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
using Random = UnityEngine.Random;

namespace HaemulBibim.BoarRace
{
    /// <summary>BoarState를 그대로 네트워크로 보내기 위한 포장</summary>
    public struct BoarPacket : INetworkSerializeByMemcpy
    {
        public BoarState State;
    }

    /// <summary>
    /// 라운드 룰렛과 BoarRace 씬을 잇는다. 모두 함께 한다.
    /// 클라이언트는 누른 키만 보낸다. 위치, 부딪힘, 채찍, 순위는 모두 서버가 정한다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BoardBoarRace : NetworkBehaviour, IBoarStage, IBoardMiniGame
    {
        [SerializeField] private BoardTurnManager board;
        [SerializeField] private HealthWalkEntryPanel panel;
        [SerializeField] private string sceneName = "BoarRace";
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
        private BoarRaceMatch match;
        private bool isSceneReady, isSceneClosed;

        // ---------- 각 컴퓨터 ----------
        private readonly BoardCurtain curtain = new();
        private BoarRaceGame game;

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

        public bool CanPlay(int playerCount) => true;

        public IEnumerator Play(Action<ulong[], int[]> finished)
        {
            people = BoardPlayers().Where(board.IsPlaying).Select(player => player.ClientId).ToArray();
            introDone.Clear();
            resultDone.Clear();

            int seed = Random.Range(1, int.MaxValue);
            isSceneReady = isSceneClosed = false;
            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            SceneEventProgressStatus started = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
            if (started != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"멧돼지 라이딩 씬을 열지 못했습니다: {started}", this);
                ReturnRpc();
                yield break;
            }
            yield return WaitUntil(() => isSceneReady, NetworkManager.NetworkConfig.LoadSceneTimeOut + 5f);

            BeginRpc(people, seed);
            yield return WaitUntil(() => HasEveryone(introDone), introTimeout);
            CountRpc();
            yield return new WaitForSecondsRealtime(BoarRaceGame.CountSeconds);
            match = new BoarRaceMatch(this, new BoarCourse(seed), people.Length);
            while (!match.IsOver)
            {
                match.Advance(Time.unscaledDeltaTime);
                yield return null;
            }
            int[] ranks = match.Ranks;
            match = null;
            yield return WaitUntil(() => HasEveryone(resultDone), resultTimeout);

            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (scene.isLoaded && NetworkManager.SceneManager.UnloadScene(scene) == SceneEventProgressStatus.Started)
                yield return WaitUntil(() => isSceneClosed, 30f);
            ReturnRpc();
            yield return new WaitForSecondsRealtime(0.7f);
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

        // ---------- 클라이언트 → 서버 (방장도 같은 경로) ----------

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void PressRpc(int first, byte[] inputs, RpcParams rpc = default)
        {
            if (inputs == null || inputs.Length > 60) return;
            match?.Feed(Array.IndexOf(people, rpc.Receive.SenderClientId), first, Array.ConvertAll(inputs, input => (BoarInput)input));
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void IntroDoneRpc(RpcParams rpc = default) => introDone.Add(rpc.Receive.SenderClientId);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ResultShownRpc(RpcParams rpc = default) => resultDone.Add(rpc.Receive.SenderClientId);

        // ---------- 서버: 진행을 모두에게 전하기 ----------

        void IBoarStage.Snapshot(BoarState[] states) => SnapshotRpc(Array.ConvertAll(states, state => new BoarPacket { State = state }));
        void IBoarStage.Happened(int seat, BoarEvent what, int index) => HappenedRpc(seat, what, index);
        void IBoarStage.Whipped(int seat, int target) => WhippedRpc(seat, target);
        void IBoarStage.Appeared(int index, int tick) => AppearedRpc(index, tick);
        void IBoarStage.Finished(int[] ranks) => FinishedRpc(ranks);

        // 자주 보내고 늦은 것은 쓸모가 없으므로 잃어버려도 다시 보내지 않는다.
        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Unreliable)]
        private void SnapshotRpc(BoarPacket[] states) { if (game != null) game.Snapshot(Array.ConvertAll(states, packet => packet.State)); }

        [Rpc(SendTo.ClientsAndHost)]
        private void HappenedRpc(int seat, BoarEvent what, int index) { if (game != null) game.Happened(seat, what, index); }

        [Rpc(SendTo.ClientsAndHost)]
        private void WhippedRpc(int seat, int target) { if (game != null) game.Whipped(seat, target); }

        [Rpc(SendTo.ClientsAndHost)]
        private void AppearedRpc(int index, int tick) { if (game != null) game.Appeared(index, tick); }

        [Rpc(SendTo.ClientsAndHost)]
        private void FinishedRpc(int[] ranks) { if (game != null) game.Finished(ranks); }

        [Rpc(SendTo.ClientsAndHost)]
        private void CountRpc() { if (game != null) game.Countdown(); }

        [Rpc(SendTo.ClientsAndHost)]
        private void CoverRpc() => panel.Cover();

        [Rpc(SendTo.ClientsAndHost)]
        private void BeginRpc(ulong[] clients, int seed)
        {
            if (game == null) return;
            var players = new List<BoarPlayer>();
            foreach (ulong client in clients)
            {
                PlayerLook look = default;
                if (LobbyNetworkState.Instance == null || !LobbyNetworkState.Instance.TryGetLook(client, out look))
                    look = new PlayerLook { Body = (byte)players.Count };
                players.Add(new BoarPlayer { Name = NameOf(client), Look = look, IsLocal = client == NetworkManager.LocalClientId });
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
            game = scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<BoarRaceGame>()).First(found => found != null);
            game.GoOnline();
            game.Pressed += (first, inputs) => PressRpc(first, Array.ConvertAll(inputs, input => (byte)input));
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
