using System;
using HaemulBibim.Board;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HaemulBibim.OfficeEscape
{
    /// <summary>한 자리에 앉은 사람</summary>
    public sealed class OfficeSeat
    {
        public string Name;
        public PlayerLook Look;
        public bool IsLocal;
        /// <summary>이 컴퓨터가 움직이는 캐릭터인가. 혼자 할 때의 봇도 그렇다.</summary>
        public bool IsMine;
    }

    /// <summary>
    /// 사무실에서 움직이는 플레이어. 폭탄돌리기의 BombTag.controller(Running, Slap)를 그대로 쓴다.
    /// 부장님에게 잡히면 그 자리에 쓰러져 다시 일어나지 않고, 다른 사람은 걸리지 않고 지나간다.
    /// 내 캐릭터는 입력대로 움직이고, 남의 캐릭터는 Follow로 받은 위치를 따라간다.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class OfficePlayer : MonoBehaviour
    {
        private static readonly int Running = Animator.StringToHash("Running");
        private static readonly int Slap = Animator.StringToHash("Slap");
        private const float RunClipSpeed = 1.8f;        // 달리기 동작이 원래 속도일 때 발이 미끄러지지 않는 이동 속도
        private const float SlapHitSeconds = 10f / 30f; // 손이 버튼에 닿는 순간
        private const float SlapSeconds = 0.6f;
        private const float FollowRush = 1.15f;         // 받은 위치를 따라잡으려고 원래보다 빨리 달리는 배율
        private const float FollowSnap = 2.5f;          // 이보다 뒤처지면 바로 옮긴다

        [SerializeField] private BoardPlayerMotion avatar;
        [SerializeField] private TextMeshPro nameLabel;
        [SerializeField, Tooltip("내 캐릭터 발밑의 고리")] private GameObject localMark;
        [SerializeField, Min(0.1f), Tooltip("1초에 달리는 거리")] private float moveSpeed = 3.2f;
        [SerializeField, Min(30f), Tooltip("1초에 도는 각도")] private float turnSpeed = 720f;
        [SerializeField, Min(0.1f), Tooltip("버튼 앞자리에서 이 거리 안이면 누를 수 있다.")] private float pressRange = 0.7f;
        [SerializeField, Min(0.1f), Tooltip("게이지를 다 채우고 문으로 뛰어가는 속도")] private float escapeSpeed = 6.5f;
        [SerializeField] private Color localNameColor = new(1f, 0.86f, 0.3f);

        [Header("잡혔을 때")]
        [SerializeField, Tooltip("쓰러지는 동작")] private AnimationClip downClip;
        [SerializeField, Tooltip("몸 색으로 뿜어져 나오는 파티클")] private ParticleSystem splash;

        [Header("결과")]
        [SerializeField, Tooltip("춤이 들어 있는 보드 캐릭터의 애니메이터")] private RuntimeAnimatorController danceController;

        private OfficePatrolMap map;
        private OfficeSeat seat;
        private Rigidbody body;
        private CapsuleCollider capsule;
        private PlayableGraph downGraph;
        private Animator animator;
        private OfficeButton[] buttons;
        private OfficeButton near;
        private OfficeButton slapping;
        private Vector3 move;
        private Vector3 facing;
        private Vector3 followed;
        private float slapTime = -1f;
        private float movedAt = -1f;
        private Vector3[] escape;
        private int escapeStep;
        private bool isPosing;

        private bool IsSlapping => slapTime >= 0f;

        /// <summary>손이 버튼에 닿았다. 인정할지는 규칙이 정한다.</summary>
        public event Action<int> Touched;
        /// <summary>퇴근하는 사람이 문에 닿았다.</summary>
        public event Action LeftOffice;

        /// <summary>잡혀서 쓰러져 있는가</summary>
        public bool IsDown { get; private set; }
        /// <summary>아직 버튼을 눌러야 하는 사람인가. 부장님은 이런 사람만 쫓는다.</summary>
        public bool IsWorking => !IsDown && escape == null && !isPosing;
        public Color BodyColor { get; private set; } = Color.white;
        public float Yaw => Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
        /// <summary>지금까지 손을 휘두른 횟수. 남의 화면에서 같은 동작을 보여 주는 데 쓴다.</summary>
        public byte SlapCount { get; private set; }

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

        public void Setup(OfficePatrolMap office, OfficeSeat who)
        {
            map = office;
            seat = who;
            followed = transform.position;
            buttons = map.GetComponentsInChildren<OfficeButton>();
            PlayerLook look = PlayerLookCatalog.Instance.Validate(who.Look);
            PlayerLookView.Apply(avatar, look);
            BodyColor = PlayerLookCatalog.Instance.Bodies[look.Body];
            nameLabel.text = who.Name;
            nameLabel.color = who.IsLocal ? localNameColor : Color.white;
            localMark.SetActive(who.IsLocal);
            if (!who.IsMine) StopPhysics();
            // 좁은 통로에서 서로 막지 않게 사람끼리는 지나간다.
            foreach (OfficePlayer other in map.Players) Physics.IgnoreCollision(capsule, other.capsule);
            map.Players.Add(this);
        }

        private void OnDestroy()
        {
            if (map) map.Players.Remove(this);
            if (downGraph.IsValid()) downGraph.Destroy();
        }

        // ---------- 움직이기 ----------

        /// <summary>월드 기준 이동 방향. 길이는 1까지만 쓴다.</summary>
        public void SetMove(Vector3 direction)
        {
            direction.y = 0f;
            move = Vector3.ClampMagnitude(direction, 1f);
        }

        /// <summary>남의 컴퓨터에서 온 위치를 따라간다.</summary>
        public void Follow(Vector3 position, float yaw, byte slaps)
        {
            if (!IsWorking || seat.IsMine) return;
            position.y = transform.position.y;
            followed = position;
            facing = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            if (slaps == SlapCount) return;
            SlapCount = slaps;
            animator.SetTrigger(Slap);
        }

        public void PressButton()
        {
            if (!IsWorking || IsSlapping || !near || !near.IsReady) return;
            slapping = near;
            slapTime = 0f;
            SlapCount++;
            facing = near.Spot.forward;
            animator.SetTrigger(Slap);
        }

        public bool CanTouch(OfficeButton button, float slack) =>
            IsWorking && Vector3.Distance(button.Spot.position, transform.position) <= pressRange + slack;

        private void Update()
        {
            if (escape != null) RunAway();
            else if (IsWorking && seat != null)
            {
                if (seat.IsMine) Act();
                else Chase();
            }
            if (!IsDown) avatar.transform.rotation = Quaternion.RotateTowards(avatar.transform.rotation, Quaternion.LookRotation(facing), turnSpeed * Time.deltaTime);
        }

        private void Act()
        {
            if (IsSlapping)
            {
                slapTime += Time.deltaTime;
                if (slapping && slapTime >= SlapHitSeconds)
                {
                    Touched?.Invoke(slapping.Station);
                    slapping = null;
                }
                if (slapTime >= SlapSeconds) slapTime = -1f;
            }

            bool running = !IsSlapping && move.sqrMagnitude > 0.0001f;
            if (running) facing = move.normalized;
            Run(running, moveSpeed);
            FindButton();
        }

        private void Chase()
        {
            float behind = Vector3.Distance(transform.position, followed);
            if (behind > 0.02f) movedAt = Time.time;
            transform.position = behind > FollowSnap ? followed : Vector3.MoveTowards(transform.position, followed, moveSpeed * FollowRush * Time.deltaTime);
            // 다음 위치가 오기까지 잠깐 멈춘 것은 계속 달리는 것으로 본다.
            Run(movedAt >= 0f && Time.time - movedAt < 0.12f, moveSpeed);
        }

        private void Run(bool running, float speed)
        {
            animator.SetBool(Running, running);
            animator.speed = running ? speed / RunClipSpeed : 1f;
        }

        private void FixedUpdate()
        {
            if (!body.isKinematic) body.linearVelocity = IsSlapping || !IsWorking ? Vector3.zero : move * moveSpeed;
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
            if (found != near) SetNear(found);
        }

        private void SetNear(OfficeButton button)
        {
            if (near && seat.IsLocal) near.SetNear(false);
            if (button && seat.IsLocal) button.SetNear(true);
            near = button;
        }

        private void Release()
        {
            SetNear(null);
            slapping = null;
            slapTime = -1f;
            StopPhysics();
            capsule.enabled = false;
        }

        // 이제부터 transform으로 직접 옮긴다. 보간을 켜 두면 옮긴 위치가 되돌려진다.
        private void StopPhysics()
        {
            if (!body.isKinematic) body.linearVelocity = Vector3.zero;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
        }

        // ---------- 잡히기 ----------

        /// <summary>at에서 잡혀, from 쪽에서 덮쳐 와 뒤로 쓰러진다. 그 뒤로는 부딪히지도 움직이지도 않는다.</summary>
        public void KnockDown(Vector3 at, Vector3 from)
        {
            if (IsDown) return;
            Release();
            IsDown = true;
            at.y = transform.position.y;
            transform.position = at;
            Vector3 toward = from - at;
            toward.y = 0f;
            avatar.transform.rotation = Quaternion.LookRotation(RoomToLie(toward.sqrMagnitude > 0.0001f ? toward.normalized : facing));
            animator.speed = 1f;
            AnimationPlayableUtilities.PlayClip(animator, downClip, out downGraph);
        }

        /// <summary>몸 색 파티클을 count개 뿜는다.</summary>
        public void Splash(int count)
        {
            ParticleSystem.MainModule main = splash.main;
            Color.RGBToHSV(BodyColor, out float hue, out float saturation, out float value);
            main.startColor = new ParticleSystem.MinMaxGradient(BodyColor, Color.HSVToRGB(hue, saturation, value * 0.8f));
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

        // ---------- 퇴근과 결과 ----------

        /// <summary>길을 따라 문으로 뛰어가 사라진다. 결과에 영향을 주지 않으므로 화면마다 따로 달린다.</summary>
        public void EscapeTo(Vector3 door)
        {
            if (!IsWorking) return;
            Release();
            escape = map.WalkTo(transform.position, door);
            escapeStep = 0;
        }

        private void RunAway()
        {
            if (escapeStep >= escape.Length) return;
            Vector3 way = escape[escapeStep] - transform.position;
            way.y = 0f;
            if (way.sqrMagnitude > 0.0001f) facing = way.normalized;
            Run(true, escapeSpeed);
            transform.position = Vector3.MoveTowards(transform.position, transform.position + way, escapeSpeed * Time.deltaTime);
            if (way.magnitude > 0.05f || ++escapeStep < escape.Length) return;
            Run(false, 0f);
            nameLabel.gameObject.SetActive(false);
            localMark.SetActive(false);
            Tween.Scale(avatar.transform, 0f, 0.18f, Ease.InBack);
            LeftOffice?.Invoke();
        }

        /// <summary>결과 자리에 세운다. 이긴 사람은 춤추고, 잡힌 사람은 그 자리에서도 누워 있다.</summary>
        public void Pose(Vector3 position, Vector3 forward, bool dance)
        {
            Release();
            escape = null;
            isPosing = true;
            transform.position = position;
            facing = forward;
            avatar.transform.rotation = Quaternion.LookRotation(forward);
            Tween.StopAll(avatar.transform);
            avatar.transform.localScale = Vector3.one;
            nameLabel.gameObject.SetActive(true);
            if (IsDown)
            {
                nameLabel.transform.localPosition = Vector3.up * 0.75f;
                return;
            }
            animator.speed = 1f;
            animator.runtimeAnimatorController = danceController;
            animator.CrossFadeInFixedTime(dance ? "VictoryRide" : "Idle", 0f, 0, 0f);
        }

        public void ShowRank(int rank)
        {
            localMark.SetActive(false);
            // 이름이 길어도 옆 사람과 겹치지 않게 줄인다.
            nameLabel.text = $"<size={(rank == 1 ? 190 : 140)}%>{rank}등</size>\n<size={Mathf.Min(100, 500 / Mathf.Max(1, seat.Name.Length))}%>{seat.Name}";
            Tween.PunchScale(nameLabel.transform, Vector3.one * 0.6f, 0.3f, 5f);
        }

        private void LateUpdate()
        {
            Camera view = Camera.main;
            if (view) nameLabel.transform.rotation = view.transform.rotation;
        }
    }
}
