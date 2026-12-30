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

namespace HaemulBibim.ArmWrestle
{
    /// <summary>
    /// 팔씨름의 화면과 입력. 판정은 ArmWrestleMatch가 하고 여기는 받은 대로 보여 준다.
    /// 씬을 바로 실행하면 봇과 겨루고, 보드게임에서는 BoardArmWrestle이 GoOnline으로 진행을 맡는다.
    /// 자리 0과 1이 선수이고 나머지는 링 뒤에서 구경한다. 경기마다 Bout으로 자리를 바꿔 앉는다.
    /// </summary>
    public sealed class ArmWrestleGame : MonoBehaviour, IArmStage
    {
        private static readonly string[] TestNames = { "나", "봇 하나", "봇 둘", "봇 셋" };

        [Header("혼자 테스트")]
        [SerializeField] private bool fillTestPlayers = true;
        [SerializeField, Range(2, 4)] private int testPlayerCount = 4;
        [Tooltip("켜면 첫 경기를 구경하고 다음 경기에 나간다.")]
        [SerializeField] private bool testAsSpectator;
        [Tooltip("봇이 1초에 누르는 횟수")]
        [SerializeField] private Vector2 botClicks = new(5f, 7.5f);

        [Header("링")]
        [SerializeField] private Camera view;
        [Tooltip("왼쪽 선수, 오른쪽 선수, 구경 두 자리")]
        [SerializeField] private ArmWrestler[] seats;
        [Tooltip("탁자 윗면의 가운데. 앞(Z)이 왼쪽 선수가 이길 때 팔이 넘어가는 쪽이다.")]
        [SerializeField] private Transform table;
        [SerializeField] private float armHeight = 0.24f;
        [SerializeField] private float pinAngle = 76f;
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private Transform crown;
        [Tooltip("이긴 사람과 진 사람이 나와 서는 곳")]
        [SerializeField] private Transform winnerSpot, loserSpot;
        [SerializeField] private HorseRaceIntro intro;
        [SerializeField] private ArmWrestleHud hud;
        [SerializeField] private ArmWrestleEmotePanel emotes;
        [SerializeField] private float resultDuration = 7f;

        [Header("소리")]
        [SerializeField] private AudioSource music;
        [SerializeField] private AudioSource crowd;
        [SerializeField] private AudioSource effects;
        [SerializeField] private AudioClip pushSound, openSound, weakSound, goodSound, perfectSound, slamSound, countSound, goSound, cheerSound, victoryMusic;

        // people은 처음 정한 참가자 순서, players는 지금 앉은 자리 순서
        private readonly List<ArmWrestlePlayer> people = new(), players = new();
        private ArmTournament tournament;
        private Pose[] seatHomes;
        private AudioClip battleMusic;
        private Pose home, wanted, smooth;
        private float homeFov, wantedFov, follow = 5f, shake, crowdVolume;
        private float lean, shownLean, strain, openedAt, speed;
        private int seed, localSeat = -1, opening;
        private bool cameraFree, isOnline, isGripping, isLive, isArcOpen, needsRelease, canRestart, isFinal;

        public event Action IntroFinished;
        public event Action Clicked;
        public event Action<int> Opened;
        public event Action<float> Struck;
        public event Action<byte> EmoteRequested;
        public event Action ResultShown;

        public int EmoteCount => emotes.Catalog.Count;
        private bool IsFighter => localSeat is 0 or 1;
        private int LocalPerson => people.FindIndex(person => person.IsLocal);

        private void Awake()
        {
            home = wanted = smooth = new Pose(view.transform.position, view.transform.rotation);
            homeFov = wantedFov = view.fieldOfView;
            crowdVolume = crowd.volume;
            battleMusic = music.clip;
            seatHomes = seats.Select(seat => new Pose(seat.transform.position, seat.transform.rotation)).ToArray();
            crown.gameObject.SetActive(false);
            emotes.Picked += RequestEmote;
        }

        private void Start()
        {
            if (fillTestPlayers && people.Count == 0) Begin(CreateTestPlayers());
        }

        private void OnDestroy() => Cursor.lockState = CursorLockMode.None;

        /// <summary>진행을 방장에게 맡긴다. 씬이 열리자마자, Start 전에 부른다.</summary>
        public void GoOnline()
        {
            isOnline = true;
            fillTestPlayers = false;
        }

        public void Begin(IReadOnlyList<ArmWrestlePlayer> newPlayers)
        {
            if (newPlayers.Count < 2 || newPlayers.Count > seats.Length)
                throw new ArgumentException($"2~{seats.Length}명만 할 수 있습니다.", nameof(newPlayers));
            people.Clear();
            people.AddRange(newPlayers);
            SitDown(Enumerable.Range(0, people.Count));
            StartCoroutine(PlayIntro());
        }

        private void SitDown(IEnumerable<int> order)
        {
            players.Clear();
            players.AddRange(order.Select(person => people[person]));
            localSeat = players.FindIndex(player => player.IsLocal);
            for (int i = 0; i < seats.Length; i++)
            {
                if (i >= players.Count)
                {
                    seats[i].gameObject.SetActive(false);
                    continue;
                }
                seats[i].transform.SetPositionAndRotation(seatHomes[i].position, seatHomes[i].rotation);
                seats[i].Setup(players[i], view.transform);
            }
            seats[0].HideName();
            seats[1].HideName();
            lean = shownLean = 0f;
            strain = 0.15f;
            isGripping = true;
        }

        private IEnumerator PlayIntro()
        {
            crowd.Play();
            yield return intro.Play(view, transform, seats[0].transform);
            cameraFree = true;
            IntroFinished?.Invoke();
            if (isOnline) yield break;

            tournament = new ArmTournament(this, people.Count, people.Count);
            for (int i = 0; i < people.Count; i++)
            {
                if (people[i].IsLocal) continue;
                StartCoroutine(FightAsBot(i));
                StartCoroutine(WatchAsBot(i));
            }
            yield return tournament.Run();
        }

        // ---------- 진행 (IArmStage) ----------

        /// <summary>자리를 바꿔 앉고 두 선수의 얼굴을 차례로 비춘다.</summary>
        public void Bout(int[] order, int timingSeed, bool final)
        {
            seed = timingSeed;
            isFinal = final;
            SitDown(order);
            emotes.CanOpen = localSeat >= 2;
            hud.SetWins(0, 0);
            hud.ShowPlayers(players[0], seats[0].BodyColor, players[1], seats[1].BodyColor);
            crown.gameObject.SetActive(false);
            music.Stop();
            music.clip = battleMusic;
            StartCoroutine(FaceOff());
        }

        private IEnumerator FaceOff()
        {
            for (int i = 0; i < 2; i++)
            {
                Transform fighter = seats[i].transform;
                Vector3 face = fighter.position + Vector3.up * 0.72f;
                Vector3 position = face + fighter.forward * 0.8f + fighter.right * (i == 0 ? 1.35f : -1.35f);
                var close = new Pose(position, Quaternion.LookRotation(face - position) * Quaternion.Euler(0f, 0f, i == 0 ? 5f : -5f));
                hud.Flash(i == 0 ? 1f : 0.5f);
                effects.PlayOneShot(slamSound, 0.7f);
                CutTo(close, 42f);
                LookFrom(close, 34f, 2.5f);
                yield return new WaitForSeconds(0.75f);
            }
        }

        public void Ready(int set)
        {
            lean = 0f;
            strain = 0.15f;
            hud.ShowControls(IsFighter);
            // 결승은 첫 판의 셋을 세는 동안 왕관이 탁자 위에 걸린다.
            crown.gameObject.SetActive(isFinal && set == 0);
            if (!music.isPlaying) music.Play();
            music.pitch = 1f + 0.06f * (isFinal ? set + 1 : set);
            CutTo(home, homeFov);
        }

        public void Count(int number)
        {
            hud.ShowNumber(number);
            effects.PlayOneShot(countSound);
            LookFrom(home, homeFov - (4 - number) * 1.5f, 9f);
        }

        private AudioSource strainAudio;

        public void Go()
        {
            isLive = true;
            if (!strainAudio) strainAudio = HaemulAudio.Channel(gameObject, true, .6f);
            strainAudio.clip = HaemulAudio.Clips.armStrain;
            if (strainAudio.clip) strainAudio.Play();
            crown.gameObject.SetActive(false);
            // 창 모드에서 연타하다가 다른 창을 누르지 않게 한다.
            if (IsFighter) Cursor.lockState = CursorLockMode.Confined;
            hud.ShowNumber(0);
            hud.Flash(0.35f);
            effects.PlayOneShot(goSound);
            Shake(0.5f);
            LookFrom(home, homeFov, 9f);
        }

        public void SetLean(float value, float secondsLeft)
        {
            if (!isLive) return;
            lean = value;
            if (secondsLeft <= 10f) hud.ShowNumber(Mathf.CeilToInt(secondsLeft));
        }

        public void Strike(int seat, TimingGrade grade)
        {
            // 내 것은 누른 순간 이미 보여 줬다.
            if (seat != localSeat) ShowStrike(seat, grade);
        }

        public void Pin(int winner, int winsLeft, int winsRight)
        {
            EndLive();
            lean = shownLean = winner == 0 ? 1f : -1f;
            strain = 0f;
            hud.SetWins(winsLeft, winsRight);
            hud.Flash(0.8f);
            hud.ShowNumber(0);
            effects.PlayOneShot(slamSound);
            effects.PlayOneShot(cheerSound, 0.7f);
            Burst(70, seats[winner].BodyColor);
            Shake(1.3f);
            // 넘어간 손이 가장 앞에 보이도록 넘어간 쪽에서 낮게 잡는다.
            Vector3 side = table.forward * shownLean;
            Vector3 position = table.position + side * 1.15f + Vector3.up * 0.5f;
            CutTo(new Pose(position, Quaternion.LookRotation(Clasp() + Vector3.up * 0.1f - position) * Quaternion.Euler(0f, 0f, -7f)), 46f);
        }

        public void Finish(int winner)
        {
            EndLive();
            isGripping = false;
            hud.HideTop();
            seats[winner].Celebrate(winnerSpot.position);
            seats[1 - winner].Die(loserSpot.position);
            crown.gameObject.SetActive(isFinal);
            music.Stop();
            music.pitch = 1f;
            music.clip = victoryMusic;
            music.Play();
            Vector3 middle = (winnerSpot.position + loserSpot.position) * 0.5f;
            Vector3 position = middle + new Vector3(0f, 1.05f, -2.75f);
            var front = new Pose(position, Quaternion.LookRotation(middle + Vector3.up * 0.62f - position));
            CutTo(new Pose(front.position + Vector3.back * 0.5f, front.rotation), 46f);
            LookFrom(front, 40f, 1.5f);
            if (isFinal) StartCoroutine(FinishResult());
        }

        private IEnumerator FinishResult()
        {
            yield return new WaitForSeconds(resultDuration);
            ResultShown?.Invoke();
            if (isOnline) yield break;
            hud.ShowRetry();
            canRestart = true;
        }

        private void EndLive()
        {
            isLive = false;
            if (strainAudio) strainAudio.Stop();
            Cursor.lockState = CursorLockMode.None;
            CloseArc();
            hud.Danger = 0f;
            hud.ShowControls(false);
        }

        // ---------- 입력 ----------

        private void Update()
        {
            if (canRestart && Keyboard.current?.spaceKey.wasPressedThisFrame == true)
            {
                canRestart = false;
                SceneManager.LoadScene(gameObject.scene.path);
                return;
            }
            if (isLive && IsFighter) ReadInput(Keyboard.current, Mouse.current);

            // 아슬아슬할수록 관중이 커지고 화면이 다가간다.
            float edge = isLive ? Mathf.InverseLerp(0.35f, 0.95f, Mathf.Abs(lean)) : 0f;
            crowd.volume = Mathf.MoveTowards(crowd.volume, crowdVolume * (1f + edge), Time.deltaTime * 0.6f);
            if (!isLive) return;
            strain = Mathf.MoveTowards(strain, 0.5f + 0.5f * edge, Time.deltaTime * 2f);
            LookFrom(new Pose(home.position + home.forward * (0.45f * edge), home.rotation), homeFov - 2f * edge, 6f);
            bool losing = localSeat == 0 && lean < 0f || localSeat == 1 && lean > 0f;
            hud.Danger = losing ? edge : 0f;
        }

        private void ReadInput(Keyboard keyboard, Mouse mouse)
        {
            bool focused = Application.isFocused;
            bool shift = focused && keyboard?.shiftKey.isPressed == true;
            if (!shift)
            {
                needsRelease = false;
                CloseArc();
            }
            else if (!isArcOpen && !needsRelease) OpenArc();

            if (isArcOpen) hud.SetNeedle(ArmTiming.Needle(speed, Time.time - openedAt));
            if (!focused || mouse == null) return;
            if (isArcOpen && mouse.rightButton.wasPressedThisFrame) StrikeNow();
            if (!mouse.leftButton.wasPressedThisFrame) return;
            hud.PunchClick();
            effects.PlayOneShot(pushSound, 0.45f);
            seats[localSeat].Bulge(0.25f);
            Shake(0.12f);
            if (isOnline) Clicked?.Invoke();
            else tournament.Click(LocalPerson);
        }

        private void OpenArc()
        {
            isArcOpen = true;
            openedAt = Time.time;
            speed = ArmTiming.Speed(seed, localSeat, opening);
            hud.SetNeedle(0f);
            hud.OpenArc();
            effects.PlayOneShot(openSound, 0.5f);
            if (isOnline) Opened?.Invoke(opening);
            else tournament.Open(LocalPerson, opening);
            opening++;
        }

        private void StrikeNow()
        {
            isArcOpen = false;
            needsRelease = true;
            float seconds = Time.time - openedAt;
            TimingGrade grade = ArmTiming.Grade(ArmTiming.Needle(speed, seconds));
            hud.StrikeArc(grade);
            ShowStrike(localSeat, grade);
            if (isOnline) Struck?.Invoke(seconds);
            else tournament.Strike(LocalPerson, seconds);
        }

        private void CloseArc()
        {
            if (!isArcOpen) return;
            isArcOpen = false;
            hud.CloseArc();
        }

        private void ShowStrike(int seat, TimingGrade grade)
        {
            (AudioClip sound, int count, float power) = grade switch
            {
                TimingGrade.Perfect => (perfectSound, 60, 1f),
                TimingGrade.Good => (goodSound, 24, 0.5f),
                _ => (weakSound, 0, 0f)
            };
            effects.PlayOneShot(sound);
            seats[seat].Bulge(power);
            Burst(count, grade == TimingGrade.Perfect ? new Color(1f, 0.85f, 0.25f) : seats[seat].BodyColor);
            Shake(power * 0.9f);
            strain = Mathf.Max(strain, 0.5f + power);
            if (grade == TimingGrade.Perfect) hud.Flash(0.45f);
            // 가장자리에서 누르면 힘이 빠지며 밀린다.
            if (grade != TimingGrade.Weak) return;
            strain = 0f;
            Burst(10, new Color(0.45f, 0.44f, 0.55f));
            if (seat != localSeat) return;
            Shake(0.55f);
            hud.Penalty();
        }

        // ---------- 이모트 ----------

        private void RequestEmote(byte emote)
        {
            if (isOnline) EmoteRequested?.Invoke(emote);
            else PlayEmote(localSeat, emote);
        }

        /// <summary>구경하는 자리만 이모트를 한다.</summary>
        public void PlayEmote(int seat, byte emote)
        {
            if (seat < 2 || seat >= players.Count) return;
            seats[seat].PlayEmote(emote < EmoteCount ? emotes.Catalog[emote].state : null);
        }

        // ---------- 팔, 카메라 ----------

        private Vector3 Clasp()
        {
            float angle = shownLean * pinAngle * Mathf.Deg2Rad;
            return table.position + (table.forward * Mathf.Sin(angle) + table.up * Mathf.Cos(angle)) * armHeight;
        }

        private void LateUpdate()
        {
            shownLean = Mathf.Lerp(shownLean, lean, 1f - Mathf.Exp(-(isLive ? 13f : 6f) * Time.deltaTime));
            hud.SetLean(shownLean);
            if (isGripping)
            {
                Vector3 tremble = new Vector3(Mathf.Sin(Time.time * 73f), Mathf.Sin(Time.time * 91f), Mathf.Sin(Time.time * 59f)) * (0.006f * strain);
                Vector3 clasp = Clasp() + tremble;
                for (int i = 0; i < 2; i++)
                {
                    Transform seat = seats[i].transform;
                    Vector3 brace = table.position - seat.forward * 0.13f - seat.right * 0.315f + Vector3.up * 0.06f;
                    seats[i].Grip(clasp, brace, i == 0 ? shownLean : -shownLean, strain);
                }
            }
            if (crown.gameObject.activeSelf)
            {
                Vector3 place = isGripping ? table.position + Vector3.up * 0.62f : winnerSpot.position + Vector3.up * 1.27f;
                crown.SetPositionAndRotation(place + Vector3.up * (0.05f * Mathf.Sin(Time.time * 4f)), Quaternion.Euler(0f, Time.time * 90f, 0f));
            }
            if (cameraFree) MoveCamera();
        }

        private void MoveCamera()
        {
            float amount = 1f - Mathf.Exp(-follow * Time.deltaTime);
            smooth.position = Vector3.Lerp(smooth.position, wanted.position, amount);
            smooth.rotation = Quaternion.Slerp(smooth.rotation, wanted.rotation, amount);
            view.fieldOfView = Mathf.Lerp(view.fieldOfView, wantedFov, amount);
            shake = Mathf.Max(0f, shake - Time.deltaTime * 3f);
            float reach = 0.05f * shake * shake;
            view.transform.SetPositionAndRotation(
                smooth.position + smooth.rotation * new Vector3(Mathf.Sin(Time.time * 71f), Mathf.Sin(Time.time * 93f + 1f)) * reach,
                smooth.rotation * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 60f) * 1.4f * shake * shake));
        }

        private void LookFrom(Pose pose, float fieldOfView, float quickness)
        {
            wanted = pose;
            wantedFov = fieldOfView;
            follow = quickness;
        }

        // 캐릭터 사이를 뚫고 지나가지 않게 바로 넘어간다.
        private void CutTo(Pose pose, float fieldOfView)
        {
            LookFrom(pose, fieldOfView, 9f);
            smooth = pose;
            view.fieldOfView = fieldOfView;
        }

        private void Shake(float power) => shake = Mathf.Max(shake, power);

        private void Burst(int count, Color color)
        {
            ParticleSystem.MainModule main = sparks.main;
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.6f));
            sparks.transform.position = Clasp();
            sparks.Emit(count);
        }

        // ---------- 혼자 테스트 ----------

        private List<ArmWrestlePlayer> CreateTestPlayers()
        {
            int mine = testAsSpectator && testPlayerCount > 2 ? 2 : 0;
            return Enumerable.Range(0, testPlayerCount).Select(i => new ArmWrestlePlayer
            {
                Name = i == mine ? TestNames[0] : TestNames[i == 0 ? mine : i],
                IsLocal = i == mine,
                Look = i == mine ? PlayerLook.LoadMine() : new PlayerLook { Body = (byte)(i + 1), Accessory = (byte)(i + 1) }
            }).ToList();
        }

        private IEnumerator FightAsBot(int person)
        {
            int openings = 0;
            float nextStrike = 0f;
            while (tournament.Champion < 0)
            {
                yield return new WaitForSeconds(1f / Random.Range(botClicks.x, botClicks.y));
                if (!isLive || tournament.SeatOf(person) > 1) continue;
                tournament.Click(person);
                if (Time.time < nextStrike) continue;
                nextStrike = Time.time + Random.Range(1.6f, 3.2f);
                tournament.Open(person, openings++);
                float wait = Random.Range(0.3f, 0.9f);
                yield return new WaitForSeconds(wait);
                tournament.Strike(person, wait);
            }
        }

        // 선수로 앉아 있는 동안에는 PlayEmote가 무시한다.
        private IEnumerator WatchAsBot(int person)
        {
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(1f, 5f));
                PlayEmote(tournament.SeatOf(person), (byte)Random.Range(0, EmoteCount));
            }
        }
    }
}
