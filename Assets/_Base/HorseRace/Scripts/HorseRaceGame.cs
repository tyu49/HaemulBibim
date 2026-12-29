using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HaemulBibim.Board;
using HorseRace.Racing;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace HorseRace
{
    /// <summary>
    /// 경마장 미니게임의 진행. 답 적기 → 답 공개 → 화면으로 줌인 → 경주 → 관람석으로 돌아와 결과 발표.
    /// 씬을 바로 실행하면 봇과 함께 혼자 해 볼 수 있고, 보드게임에서는 BoardHorseRace가 GoOnline으로 진행을 맡는다.
    /// </summary>
    public sealed class HorseRaceGame : MonoBehaviour
    {
        private static readonly string[] TestNames = { "나", "봇 하나", "봇 둘", "봇 셋" };

        [Header("혼자 테스트")]
        [Tooltip("켜면 씬을 바로 실행했을 때 내 자리와 봇을 채운다.")]
        [SerializeField] private bool fillTestPlayers = true;
        [SerializeField, Range(1, 4)] private int testPlayerCount = 4;
        [SerializeField] private Vector2 botAnswerDelay = new(2f, 6f);
        [Tooltip("결과가 나온 뒤 Space로 씬을 다시 시작한다.")]
        [SerializeField] private bool restartWithSpace = true;

        [Header("경주")]
        [SerializeField] private RaceFlowController race;
        [SerializeField] private LeaderCameraController raceCameraRig;
        [SerializeField] private Camera raceCamera;
        [Tooltip("베팅 중에는 경마장 화면 안에 그리고, 경주 중에는 전체 화면에 그린다.")]
        [SerializeField] private Canvas[] raceCanvases;

        [Header("관람석")]
        [SerializeField] private GameObject arena;
        [SerializeField] private Camera arenaCamera;
        [Tooltip("가로 16, 세로 9 비율의 Quad")]
        [SerializeField] private Renderer screen;
        [SerializeField] private HorseRaceSeat[] seats;
        [SerializeField] private float seatSpacing = 3.2f;

        [Header("입장 컷신")]
        [SerializeField] private HorseRaceIntro intro;

        [Header("UI")]
        [SerializeField] private HorseRaceBetPanel betPanel;
        [Tooltip("온라인 베팅의 남은 시간. 마지막 10초에만 보인다.")]
        [SerializeField] private TextMeshProUGUI betTimer;
        [SerializeField] private RawImage fullScreenFeed;
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private TextMeshProUGUI resultTitle;
        [SerializeField] private TextMeshProUGUI resultDetail;
        [SerializeField] private GameObject restartHint;

        [Header("연출 시간(초)")]
        [SerializeField] private float beforeReveal = 0.6f;
        [SerializeField] private float revealStagger = 0.12f;
        [SerializeField] private float afterReveal = 1.8f;
        [SerializeField] private float zoomDuration = 2.2f;
        [SerializeField] private float winnerShotDuration = 5f;
        [Tooltip("온라인에서 결과를 보여 준 뒤 보드로 돌아가기까지")]
        [SerializeField] private float resultDuration = 4.5f;

        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        private readonly List<HorseRacePlayer> players = new();
        private RenderTexture feed;
        private Pose arenaView;
        private bool isBetting;
        private bool canRestart;
        private bool isOnline;
        private bool hasOfficialResult;
        private float betSeconds;
        private HorseRaceBet officialWinner;

        /// <summary>경주가 끝나고 결과가 정해지면 한 번 알린다.</summary>
        public event Action<HorseRaceResult> Finished;
        /// <summary>온라인에서 내 답을 냈다. 확정은 방장이 한다.</summary>
        public event Action<HorseRaceBet> LocalBetSubmitted;
        /// <summary>온라인에서 결과 화면까지 다 보여 줬다.</summary>
        public event Action ResultShown;

        private void Awake()
        {
            race.KeyboardControl = false;
            race.Finished += OnRaceFinished;
            betPanel.Submitted += OnLocalSubmitted;

            feed = new RenderTexture(1920, 1080, 24) { name = "경마장 화면", antiAliasing = 1 };
            fullScreenFeed.texture = feed;
            var block = new MaterialPropertyBlock();
            block.SetTexture(BaseMap, feed);
            screen.SetPropertyBlock(block);

            arenaView = new Pose(arenaCamera.transform.position, arenaCamera.transform.rotation);
            resultPanel.SetActive(false);
            betPanel.Close();
            betTimer.text = string.Empty;
            ShowArena();
            SetFeedAlpha(0f);
        }

        private void Start()
        {
            if (fillTestPlayers && players.Count == 0) BeginBetting(CreateTestPlayers());
        }

        private void OnDestroy()
        {
            race.Finished -= OnRaceFinished;
            betPanel.Submitted -= OnLocalSubmitted;
            if (raceCamera != null) raceCamera.targetTexture = null;
            feed.Release();
            Destroy(feed);
        }

        // ---------- 온라인 (BoardHorseRace가 부른다) ----------

        /// <summary>답 확정과 결과를 방장에게 맡긴다. 씬이 열리자마자, Start 전에 부른다.</summary>
        public void GoOnline()
        {
            isOnline = true;
            fillTestPlayers = false;
            restartWithSpace = false;
        }

        public void ShowSubmitted(int seat) => seats[seat].ShowSubmitted();

        /// <summary>모두의 답이 정해졌다. 시드가 같으면 모두 같은 경주를 본다. 못 낸 사람은 None이다.</summary>
        public void StartRace(IReadOnlyList<HorseRaceBet> bets, int seed)
        {
            for (int i = 0; i < players.Count; i++) players[i].Bet = bets[i];
            isBetting = false;
            StartCoroutine(RevealAndRace(seed));
        }

        /// <summary>방장이 정한 우승자와 돈. 혹시 이 컴퓨터의 경주가 다르게 끝났어도 이 결과를 보여 준다.</summary>
        public void SetOfficialResult(HorseRaceBet winner, IReadOnlyList<int> rewards)
        {
            officialWinner = winner;
            for (int i = 0; i < players.Count; i++) players[i].Reward = rewards[i];
            hasOfficialResult = true;
        }

        /// <summary>자리를 채우고 입장 컷신을 보여 준 뒤 베팅을 시작한다. 자리 번호는 넘긴 순서다. 제한 시간이 0이면 끝없이 기다린다.</summary>
        public void BeginBetting(IReadOnlyList<HorseRacePlayer> newPlayers, float betTimeLimit = 0f)
        {
            if (newPlayers.Count == 0 || newPlayers.Count > seats.Length)
                throw new ArgumentException($"1~{seats.Length}명만 앉을 수 있습니다.", nameof(newPlayers));

            betSeconds = betTimeLimit;
            players.Clear();
            players.AddRange(newPlayers);
            for (int i = 0; i < seats.Length; i++)
            {
                seats[i].gameObject.SetActive(i < players.Count);
                if (i >= players.Count) continue;

                Vector3 position = seats[i].transform.localPosition;
                position.x = (i - (players.Count - 1) * 0.5f) * seatSpacing;
                seats[i].transform.localPosition = position;
                players[i].Bet = HorseRaceBet.None;
                seats[i].Sit(players[i]);
            }

            StartCoroutine(PlayIntro());
        }

        private IEnumerator PlayIntro()
        {
            yield return intro.Play(arenaCamera, arena.transform, seats[0].transform);
            isBetting = true;
            if (players.Any(player => player.IsLocal))
            {
                betPanel.Open();
                if (betSeconds > 0f) StartCoroutine(CountDownBet());
            }
            if (!isOnline)
                for (int i = 1; i < players.Count; i++) StartCoroutine(AnswerAsBot(i));
        }

        private IEnumerator CountDownBet()
        {
            bool submitted = false;
            LocalBetSubmitted += OnSubmitted;
            for (float left = betSeconds; left > 0f && isBetting && !submitted; left -= Time.deltaTime)
            {
                betTimer.text = left <= 10f ? Mathf.CeilToInt(left).ToString() : string.Empty;
                yield return null;
            }
            LocalBetSubmitted -= OnSubmitted;
            betTimer.text = string.Empty;
            if (submitted || !isBetting) yield break;

            // 못 낸 사람은 기권이다.
            betPanel.Close();
            LocalBetSubmitted?.Invoke(HorseRaceBet.None);

            void OnSubmitted(HorseRaceBet _) => submitted = true;
        }

        /// <summary>한 자리의 답을 확정한다. 모두 내면 경주로 넘어간다. 이미 냈거나 후보가 아니면 false</summary>
        public bool SubmitBet(int seat, HorseRaceBet bet)
        {
            if (!isBetting || seat < 0 || seat >= players.Count || players[seat].Bet != HorseRaceBet.None) return false;
            if (bet == HorseRaceBet.None || !Enum.IsDefined(typeof(HorseRaceBet), bet)) return false;

            players[seat].Bet = bet;
            seats[seat].ShowSubmitted();
            if (players.All(player => player.Bet != HorseRaceBet.None))
            {
                isBetting = false;
                StartCoroutine(RevealAndRace(Random.Range(1, int.MaxValue)));
            }
            return true;
        }

        private void OnLocalSubmitted(HorseRaceBet bet)
        {
            if (isOnline) LocalBetSubmitted?.Invoke(bet);
            else SubmitBet(players.FindIndex(player => player.IsLocal), bet);
        }

        private IEnumerator RevealAndRace(int seed)
        {
            yield return new WaitForSeconds(beforeReveal);
            betPanel.Close();
            for (int i = 0; i < players.Count; i++) seats[i].Reveal(players[i].Bet, i * revealStagger);
            yield return new WaitForSeconds(afterReveal);

            yield return Zoom(0f, 1f, Ease.InOutCubic).ToYieldInstruction();
            ShowRace();
            SetFeedAlpha(0f);
            race.TryStartRace(seed);
        }

        private void OnRaceFinished(HorseRaceBet winner) => StartCoroutine(ShowResult(new HorseRaceResult(winner, players)));

        private IEnumerator ShowResult(HorseRaceResult result)
        {
            Finished?.Invoke(result);
            yield return new WaitForSeconds(winnerShotDuration);
            if (isOnline)
            {
                while (!hasOfficialResult) yield return null;
                result = new HorseRaceResult(officialWinner, players);
            }
            race.ReleaseClock();

            SetFeedAlpha(1f);
            ShowArena();
            for (int i = 0; i < players.Count; i++) seats[i].ShowResult(result.IsCorrect(players[i]), players[i].Reward);
            yield return Zoom(1f, 0f, Ease.InOutCubic).ToYieldInstruction();

            string[] winners = players.Where(result.IsCorrect).Select(player => player.Name).ToArray();
            resultTitle.text = result.Winner == HorseRaceBet.None ? "우승자 없음" : $"우승: {HorseRaceBets.GetLabel(result.Winner)}";
            resultDetail.text = winners.Length == 0 ? "아무도 못 맞혔어요!" : $"적중: {string.Join(", ", winners)}";
            int myReward = players.Where(player => player.IsLocal).Sum(player => player.Reward);
            if (myReward != 0) resultDetail.text += myReward > 0 ? $"   <color=#8CFF80>내 돈 +{myReward}만</color>" : $"   <color=#FF9E8C>내 돈 {myReward}만</color>";
            restartHint.SetActive(restartWithSpace);
            resultPanel.SetActive(true);
            Tween.Scale(resultPanel.transform, 0.6f, 1f, 0.35f, Ease.OutBack);
            canRestart = restartWithSpace;

            yield return new WaitForSeconds(resultDuration);
            ResultShown?.Invoke();
        }

        private void Update()
        {
            if (!canRestart || Keyboard.current?.spaceKey.wasPressedThisFrame != true) return;
            canRestart = false;
            SceneManager.LoadScene(gameObject.scene.path);
        }

        private void ShowArena()
        {
            arena.SetActive(true);
            arenaCamera.enabled = true;
            raceCamera.targetTexture = feed;
            raceCameraRig.ManualControl = false;
            foreach (Canvas canvas in raceCanvases)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = raceCamera;
                canvas.planeDistance = raceCamera.nearClipPlane + 0.05f;
            }
        }

        private void ShowRace()
        {
            foreach (Canvas canvas in raceCanvases) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            raceCamera.targetTexture = null;
            raceCameraRig.ManualControl = true;
            arenaCamera.enabled = false;
            arena.SetActive(false);
        }

        // 1이면 화면이 시야를 꽉 채운다. 끝부분에서 같은 영상을 전체 화면에 겹쳐 카메라를 바꾸는 순간을 숨긴다.
        private Tween Zoom(float from, float to, Ease ease) => Tween.Custom(this, from, to, zoomDuration, (game, amount) =>
        {
            Pose close = game.GetScreenView();
            game.arenaCamera.transform.SetPositionAndRotation(
                Vector3.Lerp(game.arenaView.position, close.position, amount),
                Quaternion.Slerp(game.arenaView.rotation, close.rotation, amount));
            game.SetFeedAlpha(Mathf.InverseLerp(0.96f, 1f, amount));
        }, ease);

        private Pose GetScreenView()
        {
            Transform target = screen.transform;
            Vector2 size = target.lossyScale;
            float halfHeight = Mathf.Min(size.y, size.x / arenaCamera.aspect) * 0.5f;
            float distance = halfHeight / Mathf.Tan(arenaCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return new Pose(target.position - target.forward * distance, target.rotation);
        }

        private void SetFeedAlpha(float alpha)
        {
            fullScreenFeed.color = new Color(1f, 1f, 1f, alpha);
            fullScreenFeed.enabled = alpha > 0f;
        }

        private List<HorseRacePlayer> CreateTestPlayers()
        {
            var result = new List<HorseRacePlayer>();
            for (int i = 0; i < testPlayerCount; i++)
            {
                result.Add(new HorseRacePlayer
                {
                    Name = TestNames[i],
                    IsLocal = i == 0,
                    Look = i == 0 ? PlayerLook.LoadMine() : new PlayerLook { Body = (byte)i, Accessory = (byte)(i + 1) }
                });
            }
            return result;
        }

        private IEnumerator AnswerAsBot(int seat)
        {
            yield return new WaitForSeconds(Random.Range(botAnswerDelay.x, botAnswerDelay.y));
            SubmitBet(seat, (HorseRaceBet)Random.Range((int)HorseRaceBet.Horse1, (int)HorseRaceBet.Sans + 1));
        }
    }
}
