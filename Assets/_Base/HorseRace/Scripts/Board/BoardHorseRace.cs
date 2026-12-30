using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BoardGameRelayLobby;
using HaemulBibim.Board;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HorseRace
{
    /// <summary>
    /// 보드의 경마장 칸과 HorseRace 씬을 잇는다. 도착한 사람이 들어가기를 고르면 모두 함께 경마장으로 가서 베팅하고,
    /// 결과대로 돈을 주고받은 뒤 보드의 원래 차례로 돌아온다.
    /// 입장, 베팅 확정, 경주 시드, 우승자, 돈은 전부 서버가 정한다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BoardHorseRace : NetworkBehaviour
    {
        private const string TileSuffix = "경마장";

        [SerializeField] private BoardTurnManager board;
        [SerializeField] private BoardPlayerStatus status;
        [SerializeField] private HorseRaceEntryPanel panel;
        [SerializeField] private string sceneName = "HorseRace";
        [Tooltip("경마장에 있는 동안 멈춰 둘 보드 쪽 스크립트")]
        [SerializeField] private Behaviour[] pausedOnBoard;

        [Header("규칙 (돈은 1이 1만)")]
        [Tooltip("켜면 모두 함께 베팅한다. 끄면 칸을 밟은 사람만 베팅하고 나머지는 구경한다.")]
        [SerializeField] private bool everyoneBets = true;
        [SerializeField, Min(0)] private int correctReward = 10;
        [Tooltip("가진 돈이 모자라면 가진 만큼만 잃는다.")]
        [SerializeField, Min(0)] private int wrongPenalty = 10;

        [Header("제한 시간(초)")]
        [Tooltip("지나면 들어가지 않는다.")]
        [SerializeField] private float choiceSeconds = 15f;
        [Tooltip("지나면 기권이고, 못 맞힌 것으로 친다.")]
        [SerializeField] private float betSeconds = 60f;
        [Tooltip("불러오기와 컷신이 느린 컴퓨터를 기다려 주는 여유")]
        [SerializeField] private float loadingGrace = 20f;
        [SerializeField] private float raceTimeout = 360f;
        [SerializeField] private float resultTimeout = 60f;

        // ---------- 서버 ----------
        private readonly Dictionary<ulong, HorseRaceBet> bets = new();
        private readonly HashSet<ulong> shownResult = new();
        private ulong[] bettors = Array.Empty<ulong>();
        private ulong chooser;
        private bool? choice;
        private bool isBetting, isRunning, isSceneReady, isSceneClosed;

        // ---------- 각 컴퓨터 ----------
        private readonly List<Behaviour> hiddenBehaviours = new();
        private readonly List<Renderer> hiddenRenderers = new();
        private readonly List<Collider> hiddenColliders = new();
        private readonly List<AudioSource> mutedSources = new();
        private HorseRaceGame game;
        private ulong[] seatOwners;
        private HorseRaceBet? localWinner;
        private bool isAway;

        public override void OnNetworkSpawn()
        {
            panel.Chosen += OnChosen;
            SceneManager.sceneLoaded += OnSceneLoaded;
            if (!IsServer) return;
            board.LandingHandlers.Add(OnLanded);
            NetworkManager.SceneManager.OnLoadEventCompleted += OnLoadCompleted;
            NetworkManager.SceneManager.OnUnloadEventCompleted += OnUnloadCompleted;
        }

        public override void OnNetworkDespawn()
        {
            panel.Chosen -= OnChosen;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            board.LandingHandlers.Remove(OnLanded);
            if (NetworkManager.SceneManager != null)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted -= OnLoadCompleted;
                NetworkManager.SceneManager.OnUnloadEventCompleted -= OnUnloadCompleted;
            }

            StopAllCoroutines();
            isRunning = isBetting = false;
            panel.Hide();
            if (!isAway) return;

            // 경주 중에 접속이 끊겨도 보드 씬이 남아 있으면 되돌려 놓는다.
            Scene race = SceneManager.GetSceneByName(sceneName);
            if (race.isLoaded) SceneManager.UnloadSceneAsync(race);
            ShowBoard();
            panel.Uncover(true);
        }

        // ---------- 서버: 전체 진행 ----------

        private bool OnLanded(ulong actor, BoardPathNode tile, Action finish)
        {
            if (isRunning || !tile.name.EndsWith(TileSuffix, StringComparison.Ordinal)) return false;
            StartCoroutine(Run(actor, finish));
            return true;
        }

        private IEnumerator Run(ulong actor, Action finish)
        {
            isRunning = true;
            // 이 칸을 맡았다고 답한 다음에 보드의 단계가 바뀐다.
            yield return null;

            chooser = actor;
            choice = null;
            AskRpc(actor, correctReward, wrongPenalty, choiceSeconds);
            yield return WaitUntil(() => choice.HasValue, choiceSeconds + 0.5f);

            if (choice == true) yield return Race(actor);
            else HidePanelRpc();

            isRunning = false;
            finish();
        }

        private IEnumerator Race(ulong actor)
        {
            bettors = BoardPlayers()
                .Where(player => everyoneBets ? board.IsPlaying(player) : player.ClientId == actor)
                .Select(player => player.ClientId)
                .ToArray();
            bets.Clear();
            shownResult.Clear();
            localWinner = null;

            isSceneReady = isSceneClosed = false;
            yield return BoardMiniGames.GuideOnce("경마장");
            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            SceneEventProgressStatus started = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
            if (started != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"경마장 씬을 열지 못했습니다: {started}", this);
                ReturnRpc();
                yield break;
            }
            yield return WaitUntil(() => isSceneReady, NetworkManager.NetworkConfig.LoadSceneTimeOut + 5f);

            isBetting = true;
            BeginRpc(bettors, betSeconds);
            yield return WaitUntil(() => bettors.All(bets.ContainsKey), betSeconds + loadingGrace);
            isBetting = false;

            StartRaceRpc(bettors.Select(BetOf).Select(bet => (byte)bet).ToArray(), UnityEngine.Random.Range(1, int.MaxValue));
            yield return WaitUntil(() => localWinner.HasValue, raceTimeout);

            HorseRaceBet winner = localWinner ?? HorseRaceBet.None;
            int[] rewards = bettors.Select(id => RewardFor(id, winner)).ToArray();
            ResultRpc((byte)winner, rewards);
            yield return WaitUntil(() => BoardPlayers().All(player => shownResult.Contains(player.ClientId)), resultTimeout);

            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (scene.isLoaded && NetworkManager.SceneManager.UnloadScene(scene) == SceneEventProgressStatus.Started)
                yield return WaitUntil(() => isSceneClosed, 30f);
            ReturnRpc();

            // 보드로 돌아온 뒤에 바꿔야 모서리의 돈이 올라가고 내려가는 모습이 보인다.
            yield return new WaitForSecondsRealtime(0.7f);
            for (int i = 0; i < bettors.Length; i++)
                if (rewards[i] != 0) status.AddMoney(bettors[i], rewards[i]);
            yield return new WaitForSecondsRealtime(1.4f);
        }

        /// <summary>경주 중에는 게임 시간이 60프레임에 묶이므로 실제 시간으로 잰다.</summary>
        private static IEnumerator WaitUntil(Func<bool> done, float seconds)
        {
            double limit = Time.realtimeSinceStartupAsDouble + seconds;
            while (!done() && Time.realtimeSinceStartupAsDouble < limit) yield return null;
        }

        private HorseRaceBet BetOf(ulong clientId) => bets.TryGetValue(clientId, out HorseRaceBet bet) ? bet : HorseRaceBet.None;

        private int RewardFor(ulong clientId, HorseRaceBet winner)
        {
            // 우승자가 없으면 아무도 맞힐 수 없으므로 돈을 건드리지 않는다.
            if (winner == HorseRaceBet.None) return 0;
            if (BetOf(clientId) == winner) return correctReward;
            return -Mathf.Min(wrongPenalty, Mathf.Max(0, status.GetMoney(clientId)));
        }

        private void OnLoadCompleted(string loaded, LoadSceneMode _, List<ulong> __, List<ulong> ___) => isSceneReady |= loaded == sceneName;
        private void OnUnloadCompleted(string unloaded, LoadSceneMode _, List<ulong> __, List<ulong> ___) => isSceneClosed |= unloaded == sceneName;

        // ---------- 클라이언트 → 서버 (방장도 같은 경로) ----------

        private void OnChosen(bool enter) => ChooseRpc(enter);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ChooseRpc(bool enter, RpcParams rpc = default)
        {
            if (isRunning && !choice.HasValue && rpc.Receive.SenderClientId == chooser) choice = enter;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void BetRpc(byte value, RpcParams rpc = default)
        {
            var bet = (HorseRaceBet)value;
            int seat = Array.IndexOf(bettors, rpc.Receive.SenderClientId);
            if (!isBetting || seat < 0 || !Enum.IsDefined(typeof(HorseRaceBet), bet)) return;
            // None은 시간이 다 돼 기권한 것이다. 무엇을 적었는지는 모두 낼 때까지 알리지 않는다.
            if (bets.TryAdd(rpc.Receive.SenderClientId, bet) && bet != HorseRaceBet.None) SubmittedRpc(seat);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ResultShownRpc(RpcParams rpc = default) => shownResult.Add(rpc.Receive.SenderClientId);

        // ---------- 서버 → 전원 ----------

        [Rpc(SendTo.ClientsAndHost)]
        private void AskRpc(ulong actor, int reward, int penalty, float seconds)
        {
            if (actor == NetworkManager.LocalClientId) panel.Ask(reward, penalty, seconds);
            else panel.ShowWaiting(NameOf(actor), seconds);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void HidePanelRpc() => panel.Hide();

        [Rpc(SendTo.ClientsAndHost)]
        private void CoverRpc() => panel.Cover();

        [Rpc(SendTo.ClientsAndHost)]
        private void BeginRpc(ulong[] owners, float seconds)
        {
            seatOwners = owners;
            if (game == null) return;

            var players = new List<HorseRacePlayer>();
            foreach (ulong owner in owners)
            {
                PlayerLook look = default;
                if (LobbyNetworkState.Instance == null || !LobbyNetworkState.Instance.TryGetLook(owner, out look))
                    look = new PlayerLook { Body = (byte)players.Count };
                players.Add(new HorseRacePlayer { Name = NameOf(owner), Look = look, IsLocal = owner == NetworkManager.LocalClientId });
            }

            panel.Uncover(true);
            game.BeginBetting(players, seconds);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SubmittedRpc(int seat)
        {
            if (game != null) game.ShowSubmitted(seat);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void StartRaceRpc(byte[] values, int seed)
        {
            if (game != null) game.StartRace(values.Select(value => (HorseRaceBet)value).ToArray(), seed);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ResultRpc(byte winner, int[] rewards)
        {
            if (game != null) game.SetOfficialResult((HorseRaceBet)winner, rewards);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ReturnRpc()
        {
            game = null;
            ShowBoard();
            panel.Uncover(false);
        }

        // ---------- 각 컴퓨터: 씬 바꾸기 ----------

        // Start보다 먼저 불리므로 혼자 테스트용 봇이 채워지기 전에 온라인으로 바꿀 수 있다.
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != sceneName || mode != LoadSceneMode.Additive) return;

            HideBoard();
            SceneManager.SetActiveScene(scene);
            game = scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<HorseRaceGame>()).First(found => found != null);
            game.GoOnline();
            game.LocalBetSubmitted += bet => BetRpc((byte)bet);
            game.Finished += OnLocalRaceFinished;
            game.ResultShown += () => ResultShownRpc();
        }

        private void OnLocalRaceFinished(HorseRaceResult result) => localWinner = result.Winner;

        /// <summary>보드의 네트워크 오브젝트는 살아 있어야 하므로 오브젝트를 끄지 않고 보이고 들리는 것만 끈다.</summary>
        private void HideBoard()
        {
            if (isAway) return;
            isAway = true;
            foreach (Behaviour behaviour in pausedOnBoard) Hide(behaviour);
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                if (root == gameObject) continue;
                foreach (Behaviour behaviour in root.GetComponentsInChildren<Behaviour>())
                    if (behaviour is Camera or Light or AudioListener or EventSystem or Canvas or Volume or Terrain) Hide(behaviour);
                foreach (Renderer found in root.GetComponentsInChildren<Renderer>())
                {
                    if (!found.enabled) continue;
                    found.enabled = false;
                    hiddenRenderers.Add(found);
                }
                foreach (Collider found in root.GetComponentsInChildren<Collider>())
                {
                    if (!found.enabled) continue;
                    found.enabled = false;
                    hiddenColliders.Add(found);
                }
                foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>())
                {
                    if (source.mute) continue;
                    source.mute = true;
                    mutedSources.Add(source);
                }
            }
        }

        private void Hide(Behaviour behaviour)
        {
            if (behaviour == null || !behaviour.enabled) return;
            behaviour.enabled = false;
            hiddenBehaviours.Add(behaviour);
        }

        private void ShowBoard()
        {
            if (!isAway) return;
            isAway = false;
            SceneManager.SetActiveScene(gameObject.scene);
            foreach (Behaviour behaviour in hiddenBehaviours) if (behaviour != null) behaviour.enabled = true;
            foreach (Renderer found in hiddenRenderers) if (found != null) found.enabled = true;
            foreach (Collider found in hiddenColliders) if (found != null) found.enabled = true;
            foreach (AudioSource source in mutedSources) if (source != null) source.mute = false;
            hiddenBehaviours.Clear();
            hiddenRenderers.Clear();
            hiddenColliders.Clear();
            mutedSources.Clear();
        }

        private IEnumerable<BoardTurnPlayer> BoardPlayers()
        {
            foreach (BoardTurnPlayer player in board.Players) yield return player;
        }

        private string NameOf(ulong clientId)
        {
            foreach (BoardTurnPlayer player in board.Players)
                if (player.ClientId == clientId) return player.Name.ToString();
            return "플레이어";
        }
    }
}
