using System;
using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.OfficeEscape
{
    /// <summary>
    /// 상사가 네발로 사무실을 돈다. 확 기어갔다가 멈춰서 주변을 살피고, 버튼이 눌리면 그 자리로 돌진한다.
    /// 플레이어가 눈에 띄면 쫓아가고 몸에 닿으면 덮친다. 모퉁이를 돌아 숨어도 한동안 발소리를 따라 쫓고,
    /// 놓치거나 버튼에 늦게 도착하면 도망친 쪽을 몇 번 더 뒤진 뒤에야 순찰로 돌아간다.
    /// 온라인에서는 방장만 생각하고, 나머지는 Follow로 받은 위치와 동작을 그대로 보여 준다.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Animator), typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class BossPatrol : MonoBehaviour
    {
        private enum State { Look, Dash, Alert, Pounce }

        private static readonly int Crawl = Animator.StringToHash("BossCrawl");
        private static readonly int LookAround = Animator.StringToHash("BossCrawlLook");
        private static readonly int Alert = Animator.StringToHash("BossCrawlAlert");
        private static readonly int Pounce = Animator.StringToHash("BossPounce");
        private static readonly int Spot = Animator.StringToHash("BossSpot");
        private static readonly int CrawlRate = Animator.StringToHash("CrawlRate");

        // 기기 한 바퀴(14프레임, 30fps) 동안 크기 1인 모델이 나아가는 거리. build_boss.py가 출력한다.
        private const float StridePerCycle = 0.5556f;
        private const float CycleSeconds = 14f / 30f;
        private const float MaxCyclesPerSecond = 4.5f;  // 이보다 빠르면 다리가 도는 것이 보이지 않는다
        private const float CornerRadius = 0.32f;
        private const int CornerSteps = 6;
        private const float ButtonGap = 0.15f;          // 버튼 앞에 서는 자리에서 이만큼 물러나 멈춘다

        private const float EyeHeight = 0.5f;           // 이 높이로 벽에 가렸는지 본다. 가장 낮은 칸막이보다 낮다
        private const float BodyRadius = 0.28f;
        private const float ReplanSeconds = 0.12f;
        private const float FollowRush = 1.1f, FollowSnap = 3f;
        // BossPounce 동작에서 몸이 닿는 순간과 내리치는 순간(초), 그때 뿜는 파티클 수
        private static readonly (float time, int count)[] Slams = { (0.33f, 90), (0.55f, 28), (0.75f, 28), (0.95f, 28) };

        [SerializeField] private OfficePatrolMap map;
        [SerializeField, Tooltip("머리에 붙은 불빛. 이것이 향한 쪽을 본다.")] private Transform gaze;

        [Header("속도 (1초에 가는 거리)")]
        [SerializeField, Min(0.1f), Tooltip("평소에 기어다니는 속도")] private float patrolSpeed = 6f;
        [SerializeField, Min(0.1f), Tooltip("버튼이 눌렸을 때 돌진하는 속도")] private float chargeSpeed = 10f;
        [SerializeField, Min(30f), Tooltip("1초에 도는 각도")] private float turnSpeed = 1600f;

        [Header("멈추는 때")]
        [SerializeField, Tooltip("한 번에 기어가는 거리의 최소와 최대")] private Vector2 dashDistance = new(3f, 7.5f);
        [SerializeField, Min(0f), Tooltip("멈춰서 주변을 살피는 시간(초)")] private float lookSeconds = 1.1f;
        [SerializeField, Min(0f), Tooltip("버튼에 도착해 살피는 시간(초)")] private float investigateSeconds = 0.6f;
        [SerializeField, Min(0f), Tooltip("버튼 소리를 듣고 벌떡 일어서는 시간(초). 플레이어가 도망칠 틈이다.")] private float alertSeconds = 0.5f;

        [Header("발견과 추격")]
        [SerializeField, Min(0f), Tooltip("볼 수 있는 거리")] private float sightDistance = 5.4f;
        [SerializeField, Range(1f, 360f), Tooltip("볼 수 있는 각도. Gaze 불빛보다 조금 넓다.")] private float sightAngle = 80f;
        [SerializeField, Min(0f), Tooltip("이 거리 안에 있으면 등 뒤에 있어도 알아챈다. 벽에 가리면 모른다.")] private float hearDistance = 1.8f;
        [SerializeField, Min(0.1f), Tooltip("쫓아가는 속도")] private float chaseSpeed = 3.8f;
        [SerializeField, Min(0f), Tooltip("벽에 가려 못 봐도 이 시간(초) 동안은 발소리를 따라 계속 쫓는다.")] private float loseSeconds = 1.2f;
        [SerializeField, Min(0), Tooltip("놓치거나 버튼에 도착한 뒤 도망친 쪽을 뒤지는 횟수")] private int huntCount = 1;
        [SerializeField, Min(0f), Tooltip("한 번 뒤질 때 기어가는 거리")] private float huntDistance = 5f;
        [SerializeField, Min(0f), Tooltip("발견하고 벌떡 일어서는 시간(초). 이만큼 먼저 도망칠 수 있다.")] private float noticeSeconds = 0.6f;
        [SerializeField, Min(1f), Tooltip("덮치고 다시 움직이기까지의 시간(초)")] private float pounceSeconds = 1.4f;

        // 지금 가는 길의 꺾이는 점. node가 0 이상이면 그 번호의 칸이다.
        private readonly List<(Vector3 point, int node)> corners = new();
        // 꺾이는 점을 둥글게 다듬은 길. corner는 어느 꺾이는 점에서 나왔는지다.
        private readonly List<(Vector3 point, float length, int corner)> path = new();
        private Animator animator;
        private State state;
        private float travelled;
        private float waitUntil;
        private int segment;
        private int routeIndex;
        private bool charging;
        private bool strayed;           // 순찰 길에서 벗어났는가
        private OfficePlayer target;    // 쫓거나 덮치는 중인 플레이어
        private OfficePlayer suspect;   // 놓쳤거나 버튼을 누르고 달아난 플레이어
        private int huntsLeft;
        private int heardStation = -1;  // 덮치는 동안 눌린 버튼
        private float replanAt;
        private float seenAt;
        private float pounceStart;
        private int slam;
        private Vector3 pounceFrom;
        private Vector3 facing;
        private bool isPuppet;
        private Vector3 followed;
        private float followSpeed;
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        /// <summary>덮친 몸이 바닥을 칠 때마다 세기(0~1)를 알린다.</summary>
        public event Action<float> Slammed;
        /// <summary>플레이어의 몸에 닿았다. 받은 쪽이 인정하면 Pounce를 부른다.</summary>
        public event Action<OfficePlayer> Touched;

        public bool IsLookingAround => state == State.Look;
        public bool IsCharging => charging;
        public bool IsChasing => target && state != State.Pounce;
        /// <summary>쫓고 있는 사람. 없으면 null</summary>
        public OfficePlayer Target => IsChasing ? target : null;
        public float Yaw => transform.eulerAngles.y;
        /// <summary>지금 하는 동작과 그 동작을 시작한 횟수. 남의 화면에서 그대로 보여 주는 데 쓴다.</summary>
        public byte Motion => (byte)state;
        public byte MotionCount { get; private set; }
        public float CurrentSpeed => state == State.Dash ? Speed : 0f;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            animator.applyRootMotion = false;
        }

        private void OnEnable()
        {
            if (map) map.ButtonPressed += ChargeTo;
        }

        private void OnDisable()
        {
            if (map) map.ButtonPressed -= ChargeTo;
        }

        private void Start()
        {
            if (isPuppet) return;
            if (!map || map.route.Length < 2)
            {
                Debug.LogError("BossPatrol에 순찰할 OfficePatrolMap이 연결되지 않았습니다.", this);
                enabled = false;
                return;
            }

            corners.Add((World(map.nodes[map.route[0]].position), map.route[0]));
            Smooth();
            transform.position = path[0].point;
            facing = transform.forward;
            Patrol();
        }

        private void Update()
        {
            if (isPuppet)
            {
                Mimic();
                return;
            }
            if (state != State.Pounce) Watch();

            if (state == State.Dash) Move();
            else if (state == State.Pounce) Maul();
            else if (Time.time >= waitUntil)
            {
                if (state == State.Alert)
                {
                    seenAt = Time.time;     // 일어서 있던 시간은 놓친 시간으로 치지 않는다
                    Dash();
                }
                else if (huntsLeft > 0 && suspect && suspect.IsWorking) Hunt();
                else Patrol();
            }

            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(facing), turnSpeed * Time.deltaTime);
        }

        /// <summary>station번 버튼으로 돌진한다. 어디서 무엇을 하고 있었든 바로 방향을 튼다.</summary>
        private void ChargeTo(int station)
        {
            if (!isActiveAndEnabled || isPuppet || path.Count == 0) return;
            if (state == State.Pounce)
            {
                heardStation = station;
                return;
            }
            // 눈앞의 사람을 쫓는 중에는 버튼 소리에 돌아보지 않는다.
            if (target && !Blocked(target.transform.position, 0f)) return;
            target = null;
            Transform spot = map.stations[station];
            suspect = NearestPlayer(spot.position);
            huntsLeft = huntCount;
            // 이미 다른 버튼으로 달려가던 중이면 다시 일어서지 않고 바로 방향을 튼다.
            bool alreadyRunning = charging && state == State.Dash;
            HeadTo(map.NearestNode(map.transform.InverseTransformPoint(spot.position)));
            strayed = true;
            AddCorner(spot.position - spot.forward * ButtonGap, -1);
            Smooth();
            charging = true;
            if (alreadyRunning) Dash();
            else RearUp(spot.position, alertSeconds);
        }

        private OfficePlayer NearestPlayer(Vector3 point)
        {
            OfficePlayer nearest = null;
            foreach (OfficePlayer player in map.Players)
                if (player.IsWorking && (!nearest || Vector3.Distance(player.transform.position, point) < Vector3.Distance(nearest.transform.position, point))) nearest = player;
            return nearest;
        }

        /// <summary>달아난 사람이 있는 쪽으로 huntDistance만큼 길을 따라가 본다.</summary>
        private void Hunt()
        {
            huntsLeft--;
            charging = false;
            strayed = true;
            HeadTo(map.NearestNode(map.transform.InverseTransformPoint(suspect.transform.position)));
            float length = 0f;
            for (int i = 1; i < corners.Count; i++)
            {
                length += Vector3.Distance(corners[i - 1].point, corners[i].point);
                if (length < huntDistance) continue;
                corners.RemoveRange(i + 1, corners.Count - i - 1);
                break;
            }
            Smooth();
            Dash();
        }

        private void RearUp(Vector3 toward, float seconds)
        {
            state = State.Alert;
            waitUntil = Time.time + seconds;
            facing = FlatDirection(toward - transform.position);
            Show(Alert, 0.04f);
        }

        private void Show(int clip, float fade)
        {
            MotionCount++;
            animator.CrossFadeInFixedTime(clip, fade, 0, 0f);
        }

        // ---------- 남의 화면에서 따라 하기 ----------

        /// <summary>스스로 움직이지 않고 Follow로 받은 대로만 움직이게 한다. 켜기 전에 부른다.</summary>
        public void BecomePuppet()
        {
            isPuppet = true;
            followed = transform.position;
            facing = transform.forward;
        }

        public void Follow(Vector3 position, float yaw, byte motion, byte count, float speed)
        {
            if (!isPuppet) return;
            followed = position;
            followSpeed = Mathf.Max(speed, patrolSpeed);
            // 덮치는 동작은 Pounce가 맡는다.
            if (state == State.Pounce) return;
            facing = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            var wanted = (State)motion;
            if (count == MotionCount || wanted == State.Pounce) return;
            state = wanted;
            if (wanted == State.Dash) ShowCrawl(speed);
            else Show(wanted == State.Alert ? Alert : LookAround, 0.05f);
            MotionCount = count;
        }

        private void Mimic()
        {
            if (state == State.Pounce) Maul();
            else
            {
                float behind = Vector3.Distance(transform.position, followed);
                transform.position = behind > FollowSnap ? followed : Vector3.MoveTowards(transform.position, followed, followSpeed * FollowRush * Time.deltaTime);
            }
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(facing), turnSpeed * Time.deltaTime);
        }

        // ---------- 결과 ----------

        /// <summary>멈춰 서서 삿대질한다.</summary>
        public void Scold(Vector3 position, Vector3 toward)
        {
            enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(FlatDirection(toward - position)));
            animator.CrossFadeInFixedTime(Spot, 0f, 0, 0f);
        }

        // ---------- 발견, 추격, 덮치기 ----------

        /// <summary>쫓는 중이면 길을 다시 잡고, 아니면 눈에 띄는 플레이어를 찾는다.</summary>
        private void Watch()
        {
            if (target && !target.IsWorking)
            {
                // 쫓던 사람이 퇴근했다.
                target = null;
                LookAbout(lookSeconds);
                return;
            }
            if (target)
            {
                // 이미 쫓는 사람은 고개를 돌리지 않아도 벽에 가리지만 않으면 놓치지 않는다.
                if (!Blocked(target.transform.position, 0f)) seenAt = Time.time;
                else if (state == State.Dash && Time.time - seenAt >= loseSeconds)
                {
                    suspect = target;
                    huntsLeft = huntCount;
                    target = null;
                    LookAbout(investigateSeconds);
                    return;
                }
                if (state != State.Dash || Time.time < replanAt) return;
                replanAt = Time.time + ReplanSeconds;
                PlanTo(target.transform.position);
                return;
            }

            float best = sightDistance;
            Vector3 look = FlatDirection(gaze.forward);
            foreach (OfficePlayer player in map.Players)
            {
                if (!player.IsWorking) continue;
                Vector3 to = player.transform.position - transform.position;
                to.y = 0f;
                if (to.magnitude >= best || to.magnitude > hearDistance && Vector3.Angle(look, to) > sightAngle * 0.5f || Blocked(player.transform.position, 0f)) continue;
                best = to.magnitude;
                target = player;
            }
            if (!target) return;
            charging = false;
            strayed = true;
            replanAt = 0f;
            seenAt = Time.time;
            PlanTo(target.transform.position);
            RearUp(target.transform.position, noticeSeconds);
        }

        private void PlanTo(Vector3 goal)
        {
            goal.y = transform.position.y;
            if (!Blocked(goal, BodyRadius))
            {
                corners.Clear();
                corners.Add((transform.position, -1));
            }
            else HeadTo(map.NearestNode(map.transform.InverseTransformPoint(goal)));
            AddCorner(goal, -1);
            Smooth();
        }

        /// <summary>여기서 goal까지 굵기 radius로 곧게 갈 때 벽이나 가구에 막히는가. 플레이어는 막지 않는다.</summary>
        private bool Blocked(Vector3 goal, float radius)
        {
            Vector3 from = transform.position + Vector3.up * EyeHeight, way = goal - transform.position;
            way.y = 0f;
            int count = radius > 0f
                ? Physics.SphereCastNonAlloc(from, radius, way.normalized, Hits, way.magnitude, ~0, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(from, way.normalized, Hits, way.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!Hits[i].collider.GetComponentInParent<OfficePlayer>()) return true;
            return false;
        }

        private void OnTriggerStay(Collider other)
        {
            if (state == State.Pounce || !enabled || isPuppet) return;
            var player = other.GetComponentInParent<OfficePlayer>();
            // 얇은 칸막이 너머로 닿은 것은 잡은 것이 아니다.
            if (!player || !player.IsWorking || Blocked(player.transform.position, 0f)) return;
            Touched?.Invoke(player);
        }

        /// <summary>player를 덮친다. 모든 화면에서 부른다.</summary>
        public void PounceOn(OfficePlayer player)
        {
            target = player;
            charging = false;
            strayed = true;
            state = State.Pounce;
            pounceStart = Time.time;
            slam = 0;
            pounceFrom = transform.position;
            facing = FlatDirection(player.transform.position - transform.position);
            Show(Pounce, 0.03f);
        }

        private void Maul()
        {
            float time = Time.time - pounceStart;
            Vector3 onto = target.transform.position;
            onto.y = pounceFrom.y;
            transform.position = Vector3.Lerp(pounceFrom, onto, Mathf.InverseLerp(0.07f, Slams[0].time, time));
            for (; slam < Slams.Length && time >= Slams[slam].time; slam++)
            {
                target.Splash(Slams[slam].count);
                Slammed?.Invoke(slam == 0 ? 1f : 0.35f);
            }
            if (time < pounceSeconds) return;

            target = null;
            if (isPuppet)
            {
                state = State.Look;
                return;
            }
            corners.Clear();
            corners.Add((transform.position, -1));
            Smooth();
            huntsLeft = 0;
            LookAbout(lookSeconds);
            if (heardStation < 0) return;
            int station = heardStation;
            heardStation = -1;
            ChargeTo(station);
        }

        private void LookAbout(float seconds)
        {
            state = State.Look;
            waitUntil = Time.time + seconds;
            Show(LookAround, 0.06f);
        }

        // ---------- 순찰 ----------

        private void Patrol()
        {
            charging = false;
            if (strayed) routeIndex = NearestOnRoute();
            strayed = false;
            HeadTo(map.route[routeIndex]);
            float goal = UnityEngine.Random.Range(dashDistance.x, dashDistance.y);
            for (float length = 0f; length < goal;)
            {
                int from = map.route[routeIndex];
                routeIndex = (routeIndex + 1) % (map.route.Length - 1);
                int to = map.route[routeIndex];
                Vector3 gate = map.GateBetween(from, to);
                AddCorner(World(gate), -1);
                AddCorner(World(map.nodes[to].position), to);
                length += Vector3.Distance(map.nodes[from].position, gate) + Vector3.Distance(gate, map.nodes[to].position);
                if (Array.IndexOf(map.lookStops, routeIndex) >= 0) break;
            }
            Smooth();
            Dash();
        }

        private void Dash()
        {
            state = State.Dash;
            ShowCrawl(Speed);
        }

        private void ShowCrawl(float speed)
        {
            float cycles = Mathf.Min(MaxCyclesPerSecond, speed / (StridePerCycle * transform.lossyScale.y));
            animator.SetFloat(CrawlRate, cycles * CycleSeconds);
            Show(Crawl, 0.05f);
        }

        private float Speed => target ? chaseSpeed : charging ? chargeSpeed : patrolSpeed;

        private void Move()
        {
            travelled += Speed * Time.deltaTime;
            while (segment < path.Count - 2 && path[segment + 1].length < travelled) segment++;
            if (path.Count > 1)
            {
                var (from, start, _) = path[segment];
                var (to, end, _) = path[segment + 1];
                transform.position = Vector3.Lerp(from, to, Mathf.InverseLerp(start, end, travelled));
                facing = FlatDirection(to - from);
            }
            if (travelled < path[^1].length) return;

            if (target) return;     // 쫓는 중이면 Watch가 곧 길을 다시 잡는다
            LookAbout(charging || huntsLeft > 0 ? investigateSeconds : lookSeconds);
        }

        // ---------- 길 찾기 ----------

        /// <summary>지금 자리에서 target번 칸까지 가장 짧은 길을 corners에 새로 담는다.</summary>
        private void HeadTo(int target)
        {
            int[] next = map.PathsTo(target, out float[] distance);
            int behind = path[segment].corner, ahead = path[Mathf.Min(segment + 1, path.Count - 1)].corner;
            float forward = Reach(ahead, 1, distance, out int forwardEnd), back = Reach(behind, -1, distance, out int backEnd);
            if (float.IsInfinity(forward) && float.IsInfinity(back))
            {
                // 쫓느라 칸 사이 길을 벗어나 있었다. 곧게 갈 수 있는 가장 가까운 칸부터 잇는다.
                int entry = EntryNode();
                corners.Clear();
                AddCorner(transform.position, -1);
                AddCorner(World(map.nodes[entry].position), entry);
                Follow(entry, target, next);
                return;
            }
            int step = forward <= back ? 1 : -1;
            int first = step > 0 ? ahead : behind, last = step > 0 ? forwardEnd : backEnd;

            var old = new List<(Vector3 point, int node)>(corners);
            corners.Clear();
            AddCorner(transform.position, -1);
            for (int i = first; i != last + step; i += step) AddCorner(old[i].point, old[i].node);
            Follow(old[last].node, target, next);
        }

        private void Follow(int node, int target, int[] next)
        {
            for (; node != target; node = next[node])
            {
                AddCorner(World(map.GateBetween(node, next[node])), -1);
                AddCorner(World(map.nodes[next[node]].position), next[node]);
            }
        }

        private int EntryNode()
        {
            int best = -1;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < map.nodes.Length; i++)
            {
                Vector3 point = World(map.nodes[i].position);
                float length = Vector3.Distance(point, transform.position);
                if (length >= nearest || length > 3f || Blocked(point, BodyRadius * 0.8f)) continue;
                nearest = length;
                best = i;
            }
            return best >= 0 ? best : map.NearestNode(map.transform.InverseTransformPoint(transform.position));
        }

        private int NearestOnRoute()
        {
            map.PathsTo(EntryNode(), out float[] distance);
            int best = 0;
            for (int i = 1; i < map.route.Length - 1; i++)
                if (distance[map.route[i]] < distance[map.route[best]]) best = i;
            return best;
        }

        // first번 꺾이는 점부터 step 방향으로 처음 만나는 칸을 거쳐 목적지까지 가는 거리
        private float Reach(int first, int step, float[] distance, out int end)
        {
            float length = Vector3.Distance(transform.position, corners[first].point);
            for (end = first; end >= 0 && end < corners.Count; end += step)
            {
                if (end != first) length += Vector3.Distance(corners[end - step].point, corners[end].point);
                if (corners[end].node >= 0) return length + distance[corners[end].node];
            }
            return float.PositiveInfinity;
        }

        private void AddCorner(Vector3 point, int node)
        {
            if (corners.Count > 0 && Vector3.Distance(corners[^1].point, point) < 0.001f)
            {
                if (node >= 0) corners[^1] = (corners[^1].point, node);
                return;
            }
            corners.Add((point, node));
        }

        private void Smooth()
        {
            path.Clear();
            travelled = 0f;
            segment = 0;
            Append(corners[0].point, 0);
            for (int i = 1; i < corners.Count - 1; i++)
            {
                Vector3 point = corners[i].point, back = corners[i - 1].point - point, ahead = corners[i + 1].point - point;
                Vector3 enter = point + back.normalized * Mathf.Min(CornerRadius, back.magnitude * 0.48f);
                Vector3 leave = point + ahead.normalized * Mathf.Min(CornerRadius, ahead.magnitude * 0.48f);
                for (int k = 0; k <= CornerSteps; k++)
                {
                    float t = k / (float)CornerSteps;
                    Append(Vector3.Lerp(Vector3.Lerp(enter, point, t), Vector3.Lerp(point, leave, t), t), i);
                }
            }
            if (corners.Count > 1) Append(corners[^1].point, corners.Count - 1);
        }

        private void Append(Vector3 point, int corner)
        {
            float step = path.Count == 0 ? 0f : Vector3.Distance(path[^1].point, point);
            path.Add((point, path.Count == 0 ? 0f : path[^1].length + step, corner));
        }

        private Vector3 World(Vector3 local) => map.transform.TransformPoint(local);

        private Vector3 FlatDirection(Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude < 0.000001f ? facing : direction.normalized;
        }
    }
}
