using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BoardGameRelayLobby;
using HaemulBibim.Board;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HaemulBibim.HealthWalk
{
    /// <summary>
    /// 보드의 전망대 칸과 HealthWalk 씬을 잇는다. 도착한 사람이 들어가기를 고르면 모두 함께 달리고, 순위가 정해지면 보드의 원래 차례로 돌아온다.
    /// 클라이언트는 누른 키와 그 시각만 보낸다. 서버는 같은 코스에서 그 입력을 다시 돌려 부딪힘, 잡힘, 도착, 순위를 정한다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BoardHealthWalk : NetworkBehaviour
    {
        private const string TileSuffix = "전망대";

        [SerializeField] private BoardTurnManager board;
        [SerializeField] private BoardPlayerStatus status;
        [SerializeField] private HealthWalkEntryPanel panel;
        [SerializeField] private string sceneName = "HealthWalk";
        [Tooltip("달리는 동안 멈춰 둘 보드 쪽 스크립트")]
        [SerializeField] private Behaviour[] pausedOnBoard;

        [Header("규칙")]
        [Tooltip("1등부터 받는 돈(1이 1만). 음수면 가진 만큼까지만 잃는다. 0이면 순위만 보여 준다.")]
        [SerializeField] private int[] rankRewards = { 0, 0, 0, 0 };

        [Header("제한 시간(초)")]
        [Tooltip("지나면 들어가지 않는다.")]
        [SerializeField] private float choiceSeconds = 15f;
        [Tooltip("인트로부터 모두 끝날 때까지. 넘으면 그때까지 간 거리로 순위를 정한다.")]
        [SerializeField] private float runTimeout = 110f;
        [SerializeField] private float resultTimeout = 20f;

        // ---------- 서버 ----------
        private readonly HashSet<ulong> resultDone = new();
        private ulong[] owners = Array.Empty<ulong>();
        private HealthWalkRunner[] judged = Array.Empty<HealthWalkRunner>();
        private ulong chooser;
        private bool? choice;
        private bool isRunning, isSceneReady, isSceneClosed;

        // ---------- 각 컴퓨터 ----------
        private readonly BoardCurtain curtain = new();
        private HealthWalkGame game;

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
            isRunning = false;
            panel.Hide();
            if (!curtain.IsClosed) return;

            // 도중에 접속이 끊겨도 보드 씬이 남아 있으면 되돌려 놓는다.
            Scene walk = SceneManager.GetSceneByName(sceneName);
            if (walk.isLoaded) SceneManager.UnloadSceneAsync(walk);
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
            AskRpc(actor, choiceSeconds);
            yield return WaitUntil(() => choice.HasValue, choiceSeconds + 0.5f);

            if (choice == true) yield return Walk();
            else HidePanelRpc();

            isRunning = false;
            finish();
        }

        private IEnumerator Walk()
        {
            owners = BoardPlayers().Where(board.IsPlaying).Select(player => player.ClientId).ToArray();
            resultDone.Clear();
            isSceneReady = isSceneClosed = false;
            yield return BoardMiniGames.GuideOnce("건강걷기");
            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            SceneEventProgressStatus started = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
            if (started != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"건강걷기 씬을 열지 못했습니다: {started}", this);
                ReturnRpc();
                yield break;
            }
            yield return WaitUntil(() => isSceneReady, NetworkManager.NetworkConfig.LoadSceneTimeOut + 5f);

            int seed = UnityEngine.Random.Range(1, int.MaxValue);
            var course = new HealthWalkCourse(seed);
            judged = owners.Select(_ => new HealthWalkRunner(course)).ToArray();
            BeginRpc(owners, seed);
            yield return WaitUntil(() => judged.All(runner => runner.State != RunState.Running), runTimeout);
            int[] ranks = HealthWalkRunner.Rank(judged);
            judged = Array.Empty<HealthWalkRunner>();
            RanksRpc(ranks);
            yield return WaitUntil(() => BoardPlayers().All(player => resultDone.Contains(player.ClientId)), resultTimeout);

            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (scene.isLoaded && NetworkManager.SceneManager.UnloadScene(scene) == SceneEventProgressStatus.Started)
                yield return WaitUntil(() => isSceneClosed, 30f);
            ReturnRpc();
            yield return new WaitForSecondsRealtime(0.7f);
            if (GiveRewards(ranks)) yield return new WaitForSecondsRealtime(1.4f);
        }

        private bool GiveRewards(int[] ranks)
        {
            bool gave = false;
            for (int seat = 0; seat < owners.Length; seat++)
            {
                if (ranks[seat] > rankRewards.Length) continue;
                int reward = Mathf.Max(rankRewards[ranks[seat] - 1], -Mathf.Max(0, status.GetMoney(owners[seat])));
                if (reward == 0) continue;
                status.AddMoney(owners[seat], reward);
                gave = true;
            }
            return gave;
        }

        private static IEnumerator WaitUntil(Func<bool> done, float seconds)
        {
            double limit = Time.realtimeSinceStartupAsDouble + seconds;
            while (!done() && Time.realtimeSinceStartupAsDouble < limit) yield return null;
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
        private void PressRpc(int tick, RunAction action, RpcParams rpc = default)
        {
            if (!Judge(rpc.Receive.SenderClientId, tick, out int seat)) return;
            judged[seat].Press(action);
            PressedRpc(seat, tick, action);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void AdvanceRpc(int tick, RpcParams rpc = default)
        {
            if (Judge(rpc.Receive.SenderClientId, tick, out int seat)) AdvancedRpc(seat, tick);
        }

        // 보낸 사람의 달리기를 그 시각까지 돌린다. 지난 시각으로 되돌아가는 입력은 버린다.
        private bool Judge(ulong sender, int tick, out int seat)
        {
            seat = Array.IndexOf(owners, sender);
            if (seat < 0 || seat >= judged.Length || tick < judged[seat].Tick) return false;
            while (judged[seat].State == RunState.Running && judged[seat].Tick < tick) judged[seat].Step();
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ResultShownRpc(RpcParams rpc = default) => resultDone.Add(rpc.Receive.SenderClientId);

        // ---------- 서버 → 모두 ----------

        [Rpc(SendTo.ClientsAndHost)]
        private void PressedRpc(int seat, int tick, RunAction action) { if (game != null) game.RemotePress(seat, tick, action); }

        [Rpc(SendTo.ClientsAndHost)]
        private void AdvancedRpc(int seat, int tick) { if (game != null) game.RemoteAdvance(seat, tick); }

        [Rpc(SendTo.ClientsAndHost)]
        private void RanksRpc(int[] ranks) { if (game != null) game.ShowRanks(ranks); }

        [Rpc(SendTo.ClientsAndHost)]
        private void AskRpc(ulong actor, float seconds)
        {
            if (actor == NetworkManager.LocalClientId) panel.Ask(seconds);
            else panel.ShowWaiting(NameOf(actor), seconds);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void HidePanelRpc() => panel.Hide();

        [Rpc(SendTo.ClientsAndHost)]
        private void CoverRpc() => panel.Cover();

        [Rpc(SendTo.ClientsAndHost)]
        private void BeginRpc(ulong[] clients, int seed)
        {
            if (game == null) return;
            var players = new List<HealthWalkPlayer>();
            foreach (ulong client in clients)
            {
                PlayerLook look = default;
                if (LobbyNetworkState.Instance == null || !LobbyNetworkState.Instance.TryGetLook(client, out look))
                    look = new PlayerLook { Body = (byte)players.Count };
                players.Add(new HealthWalkPlayer { Name = NameOf(client), Look = look, IsLocal = client == NetworkManager.LocalClientId });
            }
            panel.Uncover(true);
            game.Begin(players, seed);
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

            curtain.Close(gameObject.scene, gameObject, pausedOnBoard);
            SceneManager.SetActiveScene(scene);
            game = scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<HealthWalkGame>()).First(found => found != null);
            game.GoOnline();
            game.LocalPressed += (tick, action) => PressRpc(tick, action);
            game.LocalAdvanced += tick => AdvanceRpc(tick);
            game.ResultShown += () => ResultShownRpc();
        }

        private void ShowBoard()
        {
            if (!curtain.IsClosed) return;
            SceneManager.SetActiveScene(gameObject.scene);
            curtain.Open();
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
