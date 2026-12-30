using HaemulBibim.Board;
using PrimeTween;
using UnityEngine;

namespace HaemulBibim.SubwayBoss
{
    /// <summary>단소살인마의 모습. 동작의 시간표(BossMoves)를 따라 소리, 먼지, 번쩍임을 낸다.</summary>
    public sealed class BossView : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private BoardPlayerMotion avatar;
        [SerializeField] private Color skin = new(0.93f, 0.66f, 0.47f);
        [SerializeField] private Transform chest, head, leftHand, weaponTip;
        [SerializeField] private TrailRenderer trail;
        [SerializeField] private Renderer eyes;
        [SerializeField] private Light eyeLight;
        [Header("쌍절곤")]
        [SerializeField] private BossNunchaku nunchaku;
        [Tooltip("2페이즈에 주변을 붉게 물들이는 빛")]
        [SerializeField] private Light rageLight;
        [SerializeField] private float rageBrightness = 60f;
        [Header("기 모으기")]
        [SerializeField] private Transform orb;
        [SerializeField] private ParticleSystem inflow;
        [SerializeField] private AudioSource hum;
        [Header("효과")]
        [SerializeField] private ParticleSystem dust;
        [SerializeField] private ParticleSystem debris, glint, danger, aura, burst, breath;
        [Header("소리")]
        [SerializeField] private AudioSource voice;
        [SerializeField] private AudioClip[] steps;
        [SerializeField] private AudioClip swing, slam, glintSound, dangerSound, roar, breakSound, note, ring, whack, deathFall, wave, volley, link;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly string[] Clips = { "BossRest", "BossCombo", "BossSlam", "BossThrust", "BossNotes", "BossSpin", "BossRings", "BossGrab", "BossBeat", "BossRage", "BossBroken", "BossDead", "BossLeap", "BossGather", "BossFan", "BossBurst", "BossFlurry", "BossCyclone" };
        /// <summary>컷신에서 단소 두 자루가 날아오기 시작하는 틱과 이어지는 틱</summary>
        public const float CallAt = 130f, LinkAt = 200f;

        private MotionDriver motion;
        private MaterialPropertyBlock glow;
        private Vector3 last, velocity;
        private int serial = -1;
        private float passed, walked, anger;

        /// <summary>땅이 울릴 만큼 센 일이 일어났다. 값은 세기</summary>
        public System.Action<float> Shook;
        public Transform Chest => chest;
        public Transform Head => head;
        /// <summary>잡힌 사람이 매달리는 손</summary>
        public Vector3 Grip => leftHand.position;

        private void Awake()
        {
            motion = new MotionDriver(animator);
            glow = new MaterialPropertyBlock();
            trail.emitting = false;
            last = transform.position;
        }

        private void Start()
        {
            avatar.SetColors(skin, skin);
            Lens(0f);
            orb.gameObject.SetActive(false);
            rageLight.intensity = 0f;
        }

        // 선글라스 렌즈. 화나면 붉게 달아오른다.
        private void Lens(float heat)
        {
            glow.SetColor(BaseColor, Color.Lerp(new Color(0.015f, 0.016f, 0.025f), new Color(4.2f, 0.22f, 0.12f), heat));
            eyes.SetPropertyBlock(glow);
            eyeLight.intensity = heat * (2.4f + Mathf.Sin(Time.time * 9f) * 0.5f);
        }

        public void Place(Vector3 position, float yaw)
        {
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            last = position;
        }

        public void PlayLoop(string state) => motion.Loop(state, 1f, 0.2f);
        public void PlayOnce(string state, int key, float seconds) => motion.Follow(state, key, seconds, 0.15f);

        public void Roar()
        {
            voice.PlayOneShot(roar);
            Tween.Custom(this, 1f, 0f, 1.3f, (view, heat) => view.Lens(heat), Ease.InQuad);
            breath.Emit(30);
            Shook?.Invoke(1f);
        }

        public void Show(in BossState boss, Vector3 position, float yaw, float moveTick)
        {
            float delta = Mathf.Max(Time.deltaTime, 0.0001f);
            velocity = Vector3.Lerp(velocity, (position - last) / delta, 1f - Mathf.Exp(-12f * delta));
            last = position;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f));

            if (boss.Serial != serial)
            {
                serial = boss.Serial;
                passed = -1f;
            }
            if (boss.Move == BossMove.Rest) Walk(yaw);
            else motion.Follow(Clips[(int)boss.Move], boss.Serial, moveTick * BossMoves.Step, boss.Move is BossMove.Broken or BossMove.Beat or BossMove.Fan or BossMove.Burst or BossMove.Leap ? 0.03f : 0.1f);
            Perform(boss.Move, passed, moveTick);
            passed = Mathf.Max(passed, moveTick);

            anger = Mathf.MoveTowards(anger, boss.Move == BossMove.Dead ? 0f : boss.IsRaged || boss.Move == BossMove.Rage && moveTick > LinkAt ? 1f : 0f, delta * 1.5f);
            Lens(anger);
            rageLight.intensity = anger * rageBrightness * (0.9f + 0.1f * Mathf.Sin(Time.time * 7f));
            nunchaku.Grow(boss.IsRaged ? 1f : boss.Move == BossMove.Rage ? Mathf.Clamp01((moveTick - CallAt) / (LinkAt - CallAt)) : 0f);
            Charge(boss.Move, moveTick);
            ParticleSystem.EmissionModule emission = aura.emission;
            emission.enabled = boss.IsRaged && boss.Move is not (BossMove.Broken or BossMove.Dead);
        }

        private void Walk(float yaw)
        {
            Vector3 flat = new(velocity.x, 0f, velocity.z);
            float pace = flat.magnitude;
            if (pace < 0.5f)
            {
                motion.Loop("BossRest", 1f, 0.25f);
                return;
            }
            float side = Mathf.DeltaAngle(yaw * Mathf.Rad2Deg, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg);
            motion.Loop(Mathf.Abs(side) < 45f ? "BossMoveF" : side < 0f ? "BossMoveL" : "BossMoveR", Mathf.Clamp(pace / 2.6f, 0.6f, 1.8f), 0.22f);
            walked += pace * Time.deltaTime;
            if (walked < 1.5f) return;
            walked = 0f;
            voice.PlayOneShot(steps[Random.Range(0, steps.Length)], 0.65f);
            Puff(transform.position, 4);
        }

        // 무기 끝에 기운이 모여 점점 커진다. 얼마나 모을지는 방장만 알고, 보는 사람은 크기로 짐작한다.
        private void Charge(BossMove move, float tick)
        {
            float amount = move switch
            {
                BossMove.Gather => Mathf.Clamp01((tick - 8f) / 137f),
                BossMove.Slam when tick < 58f => Mathf.Clamp01((tick - 8f) / 90f),
                BossMove.Rage when tick > CallAt && tick < LinkAt => 0.12f,
                _ => 0f
            };
            bool isOn = amount > 0f;
            if (orb.gameObject.activeSelf != isOn)
            {
                orb.gameObject.SetActive(isOn);
                if (isOn) hum.Play();
                else hum.Stop();
            }
            ParticleSystem.EmissionModule emission = inflow.emission;
            emission.enabled = isOn;
            if (!isOn) return;
            hum.pitch = 0.85f + amount * 0.75f;
            orb.position = inflow.transform.position = weaponTip.position + Vector3.up * 0.2f;
            orb.localScale = Vector3.one * (Mathf.Lerp(0.2f, 1.05f, Mathf.Sqrt(amount)) * (1f + 0.07f * Mathf.Sin(Time.time * 38f)));
            orb.rotation = Random.rotationUniform;
            Shook?.Invoke(0.12f + 0.28f * amount);
        }

        // 동작의 시간표에서 from 틱과 to 틱 사이에 지나간 일을 한다.
        private void Perform(BossMove move, float from, float to)
        {
            MoveData data = BossMoves.Of(move);
            bool Passed(float seconds) => from < seconds * BossMoves.TicksPerSecond && to >= seconds * BossMoves.TicksPerSecond;

            bool isSwinging = false;
            for (int i = 0; i < data.Strikes.Length; i++)
            {
                Strike strike = data.Strikes[i];
                float now = to * BossMoves.Step;
                isSwinging |= now > strike.From - 0.14f && now < strike.To + 0.06f;
                if (Passed(strike.From - 0.1f)) voice.PlayOneShot(swing, strike.Damage > 25f ? 1f : 0.75f);
                // 내려찍는 공격은 닿는 자리에서 땅이 튄다.
                if (strike.Shape == StrikeShape.Circle && strike.Ahead > 0f && Passed(strike.From + 0.02f))
                    Land(transform.position + transform.forward * (strike.Ahead + 0.5f), data.Shots.Length > 0 ? 1.35f : strike.Damage / 30f, data.Shots.Length > 0 ? 55 : 30);
                if (move is BossMove.Spin or BossMove.Cyclone && Passed(strike.From)) Puff(transform.position, 16);
            }
            if (move == BossMove.Fan)
                foreach (float shot in data.Shots) isSwinging |= Mathf.Abs(to * BossMoves.Step - shot) < 0.13f;
            isSwinging |= move == BossMove.Rage && to is > 208f and < 292f;
            isSwinging &= move != BossMove.Grab;
            trail.emitting = isSwinging && !nunchaku.IsLinked;
            nunchaku.Trail(isSwinging);

            // 큰 공격은 닿기 조금 전에 무기 끝이 번쩍인다.
            if (move is BossMove.Slam or BossMove.Thrust or BossMove.Leap && Passed(data.Strikes[0].From - 0.3f)) Glint(glint, glintSound, 0.6f);
            if (move == BossMove.Combo && Passed(data.Strikes[2].From - 0.4f)) Glint(glint, glintSound, 0.45f);
            if (move is BossMove.Flurry or BossMove.Cyclone && Passed(data.Strikes[0].From - 0.4f)) Glint(glint, glintSound, 0.5f);
            if (move == BossMove.Grab && Passed(0.34f)) Glint(danger, dangerSound, 1f);
            for (int i = 0; i < data.Shots.Length; i++)
            {
                if (!Passed(data.Shots[i])) continue;
                switch (move)
                {
                    case BossMove.Slam or BossMove.Leap or BossMove.Flurry:
                        voice.PlayOneShot(wave);
                        break;
                    case BossMove.Fan or BossMove.Burst:
                        voice.PlayOneShot(volley);
                        voice.PlayOneShot(move == BossMove.Fan ? swing : slam, 0.6f);
                        breath.Emit(26);
                        Shook?.Invoke(0.7f);
                        if (move == BossMove.Burst) Puff(transform.position + transform.forward, 24);
                        break;
                    case BossMove.Rings:
                        voice.PlayOneShot(ring);
                        breath.Emit(24);
                        Shook?.Invoke(0.6f);
                        break;
                    default:
                        voice.PlayOneShot(note, 0.8f);
                        breath.Emit(10);
                        break;
                }
            }
            switch (move)
            {
                case BossMove.Rage:
                    if (Passed(0.02f)) voice.PlayOneShot(breakSound);
                    if (Passed(0.5f)) Land(transform.position + transform.forward * 0.6f, 0.6f, 5);
                    if (Passed(CallAt * BossMoves.Step)) Glint(glint, glintSound, 0.8f);
                    if (Passed(LinkAt * BossMoves.Step))
                    {
                        voice.PlayOneShot(link);
                        burst.transform.position = weaponTip.position;
                        burst.Emit(90);
                        Shook?.Invoke(1.2f);
                    }
                    foreach (float at in new[] { 4.3f, 4.7f, 5.12f, 5.5f })
                        if (Passed(at)) voice.PlayOneShot(swing, 0.9f);
                    if (Passed(5.98f))
                    {
                        voice.PlayOneShot(wave);
                        Land(transform.position + transform.forward * 2.2f, 1.5f, 26);
                    }
                    if (Passed(6.24f)) Roar();
                    break;
                case BossMove.Beat:
                    foreach (float at in new[] { 0.48f, 0.8f, 1.12f })
                        if (Passed(at))
                        {
                            voice.PlayOneShot(whack);
                            burst.transform.position = Grip;
                            burst.Emit(12);
                            Shook?.Invoke(0.45f);
                        }
                    if (Passed(1.96f)) voice.PlayOneShot(swing);
                    break;
                case BossMove.Broken:
                    if (!Passed(0.02f)) break;
                    voice.PlayOneShot(breakSound);
                    burst.transform.position = chest.position;
                    burst.Emit(60);
                    Shook?.Invoke(1.1f);
                    break;
                case BossMove.Dead:
                    if (Passed(0.02f))
                    {
                        voice.PlayOneShot(breakSound);
                        voice.PlayOneShot(roar, 0.6f);
                        burst.transform.position = chest.position;
                        burst.Emit(90);
                        Shook?.Invoke(1.4f);
                    }
                    if (Passed(2.08f)) Land(transform.position + transform.forward * 1.6f, 1.3f, 40, deathFall);
                    break;
            }
        }

        private void Glint(ParticleSystem effect, AudioClip clip, float volume)
        {
            effect.transform.position = nunchaku.IsLinked && effect == glint ? nunchaku.End : weaponTip.position;
            effect.Emit(1);
            voice.PlayOneShot(clip, volume);
        }

        private void Land(Vector3 at, float power, int count, AudioClip clip = null)
        {
            Puff(at, count);
            debris.transform.position = at + Vector3.up * 0.1f;
            debris.Emit(count);
            voice.PlayOneShot(clip != null ? clip : slam, Mathf.Min(1f, power));
            Shook?.Invoke(power);
        }

        private void Puff(Vector3 at, int count)
        {
            dust.transform.position = at + Vector3.up * 0.1f;
            dust.Emit(count);
        }

        /// <summary>맞은 자리가 움찔한다.</summary>
        public void Flinch(bool isCritical)
        {
            motion.Freeze(isCritical ? 0.09f : 0.03f);
            Tween.StopAll(animator.transform);
            animator.transform.localPosition = Vector3.zero;
            Tween.ShakeLocalPosition(animator.transform, Vector3.one * (isCritical ? 0.16f : 0.06f), 0.16f, 30f);
        }

    }
}
