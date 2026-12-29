using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HaemulBibim.Board;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace HaemulBibim.HealthWalk
{
    /// <summary>
    /// 전망대 미니게임 "건강걷기". 씬을 바로 실행하면 봇과 함께 혼자 해 볼 수 있고, 보드게임에서는 BoardHealthWalk가 진행을 맡는다.
    /// 내 캐릭터는 이 컴퓨터가 바로 움직이고, 다른 사람은 방장이 전해 준 입력을 그대로 다시 돌려 보여 준다.
    /// </summary>
    public sealed class HealthWalkGame : MonoBehaviour
    {
        // 다른 사람은 받은 곳까지 다 따라가지 않고 이만큼 뒤에서 보여 줘야 끊기지 않는다.
        private const int RemoteDelay = 7;
        private const int ReportInterval = 3;
        private const float DangerGap = 7f;

        private static readonly string[] TestNames = { "나", "봇 하나", "봇 둘", "봇 셋" };

        [Header("혼자 테스트")]
        [Tooltip("켜면 씬을 바로 실행했을 때 나와 봇을 채운다.")]
        [SerializeField] private bool fillTestPlayers = true;
        [SerializeField, Range(1, 4)] private int testPlayerCount = 4;
        [Tooltip("봇이 장애물 하나를 못 보고 부딪힐 확률")]
        [SerializeField, Range(0f, 1f)] private float botCarelessness = 0.1f;

        [Header("화면")]
        [SerializeField] private HealthWalkCamera view;
        [SerializeField] private HealthWalkAvatar[] avatars;
        [SerializeField] private HealthWalkHorde horde;
        [SerializeField] private HealthWalkProps props;
        [SerializeField] private HealthWalkIntro intro;
        [SerializeField] private HealthWalkHud hud;
        [SerializeField] private ParticleSystem boostLines;
        [SerializeField] private float resultDuration = 6.5f;
        [Tooltip("1등부터 서는 시상대 위의 자리")]
        [SerializeField] private Transform[] podium;
        [SerializeField] private Transform resultView;
        [SerializeField] private string[] victoryDances;

        [Header("소리")]
        [SerializeField] private AudioSource music;
        [SerializeField] private AudioSource stampede;
        [SerializeField] private AudioSource effects;
        [SerializeField] private AudioClip titleSound, jumpSound, slideSound, laneSound, turnSound, hitSound, drinkSound, warnSound, tackleSound, finishSound, resultSound;

        private sealed class Remote
        {
            public readonly Queue<(int tick, RunAction action)> Inputs = new();
            public int Confirmed;
            public float Playhead;
        }

        private readonly List<HealthWalkPlayer> players = new();
        private readonly List<HealthWalkRunner> runners = new();
        private readonly List<float> fractions = new();
        private readonly Dictionary<int, Remote> remotes = new();
        private readonly Dictionary<int, HealthWalkBot> bots = new();
        private HealthWalkCourse course;
        private float clock, stampedeVolume, caughtAt;
        private int localSeat = -1, watched, reportedTick, warnedRusher = -1;
        private bool isOnline, isRunning, isOver, canRestart, isWatchingPile;
        private Vector3 pile;

        /// <summary>내가 키를 눌렀다. (누른 틱, 동작)</summary>
        public event Action<int, RunAction> LocalPressed;
        /// <summary>여기까지는 더 누른 것이 없다.</summary>
        public event Action<int> LocalAdvanced;
        /// <summary>순위까지 다 보여 줬다.</summary>
        public event Action ResultShown;

        public IReadOnlyList<HealthWalkRunner> Runners => runners;
        public float Clock => clock;
        /// <summary>켜면 내 캐릭터도 봇이 움직인다. 테스트에서 쓴다.</summary>
        public static bool AutoPlay { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => AutoPlay = false;

        private void Awake()
        {
            stampedeVolume = stampede.volume;
            stampede.volume = 0f;
        }

        private void Start()
        {
            if (fillTestPlayers && players.Count == 0) Begin(CreateTestPlayers(), Random.Range(1, int.MaxValue));
        }

        /// <summary>진행을 방장에게 맡긴다. 씬이 열리자마자, Start 전에 부른다.</summary>
        public void GoOnline()
        {
            isOnline = true;
            fillTestPlayers = false;
        }

        /// <summary>인트로부터 시작한다. 자리 번호는 넘긴 순서고, 시드가 같으면 모두 같은 코스를 달린다.</summary>
        public void Begin(IReadOnlyList<HealthWalkPlayer> newPlayers, int seed)
        {
            if (newPlayers.Count == 0 || newPlayers.Count > avatars.Length)
                throw new ArgumentException($"1~{avatars.Length}명만 할 수 있습니다.", nameof(newPlayers));

            players.AddRange(newPlayers);
            localSeat = watched = players.FindIndex(player => player.IsLocal);
            if (watched < 0) watched = 0;
            course = new HealthWalkCourse(seed);
            props.Setup(course);
            horde.Setup(course, intro.DoorS);
            for (int i = 0; i < avatars.Length; i++)
            {
                avatars[i].gameObject.SetActive(i < players.Count);
                if (i >= players.Count) continue;
                int seat = i;
                var runner = new HealthWalkRunner(course);
                runner.Happened += (what, index) => OnHappened(seat, what, index);
                runners.Add(runner);
                fractions.Add(0f);
                // 같은 줄에 겹쳐도 몸이 조금씩 보이게 한다. 내 캐릭터는 항상 줄 한가운데다.
                avatars[i].Setup(players[i], runner, view.View, i == localSeat ? 0f : (i % 2 == 0 ? 0.28f : -0.28f));
                if (i != localSeat && isOnline) remotes[i] = new Remote();
                if (i != localSeat && !isOnline) bots[i] = new HealthWalkBot(runner, course, seed + i, botCarelessness);
            }
            if (AutoPlay && localSeat >= 0) bots[localSeat] = new HealthWalkBot(runners[localSeat], course, seed, 0f);
            hud.Setup(avatars.Take(players.Count).ToList(), localSeat);
            StartCoroutine(PlayIntro());
        }

        private float StartX(int seat) => (seat - (players.Count - 1) * 0.5f) * 1.05f;

        private IEnumerator PlayIntro()
        {
            yield return intro.Play(view, (state, back) =>
            {
                for (int i = 0; i < players.Count; i++) avatars[i].Stand(StartX(i), state, back);
            }, tick =>
            {
                clock = tick;
                horde.Show(tick);
            }, () =>
            {
                hud.ShowTitle();
                effects.PlayOneShot(titleSound);
                view.Shake(0.8f);
                music.Play();
                stampede.Play();
            });

            clock = 0f;
            isRunning = true;
            hud.Letterbox = false;
            hud.ShowRun(true);
            hud.ShowKeys();
            view.HasMirror = true;
        }

        // ---------- 방장이 전해 준 다른 사람의 입력 ----------

        public void RemotePress(int seat, int tick, RunAction action)
        {
            if (remotes.TryGetValue(seat, out Remote remote)) remote.Inputs.Enqueue((tick, action));
        }

        public void RemoteAdvance(int seat, int tick)
        {
            if (remotes.TryGetValue(seat, out Remote remote)) remote.Confirmed = Mathf.Max(remote.Confirmed, tick);
        }

        // ---------- 달리기 ----------

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (canRestart && keyboard?.spaceKey.wasPressedThisFrame == true)
            {
                canRestart = false;
                SceneManager.LoadScene(gameObject.scene.path);
                return;
            }
            if (!isRunning) return;

            if (keyboard != null && localSeat >= 0 && !bots.ContainsKey(localSeat)) ReadKeys(keyboard);
            // 컴퓨터가 잠깐 멈췄다고 그사이에 부딪히지는 않게 한다.
            clock += Mathf.Min(Time.deltaTime, 0.1f) * HealthWalkCourse.TicksPerSecond;
            for (int i = 0; i < runners.Count; i++)
            {
                if (remotes.TryGetValue(i, out Remote remote)) AdvanceRemote(i, remote);
                else AdvanceHere(i);
                avatars[i].Follow(fractions[i], StartX(i));
                hud.SetMark(i, runners[i].S);
            }
            float front = HealthWalkCourse.HordeAt(clock);
            hud.SetHorde(front);
            props.Trample(front);
            horde.Show(clock);

            if (!isOver) Watch();
            if (!isOnline && !isOver && runners.All(runner => runner.State != RunState.Running)) ShowRanks(HealthWalkRunner.Rank(runners));
        }

        private void AdvanceHere(int seat)
        {
            HealthWalkRunner runner = runners[seat];
            int target = Mathf.FloorToInt(clock);
            while (runner.State == RunState.Running && runner.Tick < target)
            {
                if (bots.TryGetValue(seat, out HealthWalkBot bot)) bot.Think(action => Press(seat, action));
                runner.Step();
            }
            fractions[seat] = runner.State == RunState.Running ? clock - target : 1f;
            if (seat != localSeat || !isOnline || runner.Tick == reportedTick) return;
            if (runner.Tick - reportedTick < ReportInterval && runner.State == RunState.Running) return;
            reportedTick = runner.Tick;
            LocalAdvanced?.Invoke(reportedTick);
        }

        private void AdvanceRemote(int seat, Remote remote)
        {
            HealthWalkRunner runner = runners[seat];
            float lag = remote.Confirmed - remote.Playhead - RemoteDelay;
            // 밀리면 조금 빨리, 앞서면 조금 천천히 돌려 따라잡는다.
            float rate = Mathf.Clamp(1f + lag * 0.05f, 0f, 4f);
            remote.Playhead = Mathf.Min(remote.Confirmed, remote.Playhead + Time.deltaTime * HealthWalkCourse.TicksPerSecond * rate);
            int target = Mathf.FloorToInt(remote.Playhead);
            while (runner.State == RunState.Running && runner.Tick < target)
            {
                while (remote.Inputs.Count > 0 && remote.Inputs.Peek().tick <= runner.Tick) runner.Press(remote.Inputs.Dequeue().action);
                runner.Step();
            }
            fractions[seat] = runner.State == RunState.Running ? remote.Playhead - target : 1f;
        }

        private void ReadKeys(Keyboard keyboard)
        {
            if (!Application.isFocused) return;
            if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) Press(localSeat, RunAction.Left);
            if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) Press(localSeat, RunAction.Right);
            if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame) Press(localSeat, RunAction.Jump);
            if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) Press(localSeat, RunAction.Slide);
        }

        private void Press(int seat, RunAction action)
        {
            HealthWalkRunner runner = runners[seat];
            if (runner.State != RunState.Running) return;
            runner.Press(action);
            if (seat == localSeat) LocalPressed?.Invoke(runner.Tick, action);
        }

        private void OnHappened(int seat, RunEvent what, int index)
        {
            bool mine = seat == localSeat;
            switch (what)
            {
                case RunEvent.Hit:
                    if (mine) props.Knock(index, 0.55f);
                    break;
                case RunEvent.Drink:
                    if (mine) props.Drink(index);
                    break;
                case RunEvent.Caught:
                    Pose place = HealthWalkTrack.At(runners[seat].S, runners[seat].X * HealthWalkTrack.LaneWidth);
                    avatars[seat].transform.SetPositionAndRotation(place.position, place.rotation);
                    avatars[seat].FallDown();
                    horde.Tackle(place.position, place.rotation);
                    if (seat != watched) break;
                    isWatchingPile = true;
                    caughtAt = Time.time;
                    pile = place.position;
                    view.HasMirror = false;
                    hud.ShowRun(false);
                    break;
            }
            if (mine) Feel(what);
        }

        // 내 캐릭터에게 일어난 일을 소리와 화면으로 느끼게 한다.
        private void Feel(RunEvent what)
        {
            switch (what)
            {
                case RunEvent.Lane:
                    effects.PlayOneShot(laneSound, 0.45f);
                    break;
                case RunEvent.Jump:
                    effects.PlayOneShot(jumpSound, 0.6f);
                    break;
                case RunEvent.Land:
                    view.Shake(0.22f);
                    break;
                case RunEvent.Slide:
                    effects.PlayOneShot(slideSound, 0.6f);
                    break;
                case RunEvent.Turn:
                    effects.PlayOneShot(turnSound, 0.7f);
                    break;
                case RunEvent.Hit or RunEvent.HitCorner or RunEvent.HitRusher:
                    effects.PlayOneShot(hitSound);
                    view.Shake(1.1f);
                    hud.Flash(0.45f);
                    break;
                case RunEvent.Drink:
                    effects.PlayOneShot(drinkSound, 0.8f);
                    view.Kick(11f);
                    boostLines.Play();
                    break;
                case RunEvent.Caught:
                    effects.PlayOneShot(tackleSound);
                    view.Shake(1.4f);
                    hud.Flash(0.8f);
                    break;
                case RunEvent.Finish:
                    effects.PlayOneShot(finishSound);
                    hud.Flash(0.4f);
                    view.Kick(8f);
                    break;
            }
        }

        // ---------- 보여 주기 ----------

        private void Watch()
        {
            if (isWatchingPile)
            {
                // 깔린 자리를 돌며 보여 준 뒤 아직 달리는 사람을 구경한다.
                float since = Time.time - caughtAt;
                float angle = (200f + since * 28f) * Mathf.Deg2Rad;
                view.LookAt(pile + new Vector3(Mathf.Sin(angle) * 3.4f, 3.5f, Mathf.Cos(angle) * 3.4f), pile + Vector3.up * 0.35f, 50f);
                hud.SetArrow(Vector2.zero);
                hud.Warn(2);
                hud.Danger = 0f;
                stampede.volume = Mathf.MoveTowards(stampede.volume, 0f, Time.deltaTime * 0.6f);
                if (since < 2.6f || FindLeader() < 0) return;
                isWatchingPile = false;
                watched = FindLeader();
                view.HasMirror = true;
                hud.ShowRun(true);
            }

            HealthWalkRunner runner = runners[watched];
            float fraction = fractions[watched];
            float s = Mathf.Lerp(runner.PreviousS, runner.S, fraction);
            if (runner.State == RunState.Finished)
            {
                s += Mathf.Min((clock - runner.Tick) * HealthWalkCourse.Step, 0.3f) * 9f;
                view.HasMirror = false;
                hud.ShowRun(false);
            }
            float jump = runner.JumpAge < 0 ? 0f : HealthWalkRunner.HeightAt(runner.JumpAge + fraction);
            // 인트로가 끝난 자리에서 부드럽게 이어받는다.
            view.Follow(s, Mathf.Lerp(runner.PreviousX, runner.X, fraction) * HealthWalkTrack.LaneWidth, jump, s - HealthWalkCourse.HordeAt(clock), Mathf.Clamp01(clock / 30f));

            bool running = runner.State == RunState.Running;
            float near = running ? Mathf.InverseLerp(DangerGap, 1.5f, runner.Gap) : 0f;
            hud.Danger = near;
            float loud = running ? Mathf.Lerp(0.25f, 1f, Mathf.InverseLerp(22f, 3f, runner.Gap)) : 0.15f;
            stampede.volume = Mathf.MoveTowards(stampede.volume, stampedeVolume * loud, Time.deltaTime * 1.5f);
            if (near > 0.3f) view.Shake(0.28f * near);
            hud.SetArrow(running && watched == localSeat ? Hint(runner) : Vector2.zero);
            WarnRusher(runner, running);
        }

        private int FindLeader()
        {
            int leader = -1;
            for (int i = 0; i < runners.Count; i++)
                if (runners[i].State == RunState.Running && (leader < 0 || runners[i].S > runners[leader].S)) leader = i;
            return leader;
        }

        // 모퉁이에서는 항상, 뛰어넘기와 미끄러지기는 처음 나올 때만 눌러야 할 방향을 알려 준다.
        private Vector2 Hint(HealthWalkRunner runner)
        {
            if (runner.TurnNeeded != 0) return new Vector2(runner.TurnNeeded, 0f);
            foreach (Hazard hazard in course.Hazards)
            {
                if (hazard.S > 50f) break;
                float ahead = hazard.S - runner.S;
                if (ahead is < 0.8f or > 6.5f) continue;
                if (hazard.Kind == HazardKind.Wide && runner.JumpAge < 0) return Vector2.up;
                if (hazard.Kind == HazardKind.High && runner.SlideAge < 0) return Vector2.down;
            }
            return Vector2.zero;
        }

        private void WarnRusher(HealthWalkRunner runner, bool running)
        {
            int lane = 2;
            for (int i = 0; running && i < course.Rushers.Count; i++)
            {
                Rusher rusher = course.Rushers[i];
                float behind = runner.S - rusher.PositionAt(clock);
                if (!rusher.IsRunning(clock) || behind is < 0f or > 13f) continue;
                lane = rusher.Lane;
                if (warnedRusher == i) continue;
                warnedRusher = i;
                effects.PlayOneShot(warnSound, 0.8f);
            }
            hud.Warn(lane);
        }

        /// <summary>전망대 앞 시상대에 모두 모여 순위를 보여 준다.</summary>
        public void ShowRanks(int[] ranks)
        {
            if (isOver) return;
            isOver = true;
            hud.ShowRun(false);
            hud.SetArrow(Vector2.zero);
            hud.Warn(2);
            hud.Danger = 0f;
            view.HasMirror = false;
            StartCoroutine(PlayResult(ranks));
        }

        private IEnumerator PlayResult(int[] ranks)
        {
            yield return new WaitForSeconds(1.6f);
            hud.Flash(1f);
            // 무리가 전망대 앞에서 지쳐 멈춘 뒤의 모습으로 넘긴다.
            clock = Mathf.Max(clock, HealthWalkCourse.TicksPerSecond * 200f);
            effects.PlayOneShot(resultSound);
            horde.Gather();
            int stand = 0;
            foreach (int seat in Enumerable.Range(0, players.Count).OrderBy(seat => ranks[seat]))
            {
                bool finished = runners[seat].State == RunState.Finished;
                Transform spot = podium[stand++];
                var place = new Pose(spot.position, spot.rotation);
                avatars[seat].Place(place, finished ? victoryDances[seat % victoryDances.Length] : "PlayerDown", ranks[seat], players[seat].IsLocal ? string.Empty : players[seat].Name);
                if (!finished) horde.SitOn(new Pose(place.position - place.forward * 0.1f, place.rotation * Quaternion.Euler(0f, 180f, 0f)));
            }

            for (float t = 0f; t < resultDuration; t += Time.deltaTime)
            {
                stampede.volume = Mathf.MoveTowards(stampede.volume, 0f, Time.deltaTime * 0.5f);
                float k = 1f - Mathf.Exp(-t * 1.3f);
                view.Set(resultView.position - resultView.forward * (1.2f * (1f - k)), resultView.rotation, 46f);
                yield return null;
            }
            ResultShown?.Invoke();
            if (!isOnline)
            {
                hud.ShowAgain();
                canRestart = true;
            }
        }

        private List<HealthWalkPlayer> CreateTestPlayers()
        {
            return Enumerable.Range(0, testPlayerCount).Select(i => new HealthWalkPlayer
            {
                Name = TestNames[i],
                IsLocal = i == 0,
                Look = i == 0 ? PlayerLook.LoadMine() : new PlayerLook { Body = (byte)i, Accessory = (byte)(i + 1) }
            }).ToList();
        }
    }
}
