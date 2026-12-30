using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HaemulBibim.Board;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace HaemulBibim.BoarRace
{
    /// <summary>
    /// 라운드 미니게임 "멧돼지 라이딩". 씬을 바로 실행하면 봇과 함께 혼자 해 볼 수 있고, 보드게임에서는 BoardBoarRace가 진행을 맡는다.
    /// 내 멧돼지는 누르는 즉시 이 컴퓨터가 먼저 움직이고, 방장의 상태가 오면 그 뒤에 누른 것만 다시 돌려 맞춘다.
    /// </summary>
    public sealed class BoarRaceGame : MonoBehaviour, IBoarStage
    {
        /// <summary>3, 2, 1을 세는 시간. 방장도 이만큼 기다렸다가 경주를 시작한다.</summary>
        public const float CountSeconds = 3f;
        private const int SendEvery = 2, MaxAhead = 25;

        private static readonly string[] TestNames = { "나", "봇 하나", "봇 둘", "봇 셋" };
        private static readonly float[] BotSkills = { 0.85f, 0.45f, 0.7f, 0.25f };

        [Header("혼자 테스트")]
        [Tooltip("켜면 씬을 바로 실행했을 때 나와 봇을 채운다.")]
        [SerializeField] private bool fillTestPlayers = true;
        [SerializeField, Range(1, 4)] private int testPlayerCount = 4;

        [Header("화면")]
        [SerializeField] private BoarRaceCamera view;
        [SerializeField] private BoarMount[] mounts;
        [SerializeField] private BoarProps props;
        [SerializeField] private BoarRaceIntro intro;
        [SerializeField] private BoarRaceHud hud;
        [SerializeField] private ParticleSystem speedLines;
        [SerializeField] private float resultDuration = 6.5f;
        [Tooltip("1등부터 서는 자리")]
        [SerializeField] private Transform[] podium;
        [SerializeField] private Transform resultView;
        [SerializeField] private string[] victoryDances;

        [Header("소리")]
        [SerializeField] private AudioSource music;
        [SerializeField] private AudioSource effects, wind;
        [SerializeField] private AudioClip[] hoofSounds;
        [SerializeField] private AudioClip titleSound, countSound, goSound, whipSound, squealSound, gruntSound, crashSound, eatSound, leapSound, landSound, finishSound, resultSound;

        private sealed class Rider
        {
            /// <summary>방장이 마지막으로 알려 준 상태. 내 것은 그 뒤의 입력까지 돌린 상태다.</summary>
            public BoarState State;
            public float ShownS, ShownX;
        }

        private readonly List<BoarPlayer> players = new();
        private readonly List<Rider> riders = new();
        private readonly List<BoarInput> inputs = new();
        private BoarCourse course;
        private BoarHerd herd;
        private BoarRaceMatch match;
        private BoarBot autopilot;
        private int localSeat = -1, tick, sent, acknowledged = -1, lastHit = -1, lastFruit = -1, lastWild = -1, watched;
        private Coroutine introRoutine;
        private float fraction, errorS, errorX, startBlend, windVolume, finishedFor;
        private bool isOnline, isRunning, isOver, isIntroDone, canRestart, whipQueued;

        /// <summary>내가 누른 것. (첫 입력의 틱, 틱마다 하나씩)</summary>
        public event Action<int, BoarInput[]> Pressed;
        public event Action IntroFinished;
        /// <summary>순위까지 다 보여 줬다.</summary>
        public event Action ResultShown;

        /// <summary>켜면 내 멧돼지도 봇이 몬다. 테스트에서 쓴다.</summary>
        public static bool AutoPlay { get; set; }
        /// <summary>0보다 크면 혼자 테스트의 인원을 바꾼다.</summary>
        public static int TestPlayers { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AutoPlay = false;
            TestPlayers = 0;
        }

        private void Awake()
        {
            windVolume = wind.volume;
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
        public void Begin(IReadOnlyList<BoarPlayer> newPlayers, int seed)
        {
            if (newPlayers.Count == 0 || newPlayers.Count > mounts.Length)
                throw new ArgumentException($"1~{mounts.Length}명만 할 수 있습니다.", nameof(newPlayers));

            players.AddRange(newPlayers);
            localSeat = players.FindIndex(player => player.IsLocal);
            watched = Mathf.Max(0, localSeat);
            course = new BoarCourse(seed);
            herd = new BoarHerd(course);
            props.Setup(course);
            for (int i = 0; i < mounts.Length; i++)
            {
                mounts[i].gameObject.SetActive(i < players.Count);
                if (i >= players.Count) continue;
                var rider = new Rider { State = BoarRider.Start(BoarRaceMatch.StartX(i, players.Count)) };
                rider.ShownX = rider.State.X;
                riders.Add(rider);
                mounts[i].Setup(players[i], view.View);
                mounts[i].Ride(0f, rider.ShownX, 0f, 0f, false);
            }
            mounts[watched].Stepped = () => effects.PlayOneShot(hoofSounds[Random.Range(0, hoofSounds.Length)], 0.34f);
            if (AutoPlay && localSeat >= 0) autopilot = new BoarBot(course, 0.9f, seed);
            if (!isOnline)
            {
                match = new BoarRaceMatch(this, course, players.Count);
                for (int i = 0; i < players.Count; i++)
                    if (i != localSeat) match.AddBot(i, BotSkills[i], seed + i);
            }
            hud.Setup(mounts.Take(players.Count).ToList(), localSeat);
            introRoutine = StartCoroutine(PlayIntro());
        }

        private IEnumerator PlayIntro()
        {
            yield return intro.Play(view, mounts.Take(players.Count).ToList(), watched, riders[watched].ShownX, () =>
            {
                hud.ShowTitle();
                effects.PlayOneShot(titleSound);
                view.Shake(0.8f);
            });
            EndIntro();
            IntroFinished?.Invoke();
            if (!isOnline) Countdown();
        }

        private void EndIntro()
        {
            isIntroDone = true;
            hud.Letterbox = false;
            hud.ShowRun(true);
            if (localSeat >= 0) hud.ShowKeys(CountSeconds + 4f);
        }

        /// <summary>모두 준비되면 3, 2, 1을 세고 출발한다.</summary>
        public void Countdown() => StartCoroutine(PlayCountdown());

        private IEnumerator PlayCountdown()
        {
            // 느린 컴퓨터에서 인트로가 덜 끝났어도 출발은 함께 한다.
            if (!isIntroDone)
            {
                StopCoroutine(introRoutine);
                EndIntro();
                view.Follow(0f, riders[watched].ShownX, 0f, 0f);
            }
            for (int number = 3; number > 0; number--)
            {
                hud.ShowCount(number);
                effects.PlayOneShot(countSound);
                foreach (BoarMount mount in mounts.Take(players.Count)) mount.Kick();
                yield return new WaitForSeconds(CountSeconds / 3f);
            }
            hud.ShowCount(0);
            effects.PlayOneShot(goSound);
            effects.PlayOneShot(whipSound);
            effects.PlayOneShot(gruntSound);
            music.Play();
            hud.Flash(0.35f);
            view.Kick(12f);
            view.Shake(0.7f);
            for (int i = 0; i < players.Count; i++)
            {
                mounts[i].Whip(null);
                mounts[i].Snort();
            }
            isRunning = true;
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
            if (!isRunning || isOver) return;

            if (keyboard != null && Application.isFocused && keyboard.spaceKey.wasPressedThisFrame) whipQueued = true;
            // 창이 잠깐 멈췄을 때는 그만큼만 따라잡는다.
            fraction += Mathf.Min(Time.deltaTime, 0.5f) * BoarCourse.TicksPerSecond;
            for (; fraction >= 1f; fraction--) StepLocal(keyboard);
            match?.Advance(Time.deltaTime);
            if (isOver) return;
            Show();
        }

        private void StepLocal(Keyboard keyboard)
        {
            if (localSeat < 0)
            {
                tick++;
                return;
            }
            Rider me = riders[localSeat];
            BoarInput input = autopilot != null ? autopilot.Think(me.State, localSeat, riders.Count, i => riders[i].State, herd) : ReadKeys(keyboard);
            inputs.Add(input);
            BoarRider.Step(ref me.State, input, course, herd, localSeat, OnLocal);
            tick++;
            if (tick - sent < SendEvery) return;
            BoarInput[] fresh = inputs.GetRange(sent, tick - sent).ToArray();
            if (isOnline) Pressed?.Invoke(sent, fresh);
            else match.Feed(localSeat, sent, fresh);
            sent = tick;
        }

        private BoarInput ReadKeys(Keyboard keyboard)
        {
            if (keyboard == null || !Application.isFocused) return BoarInput.None;
            BoarInput input = BoarInput.None;
            if (keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed) input |= BoarInput.Left;
            if (keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed) input |= BoarInput.Right;
            if (whipQueued)
            {
                input |= BoarInput.Whip;
                // 거의 다 식었을 때 누른 것은 기억했다가 바로 휘두른다.
                if (riders[localSeat].State.Cooldown is 0 or > 10) whipQueued = false;
            }
            return input;
        }

        // ---------- 진행을 받기 ----------

        public void Snapshot(BoarState[] states)
        {
            if (states.Length != riders.Count || isOver) return;
            for (int i = 0; i < states.Length; i++)
            {
                if (i != localSeat)
                {
                    if (states[i].Tick >= riders[i].State.Tick) riders[i].State = states[i];
                    continue;
                }
                if (states[i].Tick <= acknowledged) continue;
                Reconcile(states[i]);
            }
            if (localSeat < 0) tick = Mathf.Max(tick, states.Max(state => state.Tick));
        }

        // 방장의 상태에서 시작해 아직 반영되지 않은 내 입력을 다시 돌린다. 어긋난 만큼은 화면에서 서서히 메운다.
        private void Reconcile(BoarState state)
        {
            Rider me = riders[localSeat];
            acknowledged = state.Tick;
            float s = me.State.S, x = me.State.X;
            while (inputs.Count < state.Tick) inputs.Add(BoarInput.None);
            if (tick < state.Tick)
            {
                tick = state.Tick;
                sent = Mathf.Max(sent, tick);
            }
            me.State = state;
            for (int i = state.Tick; i < tick; i++) BoarRider.Step(ref me.State, inputs[i], course, herd, localSeat);
            errorS += s - me.State.S;
            errorX += x - me.State.X;
            if (Mathf.Abs(errorS) > 12f) errorS = 0f;
        }

        public void Appeared(int index, int startTick)
        {
            herd.Start(index, startTick);
            effects.PlayOneShot(squealSound, 0.3f);
        }

        public void Happened(int seat, BoarEvent what, int index)
        {
            if (what == BoarEvent.Grab && herd != null) herd.Take(index, seat);
            if (isOver || seat >= riders.Count) return;
            if (seat == localSeat)
            {
                // 이미 먼저 보여 준 것은 넘어간다.
                if (what == BoarEvent.Hit && index != lastHit || what == BoarEvent.Eat && index != lastFruit || what == BoarEvent.Grab && index != lastWild) OnLocal(what, index);
                return;
            }
            float volume = Nearness(seat);
            switch (what)
            {
                case BoarEvent.Hit:
                    mounts[seat].Hurt(18);
                    effects.PlayOneShot(crashSound, 0.6f * volume);
                    break;
                case BoarEvent.Eat:
                    mounts[seat].Eat();
                    break;
                case BoarEvent.Grab:
                    mounts[seat].Catch(props.Wild(index));
                    effects.PlayOneShot(whipSound, 0.55f * volume);
                    effects.PlayOneShot(leapSound, 0.4f * volume);
                    break;
                case BoarEvent.Ride:
                    effects.PlayOneShot(landSound, 0.6f * volume);
                    break;
                case BoarEvent.Finish:
                    effects.PlayOneShot(finishSound, 0.35f);
                    break;
            }
        }

        // 내 멧돼지에게 일어난 일을 소리와 화면으로 느끼게 한다.
        private void OnLocal(BoarEvent what, int index)
        {
            if (isOver) return;
            BoarMount mount = mounts[localSeat];
            switch (what)
            {
                case BoarEvent.Swing:
                    int target = FindTarget();
                    mount.Whip(target >= 0 ? mounts[target] : null);
                    effects.PlayOneShot(whipSound, 0.9f);
                    view.Kick(3f);
                    break;
                case BoarEvent.Hit:
                    lastHit = index;
                    props.Knock(index);
                    mount.Hurt(34);
                    effects.PlayOneShot(crashSound);
                    effects.PlayOneShot(squealSound, 0.6f);
                    view.Shake(1.25f);
                    hud.Hurt();
                    break;
                case BoarEvent.Eat:
                    lastFruit = index;
                    props.Eat(index);
                    mount.Eat();
                    effects.PlayOneShot(eatSound, 0.8f);
                    effects.PlayOneShot(gruntSound, 0.7f);
                    view.Kick(13f);
                    speedLines.Play();
                    break;
                case BoarEvent.Leap:
                    effects.PlayOneShot(leapSound);
                    effects.PlayOneShot(squealSound, 0.45f);
                    view.Kick(9f);
                    break;
                case BoarEvent.Land:
                    effects.PlayOneShot(landSound);
                    view.Shake(1.1f);
                    break;
                case BoarEvent.Grab:
                    lastWild = index;
                    mount.Catch(props.Wild(index));
                    effects.PlayOneShot(whipSound, 0.9f);
                    effects.PlayOneShot(leapSound);
                    view.Kick(8f);
                    break;
                case BoarEvent.Ride:
                    effects.PlayOneShot(landSound);
                    effects.PlayOneShot(gruntSound);
                    effects.PlayOneShot(squealSound, 0.7f);
                    hud.Flash(0.25f);
                    view.Shake(1.1f);
                    view.Kick(13f);
                    speedLines.Play();
                    break;
                case BoarEvent.Finish:
                    effects.PlayOneShot(finishSound);
                    hud.Flash(0.6f);
                    hud.ShowRun(false);
                    break;
            }
        }

        public void Whipped(int seat, int target)
        {
            if (isOver) return;
            // 내 채찍은 누른 순간 이미 휘둘렀다.
            if (seat != localSeat)
            {
                mounts[seat].Whip(target >= 0 ? mounts[target] : null);
                effects.PlayOneShot(whipSound, 0.55f * Nearness(seat));
            }
            if (target < 0) return;
            bool mine = target == localSeat || seat == localSeat;
            StartCoroutine(Struck(target, mine));
        }

        // 줄 끝이 닿는 순간에 맞춰 터뜨린다.
        private IEnumerator Struck(int target, bool mine)
        {
            yield return new WaitForSeconds(target == localSeat ? 0.03f : BoarLash.CrackTime * 0.6f);
            if (isOver) yield break;
            mounts[target].Hurt(mine ? 46 : 26);
            effects.PlayOneShot(squealSound, mine ? 0.95f : 0.5f * Nearness(target));
            if (!mine) yield break;
            effects.PlayOneShot(crashSound, 0.6f);
            view.Shake(target == localSeat ? 1.35f : 0.7f);
            if (target == localSeat) hud.Hurt();
            else
            {
                view.Kick(9f);
                speedLines.Play();
            }
        }

        private float Nearness(int seat) => Mathf.Lerp(1f, 0.15f, Mathf.Abs(riders[seat].ShownS - riders[watched].ShownS) / 30f);

        // ---------- 보여 주기 ----------

        private int FindTarget() => BoarRaceMatch.FindTarget(localSeat, riders.Count, i => riders[i].State, PositionNow);

        // 남의 상태는 조금 전 것이므로 그동안 달린 만큼 앞에 있는 것으로 본다.
        private float PositionNow(BoarState state) => state.S + state.Speed * Mathf.Clamp(tick - state.Tick, 0, MaxAhead) * BoarCourse.Step;

        // 옮겨 타는 데 남은 틱. 남의 것은 알려 준 뒤로 흐른 만큼 뺀다.
        private float JumpNow(int seat)
        {
            BoarState state = riders[seat].State;
            return state.Jump == 0 ? 0f : Mathf.Max(0f, state.Jump - Mathf.Max(0f, tick + fraction - state.Tick));
        }

        // 누가 내려앉은 야생 멧돼지는 그 사람의 멧돼지로 보인다. 날아가는 동안에는 아직 달리고 있다.
        private bool IsTaken(int wild)
        {
            int owner = herd.OwnerOf(wild);
            if (localSeat >= 0 && riders[localSeat].State.Wild == wild) owner = localSeat;
            return owner >= 0 && (riders[owner].State.Wild > wild || riders[owner].State.Wild == wild && JumpNow(owner) <= 0f);
        }

        private void Show()
        {
            float smooth = 1f - Mathf.Exp(-12f * Time.deltaTime);
            errorS *= Mathf.Exp(-9f * Time.deltaTime);
            errorX *= Mathf.Exp(-9f * Time.deltaTime);
            for (int i = 0; i < riders.Count; i++)
            {
                Rider rider = riders[i];
                BoarState state = rider.State;
                if (i == localSeat)
                {
                    rider.ShownS = state.S + state.Speed * fraction * BoarCourse.Step + errorS;
                    rider.ShownX = state.X + state.SideSpeed * fraction * BoarCourse.Step + errorX;
                }
                else
                {
                    float late = Mathf.Clamp(tick + fraction - state.Tick, 0f, MaxAhead) * BoarCourse.Step;
                    rider.ShownS = Mathf.Lerp(rider.ShownS + state.Speed * Time.deltaTime, state.S + state.Speed * late, smooth);
                    rider.ShownX = Mathf.Lerp(rider.ShownX, state.X + state.SideSpeed * Mathf.Min(late, 0.12f), smooth);
                }
                mounts[i].Ride(rider.ShownS, rider.ShownX, state.Speed, state.SideSpeed, state.Stun > 0, JumpNow(i));
                mounts[i].SetBoar(state.Wild);
                hud.SetMark(i, rider.ShownS);
            }

            // 구경하는 사람은 맨 앞을 본다.
            if (localSeat < 0) watched = Enumerable.Range(0, riders.Count).OrderByDescending(i => riders[i].ShownS).First();
            Rider focus = riders[watched];
            int[] ranks = BoarRaceMatch.Rank(riders.Select(rider =>
            {
                BoarState shown = rider.State;
                shown.S = rider.ShownS;
                return shown;
            }).ToArray());
            hud.SetRank(ranks[watched]);
            props.Show(tick + fraction, focus.ShownS);

            // 야생 멧돼지가 닿으면 채찍은 사람보다 먼저 그쪽으로 간다.
            bool canAim = localSeat >= 0 && !focus.State.IsFinished && focus.State.Jump == 0;
            int wild = canAim ? herd.Find(focus.State, localSeat) : -1, target = canAim && wild < 0 ? FindTarget() : -1;
            props.ShowWilds(herd, tick + fraction, IsTaken, focus.State.Cooldown < 12 ? wild : -1, view.transform);
            for (int i = 0; i < riders.Count; i++) mounts[i].SetAim(i == target && focus.State.Cooldown < 12);
            hud.SetWhip(1f - (float)focus.State.Cooldown / BoarRider.CooldownTicks, target >= 0 || wild >= 0);

            wind.volume = Mathf.Lerp(wind.volume, windVolume * Mathf.Lerp(0.5f, 1.6f, focus.State.Speed / 24f), smooth);
            startBlend = Mathf.MoveTowards(startBlend, 1f, Time.deltaTime * 1.6f);
            if (focus.State.IsFinished) WatchFinish(focus);
            else view.Follow(focus.ShownS, focus.ShownX, focus.State.Speed, focus.State.SideSpeed, isIntroDone ? startBlend : 1f);
        }

        // 결승선을 넘으면 앞에서 돌아보며 뒤따라 들어오는 사람까지 담는다.
        private void WatchFinish(Rider focus)
        {
            finishedFor += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, finishedFor / 0.9f), angle = Mathf.Lerp(0f, 1f, k);
            float side = focus.ShownX * 0.8f + Mathf.Sin(angle * Mathf.PI) * 5f + angle * 1.6f;
            Vector3 position = BoarTrack.At(focus.ShownS + Mathf.Lerp(-4.7f, 6f, angle), side, Mathf.Lerp(2.65f, 1.7f, angle)).position;
            Vector3 target = BoarTrack.At(focus.ShownS + Mathf.Lerp(7.5f, 0f, angle), focus.ShownX, 1.35f).position;
            view.LookAt(position, target, Mathf.Lerp(66f, 52f, k));
        }

        /// <summary>1등부터 바위 위에 모여 순위를 보여 준다.</summary>
        public void Finished(int[] ranks)
        {
            if (isOver) return;
            isOver = true;
            hud.ShowRun(false);
            for (int i = 0; i < riders.Count; i++) mounts[i].SetAim(false);
            StartCoroutine(PlayResult(ranks));
        }

        private IEnumerator PlayResult(int[] ranks)
        {
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                for (int i = 0; i < riders.Count; i++) mounts[i].Ride(riders[i].ShownS += 5f * Time.deltaTime, riders[i].ShownX, 5f, 0f, false);
                yield return null;
            }
            hud.Flash(1f);
            effects.PlayOneShot(resultSound);
            effects.PlayOneShot(gruntSound);
            int stand = 0;
            foreach (int seat in Enumerable.Range(0, players.Count).OrderBy(seat => ranks[seat]))
            {
                Transform spot = podium[stand++];
                mounts[seat].Place(new Pose(spot.position, spot.rotation), victoryDances[seat % victoryDances.Length], ranks[seat]);
            }
            float music0 = music.volume;
            for (float t = 0f; t < resultDuration; t += Time.deltaTime)
            {
                music.volume = Mathf.Lerp(music0, music0 * 0.45f, t);
                float k = 1f - Mathf.Exp(-t * 1.3f);
                view.Set(resultView.position - resultView.forward * (1.6f * (1f - k)) + resultView.right * Mathf.Sin(t * 0.35f) * 0.5f, resultView.rotation, 44f);
                yield return null;
            }
            ResultShown?.Invoke();
            if (isOnline) yield break;
            hud.ShowAgain();
            canRestart = true;
        }

        private List<BoarPlayer> CreateTestPlayers()
        {
            PlayerLook mine = PlayerLook.LoadMine();
            return Enumerable.Range(0, TestPlayers > 0 ? TestPlayers : testPlayerCount).Select(i => new BoarPlayer
            {
                Name = TestNames[i],
                IsLocal = i == 0,
                Look = i == 0 ? mine : new PlayerLook { Body = (byte)((mine.Body + i) % PlayerLookCatalog.Instance.Bodies.Length), Accessory = (byte)(i + 1) }
            }).ToList();
        }
    }
}
