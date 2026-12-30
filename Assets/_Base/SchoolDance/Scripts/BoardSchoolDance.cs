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

namespace HaemulBibim.SchoolDance
{
    /// <summary>
    /// 보드의 학교 칸과 SchoolDance 씬을 잇는다. 도착한 사람이 들어가기를 고르면 모두 함께 교실로 가고, 순위가 정해지면 보드의 원래 차례로 돌아온다.
    /// 선생님의 행동, 게이지, 적발, 순위는 전부 서버가 정한다. 클라이언트는 춤 키를 누르고 있는지만 보낸다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BoardSchoolDance : NetworkBehaviour, IDanceStage
    {
        private const string TileSuffix = "학교";
        // 통신이 아주 느린 사람도 이보다 더 봐 주지는 않는다.
        private const float MaxLatency = 0.25f;

        [SerializeField] private BoardTurnManager board;
        [SerializeField] private BoardPlayerStatus status;
        [SerializeField] private SchoolDanceEntryPanel panel;
        [SerializeField] private string sceneName = "SchoolDance";
        [Tooltip("교실에 있는 동안 멈춰 둘 보드 쪽 스크립트")]
        [SerializeField] private Behaviour[] pausedOnBoard;

        [Header("규칙")]
        [Tooltip("1등부터 받는 돈(1이 1만). 음수면 가진 만큼까지만 잃는다. 0이면 순위만 보여 준다.")]
        [SerializeField] private int[] rankRewards = { 0, 0, 0, 0 };

        [Header("제한 시간(초)")]
        [Tooltip("지나면 들어가지 않는다.")]
        [SerializeField] private float choiceSeconds = 15f;
        [Tooltip("인트로가 느린 컴퓨터를 기다려 주는 시간")]
        [SerializeField] private float introTimeout = 25f;
        [SerializeField] private float resultTimeout = 20f;

        // ---------- 서버 ----------
        private readonly HashSet<ulong> introDone = new();
        private readonly HashSet<ulong> resultDone = new();
        private ulong[] dancers = Array.Empty<ulong>();
        private SchoolDanceMatch match;
        private ulong chooser;
        private bool? choice;
        private bool isRunning, isSceneReady, isSceneClosed;

        // ---------- 각 컴퓨터 ----------
        private readonly List<Behaviour> hiddenBehaviours = new();
        private readonly List<Renderer> hiddenRenderers = new();
        private readonly List<Collider> hiddenColliders = new();
        private readonly List<AudioSource> mutedSources = new();
        private SchoolDanceGame game;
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
            isRunning = false;
            match = null;
            panel.Hide();
            if (!isAway) return;

            // 도중에 접속이 끊겨도 보드 씬이 남아 있으면 되돌려 놓는다.
            Scene school = SceneManager.GetSceneByName(sceneName);
            if (school.isLoaded) SceneManager.UnloadSceneAsync(school);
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

            if (choice == true) yield return Class();
            else HidePanelRpc();

            isRunning = false;
            finish();
        }

        private IEnumerator Class()
        {
            dancers = BoardPlayers().Where(board.IsPlaying).Select(player => player.ClientId).ToArray();
            introDone.Clear();
            resultDone.Clear();

            isSceneReady = isSceneClosed = false;
            yield return BoardMiniGames.GuideOnce("몰래 춤추기");
            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            SceneEventProgressStatus started = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
            if (started != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"학교 씬을 열지 못했습니다: {started}", this);
                ReturnRpc();
                yield break;
            }
            yield return WaitUntil(() => isSceneReady, NetworkManager.NetworkConfig.LoadSceneTimeOut + 5f);

            BeginRpc(dancers);
            yield return WaitUntil(() => HasEveryone(introDone), introTimeout);

            if (game != null)
            {
                match = new SchoolDanceMatch(this, dancers.Length, game.DanceCount, game.RoundSeconds) { LatencyOf = LatencyOf };
                yield return match.Run();
                yield return WaitUntil(() => HasEveryone(resultDone), resultTimeout);
            }
            int[] ranks = match?.Ranks;
            match = null;

            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (scene.isLoaded && NetworkManager.SceneManager.UnloadScene(scene) == SceneEventProgressStatus.Started)
                yield return WaitUntil(() => isSceneClosed, 30f);
            ReturnRpc();
            yield return new WaitForSecondsRealtime(0.7f);
            if (ranks != null && GiveRewards(ranks)) yield return new WaitForSecondsRealtime(1.4f);
        }

        private bool GiveRewards(int[] ranks)
        {
            bool gave = false;
            for (int seat = 0; seat < dancers.Length; seat++)
            {
                if (ranks[seat] < 1 || ranks[seat] > rankRewards.Length) continue;
                int reward = Mathf.Max(rankRewards[ranks[seat] - 1], -Mathf.Max(0, status.GetMoney(dancers[seat])));
                if (reward == 0) continue;
                status.AddMoney(dancers[seat], reward);
                gave = true;
            }
            return gave;
        }

        private static IEnumerator WaitUntil(Func<bool> done, float seconds)
        {
            double limit = Time.realtimeSinceStartupAsDouble + seconds;
            while (!done() && Time.realtimeSinceStartupAsDouble < limit) yield return null;
        }

        private bool HasEveryone(HashSet<ulong> reported) => BoardPlayers().All(player => reported.Contains(player.ClientId));

        private float LatencyOf(int seat)
        {
            ulong clientId = dancers[seat];
            if (clientId == NetworkManager.ServerClientId) return 0f;
            return Mathf.Min(MaxLatency, NetworkManager.NetworkConfig.NetworkTransport.GetCurrentRtt(clientId) / 1000f);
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
        private void DanceRpc(bool dancing, RpcParams rpc = default) =>
            match?.SetDancing(Array.IndexOf(dancers, rpc.Receive.SenderClientId), dancing);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void IntroDoneRpc(RpcParams rpc = default) => introDone.Add(rpc.Receive.SenderClientId);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ResultShownRpc(RpcParams rpc = default) => resultDone.Add(rpc.Receive.SenderClientId);

        // ---------- 서버: 진행을 모두에게 전하기 ----------

        void IDanceStage.BeginRound(int[] seats, int level) => BeginRoundRpc(seats, level);
        void IDanceStage.SetTeacher(TeacherState state) => TeacherRpc(state);
        void IDanceStage.SetDance(int seat, int dance) => SetDanceRpc(seat, dance);
        void IDanceStage.SetGauge(int seat, float value) => GaugeRpc(seat, value, RpcTarget.Single(dancers[seat], RpcTargetUse.Temp));
        void IDanceStage.SetClock(int secondsLeft) => ClockRpc(secondsLeft);
        void IDanceStage.Shoot(int[] seats) => ShootRpc(seats);
        void IDanceStage.Pop(int seat) => PopRpc(seat);
        void IDanceStage.ShowRanks(int[] ranks) => RanksRpc(ranks);

        [Rpc(SendTo.ClientsAndHost)]
        private void BeginRoundRpc(int[] seats, int level) { if (game != null) game.BeginRound(seats, level); }

        [Rpc(SendTo.ClientsAndHost)]
        private void TeacherRpc(TeacherState state) { if (game != null) game.SetTeacher(state); }

        [Rpc(SendTo.ClientsAndHost)]
        private void SetDanceRpc(int seat, int dance) { if (game != null) game.SetDance(seat, dance); }

        [Rpc(SendTo.SpecifiedInParams)]
        private void GaugeRpc(int seat, float value, RpcParams rpc) { if (game != null) game.SetGauge(seat, value); }

        [Rpc(SendTo.ClientsAndHost)]
        private void ClockRpc(int secondsLeft) { if (game != null) game.SetClock(secondsLeft); }

        [Rpc(SendTo.ClientsAndHost)]
        private void ShootRpc(int[] seats) { if (game != null) game.Shoot(seats); }

        [Rpc(SendTo.ClientsAndHost)]
        private void PopRpc(int seat) { if (game != null) game.Pop(seat); }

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
        private void BeginRpc(ulong[] owners)
        {
            if (game == null) return;
            var players = new List<SchoolDancePlayer>();
            foreach (ulong owner in owners)
            {
                PlayerLook look = default;
                if (LobbyNetworkState.Instance == null || !LobbyNetworkState.Instance.TryGetLook(owner, out look))
                    look = new PlayerLook { Body = (byte)players.Count };
                players.Add(new SchoolDancePlayer { Name = NameOf(owner), Look = look, IsLocal = owner == NetworkManager.LocalClientId });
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

            HideBoard();
            SceneManager.SetActiveScene(scene);
            game = scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<SchoolDanceGame>()).First(found => found != null);
            game.GoOnline();
            game.LocalDanceChanged += dancing => DanceRpc(dancing);
            game.IntroFinished += () => IntroDoneRpc();
            game.ResultShown += () => ResultShownRpc();
        }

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
