using HaemulBibim.Board;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HaemulBibim.OfficeEscape
{
    /// <summary>
    /// 사무실에서 움직이는 플레이어. 폭탄돌리기의 BombTag.controller(Running, Slap)를 그대로 쓴다.
    /// 부장님에게 잡히면 그 자리에 쓰러져 다시 일어나지 않고, 다른 사람은 걸리지 않고 지나간다.
    /// 입력은 OfficePlayerInput이 넣어 준다. 멀티에서 남의 캐릭터는 그 컴포넌트를 끄고 받은 값을 넣으면 된다.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class OfficePlayer : MonoBehaviour
    {
        private static readonly int Running = Animator.StringToHash("Running");
        private static readonly int Slap = Animator.StringToHash("Slap");
        private const float RunClipSpeed = 1.8f;        // 달리기 동작이 원래 속도일 때 발이 미끄러지지 않는 이동 속도
        private const float SlapHitSeconds = 10f / 30f; // 손이 버튼에 닿는 순간
        private const float SlapSeconds = 0.6f;

        [SerializeField] private OfficePatrolMap map;
        [SerializeField] private BoardPlayerMotion avatar;
        [SerializeField, Min(0.1f), Tooltip("1초에 달리는 거리")] private float moveSpeed = 3.2f;
        [SerializeField, Min(30f), Tooltip("1초에 도는 각도")] private float turnSpeed = 720f;
        [SerializeField, Min(0.1f), Tooltip("버튼 앞자리에서 이 거리 안이면 누를 수 있다.")] private float pressRange = 0.7f;

        [Header("잡혔을 때")]
        [SerializeField, Tooltip("쓰러지는 동작")] private AnimationClip downClip;
        [SerializeField, Tooltip("몸 색으로 뿜어져 나오는 파티클")] private ParticleSystem splash;

        private Rigidbody body;
        private CapsuleCollider capsule;
        private PlayableGraph downGraph;
        private Color bodyColor = Color.white;
        private Animator animator;
        private OfficeButton[] buttons;
        private OfficeButton near;
        private OfficeButton slapping;
        private Vector3 move;
        private Vector3 facing;
        private float slapTime = -1f;

        private bool IsSlapping => slapTime >= 0f;

        /// <summary>잡혀서 쓰러져 있는가</summary>
        public bool IsDown { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            animator = avatar.GetComponent<Animator>();
            facing = transform.forward;
            // 벽에 비스듬히 부딪혀도 걸리지 않고 미끄러지게 한다.
            capsule = GetComponent<CapsuleCollider>();
            capsule.sharedMaterial = new PhysicsMaterial("OfficePlayer")
            {
                dynamicFriction = 0f, staticFriction = 0f, frictionCombine = PhysicsMaterialCombine.Minimum
            };
        }

        private void Start()
        {
            buttons = map.GetComponentsInChildren<OfficeButton>();
            PlayerLook look = PlayerLookCatalog.Instance.Validate(PlayerLook.LoadMine());
            PlayerLookView.Apply(avatar, look);
            bodyColor = PlayerLookCatalog.Instance.Bodies[look.Body];
        }

        private void OnEnable()
        {
            if (map) map.Players.Add(this);
        }

        private void OnDisable()
        {
            if (map) map.Players.Remove(this);
        }

        private void OnDestroy()
        {
            if (downGraph.IsValid()) downGraph.Destroy();
        }

        /// <summary>from 쪽에서 덮쳐 와 뒤로 쓰러진다. 그 뒤로는 부딪히지도 움직이지도 않는다.</summary>
        public void KnockDown(Vector3 from)
        {
            if (IsDown) return;
            IsDown = true;
            slapping = null;
            slapTime = -1f;
            if (near) near.SetHighlighted(false);
            near = null;
            body.linearVelocity = Vector3.zero;
            body.isKinematic = true;
            capsule.enabled = false;

            Vector3 toward = from - transform.position;
            toward.y = 0f;
            avatar.transform.rotation = Quaternion.LookRotation(RoomToLie(toward.sqrMagnitude > 0.0001f ? toward.normalized : facing));
            animator.speed = 1f;
            AnimationPlayableUtilities.PlayClip(animator, downClip, out downGraph);
        }

        /// <summary>몸 색 파티클을 count개 뿜는다.</summary>
        public void Splash(int count)
        {
            ParticleSystem.MainModule main = splash.main;
            Color.RGBToHSV(bodyColor, out float hue, out float saturation, out float value);
            main.startColor = new ParticleSystem.MinMaxGradient(bodyColor, Color.HSVToRGB(hue, saturation, value * 0.8f));
            splash.Emit(count);
        }

        // 누운 몸이 벽을 뚫지 않는 방향 가운데 원하는 방향에 가장 가까운 것
        private Vector3 RoomToLie(Vector3 wanted)
        {
            const float HalfBody = 0.62f;
            Vector3 center = transform.position + Vector3.up * 0.3f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 way = Quaternion.Euler(0f, (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * 25f, 0f) * wanted;
                if (!Physics.Raycast(center, way, HalfBody, ~0, QueryTriggerInteraction.Ignore) && !Physics.Raycast(center, -way, HalfBody, ~0, QueryTriggerInteraction.Ignore)) return way;
            }
            return wanted;
        }

        /// <summary>월드 기준 이동 방향. 길이는 1까지만 쓴다.</summary>
        public void SetMove(Vector3 direction)
        {
            direction.y = 0f;
            move = Vector3.ClampMagnitude(direction, 1f);
        }

        public void PressButton()
        {
            if (IsDown || IsSlapping || !near) return;
            slapping = near;
            slapTime = 0f;
            facing = near.Spot.forward;
            animator.SetTrigger(Slap);
        }

        private void Update()
        {
            if (IsDown) return;
            if (IsSlapping)
            {
                slapTime += Time.deltaTime;
                if (slapping && slapTime >= SlapHitSeconds)
                {
                    slapping.Press();
                    slapping = null;
                }
                if (slapTime >= SlapSeconds) slapTime = -1f;
            }

            bool running = !IsSlapping && move.sqrMagnitude > 0.0001f;
            if (running) facing = move.normalized;
            animator.SetBool(Running, running);
            animator.speed = running ? moveSpeed / RunClipSpeed : 1f;
            avatar.transform.rotation = Quaternion.RotateTowards(avatar.transform.rotation, Quaternion.LookRotation(facing), turnSpeed * Time.deltaTime);
            FindButton();
        }

        private void FixedUpdate()
        {
            if (!IsDown) body.linearVelocity = IsSlapping ? Vector3.zero : move * moveSpeed;
        }

        private void FindButton()
        {
            OfficeButton found = null;
            float best = pressRange;
            foreach (OfficeButton button in buttons)
            {
                float distance = Vector3.Distance(button.Spot.position, transform.position);
                if (distance >= best) continue;
                best = distance;
                found = button;
            }
            if (found == near) return;
            if (near) near.SetHighlighted(false);
            if (found) found.SetHighlighted(true);
            near = found;
        }
    }
}
