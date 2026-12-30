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

namespace HaemulBibim.Hospital
{
    /// <summary>
    /// 보드의 병원 칸과 Hospital 씬을 잇는다. 도착한 사람이 들어가기를 고르면 모두 들어가고, 그중 무작위 한 명이 괴물이 된다.
    /// 각자는 자기 위치와 누른 단추만 보낸다. 괴물 역할, 퓨즈, 붙잡힘, 탈출, 보상은 모두 서버가 정한다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BoardHospital : NetworkBehaviour
    {
        private const float StateInterval = 0.05f;

        [SerializeField] private BoardTurnManager board;
        [SerializeField] private BoardPlayerStatus status;
        [SerializeField] private HealthWalkEntryPanel panel;
        [SerializeField] private TextAsset planFile;
        [SerializeField] private string tileSuffix = "병원";
        [SerializeField] private string sceneName = "Hospital";
        [Tooltip("병원에 있는 동안 멈춰 둘 보드 쪽 스크립트")]
        [SerializeField] private Behaviour[] pausedOnBoard;

        [Header("보상(돈은 1이 1만)")]
        [SerializeField] private HospitalRewards rewards = new();

        [Header("제한 시간(초)")]
        [Tooltip("지나면 들어가지 않는다.")]
        [SerializeField] private float choiceSeconds = 15f;
        [SerializeField] private float playSeconds = 100f;
        [SerializeField] private float resultTimeout = 20f;

        // ---------- 서버 ----------
        private readonly HashSet<ulong> resultDone = new();
        private readonly List<ulong> seats = new();
        private readonly List<HospitalBot> bots = new();
        private HospitalRules rules;
        private ulong actor;
        private bool? choice;
        private float sinceState;
        private bool isRunning, isJudging, isSceneReady, isSceneClosed;

        // ---------- 각 컴퓨터 ----------
        private readonly BoardCurtain curtain = new();
        private HospitalGame game;

        public override void OnNetworkSpawn()
        {
            panel.Chosen += OnChosen;
            SceneManager.sceneLoaded += OnSceneLoaded;
            if (!IsServer) return;
            // 병원 칸에 진료 안내를 띄우는 예전 처리보다 먼저 맡는다.
            board.LandingHandlers.Insert(0, OnLanded);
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
            isRunning = isJudging = false;
            panel.Hide();
            if (!curtain.IsClosed) return;

            // 도중에 접속이 끊겨도 보드 씬이 남아 있으면 되돌려 놓는다.
            Scene ward = SceneManager.GetSceneByName(sceneName);
            if (ward.isLoaded) SceneManager.UnloadSceneAsync(ward);
            ShowBoard();
            panel.Uncover(true);
        }

        // ---------- 서버: 전체 진행 ----------

        private bool OnLanded(ulong who, BoardPathNode tile, Action finish)
        {
            if (isRunning || !tile.name.EndsWith(tileSuffix, StringComparison.Ordinal)) return false;
            StartCoroutine(Run(who, finish));
            return true;
        }

        private IEnumerator Run(ulong who, Action finish)
        {
            isRunning = true;
            // 이 칸을 맡았다고 답한 다음에 보드의 단계가 바뀐다.
            yield return null;

            actor = who;
            choice = null;
            AskRpc(who, choiceSeconds);
            yield return WaitUntil(() => choice.HasValue, choiceSeconds + 0.5f);

            if (choice == true) yield return Visit();
            else HidePanelRpc();

            isRunning = false;
            finish();
        }

        private IEnumerator Visit()
        {
            resultDone.Clear();
            isSceneReady = isSceneClosed = false;
            yield return BoardMiniGames.GuideOnce("폐병원 탈출");
            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            SceneEventProgressStatus started = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
            if (started != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"병원 씬을 열지 못했습니다: {started}", this);
                ReturnRpc();
                yield break;
            }
            yield return WaitUntil(() => isSceneReady, NetworkManager.NetworkConfig.LoadSceneTimeOut + 5f);

            seats.Clear();
            foreach (BoardTurnPlayer player in BoardPlayers()) seats.Add(player.ClientId);
            // 혼자 방을 열어 시험할 때만 봇이 상대가 된다.
            int count = Mathf.Max(2, seats.Count), seed = UnityEngine.Random.Range(1, int.MaxValue), monster = UnityEngine.Random.Range(0, count);
            rules = new HospitalRules(new HospitalPlan(planFile.text), count, monster, seed, playSeconds);
            rules.Heard += (who, where, what) => HeardRpc((byte)who, where, what);
            rules.Caught += grab => CaughtRpc((byte)grab.Victim, grab.Position, grab.Yaw, grab.Landing);
            bots.Clear();
            for (int i = seats.Count; i < count; i++) bots.Add(new HospitalBot(rules, i, seed % 1000));
            BeginRpc(seats.ToArray(), (byte)count, (byte)monster, seed, playSeconds);
            yield return new WaitForSecondsRealtime(HospitalGame.IntroSeconds);
            isJudging = true;
            yield return WaitUntil(() => rules.IsOver, playSeconds + 10f);
            isJudging = false;
            var states = new byte[count];
            int[] money = new int[count], health = new int[count];
            for (int i = 0; i < count; i++)
            {
                states[i] = (byte)rules.People[i].State;
                money[i] = rewards.MoneyOf(rules, i);
                if (i < seats.Count) money[i] = Mathf.Max(money[i], -Mathf.Max(0, status.GetMoney(seats[i])));
                health[i] = rewards.HealthOf(rules, i);
            }
            StateRpc(HospitalSnapshot.From(rules));
            FinishRpc(states, money, health);
            yield return WaitUntil(() => seats.All(resultDone.Contains), resultTimeout);

            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (scene.isLoaded && NetworkManager.SceneManager.UnloadScene(scene) == SceneEventProgressStatus.Started)
                yield return WaitUntil(() => isSceneClosed, 30f);
            ReturnRpc();

            // 보드로 돌아온 뒤에 바꿔야 모서리의 숫자가 오르내리는 모습이 보인다.
            yield return new WaitForSecondsRealtime(0.7f);
            for (int i = 0; i < seats.Count; i++)
            {
                if (money[i] != 0) status.AddMoney(seats[i], money[i]);
                if (health[i] != 0) status.AddStat(seats[i], StatType.Health, health[i]);
            }
            yield return new WaitForSecondsRealtime(1.4f);
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || !isJudging) return;
            foreach (HospitalBot bot in bots) bot.Think(Time.deltaTime);
            rules.Step(Time.deltaTime);
            sinceState += Time.unscaledDeltaTime;
            if (sinceState < StateInterval) return;
            sinceState = 0f;
            StateRpc(HospitalSnapshot.From(rules));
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
            if (isRunning && !choice.HasValue && rpc.Receive.SenderClientId == actor) choice = enter;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
        private void MoveRpc(Vector2 position, float yaw, float pitch, bool isLit, bool isHelping, RpcParams rpc = default)
        {
            int seat = seats.IndexOf(rpc.Receive.SenderClientId);
            if (isJudging && seat >= 0 && float.IsFinite(position.x + position.y + yaw + pitch)) rules.Report(seat, position, yaw, pitch, isLit, isHelping);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void UseRpc(RpcParams rpc = default)
        {
            int seat = seats.IndexOf(rpc.Receive.SenderClientId);
            if (isJudging && seat >= 0) rules.Use(seat);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SwingRpc(RpcParams rpc = default)
        {
            if (isJudging && seats.IndexOf(rpc.Receive.SenderClientId) == rules.MonsterSeat) rules.Swing();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void TrapRpc(RpcParams rpc = default)
        {
            if (isJudging && seats.IndexOf(rpc.Receive.SenderClientId) == rules.MonsterSeat) rules.SetTrap();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ResultShownRpc(RpcParams rpc = default) => resultDone.Add(rpc.Receive.SenderClientId);

        // ---------- 서버 → 모두 ----------

        [Rpc(SendTo.ClientsAndHost)]
        private void AskRpc(ulong who, float seconds)
        {
            if (who == NetworkManager.LocalClientId) panel.Ask(seconds);
            else panel.ShowWaiting(NameOf(who), seconds);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void HidePanelRpc() => panel.Hide();

        [Rpc(SendTo.ClientsAndHost)]
        private void CoverRpc() => panel.Cover();

        [Rpc(SendTo.ClientsAndHost)]
        private void BeginRpc(ulong[] people, byte count, byte monster, int seed, float seconds)
        {
            if (game == null) return;
            var players = new HospitalPlayer[count];
            int mine = 0;
            for (int i = 0; i < count; i++)
            {
                players[i] = new HospitalPlayer { Name = "봇", Look = new PlayerLook { Body = (byte)i } };
                if (i >= people.Length) continue;
                players[i].Name = NameOf(people[i]);
                if (LobbyNetworkState.Instance != null && LobbyNetworkState.Instance.TryGetLook(people[i], out PlayerLook look)) players[i].Look = look;
                if (people[i] == NetworkManager.LocalClientId) mine = i;
            }
            panel.Uncover(true);
            game.Begin(players, mine, monster, seed, seconds);
        }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Unreliable)]
        private void StateRpc(HospitalSnapshot state) { if (game != null) game.Receive(state); }

        [Rpc(SendTo.ClientsAndHost)]
        private void HeardRpc(byte who, Vector2 where, HospitalNoise what) { if (game != null) game.Hear(who, where, what); }

        [Rpc(SendTo.ClientsAndHost)]
        private void CaughtRpc(byte who, Vector2 where, float yaw, Vector2 landing)
        {
            if (game != null) game.Catch(new HospitalGrab { Victim = who, Position = where, Yaw = yaw, Landing = landing });
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void FinishRpc(byte[] states, int[] money, int[] health)
        {
            if (game != null) game.Finish(Array.ConvertAll(states, state => (PersonState)state), money, health);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ReturnRpc()
        {
            game = null;
            ShowBoard();
            panel.Uncover(false);
        }

        // ---------- 각 컴퓨터: 씬 바꾸기 ----------

        // Start보다 먼저 불리므로 혼자 테스트가 시작되기 전에 온라인으로 바꿀 수 있다.
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != sceneName || mode != LoadSceneMode.Additive) return;

            curtain.Close(gameObject.scene, gameObject, pausedOnBoard);
            SceneManager.SetActiveScene(scene);
            game = scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<HospitalGame>()).First(found => found != null);
            game.GoOnline();
            game.Moved += (position, yaw, pitch, isLit, isHelping) => MoveRpc(position, yaw, pitch, isLit, isHelping);
            game.UsePressed += () => UseRpc();
            game.SwingPressed += () => SwingRpc();
            game.TrapPressed += () => TrapRpc();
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
