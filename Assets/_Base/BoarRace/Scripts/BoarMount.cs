using HaemulBibim.Board;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace HaemulBibim.BoarRace
{
    public sealed class BoarPlayer
    {
        public string Name;
        public PlayerLook Look;
        public bool IsLocal;
    }

    /// <summary>멧돼지와 그 위의 플레이어. 판정에는 관여하지 않고 받은 위치와 속도로 뛰는 모습을 만든다.</summary>
    public sealed class BoarMount : MonoBehaviour
    {
        [Header("멧돼지")]
        [SerializeField] private Transform boar;
        [SerializeField] private Transform head, tail, saddle;
        [Tooltip("왼쪽 앞, 오른쪽 앞, 왼쪽 뒤, 오른쪽 뒤")]
        [SerializeField] private Transform[] legs;
        [SerializeField] private Renderer blanket;
        [Tooltip("야생 멧돼지로 갈아타면 가죽을 바꿔 입힌다.")]
        [SerializeField] private Renderer[] hides;
        [SerializeField] private Material wildHide;
        [SerializeField] private BoarWild stray;

        [Header("플레이어")]
        [SerializeField] private BoardPlayerMotion avatar;
        [SerializeField] private BoarLash lash;
        [SerializeField] private TextMeshPro nameLabel;
        [SerializeField] private GameObject medal;
        [SerializeField] private TextMeshPro medalNumber;
        [SerializeField] private SpriteRenderer medalFace;
        [SerializeField] private Color[] medalColors;

        [Header("효과")]
        [SerializeField] private ParticleSystem dust;
        [SerializeField] private ParticleSystem burst, snort, boost;
        [SerializeField] private GameObject aim;

        private static readonly float[] LegPhase = { 0f, 0.12f, 0.52f, 0.64f };
        private const float HopHeight = 2.1f;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private Animator animator;
        private SpriteRenderer aimMark;
        private Camera view;
        private Vector3 boarHome, boarSize, headHome;
        private Material homeHide;
        private Quaternion headTurn, tailTurn;
        private Quaternion[] legTurn;
        private string pose;
        private float pace, stride, lean, twist, whipLeft, dustLeft, turned, spin, hop;
        private bool wasFlying, isPlaced, isHopping;
        private int ridden = -1;

        public Color BodyColor { get; private set; }
        public Transform Chest => avatar.transform;
        /// <summary>발이 땅을 찬 순간 불린다. 내 멧돼지의 발소리에 쓴다.</summary>
        public System.Action Stepped;

        public void Setup(BoarPlayer player, Camera camera)
        {
            view = camera;
            animator = avatar.GetComponent<Animator>();
            aimMark = aim.GetComponentInChildren<SpriteRenderer>(true);
            boarHome = boar.localPosition;
            boarSize = boar.localScale;
            homeHide = hides[0].sharedMaterial;
            headHome = head.localPosition;
            headTurn = head.localRotation;
            tailTurn = tail.localRotation;
            legTurn = System.Array.ConvertAll(legs, leg => leg.localRotation);
            stride = Random.value;

            PlayerLook look = PlayerLookCatalog.Instance.Validate(player.Look);
            PlayerLookView.Apply(avatar, look);
            BodyColor = PlayerLookCatalog.Instance.Bodies[look.Body];
            // 안장 담요를 몸 색으로 물들여 뒤에서도 누구인지 보인다.
            var colors = new MaterialPropertyBlock();
            colors.SetColor(BaseColor, BodyColor);
            blanket.SetPropertyBlock(colors);
            ParticleSystem.MainModule main = burst.main;
            main.startColor = new ParticleSystem.MinMaxGradient(BodyColor, Color.white);
            nameLabel.text = player.IsLocal ? string.Empty : player.Name;
            medal.SetActive(false);
            SetAim(false);
            Play("RideIdle", 0f);
        }

        /// <summary>경주로 위의 자리에 놓고 speed에 맞춰 뛰게 한다. jump는 야생 멧돼지로 옮겨 타는 데 남은 틱이다.</summary>
        public void Ride(float s, float x, float speed, float sideSpeed, bool stunned, float jump = 0f)
        {
            if (isPlaced) return;
            Hop(s, x, jump);
            float leap = BoarCourse.LeapAt(s);
            bool flying = leap > 0.05f || isHopping;
            Pose place = BoarTrack.At(s, x, leap);
            lean = Mathf.Lerp(lean, Mathf.Clamp(sideSpeed / 9f, -1f, 1f) * (isHopping ? 0.4f : 1f), 1f - Mathf.Exp(-14f * Time.deltaTime));
            transform.SetPositionAndRotation(place.position, BoarTrack.Facing(s) * Quaternion.Euler(0f, lean * 20f, -lean * 13f));
            pace = speed;
            Gallop(speed, flying, stunned);

            whipLeft -= Time.deltaTime;
            if (stunned) Play("RideHit", 0.04f);
            else if (whipLeft > 0f) Play("RideWhip", 0.03f);
            else if (flying) Play("RideAir", 0.12f);
            else Play(speed > 1f ? "RideRun" : "RideIdle", 0.12f);

            if (wasFlying && !flying && !isHopping)
            {
                dust.Emit(26);
                Tween.PunchScale(boar, new Vector3(0.18f, -0.26f, 0.14f), 0.3f, 6f);
            }
            wasFlying = flying;
            if (flying || speed < 3f || (dustLeft -= Time.deltaTime) > 0f) return;
            dustLeft = stunned ? 0.012f : 0.022f;
            dust.Emit(1);
        }

        // 타던 멧돼지는 그 자리에 두고 사람만 날아가 야생 멧돼지의 등에 내려앉는다.
        private void Hop(float s, float x, float jump)
        {
            hop = jump > 0f ? 1f - jump / BoarRider.JumpTicks : 0f;
            if (isHopping == jump > 0f) return;
            isHopping = jump > 0f;
            boar.gameObject.SetActive(!isHopping);
            if (!isHopping) return;
            BoarWild left = Instantiate(stray, transform.parent);
            left.gameObject.SetActive(true);
            left.SetHide(hides[0].sharedMaterial);
            left.Leave(s, x, pace);
            boost.Stop();
        }

        /// <summary>지금 타고 있는 멧돼지. 야생이면 가죽이 달라진다.</summary>
        public void SetBoar(int wild)
        {
            if (ridden == wild || isHopping) return;
            ridden = wild;
            foreach (Renderer part in hides) part.sharedMaterial = wild >= 0 ? wildHide : homeHide;
            if (wild < 0) return;
            burst.Emit(30);
            dust.Emit(24);
            boost.Play();
            Snort();
            Tween.StopAll(boar);
            boar.localScale = boarSize;
            Tween.PunchScale(boar, new Vector3(0.28f, -0.34f, 0.24f), 0.4f, 6f);
        }

        // 네 다리가 모였다 뻗는 질주. 몸통은 한 박자 늦게 출렁인다.
        private void Gallop(float speed, bool flying, bool stunned)
        {
            float rate = Mathf.Clamp(speed / 5.6f, 0f, 3.8f);
            float before = stride;
            if (!flying) stride += rate * Time.deltaTime;
            float power = Mathf.Clamp01(speed / 9f), wave = stride * Mathf.PI * 2f;
            if (!flying && speed > 2f && Mathf.Floor(stride * 2f) != Mathf.Floor(before * 2f)) Stepped?.Invoke();

            for (int i = 0; i < legs.Length; i++)
            {
                float swing = flying ? (i < 2 ? -52f : 48f) : Mathf.Sin(wave + LegPhase[i] * Mathf.PI * 2f) * 46f * power;
                legs[i].localRotation = Quaternion.Slerp(legs[i].localRotation, Quaternion.Euler(swing, 0f, 0f) * legTurn[i], flying ? 1f - Mathf.Exp(-12f * Time.deltaTime) : 1f);
            }
            float bob = flying ? 0f : Mathf.Abs(Mathf.Sin(wave + 0.5f)) * 0.15f * power;
            float pitch = flying ? 0f : Mathf.Sin(wave + 1.1f) * 7.5f * power;
            spin = stunned ? spin + Time.deltaTime * 26f : 0f;
            float wobble = stunned ? Mathf.Sin(spin) * 15f : 0f;
            boar.localPosition = boarHome + Vector3.up * bob;
            boar.localRotation = Quaternion.Euler(pitch, stunned ? Mathf.Cos(spin * 0.7f) * 16f : 0f, wobble);
            head.localPosition = headHome;
            head.localRotation = Quaternion.Euler(-pitch * 1.25f + (stunned ? 14f : 5f * power), lean * 14f, 0f) * headTurn;
            tail.localRotation = Quaternion.Euler(Mathf.Sin(wave * 2f) * 16f * (0.3f + power), Mathf.Sin(Time.time * 9f) * 20f, 0f) * tailTurn;
        }

        /// <summary>출발선에서 콧김을 뿜으며 앞발로 땅을 긁는다. k는 0~1</summary>
        public void Paw(float k)
        {
            legs[0].localRotation = Quaternion.Euler(Mathf.Sin(k * Mathf.PI * 2f) * 32f - 10f, 0f, 0f) * legTurn[0];
            head.localRotation = Quaternion.Euler(14f + Mathf.Sin(k * Mathf.PI * 2f) * 5f, 0f, 0f) * headTurn;
        }

        public void Snort()
        {
            snort.Emit(14);
            Tween.PunchLocalRotation(head, new Vector3(-16f, 0f, 0f), 0.35f, 6f);
        }

        public void Kick() => dust.Emit(6);

        public void Whip(BoarMount target) => Whip(target != null ? target.transform : null, 0.42f);

        /// <summary>야생 멧돼지를 낚아챈다. 휘두르자마자 뛰어오른다.</summary>
        public void Catch(Transform wild) => Whip(wild, 0.16f);

        private void Whip(Transform target, float seconds)
        {
            whipLeft = seconds;
            pose = null;
            Vector3 way = target != null ? transform.InverseTransformPoint(target.position) : new Vector3(1.2f, 0.9f, 5f);
            turned = Mathf.Clamp(Mathf.Atan2(way.x, Mathf.Max(0.2f, way.z)) * Mathf.Rad2Deg, -110f, 110f);
            lash.Swing(transform, target, way);
        }

        /// <summary>맞거나 부딪혔을 때</summary>
        public void Hurt(int amount)
        {
            burst.Emit(amount);
            pose = null;
            Tween.StopAll(boar);
            boar.localScale = boarSize;
            Tween.PunchScale(boar, new Vector3(0.3f, -0.3f, 0.3f), 0.35f, 7f);
        }

        public void Eat()
        {
            boost.Play();
            Snort();
            Tween.PunchScale(boar, Vector3.one * 0.2f, 0.3f, 6f);
        }

        /// <summary>채찍이 닿는 상대라는 표시</summary>
        public void SetAim(bool visible)
        {
            if (aim.activeSelf == visible) return;
            aim.SetActive(visible);
            if (visible) Tween.Scale(aim.transform, 1.8f, 1f, 0.14f, Ease.OutQuad, useUnscaledTime: false);
        }

        /// <summary>결과 화면의 자리에 세운다. 1등은 멧돼지 등에 올라서서 춤춘다.</summary>
        public void Place(Pose place, string dance, int rank)
        {
            isPlaced = true;
            isHopping = false;
            boar.gameObject.SetActive(true);
            Tween.StopAll(boar);
            boar.localScale = boarSize;
            transform.SetPositionAndRotation(place.position, place.rotation);
            for (int i = 0; i < legs.Length; i++) legs[i].localRotation = legTurn[i];
            boar.SetLocalPositionAndRotation(boarHome, Quaternion.identity);
            head.localRotation = headTurn;
            lash.gameObject.SetActive(false);
            SetAim(false);
            turned = twist = 0f;
            avatar.transform.SetPositionAndRotation(saddle.position + (rank == 1 ? transform.up * 0.05f : Vector3.zero), saddle.rotation);
            pose = null;
            Play(rank == 1 ? dance : rank == 2 ? "RideAir" : "RideIdle", 0f);
            nameLabel.transform.localPosition = new Vector3(0f, rank == 1 ? 3.05f : 2.45f, 0f);
            medal.SetActive(true);
            medalNumber.text = rank.ToString();
            medalFace.color = medalColors[Mathf.Clamp(rank - 1, 0, medalColors.Length - 1)];
            medal.transform.localPosition = nameLabel.transform.localPosition + Vector3.up * 0.62f;
            Tween.Scale(medal.transform, 0f, 1f, 0.4f, Ease.OutBack, startDelay: 0.3f * rank);
        }

        private void Play(string state, float blend)
        {
            if (pose == state) return;
            pose = state;
            animator.CrossFadeInFixedTime(state, blend, 0, 0f);
        }

        private void LateUpdate()
        {
            if (view == null) return;
            // 몸통이 출렁이는 만큼 탄 사람도 따라 움직이고, 휘두를 때는 때리는 쪽으로 튼다.
            twist = Mathf.Lerp(twist, whipLeft > 0f ? turned : 0f, 1f - Mathf.Exp(-(whipLeft > 0f ? 26f : 9f) * Time.deltaTime));
            if (!isPlaced)
            {
                // 옮겨 타는 동안에는 몸 가운데를 축으로 한 바퀴 돈다.
                Quaternion sit = saddle.rotation * Quaternion.Euler(0f, twist, 0f), flip = sit * Quaternion.Euler(Mathf.SmoothStep(0f, 1f, hop) * 360f, 0f, 0f);
                Vector3 middle = Vector3.up * 0.55f;
                avatar.transform.SetPositionAndRotation(saddle.position + Vector3.up * (HopHeight * 4f * hop * (1f - hop)) + sit * middle - flip * middle, flip);
                lash.Draw(transform, pace);
            }
            Quaternion facing = view.transform.rotation;
            nameLabel.transform.rotation = medal.transform.rotation = aim.transform.rotation = facing;
            if (isPlaced) return;
            // 이름은 멀리서도 읽히고, 카메라에 바짝 붙은 멧돼지의 것은 화면을 가리지 않게 사라진다.
            float distance = Vector3.Dot(nameLabel.transform.position - view.transform.position, view.transform.forward);
            nameLabel.transform.localScale = Vector3.one * Mathf.Clamp(distance * 0.09f, 0.4f, 2.2f);
            nameLabel.alpha = Mathf.InverseLerp(3.5f, 5.5f, distance);
            aimMark.color = new Color(1f, 1f, 1f, nameLabel.alpha);
        }
    }
}
