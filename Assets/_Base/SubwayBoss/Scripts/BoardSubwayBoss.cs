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

namespace HaemulBibim.SubwayBoss
{
    /// <summary>전투 상태를 그대로 네트워크로 보내기 위한 포장</summary>
    public struct BossPacket : INetworkSerializeByMemcpy { public BossState State; }
    public struct HeroPacket : INetworkSerializeByMemcpy { public HeroState State; }
    public struct InputPacket : INetworkSerializeByMemcpy { public HeroInput Input; }
    public struct ShotPacket : INetworkSerializeByMemcpy { public Shot Shot; }

    /// <summary>
    /// 보드의 지하철과 SubwayBoss 씬을 잇는다. 지하철이 도중에 습격당하면 모두 함께 단소살인마와 싸우고, 끝나면 하던 이동을 마저 한다.
    /// 클라이언트는 누른 것만 보낸다. 위치, 피해, 보스의 행동, 보상은 모두 서버가 정한다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BoardSubwayBoss : NetworkBehaviour, IFightStage
    {
        [SerializeField] private BoardTurnManager board;
        [SerializeField] private BoardPlayerStatus status;
        [SerializeField] private HealthWalkEntryPanel panel;
        [SerializeField] private string sceneName = "SubwayBoss";
        [Tooltip("싸우는 동안 멈춰 둘 보드 쪽 스크립트")]
        [SerializeField] private Behaviour[] pausedOnBoard;

        [Header("달리던 지하철의 폭발")]
        [SerializeField] private ParticleSystem[] explosion;
        [SerializeField] private AudioSource explosionSound;

        [Header("보상(돈은 1이 1만)")]
        [SerializeField] private int winMoney = 30;
        [Tooltip("잃을 때는 가진 만큼까지만 잃는다.")]
        [SerializeField] private int loseMoney = -20;

        [Header("제한 시간(초)")]
        [Tooltip("인트로가 느린 컴퓨터를 기다려 주는 시간")]
        [SerializeField] private float introTimeout = 25f;
        [SerializeField] private float resultTimeout = 20f;

        // ---------- 서버 ----------
        private readonly HashSet<ulong> introDone = new();
        private readonly HashSet<ulong> resultDone = new();
        private ulong[] people = Array.Empty<ulong>();
        private FightMatch match;
        private bool isSceneReady, isSceneClosed;

        // ---------- 각 컴퓨터 ----------
        private readonly BoardCurtain curtain = new();
        private FightGame game;

        public override void OnNetworkSpawn()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            board.SubwayExploded += Explode;
            if (!IsServer) return;
            board.SubwayAmbush = finish => StartCoroutine(Run(finish));
            NetworkManager.SceneManager.OnLoadEventCompleted += OnLoadCompleted;
            NetworkManager.SceneManager.OnUnloadEventCompleted += OnUnloadCompleted;
        }

        public override void OnNetworkDespawn()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            board.SubwayExploded -= Explode;
            board.SubwayAmbush = null;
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
            Scene arena = SceneManager.GetSceneByName(sceneName);
            if (arena.isLoaded) SceneManager.UnloadSceneAsync(arena);
            ShowBoard();
            panel.Uncover(true);
        }

        private void Explode(Vector3 at)
        {
            foreach (ParticleSystem effect in explosion)
            {
                effect.transform.position = at;
                effect.Play();
            }
            explosionSound.Play();
        }

        // ---------- 서버: 전체 진행 ----------

        private IEnumerator Run(Action finish)
        {
            introDone.Clear();
            resultDone.Clear();
            isSceneReady = isSceneClosed = false;
            yield return BoardMiniGames.GuideOnce("단소살인마");
            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            SceneEventProgressStatus started = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
            if (started != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"지하철 보스전 씬을 열지 못했습니다: {started}", this);
                ReturnRpc();
                finish();
                yield break;
            }
            yield return WaitUntil(() => isSceneReady, NetworkManager.NetworkConfig.LoadSceneTimeOut + 5f);

            people = BoardPlayers().Where(board.IsPlaying).Select(player => player.ClientId).ToArray();
            BeginRpc(people);
            yield return WaitUntil(() => HasEveryone(introDone), introTimeout);
            StartRpc();
            match = new FightMatch(this, people.Length, UnityEngine.Random.Range(1, int.MaxValue), FightGame.FightSeconds);
            while (!match.IsOver)
            {
                match.Advance(Time.unscaledDeltaTime);
                yield return null;
            }
            int[] money = Array.ConvertAll(people, person => match.IsWon ? winMoney : Mathf.Max(loseMoney, -Mathf.Max(0, status.GetMoney(person))));
            match = null;
            MoneyRpc(money);
            yield return WaitUntil(() => HasEveryone(resultDone), resultTimeout);

            CoverRpc();
            yield return new WaitForSecondsRealtime(panel.CoverDuration + 0.15f);
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (scene.isLoaded && NetworkManager.SceneManager.UnloadScene(scene) == SceneEventProgressStatus.Started)
                yield return WaitUntil(() => isSceneClosed, 30f);
            // 화면이 열리기 전에 이어 가야 도착역부터 보인다.
            finish();
            ReturnRpc();

            // 보드로 돌아온 뒤에 바꿔야 모서리의 숫자가 오르내리는 모습이 보인다.
            yield return new WaitForSecondsRealtime(0.9f);
            for (int i = 0; i < people.Length; i++)
                if (money[i] != 0) status.AddMoney(people[i], money[i]);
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
        private void PressRpc(int first, InputPacket[] inputs, RpcParams rpc = default)
        {
            if (inputs == null || inputs.Length > 60) return;
            match?.Feed(Array.IndexOf(people, rpc.Receive.SenderClientId), first, Array.ConvertAll(inputs, packet => packet.Input));
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void IntroDoneRpc(RpcParams rpc = default) => introDone.Add(rpc.Receive.SenderClientId);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ResultShownRpc(RpcParams rpc = default) => resultDone.Add(rpc.Receive.SenderClientId);

        // ---------- 서버: 진행을 모두에게 전하기 ----------

        void IFightStage.Snapshot(BossState boss, HeroState[] heroes) => SnapshotRpc(new BossPacket { State = boss }, Array.ConvertAll(heroes, hero => new HeroPacket { State = hero }));
        void IFightStage.Fired(Shot shot) => FiredRpc(new ShotPacket { Shot = shot });
        void IFightStage.HeroHurt(int seat, float damage, Impact impact) => HeroHurtRpc((byte)seat, damage, impact);
        void IFightStage.BossHurt(int seat, float damage, bool isCritical) => BossHurtRpc((byte)seat, damage, isCritical);
        void IFightStage.HeroFell(int seat) => HeroFellRpc((byte)seat);
        void IFightStage.HeroRescued(int seat, int rescuer) => HeroRescuedRpc((byte)seat, (sbyte)rescuer);
        void IFightStage.Finished(bool won) => FinishedRpc(won);

        // 자주 보내고 늦은 것은 쓸모가 없으므로 잃어버려도 다시 보내지 않는다.
        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Unreliable)]
        private void SnapshotRpc(BossPacket boss, HeroPacket[] heroes) { if (game != null) game.Snapshot(boss.State, Array.ConvertAll(heroes, packet => packet.State)); }

        [Rpc(SendTo.ClientsAndHost)]
        private void FiredRpc(ShotPacket shot) { if (game != null) game.Fired(shot.Shot); }

        [Rpc(SendTo.ClientsAndHost)]
        private void HeroHurtRpc(byte seat, float damage, Impact impact) { if (game != null) game.HeroHurt(seat, damage, impact); }

        [Rpc(SendTo.ClientsAndHost)]
        private void BossHurtRpc(byte seat, float damage, bool isCritical) { if (game != null) game.BossHurt(seat, damage, isCritical); }

        [Rpc(SendTo.ClientsAndHost)]
        private void HeroFellRpc(byte seat) { if (game != null) game.HeroFell(seat); }

        [Rpc(SendTo.ClientsAndHost)]
        private void HeroRescuedRpc(byte seat, sbyte rescuer) { if (game != null) game.HeroRescued(seat, rescuer); }

        [Rpc(SendTo.ClientsAndHost)]
        private void FinishedRpc(bool won) { if (game != null) game.Finished(won); }

        [Rpc(SendTo.ClientsAndHost)]
        private void MoneyRpc(int[] money)
        {
            int seat = Array.IndexOf(people, NetworkManager.LocalClientId);
            if (game != null && seat >= 0) game.ShowMoney(money[seat]);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void StartRpc() { if (game != null) game.StartFight(); }

        [Rpc(SendTo.ClientsAndHost)]
        private void CoverRpc() => panel.Cover();

        [Rpc(SendTo.ClientsAndHost)]
        private void BeginRpc(ulong[] clients)
        {
            people = clients;
            if (game == null) return;
            var players = new List<FightPlayer>();
            foreach (ulong client in clients)
            {
                PlayerLook look = default;
                if (LobbyNetworkState.Instance == null || !LobbyNetworkState.Instance.TryGetLook(client, out look))
                    look = new PlayerLook { Body = (byte)players.Count };
                players.Add(new FightPlayer { Name = NameOf(client), Look = look, IsLocal = client == NetworkManager.LocalClientId });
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
            game = scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<FightGame>()).First(found => found != null);
            game.GoOnline();
            game.InputReady += (first, inputs) => PressRpc(first, Array.ConvertAll(inputs, input => new InputPacket { Input = input }));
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
