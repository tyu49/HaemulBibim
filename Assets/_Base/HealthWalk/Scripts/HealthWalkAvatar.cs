using HaemulBibim.Board;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace HaemulBibim.HealthWalk
{
    public sealed class HealthWalkPlayer
    {
        public string Name;
        public PlayerLook Look;
        public bool IsLocal;
    }

    /// <summary>달리는 플레이어 한 명의 모습. 위치와 동작은 HealthWalkRunner를 그대로 따라간다.</summary>
    public sealed class HealthWalkAvatar : MonoBehaviour
    {
        // 바로 뒤까지 따라오면 두 팔을 들고 도망친다.
        private const float PanicGap = 5f;
        private const float FinishRun = 0.45f;

        [SerializeField] private BoardPlayerMotion avatar;
        [SerializeField] private TextMeshPro nameLabel;
        [SerializeField] private ParticleSystem dust;
        [SerializeField] private ParticleSystem burst;
        [SerializeField] private GameObject medal;
        [SerializeField] private TextMeshPro medalNumber;
        [SerializeField] private SpriteRenderer medalFace;
        [SerializeField] private Color[] medalColors;

        private Animator animator;
        private Camera view;
        private string pose;
        private float dustLeft, finishedAt = -1f, offset;
        private bool isPinned;

        public HealthWalkRunner Runner { get; private set; }
        public Color BodyColor { get; private set; }
        public Vector3 Chest => avatar.transform.position + Vector3.up * 0.6f;
        public bool IsPlaced => isPinned;

        public void Setup(HealthWalkPlayer player, HealthWalkRunner runner, Camera camera, float sideOffset)
        {
            Runner = runner;
            view = camera;
            offset = sideOffset;
            animator = avatar.GetComponent<Animator>();
            PlayerLook look = PlayerLookCatalog.Instance.Validate(player.Look);
            PlayerLookView.Apply(avatar, look);
            BodyColor = PlayerLookCatalog.Instance.Bodies[look.Body];
            ParticleSystem.MainModule main = burst.main;
            main.startColor = new ParticleSystem.MinMaxGradient(BodyColor, Color.white);
            // 달리는 동안은 몸 색으로 알아본다. 이름은 결과에서만 보여 준다.
            nameLabel.text = string.Empty;
            medal.SetActive(false);
            runner.Happened += OnHappened;
        }

        /// <summary>출발하기 전. 줄이 아니라 나란히 선 자리에 있다.</summary>
        public void Stand(float x, string state, bool facingBack)
        {
            Pose place = HealthWalkTrack.At(0f, x);
            transform.SetPositionAndRotation(place.position, facingBack ? place.rotation * Quaternion.Euler(0f, 180f, 0f) : place.rotation);
            Play(state, 0.08f);
        }

        /// <summary>fraction은 마지막 틱에서 다음 틱까지 얼마나 왔는지(0~1)</summary>
        public void Follow(float fraction, float startX)
        {
            if (isPinned) return;
            float s = Mathf.Lerp(Runner.PreviousS, Runner.S, fraction);
            float x = Mathf.Lerp(Runner.PreviousX, Runner.X, fraction) * HealthWalkTrack.LaneWidth + offset;
            // 나란히 선 자리에서 가운데 줄로 모인다.
            x = Mathf.Lerp(startX, x, Mathf.SmoothStep(0f, 1f, s / 9f));

            if (Runner.State == RunState.Finished)
            {
                if (finishedAt < 0f) finishedAt = Time.time;
                float since = Time.time - finishedAt;
                s += Mathf.Min(since, FinishRun) * 9f;
                if (since > FinishRun) Play("VictoryRide", 0.15f);
            }
            float height = Runner.JumpAge < 0 ? 0f : HealthWalkRunner.HeightAt(Runner.JumpAge + fraction);
            Pose place = HealthWalkTrack.At(s, x, height);
            float lean = (Runner.Lane - Runner.X) * 22f;
            transform.SetPositionAndRotation(place.position, HealthWalkTrack.Slope(s) * Quaternion.Euler(0f, lean, -lean * 0.8f));

            if (Runner.State != RunState.Running) return;
            if (Runner.StumbleLeft > 0) Play("PlayerStumble", 0.05f);
            else if (Runner.JumpAge >= 0) Play("PlayerJump", 0.05f);
            else if (Runner.SlideAge >= 0) Play("PlayerSlide", 0.05f);
            else Play(Runner.Gap < PanicGap ? "PlayerPanic" : "PlayerRun", 0.1f);
            // 빨라질수록 발도 빨라진다.
            animator.speed = Runner.StumbleLeft > 0 || Runner.JumpAge >= 0 || Runner.SlideAge >= 0 ? 1f : HealthWalkCourse.SpeedAt(s) / 8f;
            if (height > 0f || (dustLeft -= Time.deltaTime) > 0f) return;
            dustLeft = Runner.SlideAge >= 0 ? 0.015f : 0.07f;
            dust.Emit(Runner.SlideAge >= 0 ? 2 : 1);
        }

        private void OnHappened(RunEvent what, int _)
        {
            switch (what)
            {
                case RunEvent.Land:
                    dust.Emit(7);
                    Tween.PunchScale(avatar.transform, new Vector3(0.16f, -0.22f, 0.16f), 0.22f, 7f);
                    break;
                case RunEvent.Jump:
                    dust.Emit(5);
                    pose = null;
                    break;
                case RunEvent.Slide:
                    pose = null;
                    break;
                case RunEvent.Hit or RunEvent.HitCorner or RunEvent.HitRusher:
                    pose = null;
                    burst.Emit(16);
                    break;
                case RunEvent.Drink:
                    Tween.PunchScale(avatar.transform, Vector3.one * 0.25f, 0.3f, 6f);
                    break;
                case RunEvent.Finish:
                    burst.Emit(40);
                    break;
            }
        }

        /// <summary>덮쳐져 그 자리에 뻗는다.</summary>
        public void FallDown()
        {
            isPinned = true;
            animator.speed = 1f;
            pose = null;
            Play("PlayerDown", 0.03f);
            burst.Emit(60);
            nameLabel.text = string.Empty;
        }

        /// <summary>결과 화면의 자리에 세우고 등수 메달을 보여 준다.</summary>
        public void Place(Pose place, string state, int rank, string playerName)
        {
            isPinned = true;
            Tween.StopAll(avatar.transform);
            avatar.transform.localScale = Vector3.one;
            transform.SetPositionAndRotation(place.position, place.rotation);
            animator.speed = 1f;
            pose = null;
            Play(state, 0f);
            nameLabel.text = playerName;
            nameLabel.transform.localPosition = new Vector3(0f, 1.42f, 0f);
            medal.SetActive(true);
            medalNumber.text = rank.ToString();
            medalFace.color = medalColors[Mathf.Clamp(rank - 1, 0, medalColors.Length - 1)];
            medal.transform.localPosition = new Vector3(0f, 1.95f, 0f);
            Tween.Scale(medal.transform, 0f, 1f, 0.4f, Ease.OutBack, startDelay: 0.25f * rank);
        }

        public void Play(string state, float blend)
        {
            if (pose == state) return;
            pose = state;
            animator.speed = 1f;
            animator.CrossFadeInFixedTime(state, blend, 0, 0f);
        }

        private void LateUpdate()
        {
            if (view == null) return;
            nameLabel.transform.rotation = medal.transform.rotation = view.transform.rotation;
        }
    }
}
