using System;
using System.Collections.Generic;
using _Member.tyu.Scripts.GameFlow;
using BoardGameRelayLobby;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

using HaemulBibim.Board;

namespace HaemulBibim.Tyu.Board
{
    public enum TyuBoardTurnPhase : byte
    {
        Waiting,      // 시작 전
        TurnStart,    // "OO의 차례" 안내
        WaitForRoll,  // 주사위 입력 대기
        Rolling,      // 주사위 연출
        Moving,       // 말 이동 연출
        ChooseBranch, // 갈림길 선택 대기
        TurnEnd       // 도착 후 짧은 여운
    }

    public struct TyuBoardTurnPlayer : INetworkSerializable, IEquatable<TyuBoardTurnPlayer>
    {
        public ulong ClientId;
        public FixedString64Bytes Name;
        public int Tile;
        public byte Slot;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref Name);
            serializer.SerializeValue(ref Tile);
            serializer.SerializeValue(ref Slot);
        }

        public bool Equals(TyuBoardTurnPlayer other) =>
            ClientId == other.ClientId && Name.Equals(other.Name) && Tile == other.Tile && Slot == other.Slot;
    }

    /// <summary>
    /// 보드 맵의 턴 진행. 주사위, 이동, 턴 전환은 전부 서버가 정하고 클라이언트는 의도만 보낸다.
    /// 연출이 있는 단계에서는 모든 플레이어의 완료 보고(또는 제한 시간)를 기다린다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class TyuBoardTurnManager : NetworkBehaviour
    {
        public const int MaxPlayers = 4;

        [SerializeField] private BoardGraph graph;
        [SerializeField] private GameManager gameManager;

        [Header("시간(초)")]
        [SerializeField] private float turnStartSeconds = 1.5f;
        [SerializeField] private float rollLimitSeconds = 20f;
        [SerializeField] private float branchLimitSeconds = 20f;
        [SerializeField] private float turnEndSeconds = 0.9f;
        [SerializeField] private float rollingTimeoutSeconds = 8f;
        [SerializeField] private float movingTimeoutPerTile = 1.2f;
        [SerializeField] private float loadingTimeoutSeconds = 15f;
        [SerializeField] private float minLoadingSeconds = 1.2f;

        public readonly NetworkVariable<TyuBoardTurnPhase> Phase = new NetworkVariable<TyuBoardTurnPhase>();
        public readonly NetworkVariable<ulong> ActiveClientId = new NetworkVariable<ulong>();
        public readonly NetworkVariable<int> Round = new NetworkVariable<int>(1);
        public readonly NetworkVariable<int> Remaining = new NetworkVariable<int>();
        /// <summary>같은 눈이 나와서 한 번 더 굴리는 차례인지.</summary>
        public readonly NetworkVariable<bool> IsExtraRoll = new NetworkVariable<bool>();
        public readonly NetworkVariable<double> Deadline = new NetworkVariable<double>();
        public readonly NetworkVariable<bool> IsLoading = new NetworkVariable<bool>();
        public readonly NetworkVariable<int> LoadedCount = new NetworkVariable<int>();
        public readonly NetworkVariable<int> ExpectedCount = new NetworkVariable<int>();

        public NetworkList<TyuBoardTurnPlayer> Players { get; private set; }

        public event Action StateChanged;
        /// <summary>굴린 사람, 눈 두 개, 연출 시드, 보고 번호</summary>
        public event Action<ulong, int, int, int, int> RollStarted;
        /// <summary>움직이는 사람, 밟을 칸들, 주사위 합, 출발 시점의 남은 칸, 보고 번호</summary>
        public event Action<ulong, int[], int, int, int> MoveStarted;

        private readonly HashSet<ulong> reported = new HashSet<ulong>();
        private readonly HashSet<ulong> loadedClients = new HashSet<ulong>();
        private BoardMoveRules rules;
        private int sequence;
        private int total;
        private bool autoStart;
        private double minLoadUntil;
        private bool isPaused;
        private double pausedAtServerTime;

        public bool IsPaused => isPaused;

        public void SetPaused(bool paused)
        {
            if (!IsSpawned || !IsServer || isPaused == paused)
                return;

            isPaused = paused;
            if (paused)
            {
                pausedAtServerTime = NetworkManager.ServerTime.Time;
            }
            else
            {
                double pausedDuration = Math.Max(0d, NetworkManager.ServerTime.Time - pausedAtServerTime);
                Deadline.Value += pausedDuration;
                minLoadUntil += pausedDuration;
            }
        }

        public BoardGraph Graph => graph;
        public bool IsMyTurn => IsSpawned && Phase.Value != TyuBoardTurnPhase.Waiting && ActiveClientId.Value == NetworkManager.LocalClientId;
        public float RemainingSeconds => IsSpawned ? Mathf.Max(0f, (float)(Deadline.Value - NetworkManager.ServerTime.Time)) : 0f;

        private void Awake() => Players = new NetworkList<TyuBoardTurnPlayer>();

        public override void OnDestroy()
        {
            Players?.Dispose();
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            Phase.OnValueChanged += OnPhaseChanged;
            ActiveClientId.OnValueChanged += OnActiveChanged;
            Round.OnValueChanged += OnNumberChanged;
            Remaining.OnValueChanged += OnNumberChanged;
            IsLoading.OnValueChanged += OnBoolChanged;
            LoadedCount.OnValueChanged += OnNumberChanged;
            ExpectedCount.OnValueChanged += OnNumberChanged;
            Players.OnListChanged += OnPlayersChanged;

            if (IsServer)
            {
                rules = new BoardMoveRules(graph.BuildLinks(), graph.StartIndex, Environment.TickCount);
                NetworkManager.OnClientConnectedCallback += OnClientConnected;
                NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
                RefreshWaitingPlayers();

                autoStart = LobbyNetworkState.Instance != null;
                if (autoStart)
                {
                    loadedClients.Clear();
                    LoadedCount.Value = 0;
                    ExpectedCount.Value = Mathf.Max(1, NetworkManager.ConnectedClientsIds.Count);
                    IsLoading.Value = true;
                    minLoadUntil = NetworkManager.ServerTime.Time + minLoadingSeconds;
                    Deadline.Value = NetworkManager.ServerTime.Time + loadingTimeoutSeconds;
                }
            }

            StateChanged?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            Phase.OnValueChanged -= OnPhaseChanged;
            ActiveClientId.OnValueChanged -= OnActiveChanged;
            Round.OnValueChanged -= OnNumberChanged;
            Remaining.OnValueChanged -= OnNumberChanged;
            IsLoading.OnValueChanged -= OnBoolChanged;
            LoadedCount.OnValueChanged -= OnNumberChanged;
            ExpectedCount.OnValueChanged -= OnNumberChanged;
            Players.OnListChanged -= OnPlayersChanged;

            if (IsServer)
            {
                NetworkManager.OnClientConnectedCallback -= OnClientConnected;
                NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
            }

            StateChanged?.Invoke();
        }

        // ---------- 클라이언트 → 서버 (방장도 같은 경로) ----------

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestStartRpc(RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId == NetworkManager.ServerClientId && Phase.Value == TyuBoardTurnPhase.Waiting)
                BeginMatch();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestRollRpc(RpcParams rpc = default)
        {
            if (Phase.Value == TyuBoardTurnPhase.WaitForRoll && IsActiveSender(rpc)) Roll();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestBranchRpc(int option, RpcParams rpc = default)
        {
            if (Phase.Value == TyuBoardTurnPhase.ChooseBranch && IsActiveSender(rpc) && rules.IsValidOption(option))
                Move(option);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ReportDoneRpc(int finishedSequence, RpcParams rpc = default)
        {
            if (finishedSequence == sequence) reported.Add(rpc.Receive.SenderClientId);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ReportSceneLoadedRpc(RpcParams rpc = default)
        {
            if (!IsServer || Phase.Value != TyuBoardTurnPhase.Waiting) return;
            loadedClients.Add(rpc.Receive.SenderClientId);
            ExpectedCount.Value = Mathf.Max(ExpectedCount.Value, NetworkManager.ConnectedClientsIds.Count);
            LoadedCount.Value = loadedClients.Count;
        }

        private bool AllLoaded()
        {
            if (NetworkManager == null || NetworkManager.ConnectedClientsIds.Count == 0)
                return false;

            for (int i = 0; i < NetworkManager.ConnectedClientsIds.Count; i++)
            {
                if (!loadedClients.Contains(NetworkManager.ConnectedClientsIds[i]))
                    return false;
            }
            return true;
        }

        private void OnBoolChanged(bool _, bool __) => StateChanged?.Invoke();

        private bool IsActiveSender(RpcParams rpc) => rules.Active != null && rules.Active.ClientId == rpc.Receive.SenderClientId;

        // ---------- 서버 → 전원 (일회성 연출) ----------

        [Rpc(SendTo.ClientsAndHost)]
        private void PlayRollRpc(ulong actor, int first, int second, int seed, int id) =>
            RollStarted?.Invoke(actor, first, second, seed, id);

        [Rpc(SendTo.ClientsAndHost)]
        private void PlayMoveRpc(ulong actor, int[] path, int diceTotal, int stepsLeft, int id) =>
            MoveStarted?.Invoke(actor, path, diceTotal, stepsLeft, id);

        // ---------- 서버 상태 머신 ----------

        private void Update()
        {
            if (!IsSpawned || !IsServer || isPaused) return;

            bool expired = NetworkManager.ServerTime.Time >= Deadline.Value;
            switch (Phase.Value)
            {
                case TyuBoardTurnPhase.Waiting:
                    if (autoStart && NetworkManager.ServerTime.Time >= minLoadUntil && (expired || AllLoaded()))
                    {
                        IsLoading.Value = false;
                        BeginMatch();
                    }
                    break;
                case TyuBoardTurnPhase.TurnStart:
                    if (expired) Enter(TyuBoardTurnPhase.WaitForRoll, rollLimitSeconds);
                    break;
                case TyuBoardTurnPhase.WaitForRoll:
                    if (expired) Roll();
                    break;
                case TyuBoardTurnPhase.Rolling:
                    if (expired || AllReported()) AfterRoll();
                    break;
                case TyuBoardTurnPhase.Moving:
                    if (expired || AllReported()) AfterMove();
                    break;
                case TyuBoardTurnPhase.ChooseBranch:
                    if (expired) Move(rules.RandomOption());
                    break;
                case TyuBoardTurnPhase.TurnEnd:
                    if (expired)
                    {
                        bool extra = rules.ExtraRoll;
                        GameManager gm = ActiveGameManager;
                        if (gm != null && !gm.HasAnyActivePlayer())
                        {
                            gm.GameEnd();
                            Phase.Value = TyuBoardTurnPhase.Waiting;
                            break;
                        }

                        if (!MoveToNextActiveRuleTurn())
                        {
                            gm?.GameEnd();
                            Phase.Value = TyuBoardTurnPhase.Waiting;
                            break;
                        }

                        StartTurn(extra);
                    }
                    break;
            }
        }

        private GameManager ActiveGameManager => gameManager != null ? gameManager : GameManager.Instance;

        private int FindSlot(ulong clientId)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ClientId == clientId)
                    return Players[i].Slot;
            }
            return -1;
        }

        private bool MoveToNextActiveRuleTurn()
        {
            GameManager gm = ActiveGameManager;
            if (gm == null)
            {
                rules.NextTurn();
                return rules.Active != null;
            }

            if (!gm.HasAnyActivePlayer())
                return false;

            int maxChecks = Mathf.Max(1, Players.Count);
            for (int i = 0; i < maxChecks; i++)
            {
                rules.NextTurn();
                if (rules.Active == null)
                    return false;

                int slot = FindSlot(rules.Active.ClientId);
                if (slot < 0 || gm.IsPlayerActive(slot))
                    return true;
            }

            return false;
        }

        private void BeginMatch()
        {
            autoStart = false;
            RefreshWaitingPlayers();

            var ids = new List<ulong>();
            foreach (TyuBoardTurnPlayer player in Players) ids.Add(player.ClientId);
            if (ids.Count == 0) return;

            rules.Begin(ids);
            ActiveGameManager?.SyncMatchStarted(ids.Count);
            StartTurn();
        }

        private void StartTurn(bool extraRoll = false)
        {
            if (rules.Active == null)
            {
                Phase.Value = TyuBoardTurnPhase.Waiting;
                return;
            }

            ActiveClientId.Value = rules.Active.ClientId;
            Round.Value = rules.Round;
            Remaining.Value = 0;
            IsExtraRoll.Value = extraRoll;
            ActiveGameManager?.SyncTurnStarted(FindSlot(rules.Active.ClientId), rules.Round);
            Enter(TyuBoardTurnPhase.TurnStart, turnStartSeconds);
        }

        private void Roll()
        {
            rules.Roll(out int first, out int second);
            total = first + second;
            Remaining.Value = total;
            EnterPresentation(TyuBoardTurnPhase.Rolling, rollingTimeoutSeconds);
            PlayRollRpc(rules.Active.ClientId, first, second, UnityEngine.Random.Range(1, int.MaxValue), sequence);
        }

        private void AfterRoll()
        {
            // 갈림길 칸 위에서 턴을 시작했다면 움직이기 전에 먼저 고른다.
            if (rules.NeedsChoice) Enter(TyuBoardTurnPhase.ChooseBranch, branchLimitSeconds);
            else Move(0);
        }

        private void Move(int option)
        {
            int stepsLeft = rules.Remaining;
            int[] path = rules.Advance(option);
            SyncTile(rules.Active);
            EnterPresentation(TyuBoardTurnPhase.Moving, 5f + path.Length * movingTimeoutPerTile);
            PlayMoveRpc(rules.Active.ClientId, path, total, stepsLeft, sequence);
        }

        private void AfterMove()
        {
            Remaining.Value = rules.Remaining;
            if (rules.NeedsChoice)
            {
                Enter(TyuBoardTurnPhase.ChooseBranch, branchLimitSeconds);
                return;
            }

            GameManager gm = ActiveGameManager;
            if (gm != null && rules.Active != null)
            {
                int slot = FindSlot(rules.Active.ClientId);
                gm.BeginBoardEvent(slot, _ =>
                {
                    if (!IsSpawned || !IsServer)
                        return;

                    if (gm.CurrentPhase == GamePhase.GameOver)
                    {
                        Phase.Value = TyuBoardTurnPhase.Waiting;
                        return;
                    }

                    Enter(TyuBoardTurnPhase.TurnEnd, turnEndSeconds);
                });
                return;
            }

            Enter(TyuBoardTurnPhase.TurnEnd, turnEndSeconds);
        }

        private void Enter(TyuBoardTurnPhase phase, float seconds)
        {
            Deadline.Value = NetworkManager.ServerTime.Time + seconds;
            Phase.Value = phase;
        }

        private void EnterPresentation(TyuBoardTurnPhase phase, float timeout)
        {
            sequence++;
            reported.Clear();
            Enter(phase, timeout);
        }

        private bool AllReported()
        {
            foreach (BoardMoveRules.Player player in rules.Players)
                if (!reported.Contains(player.ClientId)) return false;
            return true;
        }

        private void SyncTile(BoardMoveRules.Player player)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                TyuBoardTurnPlayer state = Players[i];
                if (state.ClientId != player.ClientId) continue;

                state.Tile = player.Tile;
                Players[i] = state;
            }
        }

        private void RefreshWaitingPlayers()
        {
            Players.Clear();
            foreach (ulong id in NetworkManager.ConnectedClientsIds)
            {
                if (Players.Count == MaxPlayers) break;

                int slot = Players.Count;
                Players.Add(new TyuBoardTurnPlayer
                {
                    ClientId = id,
                    Name = new FixedString64Bytes(FindLobbyName(id) ?? $"플레이어 {slot + 1}"),
                    Tile = graph.StartIndex,
                    Slot = (byte)slot
                });
            }
        }

        private static string FindLobbyName(ulong clientId)
        {
            LobbyNetworkState lobby = LobbyNetworkState.Instance;
            if (lobby == null) return null;

            foreach (LobbyPlayerState player in lobby.Players)
                if (player.ClientId == clientId && player.PlayerName.Length > 0) return player.PlayerName.ToString();
            return null;
        }

        private void OnClientConnected(ulong id)
        {
            if (Phase.Value == TyuBoardTurnPhase.Waiting) RefreshWaitingPlayers();
        }

        private void OnClientDisconnected(ulong id)
        {
            if (!IsSpawned || NetworkManager.ShutdownInProgress) return;

            for (int i = Players.Count - 1; i >= 0; i--)
                if (Players[i].ClientId == id) Players.RemoveAt(i);

            if (Phase.Value != TyuBoardTurnPhase.Waiting && rules.Remove(id)) StartTurn();
        }

        private void OnPhaseChanged(TyuBoardTurnPhase _, TyuBoardTurnPhase __) => StateChanged?.Invoke();
        private void OnActiveChanged(ulong _, ulong __) => StateChanged?.Invoke();
        private void OnNumberChanged(int _, int __) => StateChanged?.Invoke();
        private void OnPlayersChanged(NetworkListEvent<TyuBoardTurnPlayer> _) => StateChanged?.Invoke();
    }
}