using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HaemulBibim.Board;
using HorseRace;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace HaemulBibim.OfficeEscape
{
    /// <summary>방장이 모두에게 1초에 여러 번 보내는 사무실의 모습</summary>
    public struct OfficeSnapshot
    {
        public int Number;
        /// <summary>x와 z는 위치, y는 바라보는 각도</summary>
        public Vector3 Boss;
        public byte BossMotion, BossMotionCount;
        public float BossSpeed;
        /// <summary>부장님이 쫓는 자리. 없으면 255</summary>
        public byte Chased;
        public Vector3[] People;
        public byte[] Slaps;
    }

    /// <summary>
    /// 칼퇴근 대작전의 화면과 입력. 규칙은 OfficeEscapeMatch가 정한다.
    /// 씬을 바로 실행하면 봇과 하고, 보드게임에서는 BoardOfficeEscape가 GoOnline으로 통신을 맡는다.
    /// 부장님은 방장 컴퓨터에서만 생각하고, 각자의 캐릭터는 각자의 컴퓨터가 움직인다.
    /// </summary>
    public sealed class OfficeEscapeGame : MonoBehaviour, IOfficeStage
    {
        private const byte Nobody = 255;
        private const float SendInterval = 0.05f;
        // 통신이 늦은 만큼 버튼에서 떨어져 보여도 인정하는 거리
        private const float TouchSlack = 1.2f;
        // 내가 잡히면 카메라가 덮치는 곳으로 파고들었다가 돌아온다.
        private const float DiveSeconds = 1.9f, DiveReach = 0.62f;
        private static readonly string[] TestNames = { "나", "봇 하나", "봇 둘", "봇 셋" };

        [Header("혼자 테스트")]
        [SerializeField] private bool fillTestPlayers = true;
        [SerializeField, Range(1, 4)] private int testPlayerCount = 4;
        [Tooltip("내 캐릭터도 봇이 움직인다.")]
        [SerializeField] private bool playMyselfAsBot;

        [Header("무대")]
        [SerializeField] private Camera view;
        [SerializeField] private OfficePatrolMap map;
        [SerializeField] private BossPatrol boss;
        [SerializeField] private OfficePlayer playerPrefab;
        [SerializeField] private Transform[] starts;
        [Tooltip("퇴근하는 문 앞")]
        [SerializeField] private Transform door;
        [Tooltip("1등이 춤추는 자리와 그 옆자리들")]
        [SerializeField] private Transform[] podium;
        [SerializeField] private Transform scoldSpot, resultView;
        [SerializeField] private ParticleSystem confetti;
        [SerializeField] private HorseRaceIntro intro;
        [SerializeField] private OfficeEscapeHud hud;
        [SerializeField] private float resultDuration = 7f;

        [Header("소리")]
        [SerializeField] private AudioSource effects;
        [SerializeField] private AudioSource music;
        [SerializeField] private AudioClip goSound, pressSound, gaugeSound, alertSound, caughtSound, slamSound, leaveSound, tickSound, cheerSound, workMusic, victoryMusic;

        private OfficePlayer[] people = Array.Empty<OfficePlayer>();
        private OfficeSeat[] seats = Array.Empty<OfficeSeat>();
        private OfficeButton[] buttons;
        private OfficeEscapeMatch match;
        private Pose home;
        private Vector3 diveAt;
        private float divedAt = float.NegativeInfinity;
        private float shake, limit, startedAt, sendAt;
        private int localSeat = -1, sent, received = -1;
        private byte chased = Nobody;
        private bool isOnline, isHost = true, isOpen, cameraFree, canRestart;

        public event Action IntroFinished;
        public event Action ResultShown;
        /// <summary>내 캐릭터의 위치(y는 각도)와 손을 휘두른 횟수</summary>
        public event Action<Vector3, byte> Moved;
        /// <summary>내 손이 닿은 버튼</summary>
        public event Action<int> Touched;
        /// <summary>방장에게서만 불린다.</summary>
        public event Action<OfficeSnapshot> SnapshotReady;

        public int LocalSeat => localSeat;

        private void Awake()
        {
            buttons = map.GetComponentsInChildren<OfficeButton>().OrderBy(button => button.Station).ToArray();
            boss.enabled = false;
        }

        private void Start()
        {
            if (fillTestPlayers && people.Length == 0) Begin(CreateTestSeats());
        }

        /// <summary>통신을 밖에 맡긴다. 씬이 열리자마자, Start 전에 부른다.</summary>
        public void GoOnline(bool host)
        {
            isOnline = true;
            isHost = host;
            fillTestPlayers = false;
        }

        public void Begin(IReadOnlyList<OfficeSeat> newSeats)
        {
            if (newSeats.Count < 1 || newSeats.Count > starts.Length)
                throw new ArgumentException($"1~{starts.Length}명만 할 수 있습니다.", nameof(newSeats));
            seats = newSeats.ToArray();
            people = new OfficePlayer[seats.Length];
            localSeat = Array.FindIndex(seats, seat => seat.IsLocal);
            for (int i = 0; i < seats.Length; i++)
            {
                OfficePlayer person = people[i] = Instantiate(playerPrefab, starts[i].position, starts[i].rotation, transform);
                person.name = "Player_" + (i + 1);
                person.Setup(map, seats[i]);
                int seat = i;
                person.LeftOffice += () => ShowLeave(seat);
                if (seats[i].IsMine) person.Touched += station => ReportTouch(seat, station);
            }
            hud.Setup(seats, people.Select(person => person.BodyColor).ToArray());
            boss.Slammed += Shake;
            if (isHost) boss.Touched += OnBossTouched;
            else
            {
                boss.BecomePuppet();
                boss.enabled = true;
            }
            StartCoroutine(PlayIntro());
        }

        private IEnumerator PlayIntro()
        {
            yield return intro.Play(view, map.transform, people[Mathf.Max(0, localSeat)].transform);
            home = new Pose(view.transform.position, view.transform.rotation);
            cameraFree = true;
            IntroFinished?.Invoke();
            if (!isOnline) yield return RunMatch(this);
        }

        /// <summary>방장이 첫 신호부터 순위까지 진행한다.</summary>
        public IEnumerator RunMatch(IOfficeStage stage)
        {
            match = new OfficeEscapeMatch(stage, people.Length, buttons.Length);
            yield return match.Run();
        }

        public int[] Ranks => match.Ranks;

        // ---------- 방장의 판정 ----------

        private void ReportTouch(int seat, int station)
        {
            if (isHost) TouchButton(seat, station);
            else Touched?.Invoke(station);
        }

        /// <summary>방장이 보기에도 버튼 앞에 있을 때만 인정한다.</summary>
        public void TouchButton(int seat, int station)
        {
            if (match == null || seat < 0 || seat >= people.Length || station < 0 || station >= buttons.Length) return;
            if (people[seat].CanTouch(buttons[station], TouchSlack)) match.Press(seat, station);
        }

        private void OnBossTouched(OfficePlayer person) =>
            match?.Catch(Array.IndexOf(people, person), person.transform.position, boss.transform.position);

        // ---------- 주고받기 ----------

        public void PersonMoved(int seat, Vector3 pose, byte slaps)
        {
            if (seat >= 0 && seat < people.Length) people[seat].Follow(new Vector3(pose.x, 0f, pose.z), pose.y, slaps);
        }

        public void ShowSnapshot(OfficeSnapshot snapshot)
        {
            // 순서가 뒤바뀌어 늦게 온 것은 버린다.
            if (isHost || snapshot.Number <= received || snapshot.People.Length != people.Length) return;
            received = snapshot.Number;
            boss.Follow(new Vector3(snapshot.Boss.x, boss.transform.position.y, snapshot.Boss.z), snapshot.Boss.y, snapshot.BossMotion, snapshot.BossMotionCount, snapshot.BossSpeed);
            SetChased(snapshot.Chased);
            for (int i = 0; i < people.Length; i++) PersonMoved(i, snapshot.People[i], snapshot.Slaps[i]);
        }

        private void SendState()
        {
            if (!isOnline || !isOpen || Time.time < sendAt) return;
            sendAt = Time.time + SendInterval;
            if (!isHost)
            {
                if (localSeat >= 0 && people[localSeat].IsWorking) Moved?.Invoke(PoseOf(people[localSeat]), people[localSeat].SlapCount);
                return;
            }
            Vector3 at = boss.transform.position;
            SnapshotReady?.Invoke(new OfficeSnapshot
            {
                Number = sent++, Boss = new Vector3(at.x, boss.Yaw, at.z), BossMotion = boss.Motion, BossMotionCount = boss.MotionCount, BossSpeed = boss.CurrentSpeed, Chased = chased,
                People = people.Select(PoseOf).ToArray(), Slaps = people.Select(person => person.SlapCount).ToArray()
            });
        }

        private static Vector3 PoseOf(OfficePlayer person)
        {
            Vector3 at = person.transform.position;
            return new Vector3(at.x, person.Yaw, at.z);
        }

        // ---------- 진행 (IOfficeStage) ----------

        public void Go(float seconds)
        {
            limit = seconds;
            startedAt = Time.time;
            isOpen = true;
            hud.ShowBoard();
            hud.Flash(0.45f);
            effects.PlayOneShot(goSound);
            music.clip = workMusic;
            music.Play();
            Shake(0.6f);
            if (isHost) boss.enabled = true;
            for (int i = 0; i < people.Length; i++)
            {
                if (!seats[i].IsMine) continue;
                if (seats[i].IsLocal && (isOnline || !playMyselfAsBot)) people[i].gameObject.AddComponent<OfficePlayerInput>();
                else people[i].gameObject.AddComponent<OfficeBot>().Setup(map, boss);
            }
        }

        public void Pressed(int station, int seat, int gauge)
        {
            buttons[station].Press(OfficeEscapeMatch.ButtonCooldown);
            hud.SetGauge(seat, gauge);
            effects.PlayOneShot(pressSound, seat == localSeat ? 1f : 0.45f);
            if (seat != localSeat) return;
            effects.PlayOneShot(gaugeSound, 0.8f);
            Shake(0.25f);
        }

        public void Finished(int seat)
        {
            hud.ShowLeft(seat);
            people[seat].EscapeTo(door.position);
            effects.PlayOneShot(cheerSound, seat == localSeat ? 0.8f : 0.35f);
        }

        public void Caught(int seat, Vector3 at, Vector3 from)
        {
            people[seat].KnockDown(at, from);
            boss.PounceOn(people[seat]);
            hud.ShowDown(seat);
            effects.PlayOneShot(caughtSound, seat == localSeat ? 1f : 0.6f);
            if (seat != localSeat) return;
            diveAt = at;
            divedAt = Time.time;
        }

        public void ShowRanks(int[] ranks)
        {
            isOpen = false;
            divedAt = float.NegativeInfinity;
            hud.HideClock();
            hud.HideBoard();
            hud.SetChased(false);
            hud.Flash(1f);
            foreach (OfficePlayer person in people)
            {
                if (person.TryGetComponent(out OfficePlayerInput input)) input.enabled = false;
                if (person.TryGetComponent(out OfficeBot bot)) bot.enabled = false;
                person.SetMove(Vector3.zero);
            }
            boss.enabled = false;

            // 앞줄에 등수대로 모은다. 잡힌 사람은 누운 채로 둔다.
            int[] order = Enumerable.Range(0, people.Length).OrderBy(seat => ranks[seat]).ToArray();
            for (int place = 0; place < order.Length; place++)
                people[order[place]].Pose(podium[place].position, podium[place].forward, ranks[order[place]] == 1);
            for (int seat = 0; seat < people.Length; seat++) people[seat].ShowRank(ranks[seat]);

            home = new Pose(resultView.position, resultView.rotation);
            StartCoroutine(Scold());
            if (people.Any(person => !person.IsDown))
            {
                confetti.transform.position = podium[0].position + new Vector3(0f, 0.4f, 0.6f);
                confetti.Play();
                effects.PlayOneShot(cheerSound, 0.8f);
                music.Stop();
                music.pitch = 1f;
                music.clip = victoryMusic;
                music.Play();
            }
            else music.Stop();
            StartCoroutine(FinishResult());
        }

        // 1등이 춤추는 동안 옆에서 계속 삿대질한다.
        private IEnumerator Scold()
        {
            while (true)
            {
                boss.Scold(scoldSpot.position, podium[0].position);
                yield return new WaitForSeconds(1.5f);
            }
        }

        private IEnumerator FinishResult()
        {
            yield return new WaitForSeconds(resultDuration);
            ResultShown?.Invoke();
            if (isOnline) yield break;
            hud.ShowRetry();
            canRestart = true;
        }

        // ---------- 매 프레임 ----------

        private void Update()
        {
            if (canRestart && Keyboard.current?.spaceKey.wasPressedThisFrame == true)
            {
                canRestart = false;
                SceneManager.LoadScene(gameObject.scene.path);
                return;
            }
            if (!isOpen) return;
            if (hud.SetClock(Mathf.Max(0f, limit - (Time.time - startedAt)), limit)) effects.PlayOneShot(tickSound, 0.7f);
            if (isHost) SetChased(boss.Target ? (byte)Array.IndexOf(people, boss.Target) : Nobody);
            SendState();
        }

        private void SetChased(byte seat)
        {
            if (seat == chased) return;
            chased = seat;
            bool mine = seat != Nobody && seat == localSeat;
            hud.SetChased(mine);
            music.pitch = mine ? 1.5f : 1f;
            if (seat != Nobody) effects.PlayOneShot(alertSound, mine ? 1f : 0.3f);
        }

        private void ShowLeave(int seat)
        {
            effects.PlayOneShot(leaveSound, 0.8f);
            people[seat].Splash(24);
        }

        private void Shake(float power)
        {
            shake = Mathf.Max(shake, power);
            if (power >= 1f) effects.PlayOneShot(slamSound);
        }

        private void LateUpdate()
        {
            if (!cameraFree) return;
            shake = Mathf.Max(0f, shake - Time.deltaTime / 0.35f);
            float dive = Mathf.Clamp01((Time.time - divedAt) / DiveSeconds);
            // 0.2초쯤에 확 들어가고, 끝 0.5초에 돌아온다.
            float near = dive < 1f ? Mathf.SmoothStep(0f, 1f, dive / 0.12f) * Mathf.SmoothStep(0f, 1f, (1f - dive) / 0.27f) * DiveReach : 0f;
            Vector3 look = Vector3.Lerp(home.position + home.forward * Vector3.Dot(diveAt - home.position, home.forward), diveAt, near / DiveReach);
            Vector3 position = Vector3.Lerp(home.position, look, near);
            view.transform.SetPositionAndRotation(position + Random.insideUnitSphere * (0.22f * shake * shake), near > 0f ? Quaternion.LookRotation(look - position) : home.rotation);
        }

        private List<OfficeSeat> CreateTestSeats()
        {
            var made = new List<OfficeSeat>();
            for (int i = 0; i < testPlayerCount; i++)
                made.Add(new OfficeSeat { Name = TestNames[i], IsLocal = i == 0, IsMine = true, Look = i == 0 ? PlayerLook.LoadMine() : new PlayerLook { Body = (byte)i } });
            return made;
        }
    }
}
