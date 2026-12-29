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

namespace HaemulBibim.Court
{
    /// <summary>
    /// 보드의 법원 칸과 Court 씬을 잇는다. 도착한 사람이 상대를 고르면 모두 법정으로 가고, 판결대로 돈을 주고받은 뒤 돌아온다.
    /// 클라이언트는 상대와 변호사비만 보낸다. 승패, 역전, 돈은 모두 서버가 정한다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BoardCourt : NetworkBehaviour
    {
        [SerializeField] private BoardTurnManager board;
        [SerializeField] private BoardPlayerStatus status;
        [SerializeField] private BoardItems items;
        [SerializeField] private CourtEntryPanel panel;
        [SerializeField] private string tileSuffix = "법원";
        [SerializeField] private string sceneName = "Court";
        [Tooltip("법정에 있는 동안 멈춰 둘 보드 쪽 스크립트")]
        [SerializeField] private Behaviour[] pausedOnBoard;

        [Header("규칙")]
        [Tooltip("팀원의 소송 카드를 복제한 것. Amount가 승자가 더 받는 상대 비용의 비율(%)이고 설명은 입장 창에 나온다.")]
        [SerializeField] private BoardEventSO lawsuit;
        [Tooltip("돈을 적게 낸 쪽이 판결을 뒤집을 확률")]
        [SerializeField, Range(0f, 1f)] private float upsetChance = 0.1f;

        [Header("제한 시간(초)")]
        [Tooltip("지나면 고소하지 않는다.")]
        [SerializeField] private float chooseSeconds = 15f;
        [Tooltip("지나면 그때 맞춰 둔 금액으로 정해진다.")]
        [SerializeField] private float hireSeconds = 30f;
        [Tooltip("인트로가 느린 컴퓨터를 기다려 주는 시간")]
        [SerializeField] private float introTimeout = 25f;
        [SerializeField] private float resultTimeout = 60f;

        // ---------- 서버 ----------
        private readonly HashSet<ulong> introDone = new();
        private readonly HashSet<ulong> resultDone = new();
        private readonly int[] fees = new int[2];
        private ulong[] people = Array.Empty<ulong>(), targets = Array.Empty<ulong>();
        private ulong plaintiff;
        private ulong? defendant;
        private bool isRunning, isChoosing, isHiring, hasPassed, isSceneReady, isSceneClosed;

        // ---------- 각 컴퓨터 ----------
        private readonly BoardCurtain curtain = new();
        private CourtGame game;

        public override void OnNetworkSpawn()
        {
            panel.Sued += OnSued;
            panel.Passed += OnPassed;
            SceneManager.sceneLoaded += OnSceneLoaded;
            if (!IsServer) return;
            // 법원 칸에 안내만 띄우는 예전 처리보다 먼저 맡는다.
            board.LandingHandlers.Insert(0, OnLanded);
            NetworkManager.SceneManager.OnLoadEventCompleted += OnLoadCompleted;
            NetworkManager.SceneManager.OnUnloadEventCompleted += OnUnloadCompleted;
        }

        public override void OnNetworkDespawn()
        {
            panel.Sued -= OnSued;
            panel.Passed -= OnPassed;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            board.LandingHandlers.Remove(OnLanded);
            if (NetworkManager.SceneManager != null)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted -= OnLoadCompleted;
                NetworkManager.SceneManager.OnUnloadEventCompleted -= OnUnloadCompleted;
            }

            StopAllCoroutines();
            isRunning = isChoosing = isHiring = false;
            panel.Hide();
            if (!curtain.IsClosed) return;

            // 재판 중에 접속이 끊겨도 보드 씬이 남아 있으면 되돌려 놓는다.
            Scene court = SceneManager.GetSceneByName(sceneName);
            if (court.isLoaded) SceneManager.UnloadSceneAsync(court);
            ShowBoard();
            panel.Uncover(true);
        }

        // ---------- 서버: 전체 진행 ----------

        private bool OnLanded(ulong actor, BoardPathNode tile, Action finish)
        {
            if (isRunning || !tile.name.EndsWith(tileSuffix, StringComparison.Ordinal)) return false;
            targets = BoardPlayers().Where(player => player.ClientId != actor && board.IsPlaying(player)).Select(player => player.ClientId).ToArray();
            // 고소할 사람이 없으면 다른 처리에 맡긴다.
            if (targets.Length == 0) return false;
            StartCoroutine(Run(actor, finish));
            return true;
        }

        private IEnumerator Run(ulong actor, Action finish)
        {
            isRunning = true;
            // 이 칸을 맡았다고 답한 다음에 보드의 단계가 바뀐다.
            yield return null;

            plaintiff = actor;
            defendant = null;
            hasPassed = false;
            isChoosing = true;
            AskRpc(actor, targets, chooseSeconds);
            yield return WaitUntil(() => defendant.HasValue || hasPassed, chooseSeconds + 0.5f);
            isChoosing = false;

            if (defendant.HasValue) yield return Trial(actor, defendant.Value);
            else HidePanelRpc();

            isRunning = false;
            finish();
        }

        private IEnumerator Trial(ulong actor, ulong opponent)
        {
            people = new[] { actor, opponent }.Concat(BoardPlayers().Select(player => player.ClientId).Where(id => id != actor && id != opponent)).ToArray();
            introDone.Clear();
            resultDone.Clear();
            fees[0] = fees[1] = -1;

            isSceneReady = isSceneClosed = false;
            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            SceneEventProgressStatus started = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
            if (started != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"법정 씬을 열지 못했습니다: {started}", this);
                ReturnRpc();
                yield break;
            }
            yield return WaitUntil(() => isSceneReady, NetworkManager.NetworkConfig.LoadSceneTimeOut + 5f);

            BeginRpc(people);
            yield return WaitUntil(() => HasEveryone(introDone), introTimeout);
            isHiring = true;
            HireRpc(hireSeconds);
            // 시간이 다 되면 각자의 화면이 맞춰 둔 금액을 보낸다. 그것이 오는 시간을 조금 더 기다린다.
            yield return WaitUntil(() => fees[0] >= 0 && fees[1] >= 0, hireSeconds + 3f);
            isHiring = false;
            for (int seat = 0; seat < 2; seat++) fees[seat] = Mathf.Clamp(fees[seat], 0, MoneyOf(seat));
            yield return new WaitForSecondsRealtime(0.4f);

            CourtVerdict verdict = CourtRules.Judge(fees[0], fees[1], lawsuit.Amount, upsetChance, UnityEngine.Random.value);
            VerdictRpc(fees[0], fees[1], verdict.Favored, verdict.Winner, verdict.Delta0, verdict.Delta1);
            yield return WaitUntil(() => HasEveryone(resultDone), resultTimeout);

            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (scene.isLoaded && NetworkManager.SceneManager.UnloadScene(scene) == SceneEventProgressStatus.Started)
                yield return WaitUntil(() => isSceneClosed, 30f);
            ReturnRpc();

            // 보드로 돌아온 뒤에 바꿔야 모서리의 돈이 오르내리는 모습이 보인다.
            yield return new WaitForSecondsRealtime(0.7f);
            for (int seat = 0; seat < 2; seat++)
                if (verdict.DeltaOf(seat) != 0) status.AddMoney(people[seat], verdict.DeltaOf(seat));
            yield return new WaitForSecondsRealtime(1.4f);
        }

        private static IEnumerator WaitUntil(Func<bool> done, float seconds)
        {
            double limit = Time.realtimeSinceStartupAsDouble + seconds;
            while (!done() && Time.realtimeSinceStartupAsDouble < limit) yield return null;
        }

        private int MoneyOf(int seat) => Mathf.Max(0, status.GetMoney(people[seat]));
        private bool HasEveryone(HashSet<ulong> reported) => BoardPlayers().All(player => reported.Contains(player.ClientId));

        private void OnLoadCompleted(string loaded, LoadSceneMode _, List<ulong> __, List<ulong> ___) => isSceneReady |= loaded == sceneName;
        private void OnUnloadCompleted(string unloaded, LoadSceneMode _, List<ulong> __, List<ulong> ___) => isSceneClosed |= unloaded == sceneName;

        // ---------- 클라이언트 → 서버 (방장도 같은 경로) ----------

        private void OnSued(ulong target) => SueRpc(target);
        private void OnPassed() => PassRpc();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SueRpc(ulong target, RpcParams rpc = default)
        {
            if (isChoosing && !hasPassed && !defendant.HasValue && rpc.Receive.SenderClientId == plaintiff && targets.Contains(target)) defendant = target;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void PassRpc(RpcParams rpc = default)
        {
            if (isChoosing && !defendant.HasValue && rpc.Receive.SenderClientId == plaintiff) hasPassed = true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void FeeRpc(int fee, RpcParams rpc = default)
        {
            int seat = Array.IndexOf(people, rpc.Receive.SenderClientId);
            if (!isHiring || seat is < 0 or > 1 || fees[seat] >= 0) return;
            // 가진 돈보다 많이 적어 보내도 가진 만큼만 받는다. 금액은 둘 다 정할 때까지 알리지 않는다.
            fees[seat] = Mathf.Clamp(fee, 0, MoneyOf(seat));
            SubmittedRpc(seat);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void IntroDoneRpc(RpcParams rpc = default) => introDone.Add(rpc.Receive.SenderClientId);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ResultShownRpc(RpcParams rpc = default) => resultDone.Add(rpc.Receive.SenderClientId);

        // ---------- 서버 → 전원 ----------

        [Rpc(SendTo.ClientsAndHost)]
        private void AskRpc(ulong actor, ulong[] opponents, float seconds)
        {
            if (actor == NetworkManager.LocalClientId) panel.Ask(items, opponents, lawsuit.Description, seconds);
            else panel.ShowWaiting(NameOf(actor), seconds);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void HidePanelRpc() => panel.Hide();

        [Rpc(SendTo.ClientsAndHost)]
        private void CoverRpc() => panel.Cover();

        [Rpc(SendTo.ClientsAndHost)]
        private void BeginRpc(ulong[] clients)
        {
            if (game == null) return;
            var players = new List<CourtPlayer>();
            foreach (ulong client in clients)
            {
                PlayerLook look = default;
                if (LobbyNetworkState.Instance == null || !LobbyNetworkState.Instance.TryGetLook(client, out look))
                    look = new PlayerLook { Body = (byte)players.Count };
                players.Add(new CourtPlayer { Name = NameOf(client), Look = look, IsLocal = client == NetworkManager.LocalClientId, Money = status.GetMoney(client) });
            }
            panel.Uncover(true);
            game.Begin(players);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void HireRpc(float seconds) { if (game != null) game.StartHire(seconds); }

        [Rpc(SendTo.ClientsAndHost)]
        private void SubmittedRpc(int seat) { if (game != null) game.ShowSubmitted(seat); }

        [Rpc(SendTo.ClientsAndHost)]
        private void VerdictRpc(int fee0, int fee1, int favored, int winner, int delta0, int delta1)
        {
            if (game != null) game.Conclude(fee0, fee1, new CourtVerdict(favored, winner, delta0, delta1));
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
            game = scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<CourtGame>()).First(found => found != null);
            game.GoOnline();
            game.FeeChosen += fee => FeeRpc(fee);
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
