using HaemulBibim.Board;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace HaemulBibim.SubwayBoss
{
    public sealed class FightPlayer
    {
        public string Name;
        public PlayerLook Look;
        public bool IsLocal;
    }

    /// <summary>싸우는 플레이어 한 명의 모습. 판정에는 관여하지 않고 받은 상태를 동작과 효과로 바꾼다.</summary>
    public sealed class HeroView : MonoBehaviour
    {
        [SerializeField] private BoardPlayerMotion avatar;
        [SerializeField] private Transform pole, flask, chest;
        [SerializeField] private TrailRenderer trail;
        [SerializeField] private TextMeshPro nameLabel;
        [SerializeField] private ParticleSystem dust, spark, heal, charge, blood;

        [Header("소리")]
        [SerializeField] private AudioSource voice;
        [SerializeField] private AudioClip[] swings, hits, steps;
        [SerializeField] private AudioClip heavySwing, critical, hurt, roll, drink, charged, fall, rescued;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private const float StepLength = 1.15f;

        private MotionDriver motion;
        private Camera view;
        private Vector3 last, velocity;
        private HeroAct act;
        private int actKey, lastTick;
        private bool isHidden;
        private float walked, loudness = 1f;
        private bool isReleased, isCharged;

        public Transform Chest => chest;
        public Color BodyColor { get; private set; }
        public string PlayerName { get; private set; }

        public void Setup(FightPlayer player, Camera camera)
        {
            view = camera;
            PlayerName = player.Name;
            motion = new MotionDriver(avatar.GetComponent<Animator>());
            PlayerLook look = PlayerLookCatalog.Instance.Validate(player.Look);
            PlayerLookView.Apply(avatar, look);
            BodyColor = PlayerLookCatalog.Instance.Bodies[look.Body];
            var colors = new MaterialPropertyBlock();
            colors.SetColor(BaseColor, BodyColor * 1.6f);
            trail.SetPropertyBlock(colors);
            trail.emitting = false;
            nameLabel.text = player.IsLocal ? string.Empty : player.Name;
            loudness = player.IsLocal ? 1f : 0.4f;
            flask.gameObject.SetActive(false);
            last = transform.position;
            motion.Loop("HeroIdle");
        }

        /// <summary>컷신 동안 잠깐 감춘다.</summary>
        public void Hide(bool isHidden)
        {
            if (this.isHidden == isHidden) return;
            this.isHidden = isHidden;
            foreach (Renderer part in GetComponentsInChildren<Renderer>(true)) part.forceRenderingOff = isHidden;
        }

        /// <summary>인트로와 결과 화면에서 자리에 세운다.</summary>
        public void Place(Vector3 position, float yaw, string state, float pace = 1f)
        {
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            last = position;
            nameLabel.alpha = 0f;
            trail.emitting = false;
            flask.gameObject.SetActive(false);
            motion.Loop(state, pace, 0.2f);
        }

        public void PlayOnce(string state, int key, float seconds) => motion.Follow(state, key, seconds, 0.1f);

        /// <summary>position은 이미 매끄럽게 만든 자리, tick은 지금 동작이 시작된 뒤 흐른 틱(소수)이다.</summary>
        public void Show(in HeroState hero, Vector3 position, float yaw, float tick)
        {
            float delta = Mathf.Max(Time.deltaTime, 0.0001f);
            velocity = Vector3.Lerp(velocity, (position - last) / delta, 1f - Mathf.Exp(-16f * delta));
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f));
            nameLabel.alpha = hero.IsUp ? 1f : 0f;

            bool isNew = hero.Act != act || hero.ActTick < lastTick - 2 || hero.IsReleased != isReleased;
            if (isNew)
            {
                actKey++;
                act = hero.Act;
                isReleased = hero.IsReleased;
                isCharged = false;
                Started(hero);
            }
            lastTick = hero.ActTick;
            float seconds = tick * BossMoves.Step;
            switch (hero.Act)
            {
                case HeroAct.Free:
                    Walk(yaw, hero.Speed);
                    break;
                case HeroAct.Roll:
                    motion.Follow("HeroRoll", actKey, seconds, 0.03f);
                    break;
                case HeroAct.Heavy when !hero.IsReleased:
                    motion.Follow("HeroCharge", actKey, seconds);
                    if (isCharged || hero.Charge < HeroRules.HeavyMax) break;
                    isCharged = true;
                    charge.Emit(26);
                    voice.PlayOneShot(charged, 0.7f * loudness);
                    break;
                case HeroAct.Heavy:
                    motion.Follow("HeroHeavy", actKey, seconds, 0.02f);
                    break;
                case HeroAct.Drink:
                    motion.Follow("HeroDrink", actKey, seconds);
                    break;
                case HeroAct.Revive:
                    motion.Loop("HeroRevive");
                    break;
                case HeroAct.Stagger:
                    motion.Follow("HeroStagger", actKey, seconds, 0.02f);
                    break;
                case HeroAct.Knocked:
                    motion.Follow("HeroKnocked", actKey, seconds, 0.02f);
                    break;
                case HeroAct.Held:
                    motion.Loop("HeroHeld", 1f, 0.05f);
                    break;
                case HeroAct.Downed:
                    motion.Follow("HeroDowned", actKey, seconds);
                    break;
                default:
                    motion.Follow("HeroLight" + (hero.Act - HeroAct.Light1 + 1), actKey, seconds, 0.04f);
                    break;
            }
            flask.gameObject.SetActive(hero.Act == HeroAct.Drink && tick < 54f);
            trail.emitting = HeroRules.IsLight(hero.Act) && tick is > 7f and < 21f || hero.Act == HeroAct.Heavy && hero.IsReleased && tick < 14f;
            last = position;
        }

        // 카메라가 자리를 잡은 뒤에 이름이 화면을 보게 한다.
        private void LateUpdate()
        {
            if (view != null) nameLabel.transform.rotation = view.transform.rotation;
        }

        // 누르는 순간의 소리와 먼지
        private void Started(in HeroState hero)
        {
            switch (hero.Act)
            {
                case HeroAct.Roll:
                    voice.PlayOneShot(roll, 0.8f * loudness);
                    dust.Emit(9);
                    break;
                case HeroAct.Heavy when hero.IsReleased:
                    voice.PlayOneShot(heavySwing, loudness);
                    break;
                case HeroAct.Drink:
                    voice.PlayOneShot(drink, 0.8f * loudness);
                    break;
                case HeroAct.Light1:
                case HeroAct.Light2:
                case HeroAct.Light3:
                    voice.PlayOneShot(swings[hero.Act - HeroAct.Light1], 0.75f * loudness);
                    break;
            }
        }

        private void Walk(float yaw, float speed)
        {
            Vector3 flat = new(velocity.x, 0f, velocity.z);
            float pace = flat.magnitude;
            if (speed < 0.1f || pace < 0.6f)
            {
                motion.Loop("HeroIdle", 1f, 0.16f);
                return;
            }
            bool isRunning = pace > 4.7f;
            float side = Mathf.DeltaAngle(yaw * Mathf.Rad2Deg, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg);
            string way = Mathf.Abs(side) < 50f ? "F" : Mathf.Abs(side) > 130f ? "B" : side < 0f ? "L" : "R";
            motion.Loop(isRunning ? "HeroRun" : "HeroMove" + way, isRunning ? pace / 5f : pace / 3.2f);
            walked += pace * Time.deltaTime;
            if (walked < StepLength * (isRunning ? 1.35f : 1f)) return;
            walked = 0f;
            voice.PlayOneShot(steps[Random.Range(0, steps.Length)], 0.4f * loudness);
            if (isRunning) dust.Emit(2);
        }

        /// <summary>내 무기가 보스에 닿았다. 잠깐 굳으며 불꽃이 튄다.</summary>
        public void Hit(Vector3 at, bool isHeavy, bool isCritical)
        {
            motion.Freeze(isCritical ? 0.11f : isHeavy ? 0.09f : 0.05f);
            spark.transform.position = at;
            spark.Emit(isCritical ? 46 : isHeavy ? 30 : 14);
            voice.PlayOneShot(isCritical ? critical : hits[Random.Range(0, hits.Length)], (isHeavy || isCritical ? 1f : 0.8f) * loudness);
        }

        public void Hurt(Impact impact)
        {
            if (impact == Impact.Grab) return;
            motion.Freeze(0.05f);
            blood.Emit(impact == Impact.Knock ? 26 : 14);
            voice.PlayOneShot(hurt, loudness);
        }

        public void Healed() => heal.Emit(22);

        public void Fell() => voice.PlayOneShot(fall, Mathf.Max(0.7f, loudness));

        public void Rescued()
        {
            heal.Emit(40);
            voice.PlayOneShot(rescued, 0.9f);
            Tween.PunchScale(avatar.transform, new Vector3(-0.25f, 0.35f, -0.25f), 0.4f, 6f);
        }

        /// <summary>결과 화면: 봉을 치우고 춤춘다.</summary>
        public void Celebrate(string dance)
        {
            pole.gameObject.SetActive(false);
            nameLabel.alpha = 1f;
            motion.Loop(dance, 1f, 0.25f);
        }
    }
}
