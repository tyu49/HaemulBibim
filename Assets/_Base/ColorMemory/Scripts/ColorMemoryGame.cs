using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HaemulBibim.Board;
using HorseRace;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace HaemulBibim.ColorMemory
{
    /// <summary>
    /// 색깔 맞추기의 화면과 입력. 판정은 ColorMemoryMatch가 하고 여기는 받은 대로 보여 준다.
    /// 씬을 바로 실행하면 봇과 하고, 보드게임에서는 BoardColorMemory가 GoOnline으로 진행을 맡는다.
    /// </summary>
    public sealed class ColorMemoryGame : MonoBehaviour, IColorStage
    {
        private static readonly string[] TestNames = { "나", "봇 하나", "봇 둘", "봇 셋" };

        [Header("혼자 테스트")]
        [SerializeField] private bool fillTestPlayers = true;
        [SerializeField, Range(2, 4)] private int testPlayerCount = 4;
        [Tooltip("봇이 색 하나를 맞힐 확률")]
        [SerializeField, Range(0f, 1f)] private float botAccuracy = 0.85f;
        [Tooltip("봇이 색 하나를 밟는 데 걸리는 시간(초)")]
        [SerializeField] private Vector2 botDelay = new(0.35f, 0.8f);

        [Header("무대")]
        [SerializeField] private Camera view;
        [SerializeField] private ColorMemoryScreen screen;
        [SerializeField] private ColorMemorySeat[] seats;
        [SerializeField] private ParticleSystem confetti;
        [SerializeField] private HorseRaceIntro intro;
        [SerializeField] private ColorMemoryHud hud;
        [SerializeField] private float resultDuration = 7f;

        [Header("소리")]
        [SerializeField] private AudioSource effects;
        [SerializeField] private AudioSource music;
        [Tooltip("발판과 같은 순서. 화면에 뜰 때와 밟을 때 같은 음이 난다.")]
        [SerializeField] private AudioClip[] tones;
        [SerializeField] private AudioClip countSound, goSound, hopSound, wrongSound, rightSound, tickSound, cheerSound, victoryMusic;

        private readonly List<ColorMemoryPlayer> players = new();
        private readonly List<int> shown = new();
        private ColorMemoryMatch match;
        private Pose home, wanted;
        // 흔들림을 뺀 카메라 위치
        private Vector3? steady;
        private float homeFov, wantedFov, follow = 5f, shake;
        private float openedAt, limit;
        private int localSeat = -1, length, entered;
        private bool cameraFree, isOnline, isOpen, canRestart;

        public event Action IntroFinished;
        /// <summary>밟은 색과 입력이 열린 뒤 흐른 시간</summary>
        public event Action<int, float> Pressed;
        public event Action ResultShown;

        private void Awake()
        {
            home = wanted = new Pose(view.transform.position, view.transform.rotation);
            homeFov = wantedFov = view.fieldOfView;
        }

        private void Start()
        {
            if (fillTestPlayers && players.Count == 0) Begin(CreateTestPlayers());
        }

        /// <summary>진행을 방장에게 맡긴다. 씬이 열리자마자, Start 전에 부른다.</summary>
        public void GoOnline()
        {
            isOnline = true;
            fillTestPlayers = false;
        }

        public void Begin(IReadOnlyList<ColorMemoryPlayer> newPlayers)
        {
            if (newPlayers.Count < 1 || newPlayers.Count > seats.Length)
                throw new ArgumentException($"1~{seats.Length}명만 할 수 있습니다.", nameof(newPlayers));
            players.Clear();
            players.AddRange(newPlayers);
            localSeat = players.FindIndex(player => player.IsLocal);
            // 둘이면 가운데 두 자리를 쓴다.
            if (players.Count <= 2) seats = new[] { seats[1], seats[2], seats[0], seats[3] };
            for (int i = 0; i < players.Count; i++) seats[i].Setup(players[i], view.transform);
            StartCoroutine(PlayIntro());
        }

        private IEnumerator PlayIntro()
        {
            yield return intro.Play(view, transform, seats[Mathf.Max(0, localSeat)].transform);
            cameraFree = true;
            IntroFinished?.Invoke();
            if (isOnline) yield break;
            match = new ColorMemoryMatch(this, players.Count);
            yield return match.Run();
        }

        // ---------- 진행 (IColorStage) ----------

        public void Count(int number)
        {
            hud.ShowCount(number);
            if (number <= 0)
            {
                effects.PlayOneShot(rightSound, 0.8f);
                return;
            }
            effects.PlayOneShot(countSound);
            Shake(0.25f);
            // 셀 때마다 화면 쪽으로 한 걸음씩 다가간다.
            LookFrom(new Pose(home.position + home.forward * (0.55f * (4 - number)), home.rotation), homeFov - (4 - number), 9f);
        }

        public void BeginRound(int round, int count)
        {
            shown.Clear();
            screen.Clear();
            hud.ShowRound(round);
            for (int i = 0; i < players.Count; i++) seats[i].Restore(count);
            // 외우는 동안에는 화면 쪽으로 다가간다.
            LookFrom(new Pose(home.position + home.forward * 1.6f, home.rotation), homeFov - 3f, 1.6f);
        }

        public void ShowColor(int color)
        {
            if (color < 0)
            {
                screen.Clear();
                return;
            }
            shown.Add(color);
            screen.Show(color);
            effects.PlayOneShot(tones[color]);
            Shake(0.06f);
        }

        public void Go(int count, float seconds)
        {
            length = count;
            limit = seconds;
            entered = 0;
            openedAt = Time.time;
            isOpen = true;
            hud.ShowGo();
            effects.PlayOneShot(goSound);
            if (localSeat >= 0) seats[localSeat].ShowKeys(true);
            // 내 자리로 다가가되 옆 사람이 얼마나 넣었는지도 보이게 한다.
            if (localSeat >= 0)
            {
                Vector3 mine = seats[localSeat].transform.position;
                Vector3 position = new Vector3(mine.x * 0.84f, 6.9f, mine.z - 7.4f);
                LookFrom(new Pose(position, Quaternion.LookRotation(mine + new Vector3(-mine.x * 0.08f, 0.5f, 0f) - position)), homeFov, 7f);
            }
            Shake(0.35f);
            if (isOnline) return;
            for (int i = 0; i < players.Count; i++)
                if (!players[i].IsLocal) StartCoroutine(AnswerAsBot(i));
        }

        public void Entered(int seat, int index)
        {
            // 내 것은 누른 순간 이미 보여 줬다.
            if (seat == localSeat) return;
            seats[seat].HopInPlace();
            seats[seat].SetBulb(index, -1);
            effects.PlayOneShot(hopSound, 0.25f);
        }

        public void Reveal(int[] sequence, int[] answers, int[] totals)
        {
            CloseInput();
            LookFrom(home, homeFov, 5f);
            StartCoroutine(PlayReveal(sequence, answers, totals));
        }

        private IEnumerator PlayReveal(int[] sequence, int[] answers, int[] totals)
        {
            for (int seat = 0; seat < players.Count; seat++) seats[seat].React(true);
            yield return new WaitForSeconds(ColorMemoryMatch.RevealLead);
            for (int i = 0; i < sequence.Length; i++)
            {
                screen.Show(sequence[i]);
                effects.PlayOneShot(tones[sequence[i]], 0.8f);
                bool someoneWrong = false;
                for (int seat = 0; seat < players.Count; seat++)
                {
                    int answer = answers[seat * sequence.Length + i];
                    bool right = answer == sequence[i];
                    someoneWrong |= !right;
                    seats[seat].RevealBulb(i, answer, right);
                    seats[seat].React(right);
                }
                if (someoneWrong) effects.PlayOneShot(wrongSound, 0.55f);
                yield return new WaitForSeconds(ColorMemoryMatch.RevealStep);
            }
            screen.Clear();
            for (int seat = 0; seat < players.Count; seat++)
            {
                seats[seat].FaceCamera();
                seats[seat].ShowTotal(totals[seat]);
            }
            effects.PlayOneShot(rightSound);
        }

        public void ShowRanks(int[] ranks)
        {
            CloseInput();
            hud.HideRounds();
            for (int seat = 0; seat < players.Count; seat++)
                seats[seat].ShowRank(ranks[seat], players.Count > 1 && ranks[seat] == ranks.Max() && ranks[seat] != 1);
            ColorMemorySeat winner = seats[Array.IndexOf(ranks, 1)];
            confetti.transform.position = winner.Center + new Vector3(0f, 0.6f, 1.6f);
            confetti.Play();
            effects.PlayOneShot(cheerSound, 0.8f);
            HaemulAudio.StopMusic();
            music.clip = victoryMusic;
            music.Play();
            Shake(0.8f);
            // 1등에게 다가가되 옆 사람도 보이게 한다.
            Vector3 aim = winner.Center + new Vector3(-winner.Center.x * 0.3f, 0.3f, 0f);
            Vector3 position = aim + new Vector3(0f, 4.4f, -10.5f);
            LookFrom(new Pose(position, Quaternion.LookRotation(aim - position)), 42f, 3f);
            StartCoroutine(FinishResult());
            StartCoroutine(PlayLights());
        }

        // 1등이 춤추는 동안 화면이 음악에 맞춰 색을 바꾼다.
        private IEnumerator PlayLights()
        {
            for (int color = 0; ; color = (color + 1) % ColorMemoryMatch.ColorCount)
            {
                screen.Show(color);
                yield return new WaitForSeconds(0.45f);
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

        private void CloseInput()
        {
            isOpen = false;
            hud.HideClock();
            if (localSeat >= 0) seats[localSeat].ShowKeys(false);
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
            if (!isOpen) return;
            float left = Mathf.Max(0f, limit - (Time.time - openedAt));
            if (hud.SetClock(left, limit)) effects.PlayOneShot(tickSound, 0.7f);
            if (left <= 0f || localSeat < 0 || !Application.isFocused) return;
            int color = ReadColor();
            if (color >= 0) Press(color);
        }

        private int ReadColor()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                KeyControl[] keys = { keyboard.qKey, keyboard.wKey, keyboard.eKey, keyboard.aKey, keyboard.sKey, keyboard.dKey };
                int pressed = Array.FindIndex(keys, key => key.wasPressedThisFrame);
                if (pressed >= 0) return pressed;
            }
            Mouse mouse = Mouse.current;
            return mouse?.leftButton.wasPressedThisFrame == true ? seats[localSeat].PadAt(mouse.position.ReadValue(), view) : -1;
        }

        /// <summary>내 자리에서 색 하나를 밟는다.</summary>
        public void Press(int color)
        {
            if (!isOpen || entered >= length) return;
            seats[localSeat].StepOn(color);
            seats[localSeat].SetBulb(entered++, color);
            effects.PlayOneShot(tones[color]);
            if (entered == length)
            {
                effects.PlayOneShot(rightSound, 0.6f);
                seats[localSeat].ShowKeys(false);
            }
            float seconds = Time.time - openedAt;
            if (isOnline) Pressed?.Invoke(color, seconds);
            else match.Press(localSeat, color, seconds);
        }

        private IEnumerator AnswerAsBot(int seat)
        {
            int[] remembered = shown.ToArray();
            yield return new WaitForSeconds(0.4f);
            foreach (int color in remembered)
            {
                yield return new WaitForSeconds(Random.Range(botDelay.x, botDelay.y));
                if (!isOpen) yield break;
                match.Press(seat, Random.value < botAccuracy ? color : Random.Range(0, ColorMemoryMatch.ColorCount), Time.time - openedAt);
            }
        }

        private List<ColorMemoryPlayer> CreateTestPlayers()
        {
            var made = new List<ColorMemoryPlayer>();
            for (int i = 0; i < testPlayerCount; i++)
                made.Add(new ColorMemoryPlayer { Name = TestNames[i], IsLocal = i == 0, Look = i == 0 ? PlayerLook.LoadMine() : new PlayerLook { Body = (byte)i } });
            return made;
        }

        // ---------- 카메라 ----------

        private void LookFrom(Pose pose, float fov, float speed)
        {
            wanted = pose;
            wantedFov = fov;
            follow = speed;
        }

        private void Shake(float power) => shake = Mathf.Max(shake, power);

        private void LateUpdate()
        {
            if (!cameraFree) return;
            float amount = 1f - Mathf.Exp(-follow * Time.deltaTime);
            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 2.5f);
            steady = Vector3.Lerp(steady ?? view.transform.position, wanted.position, amount);
            view.transform.SetPositionAndRotation(steady.Value + Random.insideUnitSphere * (shake * 0.15f), Quaternion.Slerp(view.transform.rotation, wanted.rotation, amount));
            view.fieldOfView = Mathf.Lerp(view.fieldOfView, wantedFov, amount);
        }
    }
}
