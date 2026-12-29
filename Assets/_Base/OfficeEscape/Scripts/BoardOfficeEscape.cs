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

namespace HaemulBibim.OfficeEscape
{
    /// <summary>
    /// 라운드 룰렛과 OfficeEscape 씬을 잇는다.
    /// 클라이언트는 자기 캐릭터의 위치와 손이 닿은 버튼만 보낸다. 부장님, 게이지, 붙잡힘, 순위는 모두 서버가 정한다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BoardOfficeEscape : NetworkBehaviour, IBoardMiniGame, IOfficeStage
    {
        private const int MaxPlayers = 4;

        [SerializeField] private BoardTurnManager board;
        [Tooltip("드나들 때 화면을 가리는 데만 쓴다.")]
        [SerializeField] private HealthWalkEntryPanel panel;
        [SerializeField] private string sceneName = "OfficeEscape";
        [Tooltip("미니게임을 하는 동안 멈춰 둘 보드 쪽 스크립트")]
        [SerializeField] private Behaviour[] pausedOnBoard;

        [Header("제한 시간(초)")]
        [Tooltip("인트로가 느린 컴퓨터를 기다려 주는 시간")]
        [SerializeField] private float introTimeout = 25f;
        [SerializeField] private float resultTimeout = 20f;

        // ---------- 서버 ----------
        private readonly HashSet<ulong> introDone = new();
        private readonly HashSet<ulong> resultDone = new();
        private ulong[] people = Array.Empty<ulong>();
        private bool isRunning, isSceneReady, isSceneClosed;

        // ---------- 각 컴퓨터 ----------
        private readonly BoardCurtain curtain = new();
        private OfficeEscapeGame game;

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
            game = null;
            if (!curtain.IsClosed) return;

            // 도중에 접속이 끊겨도 보드 씬이 남아 있으면 되돌려 놓는다.
            Scene office = SceneManager.GetSceneByName(sceneName);
            if (office.isLoaded) SceneManager.UnloadSceneAsync(office);
            ShowBoard();
            panel.Uncover(true);
        }

        // ---------- 서버: 전체 진행 ----------

        public bool CanPlay(int playerCount) => playerCount is >= 2 and <= MaxPlayers;

        public IEnumerator Play(Action<ulong[], int[]> finished)
        {
            if (!IsServer || isRunning) yield break;
            isRunning = true;
            people = BoardPlayers().Where(board.IsPlaying).Select(player => player.ClientId).ToArray();
            introDone.Clear();
            resultDone.Clear();

            isSceneReady = isSceneClosed = false;
            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            SceneEventProgressStatus started = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
            if (started != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"칼퇴근 대작전 씬을 열지 못했습니다: {started}", this);
                ReturnRpc();
                isRunning = false;
                yield break;
            }
            yield return WaitUntil(() => isSceneReady, NetworkManager.NetworkConfig.LoadSceneTimeOut + 5f);

            BeginRpc(people);
            yield return WaitUntil(() => HasEveryone(introDone), introTimeout);
            yield return game.RunMatch(this);
            int[] ranks = game.Ranks.ToArray();
            yield return WaitUntil(() => HasEveryone(resultDone), resultTimeout);

            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (scene.isLoaded && NetworkManager.SceneManager.UnloadScene(scene) == SceneEventProgressStatus.Started)
                yield return WaitUntil(() => isSceneClosed, 30f);
            ReturnRpc();
            yield return new WaitForSecondsRealtime(0.7f);
            isRunning = false;
            finished(people, ranks);
        }

        private static IEnumerator WaitUntil(Func<bool> done, float seconds)
        {
            double limit = Time.realtimeSinceStartupAsDouble + seconds;
            while (!done() && Time.realtimeSinceStartupAsDouble < limit) yield return null;
        }

        private bool HasEveryone(HashSet<ulong> reported) => BoardPlayers().All(player => reported.Contains(player.ClientId));

        private void OnLoadCompleted(string loaded, LoadSceneMode _, List<ulong> __, List<ulong> ___) => isSceneReady |= loaded == sceneName;
        private void OnUnloadCompleted(string unloaded, LoadSceneMode _, List<ulong> __, List<ulong> ___) => isSceneClosed |= unloaded == sceneName;

        // ---------- 클라이언트 → 서버 ----------

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
        private void MoveRpc(Vector3 pose, byte slaps, RpcParams rpc = default)
        {
            if (isRunning && game != null) game.PersonMoved(Array.IndexOf(people, rpc.Receive.SenderClientId), pose, slaps);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void TouchRpc(int station, RpcParams rpc = default)
        {
            if (isRunning && game != null) game.TouchButton(Array.IndexOf(people, rpc.Receive.SenderClientId), station);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void IntroDoneRpc(RpcParams rpc = default) => introDone.Add(rpc.Receive.SenderClientId);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ResultShownRpc(RpcParams rpc = default) => resultDone.Add(rpc.Receive.SenderClientId);

        // ---------- 서버: 진행을 모두에게 전하기 ----------

        void IOfficeStage.Go(float seconds) => GoRpc(seconds);
        void IOfficeStage.Pressed(int station, int seat, int gauge) => PressedRpc(station, seat, gauge);
        void IOfficeStage.Finished(int seat) => FinishedRpc(seat);
        void IOfficeStage.Caught(int seat, Vector3 at, Vector3 from) => CaughtRpc(seat, at, from);
        void IOfficeStage.ShowRanks(int[] ranks) => RanksRpc(ranks);

        [Rpc(SendTo.ClientsAndHost)]
        private void GoRpc(float seconds) { if (game != null) game.Go(seconds); }

        [Rpc(SendTo.ClientsAndHost)]
        private void PressedRpc(int station, int seat, int gauge) { if (game != null) game.Pressed(station, seat, gauge); }

        [Rpc(SendTo.ClientsAndHost)]
        private void FinishedRpc(int seat) { if (game != null) game.Finished(seat); }

        [Rpc(SendTo.ClientsAndHost)]
        private void CaughtRpc(int seat, Vector3 at, Vector3 from) { if (game != null) game.Caught(seat, at, from); }

        [Rpc(SendTo.ClientsAndHost)]
        private void RanksRpc(int[] ranks) { if (game != null) game.ShowRanks(ranks); }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
        private void SnapshotRpc(int number, Vector3 boss, byte motion, byte motionCount, float speed, byte chased, Vector3[] poses, byte[] slaps)
        {
            if (game != null)
                game.ShowSnapshot(new OfficeSnapshot { Number = number, Boss = boss, BossMotion = motion, BossMotionCount = motionCount, BossSpeed = speed, Chased = chased, People = poses, Slaps = slaps });
        }

        private void SendSnapshot(OfficeSnapshot shot) =>
            SnapshotRpc(shot.Number, shot.Boss, shot.BossMotion, shot.BossMotionCount, shot.BossSpeed, shot.Chased, shot.People, shot.Slaps);

        [Rpc(SendTo.ClientsAndHost)]
        private void CoverRpc() => panel.Cover();

        [Rpc(SendTo.ClientsAndHost)]
        private void BeginRpc(ulong[] clients)
        {
            if (game == null) return;
            var seats = new List<OfficeSeat>();
            foreach (ulong client in clients)
            {
                PlayerLook look = default;
                if (LobbyNetworkState.Instance == null || !LobbyNetworkState.Instance.TryGetLook(client, out look))
                    look = new PlayerLook { Body = (byte)seats.Count };
                bool mine = client == NetworkManager.LocalClientId;
                seats.Add(new OfficeSeat { Name = NameOf(client), Look = look, IsLocal = mine, IsMine = mine });
            }
            panel.Uncover(true);
            game.Begin(seats);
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
            game = scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<OfficeEscapeGame>()).First(found => found != null);
            game.GoOnline(IsServer);
            game.Moved += (pose, slaps) => MoveRpc(pose, slaps);
            game.Touched += station => TouchRpc(station);
            game.SnapshotReady += SendSnapshot;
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
