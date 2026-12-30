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
    /// 라운드 룰렛과 ArmWrestle 씬을 잇는다. 룰렛에서는 토너먼트로, StartDuel로 부르면 둘이서 한 경기만 한다.
    /// 클라이언트는 누른 버튼만 보낸다. 힘, 타이밍, 승패는 모두 서버가 정한다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BoardArmWrestle : NetworkBehaviour, IArmStage, IBoardMiniGame
    {
        private const double EmoteInterval = 0.4;

        [SerializeField] private BoardTurnManager board;
        [SerializeField] private HealthWalkEntryPanel panel;
        [SerializeField] private string sceneName = "ArmWrestle";
        [Tooltip("팔씨름하는 동안 멈춰 둘 보드 쪽 스크립트")]
        [SerializeField] private Behaviour[] pausedOnBoard;

        [Header("제한 시간(초)")]
        [Tooltip("인트로가 느린 컴퓨터를 기다려 주는 시간")]
        [SerializeField] private float introTimeout = 25f;
        [SerializeField] private float resultTimeout = 20f;

        // ---------- 서버 ----------
        private readonly HashSet<ulong> introDone = new();
        private readonly HashSet<ulong> resultDone = new();
        private readonly Dictionary<ulong, double> nextEmote = new();
        // 앞쪽이 참가자, 나머지는 끝까지 관중. 순서가 곧 참가자 번호다.
        private ulong[] people = Array.Empty<ulong>();
        private ArmTournament tournament;
        private bool isRunning, isSceneReady, isSceneClosed;

        // ---------- 각 컴퓨터 ----------
        private readonly BoardCurtain curtain = new();
        private ArmWrestleGame game;

        public override void OnNetworkSpawn()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            if (!IsServer) return;
            NetworkManager.SceneManager.OnLoadEventCompleted += OnLoadCompleted;
            NetworkManager.SceneManager.OnUnloadEventCompleted += OnUnloadCompleted;
        }

        public override void OnNetworkDespawn()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (NetworkManager.SceneManager != null)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted -= OnLoadCompleted;
                NetworkManager.SceneManager.OnUnloadEventCompleted -= OnUnloadCompleted;
            }

            StopAllCoroutines();
            isRunning = false;
            tournament = null;
            panel.Hide();
            if (!curtain.IsClosed) return;

            // 도중에 접속이 끊겨도 보드 씬이 남아 있으면 되돌려 놓는다.
            Scene ring = SceneManager.GetSceneByName(sceneName);
            if (ring.isLoaded) SceneManager.UnloadSceneAsync(ring);
            ShowBoard();
            panel.Uncover(true);
        }

        // ---------- 서버: 전체 진행 ----------

        public bool CanPlay(int playerCount) => playerCount >= 2;

        public IEnumerator Play(Action<ulong[], int[]> finished)
        {
            if (isRunning) yield break;
            // 대진은 무작위다.
            ulong[] contestants = BoardPlayers().Where(board.IsPlaying).Select(player => player.ClientId).OrderBy(_ => UnityEngine.Random.value).ToArray();
            int[] ranks = null;
            yield return Compete(contestants, result => ranks = result);
            if (ranks != null) finished(contestants, ranks);
        }

        /// <summary>
        /// 정해진 두 사람이 겨룬다. 서버에서만 부른다. 보드로 돌아온 뒤 이긴 사람의 clientId를, 열지 못했으면 ulong.MaxValue를 넘긴다.
        /// 이미 겨루고 있으면 false를 돌려주고 아무것도 하지 않는다.
        /// </summary>
        public bool StartDuel(ulong challenger, ulong rival, Action<ulong> finished)
        {
            if (!IsSpawned || !IsServer || isRunning) return false;
            StartCoroutine(RunDuel(challenger, rival, finished));
            return true;
        }

        private IEnumerator RunDuel(ulong challenger, ulong rival, Action<ulong> finished)
        {
            int[] ranks = null;
            yield return Compete(new[] { challenger, rival }, result => ranks = result);
            finished(ranks == null ? ulong.MaxValue : ranks[0] == 1 ? challenger : rival);
        }

        // finished는 contestants 순서의 등수를 받는다. 씬을 열지 못하면 부르지 않는다.
        private IEnumerator Compete(ulong[] contestants, Action<int[]> finished)
        {
            isRunning = true;
            people = contestants.Concat(BoardPlayers().Select(player => player.ClientId).Where(id => !contestants.Contains(id))).ToArray();
            introDone.Clear();
            resultDone.Clear();
            nextEmote.Clear();

            isSceneReady = isSceneClosed = false;
            yield return BoardMiniGames.GuideOnce("팔씨름 대회");
            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            SceneEventProgressStatus started = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
            if (started != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"팔씨름 씬을 열지 못했습니다: {started}", this);
                ReturnRpc();
                isRunning = false;
                yield break;
            }
            yield return WaitUntil(() => isSceneReady, NetworkManager.NetworkConfig.LoadSceneTimeOut + 5f);

            BeginRpc(people);
            yield return WaitUntil(() => HasEveryone(introDone), introTimeout);
            tournament = new ArmTournament(this, contestants.Length, people.Length);
            yield return tournament.Run();
            int[] ranks = tournament.Ranks;
            yield return WaitUntil(() => HasEveryone(resultDone), resultTimeout);

            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (scene.isLoaded && NetworkManager.SceneManager.UnloadScene(scene) == SceneEventProgressStatus.Started)
                yield return WaitUntil(() => isSceneClosed, 30f);
            ReturnRpc();
            yield return new WaitForSecondsRealtime(0.7f);
            tournament = null;
            isRunning = false;
            finished(ranks);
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

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ClickRpc(RpcParams rpc = default) => tournament?.Click(PersonOf(rpc));

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void OpenRpc(int opening, RpcParams rpc = default) => tournament?.Open(PersonOf(rpc), opening);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void StrikeRpc(float seconds, RpcParams rpc = default) => tournament?.Strike(PersonOf(rpc), seconds);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestEmoteRpc(byte emote, RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            int seat = tournament?.SeatOf(PersonOf(rpc)) ?? -1;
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

        private int PersonOf(RpcParams rpc) => Array.IndexOf(people, rpc.Receive.SenderClientId);

        // ---------- 서버: 진행을 모두에게 전하기 ----------

        void IArmStage.Bout(int[] order, int seed, bool isFinal) => BoutRpc(order, seed, isFinal);
        void IArmStage.Ready(int set) => ReadyRpc(set);
        void IArmStage.Count(int number) => CountRpc(number);
        void IArmStage.Go() => GoRpc();
        void IArmStage.SetLean(float lean, float secondsLeft) => LeanRpc(lean, secondsLeft);
        void IArmStage.Strike(int seat, TimingGrade grade) => StrikeShownRpc(seat, grade);
        void IArmStage.Pin(int winner, int winsLeft, int winsRight) => PinRpc(winner, winsLeft, winsRight);
        void IArmStage.Finish(int winner) => FinishRpc(winner);

        [Rpc(SendTo.ClientsAndHost)]
        private void BoutRpc(int[] order, int seed, bool isFinal) { if (game != null) game.Bout(order, seed, isFinal); }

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
        private void CoverRpc() => panel.Cover();

        [Rpc(SendTo.ClientsAndHost)]
        private void BeginRpc(ulong[] clients)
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
            game.Begin(players);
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
