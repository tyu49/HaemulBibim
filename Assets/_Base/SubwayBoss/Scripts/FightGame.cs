using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HaemulBibim.Board;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace HaemulBibim.SubwayBoss
{
    /// <summary>
    /// 지하철 보스전 "단소살인마". 씬을 바로 실행하면 봇 동료와 함께 혼자 해 볼 수 있고, 보드게임에서는 BoardSubwayBoss가 진행을 맡는다.
    /// 내 캐릭터는 누르는 즉시 이 컴퓨터가 먼저 움직이고, 방장의 상태가 오면 그 뒤에 누른 것만 다시 돌려 맞춘다.
    /// 보스와 동료는 방장이 보낸 상태를 조금 늦게, 대신 매끄럽게 보여 준다.
    /// </summary>
    public sealed class FightGame : MonoBehaviour, IFightStage
    {
        public const float FightSeconds = 240f;
        private const int SendEvery = 2;
        /// <summary>가장 새로운 상태보다 이만큼 늦게 보여 준다(틱). 늦게 도착한 상태가 있어도 끊기지 않는다.</summary>
        private const float ShowLate = 4f;

        private static readonly string[] TestNames = { "나", "봇 하나", "봇 둘", "봇 셋" };
        private static readonly float[] BotSkills = { 0.8f, 0.72f, 0.65f, 0.78f };

        [Header("혼자 테스트")]
        [Tooltip("켜면 씬을 바로 실행했을 때 나와 봇을 채운다.")]
        [SerializeField] private bool fillTestPlayers = true;
        [SerializeField, Range(1, 4)] private int testPlayerCount = 4;

        [Header("화면")]
        [SerializeField] private FightCamera view;
        [SerializeField] private HeroView[] heroes;
        [SerializeField] private BossView boss;
        [SerializeField] private FightShots shots;
        [SerializeField] private FightIntro intro;
        [SerializeField] private FightHud hud;
        [SerializeField] private Color rageFog = new(0.17f, 0.05f, 0.075f);
        [SerializeField] private float mouseSpeed = 0.11f;
        [SerializeField] private float winSeconds = 6.5f, loseSeconds = 5f;
        [SerializeField] private string[] victoryDances;

        [Header("소리")]
        [SerializeField] private AudioSource effects;
        [SerializeField] private AudioSource music, rageMusic;
        [SerializeField] private AudioClip victorySound, defeatSound;

        private struct Frame
        {
            public BossState Boss;
            public HeroState[] Heroes;
        }

        private struct Pressed
        {
            public HeroInput Input;
            public float BossX, BossZ;
        }

        private readonly List<FightPlayer> players = new();
        private readonly List<Frame> frames = new();
        private readonly List<Pressed> inputs = new();
        private readonly HeroState[] shown = new HeroState[4];
        private FightMatch match;
        private FightBot autopilot;
        private Coroutine introRoutine;
        private HeroState me, before;
        private BossState bossNow;
        private Vector3 error;
        private Color calmFog;
        private float bossTick, sceneTick, fraction, clock, musicVolume, held;
        private int localSeat = -1, tick, sent, acknowledged = -1, watched, struckAct;
        private HeroKeys queued;
        private bool isOnline, isRunning, isOver, isIntroDone, isScene, canRestart, isLocked = true;

        /// <summary>내가 누른 것. (첫 입력의 틱, 틱마다 하나씩)</summary>
        public event Action<int, HeroInput[]> InputReady;
        public event Action IntroFinished;
        /// <summary>결과까지 다 보여 줬다.</summary>
        public event Action ResultShown;

        /// <summary>켜면 나도 봇이 싸운다. 테스트에서 쓴다.</summary>
        public static bool AutoPlay { get; set; }
        /// <summary>0보다 크면 혼자 테스트의 인원을 바꾼다.</summary>
        public static int TestPlayers { get; set; }
        public bool IsOver => isOver;
        public BossState Boss => bossNow;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AutoPlay = false;
            TestPlayers = 0;
        }

        private void Start()
        {
            if (fillTestPlayers && players.Count == 0) Begin(CreateTestPlayers());
        }

        private void OnDestroy() => FreeCursor();

        /// <summary>진행을 방장에게 맡긴다. 씬이 열리자마자, Start 전에 부른다.</summary>
        public void GoOnline()
        {
            isOnline = true;
            fillTestPlayers = false;
        }

        /// <summary>인트로부터 시작한다. 자리 번호는 넘긴 순서다.</summary>
        public void Begin(IReadOnlyList<FightPlayer> newPlayers)
        {
            if (newPlayers.Count == 0 || newPlayers.Count > heroes.Length)
                throw new ArgumentException($"1~{heroes.Length}명만 할 수 있습니다.", nameof(newPlayers));

            players.AddRange(newPlayers);
            localSeat = players.FindIndex(player => player.IsLocal);
            watched = Mathf.Max(0, localSeat);
            int row = 0;
            for (int i = 0; i < heroes.Length; i++)
            {
                heroes[i].gameObject.SetActive(i < players.Count);
                if (i >= players.Count) continue;
                heroes[i].Setup(players[i], view.View);
                shown[i] = FightMatch.StartOf(i, players.Count);
                if (i != localSeat && row < heroes.Length - 1) hud.SetupMate(row++, heroes[i]);
            }
            me = before = shown[watched];
            bossNow = FightMatch.StartBoss(players.Count);
            boss.Shook = power => view.Shake(power * Mathf.Lerp(1f, 0.4f, Vector3.Distance(boss.transform.position, heroes[watched].transform.position) / 14f));
            musicVolume = music.volume;
            calmFog = RenderSettings.fogColor;
            int seed = Random.Range(1, int.MaxValue);
            if (AutoPlay && localSeat >= 0) autopilot = new FightBot(0.8f, seed);
            if (!isOnline)
            {
                match = new FightMatch(this, players.Count, seed, FightSeconds);
                for (int i = 0; i < players.Count; i++)
                    if (i != localSeat || autopilot != null) match.AddBot(i, BotSkills[i], seed + i);
            }
            introRoutine = StartCoroutine(PlayIntro());
        }

        private IEnumerator PlayIntro()
        {
            yield return intro.Play(view, boss, heroes.Take(players.Count).ToList(), watched, hud.ShowTitle);
            isIntroDone = true;
            IntroFinished?.Invoke();
            if (!isOnline) StartFight();
        }

        /// <summary>모두 준비되면 싸움을 시작한다.</summary>
        public void StartFight()
        {
            // 느린 컴퓨터에서 인트로가 덜 끝났어도 싸움은 함께 시작한다.
            if (!isIntroDone) StopCoroutine(introRoutine);
            isIntroDone = true;
            hud.Letterbox = false;
            hud.ShowFight(true);
            hud.ShowKeys(14f);
            music.Play();
            rageMusic.volume = 0f;
            rageMusic.Play();
            view.Begin(new Vector3(me.X, 0f, me.Z), me.Yaw * Mathf.Rad2Deg);
            isRunning = true;
        }

        // ---------- 싸움 ----------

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

            bool isFree = BoardSettingsMenu.IsOpen || !Application.isFocused;
            Cursor.lockState = isFree ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = isFree;
            if (!isFree) ReadPresses(keyboard, Mouse.current);

            // 창이 잠깐 멈췄을 때는 그만큼만 따라잡는다.
            fraction += Mathf.Min(Time.deltaTime, 0.5f) * BossMoves.TicksPerSecond;
            for (; fraction >= 1f; fraction--) StepLocal(isFree);
            match?.Advance(Time.deltaTime);
            if (isOver) return;
            Show();
        }

        // 틱 사이에 누른 것도 놓치지 않도록 모아 둔다.
        private void ReadPresses(Keyboard keyboard, Mouse mouse)
        {
            if (keyboard == null || mouse == null) return;
            if (keyboard.spaceKey.wasPressedThisFrame) queued |= HeroKeys.Roll;
            if (keyboard.rKey.wasPressedThisFrame) queued |= HeroKeys.Drink;
            if (mouse.leftButton.wasPressedThisFrame) queued |= HeroKeys.Light;
            if (mouse.rightButton.wasPressedThisFrame) queued |= HeroKeys.Heavy;
            if (keyboard.qKey.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame) isLocked = !isLocked;
            if (!isLocked) view.Turn(mouse.delta.ReadValue() * mouseSpeed);
        }

        private void StepLocal(bool isFree)
        {
            tick++;
            if (localSeat < 0) return;
            HeroInput input = isFree || bossNow.Move == BossMove.Rage ? default : ReadInput(Keyboard.current, Mouse.current);
            input.Seen = Mathf.FloorToInt(clock);
            queued = HeroKeys.None;
            inputs.Add(new Pressed { Input = input, BossX = bossNow.X, BossZ = bossNow.Z });
            before = me;
            HeroRules.Step(ref me, input, bossNow.X, bossNow.Z, OnLocal);
            // 봉이 닿는 틱이면 방장의 답을 기다리지 않고 바로 불꽃을 튀긴다.
            if (HeroRules.IsHitting(me, out _, out _) && FightMatch.Touches(me, bossNow) && bossNow.Move is not (BossMove.Rage or BossMove.Dead))
                Strike(me.Act == HeroAct.Heavy, bossNow.Move == BossMove.Broken);
            if (tick - sent < SendEvery) return;
            HeroInput[] fresh = inputs.GetRange(sent, tick - sent).ConvertAll(pressed => pressed.Input).ToArray();
            if (isOnline) InputReady?.Invoke(sent, fresh);
            else match.Feed(localSeat, sent, fresh);
            sent = tick;
        }

        private HeroInput ReadInput(Keyboard keyboard, Mouse mouse)
        {
            if (keyboard == null || mouse == null) return default;
            var input = new HeroInput { Keys = queued };
            float x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f), z = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
            if (x != 0f || z != 0f) input.Way = HeroInput.Pack(view.Yaw + Mathf.Atan2(x, z));
            if (keyboard.leftShiftKey.isPressed) input.Keys |= HeroKeys.Run;
            if (keyboard.eKey.isPressed) input.Keys |= HeroKeys.Revive;
            if (mouse.rightButton.isPressed) input.Keys |= HeroKeys.Heavy;
            float toBoss = Mathf.Atan2(bossNow.X - me.X, bossNow.Z - me.Z);
            if (isLocked)
            {
                input.Keys |= HeroKeys.Lock;
                input.Aim = HeroInput.Pack(toBoss);
                return input;
            }
            // 락온하지 않았을 때는 가는 쪽을 치되, 보스가 코앞이면 보스 쪽으로 살짝 도와준다.
            float aim = input.Way > 0 ? HeroInput.Unpack(input.Way) : me.Yaw;
            bool isClose = new Vector2(bossNow.X - me.X, bossNow.Z - me.Z).magnitude < 4f && Mathf.Abs(HeroRules.Wrap(toBoss - aim)) < 1f;
            input.Aim = HeroInput.Pack(isClose ? toBoss : aim);
            return input;
        }

        private void OnLocal(HeroEvent what)
        {
            if (what == HeroEvent.Tired) hud.Refuse(me.Stamina > 0f);
            else if (what == HeroEvent.Drank) heroes[localSeat].Healed();
        }

        private void Strike(bool isHeavy, bool isCritical)
        {
            struckAct = 12;
            heroes[localSeat].Hit(ContactPoint(localSeat), isHeavy, isCritical);
            boss.Flinch(isCritical || isHeavy);
            view.Shake(isCritical ? 0.95f : isHeavy ? 0.8f : 0.45f);
            view.Kick(isCritical ? 7f : isHeavy ? 5f : 1.6f);
        }

        private Vector3 ContactPoint(int seat)
        {
            Vector3 from = heroes[seat].Chest.position, to = boss.Chest.position;
            to.y = Mathf.Lerp(from.y, to.y, 0.45f);
            return Vector3.MoveTowards(to, from, BossMoves.BossRadius * 0.7f);
        }

        // ---------- 진행을 받기 ----------

        public void Snapshot(BossState newBoss, HeroState[] states)
        {
            if (isOver || states.Length != players.Count || frames.Count > 0 && newBoss.Tick <= frames[^1].Boss.Tick) return;
            frames.Add(new Frame { Boss = newBoss, Heroes = states });
            if (frames.Count > 40) frames.RemoveAt(0);
            if (localSeat >= 0 && states[localSeat].Tick > acknowledged && autopilot == null) Reconcile(states[localSeat]);
        }

        // 방장의 상태에서 시작해 아직 반영되지 않은 내 입력을 다시 돌린다. 어긋난 만큼은 화면에서 서서히 메운다.
        private void Reconcile(HeroState state)
        {
            acknowledged = state.Tick;
            var old = new Vector3(me.X, 0f, me.Z);
            while (inputs.Count < state.Tick) inputs.Add(default);
            if (tick < state.Tick)
            {
                tick = state.Tick;
                sent = Mathf.Max(sent, tick);
            }
            me = before = state;
            for (int i = state.Tick; i < tick; i++)
            {
                before = me;
                HeroRules.Step(ref me, inputs[i].Input, inputs[i].BossX, inputs[i].BossZ);
            }
            error += old - new Vector3(me.X, 0f, me.Z);
            if (error.magnitude > 5f) error = Vector3.zero;
        }

        public void Fired(Shot shot)
        {
            if (!isOver) shots.Add(shot);
        }

        public void HeroHurt(int seat, float damage, Impact impact)
        {
            if (isOver || seat >= players.Count) return;
            heroes[seat].Hurt(impact);
            if (seat != localSeat) return;
            hud.Hurt(Mathf.Clamp01(0.35f + damage / 40f));
            view.Shake(impact == Impact.Stagger ? 0.8f : 1.25f);
        }

        public void BossHurt(int seat, float damage, bool isCritical)
        {
            if (isOver || seat >= players.Count) return;
            if (seat == localSeat && autopilot == null)
            {
                hud.AddDamage(damage, isCritical);
                // 화면에서는 빗나갔는데 방장이 맞았다고 하면 이제라도 튀긴다.
                if (struckAct <= 0) Strike(damage > 19f, isCritical);
                return;
            }
            if (seat == localSeat) hud.AddDamage(damage, isCritical);
            heroes[seat].Hit(ContactPoint(seat), damage > 19f, isCritical);
            boss.Flinch(isCritical);
        }

        public void HeroFell(int seat)
        {
            if (isOver || seat >= players.Count) return;
            heroes[seat].Fell();
            if (seat == localSeat) view.Shake(1.2f);
        }

        public void HeroRescued(int seat, int rescuer)
        {
            if (isOver || seat >= players.Count) return;
            heroes[seat].Rescued();
            if (seat == localSeat) hud.Flash(0.3f);
        }

        // ---------- 보여 주기 ----------

        private void Show()
        {
            float delta = Time.deltaTime, smooth = 1f - Mathf.Exp(-12f * delta);
            error *= Mathf.Exp(-11f * delta);
            struckAct--;
            if (frames.Count > 0) Interpolate(delta);

            for (int i = 0; i < players.Count; i++)
            {
                bool isMine = i == localSeat && autopilot == null;
                HeroState hero = isMine ? me : shown[i];
                Vector3 position;
                float yaw, act;
                if (isMine)
                {
                    position = Vector3.Lerp(new Vector3(before.X, 0f, before.Z), new Vector3(me.X, 0f, me.Z), fraction) + error;
                    yaw = before.Yaw + HeroRules.Wrap(me.Yaw - before.Yaw) * fraction;
                    act = me.ActTick + fraction - 1f;
                }
                else
                {
                    position = new Vector3(hero.X, 0f, hero.Z);
                    yaw = hero.Yaw;
                    act = hero.ActTick + (clock - Mathf.Floor(clock));
                }
                if (hero.Act == HeroAct.Held)
                {
                    // 보스의 손에 목덜미를 잡혀 매달린다.
                    position = boss.Grip + Vector3.down * 1.15f;
                    yaw = Mathf.Atan2(bossNow.X - position.x, bossNow.Z - position.z);
                }
                heroes[i].Show(hero, position, yaw, act);
            }

            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, bossNow.IsRaged || bossTick > BossView.LinkAt && bossNow.Move == BossMove.Rage ? rageFog : calmFog, 1f - Mathf.Exp(-2f * delta));
            shots.Show(clock);
            bool isRaged = bossNow.IsRaged || bossNow.Move == BossMove.Rage;
            music.volume = Mathf.MoveTowards(music.volume, isRaged ? 0f : musicVolume, delta * 0.6f);
            rageMusic.volume = Mathf.MoveTowards(rageMusic.volume, isRaged ? musicVolume : 0f, delta * 0.6f);
            if (bossNow.Move == BossMove.Rage)
            {
                PlayScene();
                return;
            }
            if (isScene) EndScene();
            ShowHud();

            Transform body = heroes[watched].transform;
            held = Mathf.Lerp(held, heroes[watched].transform.position.y, smooth);
            bool isDown = localSeat >= 0 && !Mine.IsUp;
            view.Follow(new Vector3(body.position.x, held, body.position.z), isLocked || isDown || autopilot != null ? boss.Chest : null);
        }

        // ---------- 2페이즈 컷신 ----------

        // 보스의 틱을 따라가므로 모두의 화면에서 같은 때 같은 장면이 나온다. 이동안 방장은 아무도 다치지 않게 한다.
        private void PlayScene()
        {
            if (!isScene)
            {
                isScene = true;
                sceneTick = 0f;
                shots.Clear();
                hud.ShowFight(false);
                hud.SetLock(null, view.View);
                for (int i = 0; i < heroes.Length; i++) hud.SetRescue(i, false, default, 0f, false, view.View);
                hud.Letterbox = true;
            }
            if (sceneTick < BossView.LinkAt && bossTick >= BossView.LinkAt) hud.Flash(0.75f);
            sceneTick = bossTick;

            Transform body = boss.transform;
            float t = bossTick * BossMoves.Step;
            Vector3 At(float side, float up, float ahead) => body.position + body.right * side + Vector3.up * up + body.forward * ahead;
            static float Share(float now, float from, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, now));
            if (t < 1.9f)
            {
                // 무릎 꿇은 얼굴로 천천히 다가간다.
                float k = Share(t, 0f, 1.9f);
                view.LookAt(At(1.9f - k * 0.5f, 0.9f, 6.8f - k * 1.6f), At(0f, 1.8f, 0.3f), 40f, 4f);
            }
            else if (t < 4.25f)
            {
                // 치켜든 단소로 두 자루가 돌며 모여든다.
                float k = Share(t, 1.9f, 4f), angle = Mathf.Lerp(0.7f, -0.1f, k), far = Mathf.Lerp(6.6f, 9.8f, k);
                view.LookAt(At(Mathf.Sin(angle) * far, 0.7f, Mathf.Cos(angle) * far), At(0f, Mathf.Lerp(2.6f, 4.3f, k), 0f), 52f, -3f);
            }
            else if (t < 5.75f)
            {
                // 쌍절곤을 돌리는 온몸
                float k = Share(t, 4.25f, 5.75f), angle = Mathf.Lerp(-0.6f, -0.15f, k);
                view.LookAt(At(Mathf.Sin(angle) * 8.8f, 1.4f, Mathf.Cos(angle) * 8.8f), At(0f, 2.5f, 0f), 52f);
            }
            else
            {
                // 바닥을 내려찍고 포효한다.
                float k = Share(t, 6.05f, 6.9f);
                view.LookAt(At(1.2f, 0.75f, 8.4f - k * 2.2f), At(0f, 1.9f + k * 0.7f, 0f), 50f - k * 6f, -4f);
            }
            foreach (HeroView hero in heroes) hero.Hide(true);
        }

        private void EndScene()
        {
            isScene = false;
            foreach (HeroView hero in heroes) hero.Hide(false);
            hud.Letterbox = false;
            hud.ShowFight(true);
            Vector3 mine = heroes[watched].transform.position, way = boss.transform.position - mine;
            view.Begin(mine, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg);
        }

        private HeroState Mine => localSeat >= 0 && autopilot == null ? me : shown[watched];

        // 받은 상태들 사이에서 clock 틱의 모습을 만든다.
        private void Interpolate(float delta)
        {
            int newest = frames[^1].Boss.Tick;
            float target = newest - ShowLate;
            clock += delta * BossMoves.TicksPerSecond;
            float gap = target - clock;
            // 많이 어긋나면 바로, 조금 어긋나면 천천히 맞춘다. 가장 새로운 상태보다 앞서지는 않는다.
            clock = Mathf.Abs(gap) > 25f ? target : clock + gap * Mathf.Min(1f, delta * 3f);
            clock = Mathf.Min(clock, newest);

            int next = frames.FindIndex(frame => frame.Boss.Tick >= clock);
            if (next < 0) next = frames.Count - 1;
            Frame b = frames[next], a = frames[Mathf.Max(0, next - 1)];
            float k = b.Boss.Tick > a.Boss.Tick ? Mathf.Clamp01((clock - a.Boss.Tick) / (b.Boss.Tick - a.Boss.Tick)) : 1f, passed = Mathf.Max(0f, clock - a.Boss.Tick);
            BossState now = a.Boss;
            now.X = Mathf.Lerp(a.Boss.X, b.Boss.X, k);
            now.Z = Mathf.Lerp(a.Boss.Z, b.Boss.Z, k);
            now.Yaw = a.Boss.Yaw + HeroRules.Wrap(b.Boss.Yaw - a.Boss.Yaw) * k;
            now.Health = b.Boss.Health;
            bossNow = now;
            bossTick = now.MoveTick + passed;
            boss.Show(now, new Vector3(now.X, 0f, now.Z), now.Yaw, now.MoveTick + passed);
            for (int i = 0; i < players.Count; i++)
            {
                HeroState from = a.Heroes[i], to = b.Heroes[i], hero = from;
                hero.X = Mathf.Lerp(from.X, to.X, k);
                hero.Z = Mathf.Lerp(from.Z, to.Z, k);
                hero.Yaw = from.Yaw + HeroRules.Wrap(to.Yaw - from.Yaw) * k;
                hero.ActTick = from.ActTick + Mathf.FloorToInt(passed);
                hero.Health = to.Health;
                shown[i] = hero;
            }
        }

        private void ShowHud()
        {
            HeroState mine = Mine;
            if (localSeat >= 0) hud.SetMe(mine);
            hud.SetBoss(bossNow);
            hud.SetLock(isLocked && mine.IsUp && bossNow.Move != BossMove.Dead ? boss.Chest.position : null, view.View);
            int row = 0;
            for (int i = 0; i < players.Count; i++)
            {
                if (i == localSeat) continue;
                HeroState hero = shown[i];
                bool isDown = !hero.IsUp, isNear = isDown && mine.IsUp && new Vector2(hero.X - mine.X, hero.Z - mine.Z).magnitude < 1.7f;
                if (row >= heroes.Length - 1) break;
                hud.SetMate(row, hero);
                hud.SetRescue(row++, isDown, new Vector3(hero.X, 1.1f, hero.Z), FightMatch.RescueShare(hero), isNear, view.View);
            }
            // 내가 쓰러졌을 때는 내 위에 얼마나 살아났는지 보여 준다.
            if (localSeat >= 0)
                hud.SetRescue(heroes.Length - 1, !mine.IsUp, heroes[localSeat].transform.position + Vector3.up * 1.1f, FightMatch.RescueShare(shown[localSeat]), false, view.View);
        }

        // ---------- 결과 ----------

        public void Finished(bool won)
        {
            if (isOver) return;
            isOver = true;
            hud.ShowFight(false);
            hud.SetLock(null, view.View);
            for (int i = 0; i < heroes.Length; i++) hud.SetRescue(i, false, default, 0f, false, view.View);
            shots.Clear();
            StartCoroutine(PlayResult(won));
        }

        /// <summary>얻거나 잃은 돈. 1이 1만이다.</summary>
        public void ShowMoney(int amount) => StartCoroutine(MoneyLater(amount));

        private IEnumerator MoneyLater(int amount)
        {
            yield return new WaitForSeconds(1.8f);
            hud.ShowMoney(amount);
        }

        private IEnumerator PlayResult(bool won)
        {
            FreeCursor();
            effects.PlayOneShot(won ? victorySound : defeatSound);
            hud.ShowResult(won);
            if (won) hud.Flash(0.5f);
            Vector3 fallen = boss.transform.position, center = won ? Vector3.zero : heroes[watched].transform.position;
            // 쓰러진 보스를 등지고 모여 선다.
            Vector3 away = fallen.sqrMagnitude > 1f ? -fallen.normalized : Vector3.back;
            Vector3 side = Vector3.Cross(Vector3.up, away), stage = fallen + away * 4.6f;
            float facing = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
            if (won)
                for (int i = 0; i < players.Count; i++)
                {
                    heroes[i].Place(stage + side * ((i - (players.Count - 1) * 0.5f) * 1.7f), facing, "HeroIdle");
                    heroes[i].Celebrate(victoryDances[i % victoryDances.Length]);
                }
            float seconds = won ? winSeconds : loseSeconds;
            Vector3 start = view.transform.position;
            Quaternion turn = view.transform.rotation;
            float song = music.volume, rage = rageMusic.volume;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                music.volume = Mathf.Lerp(song, 0f, t / 1.2f);
                rageMusic.volume = Mathf.Lerp(rage, 0f, t / 1.2f);
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                if (won)
                {
                    float angle = Mathf.Lerp(-0.35f, 0.3f, k);
                    Vector3 eye = stage + (away * Mathf.Cos(angle) + side * Mathf.Sin(angle)) * Mathf.Lerp(7.2f, 6.2f, k) + Vector3.up * Mathf.Lerp(1.1f, 1.7f, k);
                    view.LookAt(eye, stage + Vector3.up * 1.35f, 46f);
                }
                else
                {
                    // 쓰러진 사람 너머로 내려다보는 보스를 올려다보며 멀어진다.
                    Vector3 back = center - fallen;
                    back = back.sqrMagnitude > 0.5f ? back.normalized : Vector3.back;
                    Vector3 eye = Vector3.ClampMagnitude(center + back * 4.2f, 13.5f) + Vector3.up * Mathf.Lerp(1.4f, 0.8f, k);
                    Quaternion look = Quaternion.LookRotation(fallen + Vector3.up * 2.3f - eye);
                    float near = Mathf.SmoothStep(0f, 1f, t / 1.4f);
                    view.Set(Vector3.Lerp(start, eye, near), Quaternion.Slerp(turn, look, near), Mathf.Lerp(56f, 50f, k));
                    boss.PlayLoop("BossRest");
                }
                yield return null;
            }
            ResultShown?.Invoke();
            if (isOnline) yield break;
            hud.ShowAgain();
            canRestart = true;
        }

        private static void FreeCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private List<FightPlayer> CreateTestPlayers()
        {
            PlayerLook mine = PlayerLook.LoadMine();
            return Enumerable.Range(0, TestPlayers > 0 ? TestPlayers : testPlayerCount).Select(i => new FightPlayer
            {
                Name = TestNames[i],
                IsLocal = i == 0,
                Look = i == 0 ? mine : new PlayerLook { Body = (byte)((mine.Body + i) % PlayerLookCatalog.Instance.Bodies.Length), Accessory = (byte)(i + 1) }
            }).ToList();
        }
    }
}
