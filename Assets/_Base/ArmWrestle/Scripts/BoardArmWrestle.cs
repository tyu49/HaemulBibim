using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BoardGameRelayLobby;
using HaemulBibim.Board;
using HaemulBibim.HealthWalk;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HaemulBibim.ArmWrestle
{
    /// <summary>
    /// 보드의 칸과 ArmWrestle 씬을 잇는다. 도착한 사람이 들어가기를 고르면 무작위 상대와 겨루고, 나머지는 링 뒤에서 구경한다.
    /// 클라이언트는 누른 버튼만 보낸다. 힘, 타이밍, 승패는 모두 서버가 정한다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BoardArmWrestle : NetworkBehaviour, IArmStage
    {
        private const double EmoteInterval = 0.4;

        [SerializeField] private BoardTurnManager board;
        [SerializeField] private BoardPlayerStatus status;
        [SerializeField] private HealthWalkEntryPanel panel;
        [SerializeField] private string sceneName = "ArmWrestle";
        [Tooltip("이름이 이 말로 끝나는 칸에서 시작한다.")]
        [SerializeField] private string tileSuffix = "감옥";
        [Tooltip("팔씨름하는 동안 멈춰 둘 보드 쪽 스크립트")]
        [SerializeField] private Behaviour[] pausedOnBoard;

        [Header("규칙")]
        [Tooltip("이긴 사람과 진 사람이 받는 돈(1이 1만). 음수면 가진 만큼까지만 잃는다. 0이면 승패만 보여 준다.")]
        [SerializeField] private int winnerReward;
        [SerializeField] private int loserReward;

        [Header("제한 시간(초)")]
        [Tooltip("지나면 들어가지 않는다.")]
        [SerializeField] private float choiceSeconds = 15f;
        [Tooltip("인트로가 느린 컴퓨터를 기다려 주는 시간")]
        [SerializeField] private float introTimeout = 25f;
        [SerializeField] private float resultTimeout = 20f;

        // ---------- 서버 ----------
        private readonly HashSet<ulong> introDone = new();
        private readonly HashSet<ulong> resultDone = new();
        private readonly Dictionary<ulong, double> nextEmote = new();
        // 앞의 둘이 선수, 나머지는 관중
        private ulong[] people = Array.Empty<ulong>();
        private ArmWrestleMatch match;
        private ulong chooser;
        private bool? choice;
        private bool isRunning, isSceneReady, isSceneClosed;

        // ---------- 각 컴퓨터 ----------
        private readonly BoardCurtain curtain = new();
        private ArmWrestleGame game;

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
            match = null;
            panel.Hide();
            if (!curtain.IsClosed) return;

            // 도중에 접속이 끊겨도 보드 씬이 남아 있으면 되돌려 놓는다.
            Scene ring = SceneManager.GetSceneByName(sceneName);
            if (ring.isLoaded) SceneManager.UnloadSceneAsync(ring);
            ShowBoard();
            panel.Uncover(true);
        }

        // ---------- 서버: 전체 진행 ----------

        private bool OnLanded(ulong actor, BoardPathNode tile, Action finish)
        {
            if (isRunning || !tile.name.EndsWith(tileSuffix, StringComparison.Ordinal)) return false;
            // 겨룰 상대가 없으면 그냥 지나간다.
            if (!BoardPlayers().Any(player => player.ClientId != actor && board.IsPlaying(player))) return false;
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

            if (choice == true) yield return Duel(actor);
            else HidePanelRpc();

            isRunning = false;
            finish();
        }

        private IEnumerator Duel(ulong actor)
        {
            ulong[] rivals = BoardPlayers().Where(player => player.ClientId != actor && board.IsPlaying(player)).Select(player => player.ClientId).ToArray();
            if (rivals.Length == 0)
            {
                HidePanelRpc();
                yield break;
            }
            ulong rival = rivals[UnityEngine.Random.Range(0, rivals.Length)];
            people = new[] { actor, rival }.Concat(BoardPlayers().Select(player => player.ClientId).Where(id => id != actor && id != rival)).ToArray();
            introDone.Clear();
            resultDone.Clear();
            nextEmote.Clear();

            isSceneReady = isSceneClosed = false;
            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            SceneEventProgressStatus started = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
            if (started != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"팔씨름 씬을 열지 못했습니다: {started}", this);
                ReturnRpc();
                yield break;
            }
            yield return WaitUntil(() => isSceneReady, NetworkManager.NetworkConfig.LoadSceneTimeOut + 5f);

            int seed = UnityEngine.Random.Range(1, int.MaxValue);
            BeginRpc(people, seed);
            yield return WaitUntil(() => HasEveryone(introDone), introTimeout);
            match = new ArmWrestleMatch(this, seed);
            yield return match.Run();
            int winner = match.Winner;
            match = null;
            yield return WaitUntil(() => HasEveryone(resultDone), resultTimeout);

            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (scene.isLoaded && NetworkManager.SceneManager.UnloadScene(scene) == SceneEventProgressStatus.Started)
                yield return WaitUntil(() => isSceneClosed, 30f);
            ReturnRpc();
            yield return new WaitForSecondsRealtime(0.7f);
            bool gave = Give(people[winner], winnerReward);
            gave |= Give(people[1 - winner], loserReward);
            if (gave) yield return new WaitForSecondsRealtime(1.4f);
        }

        private bool Give(ulong clientId, int amount)
        {
            amount = Mathf.Max(amount, -Mathf.Max(0, status.GetMoney(clientId)));
            if (amount == 0) return false;
            status.AddMoney(clientId, amount);
            return true;
        }

        private static IEnumerator WaitUntil(Func<bool> done, float seconds)
        {
            double limit = Time.realtimeSinceStartupAsDouble + seconds;
            while (!done() && Time.realtimeSinceStartupAsDouble < limit) yield return null;
        }

        private bool HasEveryone(HashSet<ulong> reported) => BoardPlayers().All(player => reported.Contains(player.ClientId));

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
        private void ClickRpc(RpcParams rpc = default) => match?.Click(SeatOf(rpc));

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void OpenRpc(int opening, RpcParams rpc = default) => match?.Open(SeatOf(rpc), opening);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void StrikeRpc(float seconds, RpcParams rpc = default) => match?.Strike(SeatOf(rpc), seconds);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestEmoteRpc(byte emote, RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            int seat = SeatOf(rpc);
            if (!isRunning || game == null || seat < 2 || emote != BoardEmotes.Stop && emote >= game.EmoteCount) return;
            double now = NetworkManager.ServerTime.Time;
            if (nextEmote.TryGetValue(sender, out double allowed) && now < allowed) return;
            nextEmote[sender] = now + EmoteInterval;
            PlayEmoteRpc(seat, emote);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void IntroDoneRpc(RpcParams rpc = default) => introDone.Add(rpc.Receive.SenderClientId);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ResultShownRpc(RpcParams rpc = default) => resultDone.Add(rpc.Receive.SenderClientId);

        private int SeatOf(RpcParams rpc) => Array.IndexOf(people, rpc.Receive.SenderClientId);

        // ---------- 서버: 진행을 모두에게 전하기 ----------

        void IArmStage.Ready(int set) => ReadyRpc(set);
        void IArmStage.Count(int number) => CountRpc(number);
        void IArmStage.Go() => GoRpc();
        void IArmStage.SetLean(float lean, float secondsLeft) => LeanRpc(lean, secondsLeft);
        void IArmStage.Strike(int seat, TimingGrade grade) => StrikeShownRpc(seat, grade);
        void IArmStage.Pin(int winner, int winsLeft, int winsRight) => PinRpc(winner, winsLeft, winsRight);
        void IArmStage.Finish(int winner) => FinishRpc(winner);

        [Rpc(SendTo.ClientsAndHost)]
        private void ReadyRpc(int set) { if (game != null) game.Ready(set); }

        [Rpc(SendTo.ClientsAndHost)]
        private void CountRpc(int number) { if (game != null) game.Count(number); }

        [Rpc(SendTo.ClientsAndHost)]
        private void GoRpc() { if (game != null) game.Go(); }

        // 자주 보내는 값이라 하나쯤 빠져도 다음 것이 메운다.
        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Unreliable)]
        private void LeanRpc(float lean, float secondsLeft) { if (game != null) game.SetLean(lean, secondsLeft); }

        [Rpc(SendTo.ClientsAndHost)]
        private void StrikeShownRpc(int seat, TimingGrade grade) { if (game != null) game.Strike(seat, grade); }

        [Rpc(SendTo.ClientsAndHost)]
        private void PinRpc(int winner, int winsLeft, int winsRight) { if (game != null) game.Pin(winner, winsLeft, winsRight); }

        [Rpc(SendTo.ClientsAndHost)]
        private void FinishRpc(int winner) { if (game != null) game.Finish(winner); }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlayEmoteRpc(int seat, byte emote) { if (game != null) game.PlayEmote(seat, emote); }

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
            var players = new List<ArmWrestlePlayer>();
            foreach (ulong client in clients)
            {
                PlayerLook look = default;
                if (LobbyNetworkState.Instance == null || !LobbyNetworkState.Instance.TryGetLook(client, out look))
                    look = new PlayerLook { Body = (byte)players.Count };
                players.Add(new ArmWrestlePlayer { Name = NameOf(client), Look = look, IsLocal = client == NetworkManager.LocalClientId });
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
            game = scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<ArmWrestleGame>()).First(found => found != null);
            game.GoOnline();
            game.Clicked += () => ClickRpc();
            game.Opened += opening => OpenRpc(opening);
            game.Struck += seconds => StrikeRpc(seconds);
            game.EmoteRequested += emote => RequestEmoteRpc(emote);
            game.IntroFinished += () => IntroDoneRpc();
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
