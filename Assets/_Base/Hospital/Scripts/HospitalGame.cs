using System;
using System.Collections;
using System.Collections.Generic;
using HaemulBibim.Board;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace HaemulBibim.Hospital
{
    public sealed class HospitalPlayer
    {
        public string Name;
        public PlayerLook Look;
    }

    /// <summary>
    /// 병원 이벤트 "폐병원 탈출". 한 명은 괴물이고 나머지는 퓨즈를 모아 전기를 켜고 나간다.
    /// 각자 자기 시점을 바로 움직이고, 규칙은 방장(BoardHospital)이 돌린다. 씬을 바로 실행하면 빈자리를 봇이 채운다.
    /// 전체 흐름은 이 파일에, 인트로와 끝 장면은 HospitalGame.Scenes.cs에 있다.
    /// </summary>
    public sealed partial class HospitalGame : MonoBehaviour
    {
        /// <summary>인트로 길이. 방장도 이만큼 기다렸다가 시간을 잰다.</summary>
        public const float IntroSeconds = 6f;
        private const float ViewDelay = 0.12f, SendInterval = 0.05f, RunPace = HospitalRules.WalkSpeed * 1.25f;
        private const float RunHeard = 13f, LockerHeard = 10f, StrikeMemory = 0.25f, Grip = 45f;
        private static readonly Color RunColor = new(1f, 0.55f, 0.3f), FuseColor = new(1f, 0.85f, 0.35f), HelpColor = new(0.45f, 1f, 0.75f), TrapColor = new(1f, 0.2f, 0.12f);

        [Header("혼자 테스트")]
        [SerializeField] private bool startAlone = true;
        [SerializeField, Range(2, 4)] private int testPlayers = 3;
        [Tooltip("0이 나. -1이면 무작위로 뽑는다.")]
        [SerializeField, Range(-1, 3)] private int testMonster = -1;
        [SerializeField] private float testSeconds = 100f;
        [SerializeField] private HospitalRewards testRewards = new();

        [Header("병동")]
        [SerializeField] private TextAsset planFile;
        [SerializeField] private GameObject inside;
        [SerializeField] private Camera view;
        [SerializeField] private Light[] flashlight;
        [SerializeField] private HospitalMonster monster;
        [SerializeField] private HospitalPatient[] patients;
        [SerializeField] private Transform[] fuses, lockerDoors, traps;
        [Tooltip("출구마다 문짝 둘")]
        [SerializeField] private Transform[] exitLeaves;
        [Tooltip("출구마다 넷. 퓨즈 수만큼만 쓴다.")]
        [SerializeField] private Transform[] sockets;
        [SerializeField] private Light[] tubes, guides;
        [SerializeField] private Renderer[] tubeModels, guideModels;
        [SerializeField] private float mouseSpeed = 0.085f;

        [Header("화면과 소리")]
        [SerializeField] private HospitalHud hud;
        [SerializeField] private AudioSource ambience, chaseMusic, effects, heart;
        [Tooltip("그 자리에서 나는 소리")]
        [SerializeField] private AudioSource[] voices;
        [SerializeField] private AudioClip[] stepSounds;
        [SerializeField] private AudioClip fuseSound, powerSound, lockerSound, clickSound, buzzSound, alertSound, caughtSound, heartSound, doorSound, thunderSound, throwSound, escapeSound, failSound, slamSound, trapSound, helpSound;

        private readonly List<(float time, HospitalSnapshot state)> received = new();
        private readonly List<HospitalBot> bots = new();
        private HospitalPlan plan;
        private HospitalRules rules;
        private HospitalPlayer[] players;
        private HospitalSnapshot now;
        private Vector2 me, stepFrom, velocity;
        private float[] flashPower, tubePower;
        private float yaw, pitch, stamina = 1f, bob, sent, nextBeat, chaseVolume, ambienceVolume, danger, shake, drift, flicker = 1f, glare = 1f, stoop, fallen;
        private float swingUntil, swingReady, strikeWanted = -1f, nextAlert, playedFor;
        private int seat, viewSeat, monsterSeat, nextVoice, busy;
        private bool isOnline, isPlaying, isLit = true, isSpent, isRunning, canRestart, isFinished, isAngry, isScared, hasPower, isHelping, isFilming;
        private int grabbed = -1;

        /// <summary>내 위치, 바라보는 방향(좌우, 위아래), 손전등, 일으키는 중</summary>
        public event Action<Vector2, float, float, bool, bool> Moved;
        /// <summary>E. 사람은 숨거나 나오고, 괴물은 사물함을 연다.</summary>
        public event Action UsePressed;
        public event Action SwingPressed;
        public event Action TrapPressed;
        public event Action ResultShown;

        public HospitalRules Rules => rules;
        public bool IsPlaying => isPlaying;
        private bool IsMonster => seat == monsterSeat;
        private bool ViewsMonster => viewSeat == monsterSeat;

        private void Awake()
        {
            plan = new HospitalPlan(planFile.text);
            chaseVolume = chaseMusic.volume;
            ambienceVolume = ambience.volume;
            chaseMusic.volume = 0f;
            flashPower = Array.ConvertAll(flashlight, light => light.intensity);
            tubePower = Array.ConvertAll(tubes, light => light.intensity);
            foreach (Light guide in guides) guide.enabled = false;
            foreach (Renderer model in guideModels) model.enabled = false;
            inside.SetActive(false);
            outside.SetActive(false);
        }

        private void Start()
        {
            if (!startAlone || players != null) return;
            var people = new HospitalPlayer[testPlayers];
            PlayerLook[] looks = TestLooks(testPlayers);
            for (int i = 0; i < testPlayers; i++) people[i] = new HospitalPlayer { Name = i == 0 ? "나" : $"봇 {i}", Look = looks[i] };
            Begin(people, 0, testMonster < 0 ? Random.Range(0, testPlayers) : Mathf.Min(testMonster, testPlayers - 1), Random.Range(1, int.MaxValue), testSeconds);
        }

        private static PlayerLook[] TestLooks(int count)
        {
            var looks = new PlayerLook[count];
            for (int i = 0; i < count; i++) looks[i] = new PlayerLook { Body = (byte)i };
            return looks;
        }

        private void OnDestroy() => FreeCursor();

        /// <summary>진행을 방장에게 맡긴다. 씬이 열리자마자, Start 전에 부른다.</summary>
        public void GoOnline()
        {
            isOnline = true;
            startAlone = false;
        }

        /// <summary>시드가 같으면 모두 같은 곳에서 퓨즈를 본다.</summary>
        public void Begin(HospitalPlayer[] newPlayers, int mySeat, int newMonsterSeat, int seed, float seconds)
        {
            players = newPlayers;
            seat = viewSeat = mySeat;
            monsterSeat = newMonsterSeat;
            rules = new HospitalRules(plan, players.Length, monsterSeat, seed, seconds);
            if (!isOnline)
            {
                rules.Heard += Hear;
                rules.Caught += Catch;
                for (int i = 1; i < players.Length; i++) bots.Add(new HospitalBot(rules, i, seed % 1000));
            }

            for (int i = 0; i < fuses.Length; i++)
            {
                fuses[i].gameObject.SetActive(i < rules.Fuses.Count);
                if (i < rules.Fuses.Count) fuses[i].position = new Vector3(rules.Fuses[i].x, 1.05f, rules.Fuses[i].y);
            }
            for (int i = 0; i < sockets.Length; i++)
            {
                int index = i % 4;
                sockets[i].gameObject.SetActive(index < rules.Fuses.Count);
                sockets[i].localPosition += Vector3.right * ((index - (rules.Fuses.Count - 1) * 0.5f) * 0.31f);
                sockets[i].GetChild(1).gameObject.SetActive(false);
            }
            // 꺼진 부모 밑에서는 캐릭터가 깨어나지 않으므로 잠깐 켜고 옷을 입힌다.
            inside.SetActive(true);
            outside.SetActive(true);
            foreach (Transform trap in traps) trap.gameObject.SetActive(false);
            var colors = new Color?[players.Length];
            for (int i = 0; i < patients.Length; i++)
            {
                patients[i].gameObject.SetActive(true);
                if (i < players.Length)
                {
                    patients[i].Dress(players[i].Look);
                    visitors[i].Dress(players[i].Look);
                    if (i != monsterSeat) colors[i] = visitors[i].BodyColor;
                }
                patients[i].gameObject.SetActive(false);
                visitors[i].gameObject.SetActive(i < players.Length);
            }
            now = HospitalSnapshot.From(rules);
            me = stepFrom = now.People[seat].Position;
            yaw = now.People[seat].Yaw;
            hud.Setup(view, rules.Fuses.Count, colors);
            for (int i = 0; i < players.Length; i++) if (i != monsterSeat) hud.SetPerson(i, now.People[i]);
            monster.Dress(players[monsterSeat].Look);
            monster.SetFirstPerson(IsMonster);
            StartCoroutine(PlayIntro());
        }

        // ---------- 방장이 보낸 상황 ----------

        public void Receive(HospitalSnapshot state)
        {
            // 순서가 뒤바뀌어 늦게 온 것은 버린다.
            if (received.Count > 0 && state.TimeLeft > received[^1].state.TimeLeft) return;
            received.Add((Time.unscaledTime, state));
            if (received.Count > 30) received.RemoveAt(0);
        }

        private HospitalSnapshot Playback()
        {
            float time = Time.unscaledTime - ViewDelay;
            while (received.Count > 2 && received[1].time <= time) received.RemoveAt(0);
            if (received.Count == 0) return now;
            if (received.Count == 1) return received[0].state;
            return HospitalSnapshot.Lerp(received[0].state, received[1].state, Mathf.Clamp01(Mathf.InverseLerp(received[0].time, received[1].time, time)));
        }

        // ---------- 하는 동안 ----------

        private void Update()
        {
            if (canRestart && Keyboard.current?.spaceKey.wasPressedThisFrame == true)
            {
                canRestart = false;
                SceneManager.LoadScene(gameObject.scene.path);
                return;
            }
            if (!isPlaying) return;

            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            playedFor += dt;
            isHelping = false;
            if (now.People[seat].State is PersonState.Active or PersonState.Down) Control(dt);
            else FreeCursor();
            if (isOnline) Take(Playback());
            else
            {
                rules.Report(seat, me, yaw, pitch, isLit, isHelping);
                foreach (HospitalBot bot in bots) bot.Think(dt);
                rules.Step(dt);
                Take(HospitalSnapshot.From(rules));
                if (rules.IsOver) FinishAlone();
            }
            Present(dt);
        }

        private void FinishAlone()
        {
            var states = new PersonState[players.Length];
            int[] money = new int[players.Length], health = new int[players.Length];
            for (int i = 0; i < players.Length; i++)
            {
                states[i] = rules.People[i].State;
                money[i] = testRewards.MoneyOf(rules, i);
                health[i] = testRewards.HealthOf(rules, i);
            }
            Finish(states, money, health);
        }

        private void Control(float dt)
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool isFree = BoardSettingsMenu.IsOpen || !Application.isFocused;
            Cursor.lockState = isFree ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = isFree;
            HospitalPose mine = now.People[seat];

            var wish = Vector2.zero;
            bool wantsRun = false;
            if (!isFree && !isScared && keyboard != null)
            {
                if (mouse != null)
                {
                    Vector2 look = mouse.delta.ReadValue() * mouseSpeed;
                    yaw = Mathf.Repeat(yaw + look.x, 360f);
                    pitch = Mathf.Clamp(pitch - look.y, -75f, 75f);
                }
                wish = new Vector2((keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f), (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f)).normalized;
                wantsRun = keyboard.leftShiftKey.isPressed && wish.y > 0f;
                if (keyboard.fKey.wasPressedThisFrame && !IsMonster && mine.Locker < 0 && mine.State == PersonState.Active)
                {
                    isLit = !isLit;
                    effects.PlayOneShot(clickSound);
                }
                isHelping = keyboard.eKey.isPressed && HurtNear() >= 0;
                if (keyboard.eKey.wasPressedThisFrame && !isHelping)
                {
                    if (isOnline) UsePressed?.Invoke();
                    else rules.Use(seat);
                }
                if (IsMonster && mouse != null)
                {
                    // 조금 일찍 눌러도 놓치지 않고 휘두른다.
                    if (mouse.leftButton.wasPressedThisFrame) strikeWanted = Time.time + StrikeMemory;
                    if (mouse.rightButton.wasPressedThisFrame) PlaceTrap();
                }
            }

            if (IsMonster && Time.time < strikeWanted) Strike();
            if (IsMonster) MoveMonster(wish, dt);
            else MovePerson(wish, wantsRun, mine, dt);

            // 방장이 아는 위치와 오래 어긋나면(막혔거나 신호가 늦었으면) 그쪽에 맞춘다.
            Vector2 truth = now.People[seat].Position;
            drift = mine.Locker < 0 && Vector2.Distance(me, truth) > 2.4f ? drift + dt : 0f;
            if (drift > 0.5f) me = truth;

            sent += dt;
            if (!isOnline || sent < SendInterval) return;
            sent = 0f;
            Moved?.Invoke(me, yaw, pitch, isLit, isHelping);
        }

        private void MovePerson(Vector2 wish, bool wantsRun, in HospitalPose mine, float dt)
        {
            bool isDown = mine.State == PersonState.Down, isStuck = mine.Locker >= 0 || mine.BindLeft > 0f || isHelping || isScared;
            isRunning = wantsRun && !isSpent && !isStuck && !isDown;
            stamina = Mathf.Clamp01(stamina + (isRunning ? -dt / HospitalRules.StaminaSeconds : dt * HospitalRules.StaminaRecovery / HospitalRules.StaminaSeconds));
            if (stamina <= 0f) isSpent = true;
            else if (isSpent && stamina * HospitalRules.StaminaSeconds >= HospitalRules.StaminaNeeded) isSpent = false;
            Walk(isStuck ? Vector2.zero : wish, isDown ? HospitalRules.CrawlSpeed : isRunning ? HospitalRules.RunSpeed : HospitalRules.WalkSpeed, dt);
            hud.SetStamina(isDown ? 1f : stamina, isSpent);

            int hurt = HurtNear();
            if (isDown) hud.SetUse(mine.Help > 0f ? UseHint.Helped : UseHint.None, mine.Help);
            else if (mine.BindLeft > 0f) hud.SetUse(UseHint.Bound, mine.BindLeft / HospitalRules.BindSeconds);
            else if (hurt >= 0) hud.SetUse(UseHint.Help, now.People[hurt].Help);
            else if (mine.Locker >= 0) hud.SetUse(UseHint.Leave);
            else hud.SetUse(HospitalRules.NearestLocker(plan, me) >= 0 ? UseHint.Hide : UseHint.None);
        }

        /// <summary>곁에 쓰러져 있어 일으켜 줄 수 있는 사람. 없으면 -1이다.</summary>
        private int HurtNear()
        {
            HospitalPose mine = now.People[seat];
            if (IsMonster || mine.State != PersonState.Active || mine.Locker >= 0 || mine.BindLeft > 0f) return -1;
            int best = -1;
            float least = HospitalRules.HelpDistance;
            for (int i = 0; i < now.People.Length; i++)
            {
                float distance = Vector2.Distance(me, now.People[i].Position);
                if (now.People[i].State != PersonState.Down || distance >= least || !plan.CanSee(me, now.People[i].Position)) continue;
                least = distance;
                best = i;
            }
            return best;
        }

        // 휘두르는 동안에도 걸음과 시선은 자유롭고, 몸이 앞으로 실린다. 방장의 답을 기다리지 않고 바로 움직인다.
        private void MoveMonster(Vector2 wish, float dt)
        {
            bool isSwinging = Time.time < swingUntil;
            bool isTired = !isSwinging && (now.Body is MonsterBody.Tired or MonsterBody.Swing || Time.time < swingUntil + 0.4f);
            if (now.Body == MonsterBody.Held || isScared)
            {
                velocity = Vector2.zero;
                if (!isScared) me = Vector2.MoveTowards(me, now.People[seat].Position, dt * 3f);
            }
            else if (isSwinging) Walk(Vector2.ClampMagnitude(wish + Vector2.up * 0.6f, 1f), HospitalRules.SwingSpeed, dt);
            else Walk(wish, isTired ? HospitalRules.TiredSpeed : rules.MonsterSpeed, dt);
            hud.SetClaw(1f - Mathf.Clamp01((swingReady - Time.time) / (HospitalRules.SwingSeconds + HospitalRules.TiredSeconds)));
            hud.SetTrap(now.Traps.Length >= HospitalRules.MaxTraps ? -1f : now.TrapWait);
            hud.SetUse(now.Body == MonsterBody.Free && HospitalRules.NearestLocker(plan, me) >= 0 ? UseHint.Search : UseHint.None);
        }

        // 0.1초쯤에 제 빠르기가 되어, 바로 반응하면서도 뚝뚝 끊기지 않는다.
        private void Walk(Vector2 wish, float speed, float dt)
        {
            Vector2 ahead = HospitalRules.Facing(yaw), side = new(ahead.y, -ahead.x);
            velocity = Vector2.MoveTowards(velocity, (ahead * wish.y + side * wish.x) * speed, Grip * dt);
            me = plan.Move(me, velocity * dt, HospitalRules.BodyRadius);
        }

        private void Strike()
        {
            if (now.Body is MonsterBody.Held or MonsterBody.Swing || Time.time < swingReady) return;
            strikeWanted = -1f;
            swingUntil = Time.time + HospitalRules.SwingSeconds;
            swingReady = swingUntil + HospitalRules.TiredSeconds;
            shake = Mathf.Max(shake, 0.25f);
            monster.Play(MonsterAct.Swing);
            effects.PlayOneShot(throwSound);
            if (isOnline) SwingPressed?.Invoke();
            else rules.Swing();
        }

        private void PlaceTrap()
        {
            if (now.Body is MonsterBody.Held or MonsterBody.Swing || now.TrapWait > 0f || now.Traps.Length >= HospitalRules.MaxTraps) return;
            if (isOnline) TrapPressed?.Invoke();
            else rules.SetTrap();
        }

        // 새 상황을 받아들이면서 바뀐 것에 소리와 연출을 붙인다.
        private void Take(HospitalSnapshot next)
        {
            HospitalSnapshot before = now;
            now = next;
            for (int i = 0; i < next.People.Length; i++)
            {
                HospitalPose was = before.People[i], person = next.People[i];
                if (i != monsterSeat) hud.SetPerson(i, person);
                if (person.Locker != was.Locker)
                {
                    int used = Mathf.Max(person.Locker, was.Locker);
                    HospitalPlan.Item locker = plan.Of("locker")[used];
                    StartCoroutine(SwingLocker(lockerDoors[used]));
                    if (i == viewSeat) effects.PlayOneShot(lockerSound);
                    else Say(lockerSound, locker.Position, 0.8f);
                    if (i == seat)
                    {
                        if (person.Locker >= 0) { yaw = locker.Yaw; pitch = 0f; }
                        else me = person.Position;
                    }
                }
                if (person.State == PersonState.Escaped && was.State != PersonState.Escaped) StartCoroutine(PlayLeave(i));
                if (person.State == PersonState.Active && was.State == PersonState.Down)
                {
                    // 일으켜졌다.
                    if (i == viewSeat) hud.Flash(HelpFlash, 0.8f);
                    if (!ViewsMonster) effects.PlayOneShot(fuseSound, 0.6f);
                }
            }
            if (next.Collected != before.Collected)
            {
                hud.SetFuses(next.Collected);
                for (int i = 0; i < rules.Fuses.Count; i++)
                {
                    int bit = 1 << i;
                    if ((next.Collected & bit) == 0 || (before.Collected & bit) != 0) continue;
                    fuses[i].gameObject.SetActive(false);
                }
                effects.PlayOneShot(fuseSound, ViewsMonster ? 0.5f : 1f);
                int count = HospitalRules.BitCount(next.Collected);
                for (int i = 0; i < sockets.Length; i++) sockets[i].GetChild(1).gameObject.SetActive(i % 4 < count);
                if (count == rules.Fuses.Count && !hasPower) StartCoroutine(PowerOn());
            }
            hud.SetTime(now.TimeLeft);
            if (IsMonster && isPlaying)
            {
                float left = HospitalRules.HeadStart(players.Length) - playedFor;
                hud.SetCountdown(now.Body == MonsterBody.Held ? left : 0f);
            }

            bool wasAngry = isAngry;
            isAngry = MonsterSeesSomeone(out bool isMe);
            if (!isAngry || wasAngry || Time.time < nextAlert) return;
            nextAlert = Time.time + 7f;
            if (isMe)
            {
                effects.PlayOneShot(alertSound);
                shake = 0.7f;
            }
            else if (ViewsMonster) effects.PlayOneShot(alertSound, 0.45f);
            else Say(alertSound, now.People[monsterSeat].Position, 0.9f);
        }

        // 괴물의 눈앞에 사람이 있으면 전구가 붉어진다. 서로의 화면에서 똑같이 계산된다.
        private bool MonsterSeesSomeone(out bool isMe)
        {
            isMe = false;
            HospitalPose hunter = now.People[monsterSeat];
            bool isAnyone = false;
            for (int i = 0; i < now.People.Length; i++)
            {
                HospitalPose person = now.People[i];
                if (i == monsterSeat || person.State != PersonState.Active || person.Locker >= 0) continue;
                Vector2 way = person.Position - hunter.Position;
                if (way.magnitude > (person.IsLit ? 11f : 6.5f) || Vector2.Angle(HospitalRules.Facing(hunter.Yaw), way) > 50f || !plan.CanSee(hunter.Position, person.Position)) continue;
                isAnyone = true;
                isMe |= i == viewSeat;
            }
            return isAnyone;
        }

        // ---------- 소리로 전해지는 것 ----------

        public void Hear(int who, Vector2 where, HospitalNoise what)
        {
            if (!isPlaying) return;
            if (what == HospitalNoise.Search) StartCoroutine(SwingLocker(lockerDoors[NearestDoor(where)]));
            // 내가 휘두른 것은 누른 순간 이미 보여 주었다.
            bool isMine = who == seat && what == HospitalNoise.Swing;
            if (who == monsterSeat && !isMine) monster.Play(what == HospitalNoise.Search ? MonsterAct.Search : what == HospitalNoise.SetTrap ? MonsterAct.Trap : MonsterAct.Swing);
            AudioClip clip = what switch
            {
                HospitalNoise.Search => lockerSound, HospitalNoise.Swing => throwSound, HospitalNoise.SetTrap => clickSound, HospitalNoise.Trapped => trapSound, HospitalNoise.Help => helpSound, _ => null
            };
            if (clip != null && !isMine)
            {
                if (who == viewSeat) effects.PlayOneShot(clip);
                else Say(clip, where, 1f);
            }
            if (what == HospitalNoise.Trapped)
            {
                if (who == viewSeat)
                {
                    shake = 1f;
                    hud.Flash(BloodFlash, 0.4f);
                }
                else if (ViewsMonster) effects.PlayOneShot(trapSound, 0.6f);
            }
            if (!ViewsMonster) return;
            // 괴물은 벽 너머의 소리를 눈으로 본다.
            float distance = Vector2.Distance(where, now.People[monsterSeat].Position);
            (float range, float size, Color tint) = what switch
            {
                HospitalNoise.Fuse => (99f, 1.1f, FuseColor),
                HospitalNoise.Trapped => (99f, 1.4f, TrapColor),
                HospitalNoise.Help => (HospitalRules.HelpHeard, 0.9f, HelpColor),
                HospitalNoise.Run => (RunHeard, 0.65f, RunColor),
                HospitalNoise.Locker => (LockerHeard, 0.65f, RunColor),
                _ => (0f, 0f, Color.clear)
            };
            if (distance < range) hud.Ripple(new Vector3(where.x, 1f, where.y), size, tint);
        }

        private int NearestDoor(Vector2 where)
        {
            IReadOnlyList<HospitalPlan.Item> lockers = plan.Of("locker");
            int best = 0;
            for (int i = 1; i < lockers.Count; i++)
                if ((lockers[i].Position - where).sqrMagnitude < (lockers[best].Position - where).sqrMagnitude) best = i;
            return best;
        }

        // 그 자리에서 소리를 낸다. 벽 너머면 작고 먹먹하다.
        private void Say(AudioClip clip, Vector2 where, float volume)
        {
            AudioSource voice = voices[nextVoice++ % voices.Length];
            bool isMuffled = !plan.CanSee(ViewPosition, where);
            voice.transform.position = new Vector3(where.x, 1.4f, where.y);
            voice.GetComponent<AudioLowPassFilter>().cutoffFrequency = isMuffled ? 1400f : 22000f;
            voice.PlayOneShot(clip, volume * (isMuffled ? 0.75f : 1f));
        }

        private static IEnumerator SwingLocker(Transform door)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.55f)
            {
                door.localRotation = Quaternion.Euler(0f, -100f * Mathf.Sin(t * Mathf.PI), 0f);
                yield return null;
            }
            door.localRotation = Quaternion.identity;
        }

        // 전기가 들어오면 두 출구 쪽으로 초록 등이 차례로 켜진다.
        private IEnumerator PowerOn()
        {
            hasPower = true;
            hud.ShowExitOpen();
            effects.PlayOneShot(powerSound);
            StartCoroutine(Surge());
            for (int i = 0; i < guides.Length; i++)
            {
                guides[i].enabled = guideModels[i].enabled = true;
                yield return new WaitForSeconds(0.12f);
            }
        }

        // 전기가 돌아온 순간 괴물은 눈이 부셔 얼굴을 가리고, 그동안 움직이지 못한다.
        private IEnumerator Surge()
        {
            if (ViewsMonster)
            {
                hud.Flash(Color.white, 0.9f);
                shake = 1f;
            }
            monster.Play(MonsterAct.Dazed);
            float end = Time.time + HospitalRules.SurgeSeconds(players.Length);
            while (Time.time < end && isPlaying)
            {
                if (!isScared) monster.SetPower(Random.value < 0.45f ? 0.05f : Random.Range(1f, 2.4f));
                yield return new WaitForSeconds(Random.Range(0.04f, 0.14f));
            }
            if (!isScared && isPlaying) monster.SetPower(1f);
        }

        // ---------- 화면 ----------

        private Vector2 ViewPosition => viewSeat == seat && now.People[seat].State is PersonState.Active or PersonState.Down && now.People[seat].Locker < 0 ? me : now.People[viewSeat].Position;

        private void Present(float dt)
        {
            HospitalPose viewed = now.People[viewSeat], hunter = now.People[monsterSeat];
            bool isLocal = viewSeat == seat && viewed.State != PersonState.Escaped, isHidden = viewed.Locker >= 0;
            Vector2 at = ViewPosition;
            float lookYaw = isLocal ? yaw : viewed.Yaw, lookPitch = isLocal ? pitch : viewed.Pitch;
            Vector2 lair = ViewsMonster ? at : hunter.Position;
            float distance = Vector2.Distance(at, lair);
            bool isSeen = plan.CanSee(at, lair);

            if (!isScared) MoveEye(at, lookYaw, lookPitch, isHidden, dt);
            // 쓰러지면 손전등이 바닥에 떨어져 앞을 희미하게 비춘다.
            LightFlash(viewed.State == PersonState.Down || ((isLocal ? isLit : viewed.IsLit) && viewed.State == PersonState.Active), isHidden, distance, dt);

            bool isNearDoor = false;
            foreach (Vector2 door in plan.Doorways) isNearDoor |= (door - lair).sqrMagnitude < 1.5f;
            // 자기 팔이 눈에 파묻히지 않게 조금 앞에 둔다.
            if (ViewsMonster) lair += HospitalRules.Facing(lookYaw) * 0.12f;
            if (!isScared && grabbed < 0) monster.Show(lair, ViewsMonster ? lookYaw : hunter.Yaw, isAngry, isNearDoor, !isSeen);
            if (ViewsMonster && !isFilming) monster.AimLamp(view.transform, glare);
            for (int i = 0; i < now.People.Length; i++)
            {
                HospitalPose person = now.People[i];
                if (i == grabbed) continue;
                bool isShown = i != monsterSeat && i != viewSeat && person.State is PersonState.Active or PersonState.Down && person.Locker < 0 && (person.State == PersonState.Down || Vector2.Distance(person.Position, at) > 0.6f);      // 겹치면 화면을 가린다
                float weak = Mathf.PerlinNoise(Time.time * 14f, i * 7f) < Mathf.InverseLerp(8f, 2.5f, Vector2.Distance(person.Position, lair)) * 0.62f ? 0.12f : 1f;
                patients[i].Show(person, isShown, ViewsMonster && person.SeenLeft > 0f, weak, stepSounds, dt);
            }
            LightTubes(lair);
            ShowTraps(dt);
            for (int i = 0; i < rules.Fuses.Count; i++) fuses[i].localRotation = Quaternion.Euler(18f, Time.time * 70f, 0f);
            Listen(distance, isSeen, dt);
        }

        // 놓인 함정은 벌어져 있고, 걸리면 이빨이 다물린다.
        private void ShowTraps(float dt)
        {
            for (int i = 0; i < traps.Length; i++)
            {
                bool isSet = i < now.Traps.Length;
                if (traps[i].gameObject.activeSelf != isSet) traps[i].gameObject.SetActive(isSet);
                if (!isSet) continue;
                HospitalTrap trap = now.Traps[i];
                traps[i].position = new Vector3(trap.Position.x, 0f, trap.Position.y);
                for (int side = 0; side < 2; side++)
                {
                    Transform jaw = traps[i].GetChild(side + 1);
                    jaw.localRotation = Quaternion.RotateTowards(jaw.localRotation, Quaternion.Euler(trap.State == TrapState.Armed ? 0f : -78f, side * 180f, 0f), dt * 900f);
                }
            }
        }

        // 발소리와 고개 흔들림은 실제로 걸은 거리에 맞춘다.
        private void MoveEye(Vector2 at, float lookYaw, float lookPitch, bool isHidden, float dt)
        {
            float walked = Vector2.Distance(at, stepFrom), pace = dt > 0f ? walked / dt : 0f;
            bool isFast = pace > RunPace;
            stepFrom = at;
            if (!isHidden && walked < 1f)
            {
                float before = bob;
                bob += walked / (ViewsMonster ? 1.6f : isFast ? 1.45f : 1.05f);
                if ((int)bob != (int)before && !ViewsMonster && fallen < 0.5f) effects.PlayOneShot(stepSounds[(int)bob % stepSounds.Length], isFast ? 0.75f : 0.32f);
            }
            shake = Mathf.MoveTowards(shake, 0f, dt * 0.9f);
            bool isNearDoor = false, isDown = now.People[viewSeat].State == PersonState.Down;
            foreach (Vector2 door in plan.Doorways) isNearDoor |= (door - at).sqrMagnitude < 0.45f;
            stoop = Mathf.MoveTowards(stoop, ViewsMonster && isNearDoor ? 1f : 0f, dt * 5f);
            // 쓰러지면 바닥에서 올려다보고, 일으켜지는 만큼 눈이 올라온다.
            fallen = Mathf.MoveTowards(fallen, isDown ? 1f - now.People[viewSeat].Help * 0.6f : 0f, dt * 2.2f);
            float height = ViewsMonster ? HospitalRules.MonsterEyeHeight - stoop * 0.22f : Mathf.Lerp(HospitalRules.EyeHeight, 0.42f, fallen);
            float lift = isHidden ? 0f : (Mathf.Abs(Mathf.Sin(bob * Mathf.PI)) * 0.055f - 0.025f) * (ViewsMonster ? 1.7f : 1f), breath = Mathf.Sin(Time.time * 1.7f) * 0.008f;
            Vector3 jitter = Random.insideUnitSphere * (shake * 0.05f);
            view.transform.SetPositionAndRotation(new Vector3(at.x, height + lift + breath, at.y) + jitter,
                Quaternion.Euler(lookPitch + stoop * 6f + shake * Random.Range(-1.5f, 1.5f), lookYaw, Mathf.Sin(bob * Mathf.PI) * (ViewsMonster ? 1.1f : fallen > 0.5f ? 5f : 0.6f) + fallen * 7f));
            bool isSwinging = ViewsMonster && (now.Body == MonsterBody.Swing || Time.time < swingUntil);
            view.fieldOfView = Mathf.Lerp(view.fieldOfView, isSwinging ? 86f : ViewsMonster ? 78f : isAngry ? 76f : isFast ? 73f : 68f, dt * (isSwinging ? 12f : 5f));
        }

        // 괴물이 가까우면 손전등이 죽어 간다.
        private void LightFlash(bool isOn, bool isHidden, float distance, float dt)
        {
            if (isFilming)
            {
                // 처형 장면은 카메라 쪽에서 은은하게 비춘다.
                for (int i = 0; i < flashlight.Length; i++)
                {
                    flashlight[i].intensity = flashPower[i] * (i == 0 ? 0.4f : 2f);
                    flashlight[i].transform.SetPositionAndRotation(view.transform.TransformPoint(0.5f, 0.5f, 0f), view.transform.rotation);
                }
                return;
            }
            isOn &= !isHidden && !ViewsMonster;
            float weak = Mathf.InverseLerp(8f, 2.5f, distance), target = Mathf.PerlinNoise(Time.time * 14f, 7f) < weak * 0.62f ? 0.12f : 1f;
            if (flicker > 0.6f && target < 0.5f && isOn) effects.PlayOneShot(buzzSound, 0.25f);
            flicker = target;
            glare = Mathf.Lerp(glare, Glare(), dt > 0f ? 1f - Mathf.Exp(-dt * 9f) : 1f);
            for (int i = 0; i < flashlight.Length; i++)
            {
                // 사물함 안에서는 문살만 겨우 보인다.
                flashlight[i].intensity = isOn ? flashPower[i] * flicker * glare * Mathf.Lerp(1f, 0.45f, fallen) : isHidden && i == 1 ? flashPower[i] * 0.05f : 0f;
                Transform beam = flashlight[i].transform;
                beam.SetPositionAndRotation(view.transform.TransformPoint(0.16f, -0.18f, 0.05f), Quaternion.Slerp(beam.rotation, view.transform.rotation, dt > 0f ? 1f - Mathf.Exp(-dt * 13f) : 1f));
            }
        }

        // 눈앞의 벽이나 사람이 하얗게 타지 않도록, 가까운 것을 비출 때는 빛을 줄인다.
        private float Glare()
        {
            Vector3 eye = view.transform.position, way = view.transform.forward;
            var from = new Vector2(eye.x, eye.z);
            float clear = 0.5f;
            while (clear < 6f && plan.CanSee(from, from + new Vector2(way.x, way.z) * clear)) clear += 0.5f;
            for (int i = 0; i < now.People.Length; i++)
            {
                if (i == viewSeat || now.People[i].State is not (PersonState.Active or PersonState.Down) || now.People[i].Locker >= 0) continue;
                Vector2 to = now.People[i].Position - from;
                if (Vector2.Angle(new Vector2(way.x, way.z), to) < 28f) clear = Mathf.Min(clear, Mathf.Max(to.magnitude, 2f));
            }
            return Mathf.Lerp(0.16f, 1f, Mathf.InverseLerp(0.5f, 6f, clear));
        }

        // 고장 난 형광등. 괴물이 지나가면 꺼졌다가 멀어지면 다시 켜진다.
        private void LightTubes(Vector2 lair)
        {
            for (int i = 0; i < tubes.Length; i++)
            {
                Vector3 place = tubes[i].transform.position;
                bool isDead = (new Vector2(place.x, place.z) - lair).sqrMagnitude < 14f;
                float noise = Mathf.PerlinNoise(Time.time * 5f, i * 13.7f);
                float level = isDead ? 0f : noise > 0.36f ? 1f : 0.12f;
                tubes[i].intensity = tubePower[i] * level;
                tubeModels[i].enabled = level > 0.5f;
            }
        }

        // 사람은 괴물이 가까울수록 심장이 빨리 뛴다. 보이지 않아도 다가오는 것을 알 수 있다.
        private void Listen(float distance, bool isSeen, float dt)
        {
            bool isChased = isAngry && (ViewsMonster || distance < 13f);
            chaseMusic.volume = Mathf.MoveTowards(chaseMusic.volume, isChased ? chaseVolume : 0f, dt * (isChased ? 3f : 0.35f));
            ambience.volume = Mathf.MoveTowards(ambience.volume, isChased ? ambienceVolume * 0.35f : ambienceVolume, dt * 0.4f);
            if (ViewsMonster) return;
            float near = Mathf.InverseLerp(13f, 2f, distance) * (isSeen ? 1f : 0.8f);
            if (now.People[viewSeat].State == PersonState.Down) near = Mathf.Max(near, 0.45f);
            danger = Mathf.MoveTowards(danger, isChased && isSeen ? Mathf.Max(0.7f, near) : near, dt * 1.2f);
            float beat = Mathf.Repeat(Time.time - nextBeat, 10f);
            hud.SetDanger((now.People[viewSeat].Locker >= 0 ? 0.55f : 1f) * danger * (0.55f + 0.45f * Mathf.Exp(-Mathf.Max(0f, beat > 5f ? 1f : beat) * 5f)));
            if (danger < 0.08f || Time.time < nextBeat) return;
            nextBeat = Time.time + Mathf.Lerp(1.15f, 0.42f, danger);
            heart.PlayOneShot(heartSound, 0.35f + danger * 0.65f);
        }

        private static void FreeCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
