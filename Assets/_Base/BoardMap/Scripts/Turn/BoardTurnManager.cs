using System;
using System.Collections.Generic;
using BoardGameRelayLobby;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using GameManager = _Member.tyu.Scripts.GameFlow.GameManager;
using GamePhase = _Member.tyu.Scripts.GameFlow.GamePhase;

namespace HaemulBibim.Board
{
    public enum BoardTurnPhase : byte
    {
        Waiting,      // 시작 전
        TurnStart,    // "OO의 차례" 안내
        WaitForRoll,  // 주사위 입력 대기
        Rolling,      // 주사위 연출
        Moving,       // 말 이동 연출
        ChooseBranch, // 갈림길 선택 대기
        TurnEnd,      // 도착 후 짧은 여운
        MapChange,    // 다음 맵으로 넘어가는 컷신
        LapPause      // 출발 칸에서 직업 선택 또는 월급 처리
    }

    public struct BoardTurnPlayer : INetworkSerializable, IEquatable<BoardTurnPlayer>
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

        public bool Equals(BoardTurnPlayer other) =>
            ClientId == other.ClientId && Name.Equals(other.Name) && Tile == other.Tile && Slot == other.Slot;
    }

    /// <summary>
    /// 보드 맵의 턴 진행. 주사위, 이동, 턴 전환은 전부 서버가 정하고 클라이언트는 의도만 보낸다.
    /// 연출이 있는 단계에서는 모든 플레이어의 완료 보고(또는 제한 시간)를 기다린다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BoardTurnManager : NetworkBehaviour
    {
        public const int MaxPlayers = 4;

        [Header("맵 (수명 순서대로)")]
        [SerializeField] private BoardEraMap[] maps = new BoardEraMap[0];
        [Tooltip("한 맵에서 진행하는 라운드 수. 다 지나면 다음 맵으로 바뀌고, 마지막 맵은 계속 이어진다.")]
        [SerializeField, Min(1)] private int roundsPerMap = 12;
        [Tooltip("처음 시작할 맵 번호. 0이면 첫 맵이다. 테스트할 때 바꿔 쓴다.")]
        [SerializeField, Min(0)] private int startMap;

        [Header("칸 이벤트와 탈락")]
        [Tooltip("도착한 칸의 이벤트를 요청하고 탈락한 사람을 기억한다. 비워 두면 이벤트 없이 진행한다.")]
        [SerializeField] private GameManager gameManager;
        [Tooltip("이벤트로 번 돈과 잃은 돈을 반영할 곳")]
        [SerializeField] private BoardPlayerStatus status;

        [Header("시간(초)")]
        [SerializeField] private float turnStartSeconds = 1.5f;
        [SerializeField] private float rollLimitSeconds = 20f;
        [SerializeField] private float branchLimitSeconds = 20f;
        [SerializeField] private float turnEndSeconds = 0.9f;
        [SerializeField] private float rollingTimeoutSeconds = 8f;
        [SerializeField] private float movingTimeoutPerTile = 1.2f;
        [SerializeField] private float mapChangeTimeoutSeconds = 60f;
        [SerializeField] private float loadingTimeoutSeconds = 15f;
        [SerializeField] private float minLoadingSeconds = 1.2f;

        public readonly NetworkVariable<BoardTurnPhase> Phase = new NetworkVariable<BoardTurnPhase>();
        public readonly NetworkVariable<ulong> ActiveClientId = new NetworkVariable<ulong>();
        public readonly NetworkVariable<int> Round = new NetworkVariable<int>(1);
        public readonly NetworkVariable<int> Remaining = new NetworkVariable<int>();
        /// <summary>같은 눈이 나와서 한 번 더 굴리는 차례인지.</summary>
        public readonly NetworkVariable<bool> IsExtraRoll = new NetworkVariable<bool>();
        public readonly NetworkVariable<double> Deadline = new NetworkVariable<double>();
        public readonly NetworkVariable<bool> IsLoading = new NetworkVariable<bool>();
        public readonly NetworkVariable<int> LoadedCount = new NetworkVariable<int>();
        public readonly NetworkVariable<int> ExpectedCount = new NetworkVariable<int>();
        public readonly NetworkVariable<int> MapIndex = new NetworkVariable<int>();
        public readonly NetworkVariable<int> MapStartRound = new NetworkVariable<int>(1);

        public NetworkList<BoardTurnPlayer> Players { get; private set; }

        public event Action StateChanged;
        /// <summary>굴린 사람, 눈 두 개, 연출 시드, 보고 번호</summary>
        public event Action<ulong, int, int, int, int> RollStarted;
        /// <summary>움직이는 사람, 밟을 칸들, 주사위 합, 출발 시점의 남은 칸, 보고 번호</summary>
        public event Action<ulong, int[], int, int, int> MoveStarted;
        public event Action<int, int> MapChangeStarted;

        private readonly HashSet<ulong> reported = new HashSet<ulong>();
        private readonly HashSet<ulong> loadedClients = new HashSet<ulong>();
        private BoardMoveRules rules;
        private int sequence;
        private int total;
        private bool autoStart, forceNextMap, eventRunning;
        private double minLoadUntil;

        public IReadOnlyList<BoardEraMap> Maps => maps;
        public int StartMap => maps.Length == 0 ? 0 : Mathf.Clamp(startMap, 0, maps.Length - 1);
        public int RoundsPerMap => roundsPerMap;
        public int RoundInMap => Round.Value - MapStartRound.Value + 1;
        public bool HasNextMap => MapIndex.Value + 1 < maps.Length;
        public bool IsMyTurn => IsSpawned && Phase.Value != BoardTurnPhase.Waiting && ActiveClientId.Value == NetworkManager.LocalClientId;
        public float RemainingSeconds => IsSpawned ? Mathf.Max(0f, (float)(Deadline.Value - NetworkManager.ServerTime.Time)) : 0f;

        private void Awake() => Players = new NetworkList<BoardTurnPlayer>();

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
            MapIndex.OnValueChanged += OnNumberChanged;
            MapStartRound.OnValueChanged += OnNumberChanged;
            IsLoading.OnValueChanged += OnBoolChanged;
            LoadedCount.OnValueChanged += OnNumberChanged;
            ExpectedCount.OnValueChanged += OnNumberChanged;
            Players.OnListChanged += OnPlayersChanged;

            if (IsServer)
            {
                MapIndex.Value = StartMap;
                BoardGraph graph = maps[StartMap].Graph;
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
            MapIndex.OnValueChanged -= OnNumberChanged;
            MapStartRound.OnValueChanged -= OnNumberChanged;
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
            if (rpc.Receive.SenderClientId == NetworkManager.ServerClientId && Phase.Value == BoardTurnPhase.Waiting)
                BeginMatch();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestRollRpc(RpcParams rpc = default)
        {
            if (Phase.Value == BoardTurnPhase.WaitForRoll && IsActiveSender(rpc)) Roll();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestBranchRpc(int option, RpcParams rpc = default)
        {
            if (Phase.Value == BoardTurnPhase.ChooseBranch && IsActiveSender(rpc) && rules.IsValidOption(option))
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
            if (!IsServer || Phase.Value != BoardTurnPhase.Waiting) return;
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

        [Rpc(SendTo.ClientsAndHost)]
        private void PlayMapChangeRpc(int map, int id) => MapChangeStarted?.Invoke(map, id);

        // ---------- 서버 상태 머신 ----------

        private void Update()
        {
            if (!IsSpawned || !IsServer) return;

            bool expired = NetworkManager.ServerTime.Time >= Deadline.Value;
            switch (Phase.Value)
            {
                case BoardTurnPhase.Waiting:
                    if (autoStart && NetworkManager.ServerTime.Time >= minLoadUntil && (expired || AllLoaded()))
                    {
                        IsLoading.Value = false;
                        BeginMatch();
                    }
                    break;
                case BoardTurnPhase.TurnStart:
                    if (expired) Enter(BoardTurnPhase.WaitForRoll, rollLimitSeconds);
                    break;
                case BoardTurnPhase.WaitForRoll:
                    if (expired) Roll();
                    break;
                case BoardTurnPhase.Rolling:
                    if (expired || AllReported()) AfterRoll();
                    break;
                case BoardTurnPhase.Moving:
                    if (expired || AllReported()) AfterMove();
                    break;
                case BoardTurnPhase.ChooseBranch:
                    if (expired) Move(CurrentBranchMiddle());
                    break;
                case BoardTurnPhase.TurnEnd:
                    if (expired)
                    {
                        BoardMoveRules.Player before = rules.Active;
                        bool extra = rules.ExtraRoll;
                        rules.NextTurn();
                        if (SkipEliminated()) StartTurn(extra && rules.Active == before);
                        else EndMatch();
                    }
                    break;
                case BoardTurnPhase.LapPause:
                    if (expired && (HasPendingInteraction == null || !HasPendingInteraction()))
                        ResumeAfterLapPause(ActiveClientId.Value, sequence);
                    break;
                case BoardTurnPhase.MapChange:
                    if (expired || AllReported()) StartTurn();
                    break;
            }
        }

        private void BeginMatch()
        {
            eliminatedClients.Clear();
            autoStart = false;
            RefreshWaitingPlayers();

            var ids = new List<ulong>();
            foreach (BoardTurnPlayer player in Players) ids.Add(player.ClientId);
            if (ids.Count == 0) return;

            rules.Begin(ids);
            if (gameManager != null) gameManager.SyncMatchStarted(ids.Count);
            MapStartRound.Value = rules.Round;
            Round.Value = rules.Round;

            EnterPresentation(BoardTurnPhase.MapChange, mapChangeTimeoutSeconds);
            PlayMapChangeRpc(MapIndex.Value, sequence);
        }

        private void StartTurn(bool extraRoll = false)
        {
            if (rules.Active == null)
            {
                Phase.Value = BoardTurnPhase.Waiting;
                return;
            }

            if (HasNextMap && (forceNextMap || rules.Round - MapStartRound.Value >= roundsPerMap))
            {
                ChangeMap();
                return;
            }

            ActiveClientId.Value = rules.Active.ClientId;
            Round.Value = rules.Round;
            Remaining.Value = 0;
            IsExtraRoll.Value = extraRoll;
            if (gameManager != null) gameManager.SyncTurnStarted(SlotOf(rules.Active.ClientId), rules.Round);
            Enter(BoardTurnPhase.TurnStart, turnStartSeconds);
        }

        /// <summary>탈락한 사람의 차례를 건너뛴다. 남은 사람이 없으면 false다.</summary>
        private readonly HashSet<ulong> eliminatedClients = new HashSet<ulong>();
        public void EliminateClient(ulong clientId)
        {
            if (IsSpawned && IsServer) eliminatedClients.Add(clientId);
        }
        private bool SkipEliminated()
        {
            if (rules.Active == null) return false;
            for (int i = 0; i <= rules.Players.Count; i++)
            {
                bool eligible = !eliminatedClients.Contains(rules.Active.ClientId) &&
                    (gameManager == null || gameManager.IsPlayerActive(SlotOf(rules.Active.ClientId)));
                if (eligible) return true;
                rules.NextTurn();
            }
            return false;
        }

        private void EndMatch()
        {
            if (gameManager != null) gameManager.GameEnd();
            Phase.Value = BoardTurnPhase.Waiting;
        }

        private int SlotOf(ulong clientId)
        {
            foreach (BoardTurnPlayer player in Players)
                if (player.ClientId == clientId) return player.Slot;
            return -1;
        }

        private void ChangeMap()
        {
            forceNextMap = false;
            int map = MapIndex.Value + 1;
            BoardGraph graph = maps[map].Graph;
            rules.ChangeBoard(graph.BuildLinks(), graph.StartIndex);
            foreach (BoardMoveRules.Player player in rules.Players) SyncTile(player);

            MapIndex.Value = map;
            MapStartRound.Value = rules.Round;
            Round.Value = rules.Round;
            Remaining.Value = 0;
            EnterPresentation(BoardTurnPhase.MapChange, mapChangeTimeoutSeconds);
            PlayMapChangeRpc(map, sequence);
        }

        [ContextMenu("다음 맵으로 (테스트, Play 중 방장만)")]
        public void SkipToNextMap()
        {
            if (!IsSpawned || !IsServer || !HasNextMap || Phase.Value == BoardTurnPhase.Waiting || Phase.Value == BoardTurnPhase.MapChange) return;

            forceNextMap = true;
            if (Phase.Value == BoardTurnPhase.TurnStart || Phase.Value == BoardTurnPhase.WaitForRoll) StartTurn();
        }

        public event Func<ulong, bool> CanRoll;
        public Func<bool> HasPendingInteraction { get; set; }

        private int CurrentBranchMiddle()
        {
            if (rules.Active == null) return 0;
            var node = maps[MapIndex.Value].Graph[rules.Active.Tile];
            return node.Next.Count / 2;
        }

        private void Roll()
        {
            if (HasPendingInteraction != null && HasPendingInteraction())
            {
                Deadline.Value = NetworkManager.ServerTime.Time + 0.5;
                return;
            }
            if (CanRoll != null && rules.Active != null)
            {
                foreach (Func<ulong, bool> allow in CanRoll.GetInvocationList())
                {
                    if (allow(rules.Active.ClientId)) continue;
                    rules.ForfeitRoll();
                    IsExtraRoll.Value = false;
                    Enter(BoardTurnPhase.TurnEnd, turnEndSeconds);
                    return;
                }
            }
            rules.Roll(out int first, out int second);
            total = first + second;
            Remaining.Value = total;
            EnterPresentation(BoardTurnPhase.Rolling, rollingTimeoutSeconds);
            PlayRollRpc(rules.Active.ClientId, first, second, UnityEngine.Random.Range(1, int.MaxValue), sequence);
        }

        private void AfterRoll()
        {
            // 갈림길 칸 위에서 턴을 시작했다면 움직이기 전에 먼저 고른다.
            if (rules.NeedsChoice) Enter(BoardTurnPhase.ChooseBranch, branchLimitSeconds);
            else Move(0);
        }

        private void Move(int option)
        {
            int stepsLeft = rules.Remaining;
            int[] path = rules.Advance(option, PauseAtStart);
            SyncTile(rules.Active);
            EnterPresentation(BoardTurnPhase.Moving, 5f + path.Length * movingTimeoutPerTile);
            PlayMoveRpc(rules.Active.ClientId, path, total, stepsLeft, sequence);
        }

        public bool PauseAtStart { get; set; }
        public event Action<ulong, int> LapPaused;

        private void AfterMove()
        {
            Remaining.Value = rules.Remaining;
            if (rules.StoppedAtStart && PauseAtStart && LapPaused != null)
            {
                Enter(BoardTurnPhase.LapPause, 60f);
                LapPaused.Invoke(rules.Active.ClientId, sequence);
                return;
            }
            ContinueMovementSegment();
        }

        private void ContinueMovementSegment()
        {
            Remaining.Value = rules.Remaining;
            if (rules.NeedsChoice) Enter(BoardTurnPhase.ChooseBranch, branchLimitSeconds);
            else if (rules.Remaining > 0) Move(0);
            else if (gameManager == null) Enter(BoardTurnPhase.TurnEnd, turnEndSeconds);
            else if (!eventRunning) RunBoardEvent();
        }

        public bool ResumeAfterLapPause(ulong actor, int pausedSequence)
        {
            if (!IsSpawned || !IsServer || Phase.Value != BoardTurnPhase.LapPause ||
                pausedSequence != sequence || rules.Active == null || rules.Active.ClientId != actor) return false;
            if (eliminatedClients.Contains(actor))
            {
                rules.ForfeitRoll();
                Enter(BoardTurnPhase.TurnEnd, turnEndSeconds);
                return true;
            }
            ContinueMovementSegment();
            return true;
        }

        /// <summary>도착한 칸의 이벤트를 요청한다. 이벤트가 결과를 돌려줄 때까지 차례를 넘기지 않는다.</summary>
        private void RunBoardEvent()
        {
            ulong actor = rules.Active.ClientId;
            int id = sequence;
            eventRunning = true;
            gameManager.BeginBoardEvent(SlotOf(actor), result =>
            {
                eventRunning = false;
                // 기다리는 동안 그 사람이 나가서 이미 다음 차례가 됐을 수 있다.
                if (!IsSpawned || id != sequence ||
                    (Phase.Value != BoardTurnPhase.Moving && Phase.Value != BoardTurnPhase.LapPause)) return;

                if (result.MoneyDelta != 0) status.AddMoney(actor, result.MoneyDelta);
                if (gameManager.CurrentPhase == GamePhase.GameOver) Phase.Value = BoardTurnPhase.Waiting;
                else Enter(BoardTurnPhase.TurnEnd, turnEndSeconds);
            });
        }

        private void Enter(BoardTurnPhase phase, float seconds)
        {
            Deadline.Value = NetworkManager.ServerTime.Time + seconds;
            Phase.Value = phase;
        }

        private void EnterPresentation(BoardTurnPhase phase, float timeout)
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

        public event Action<ulong, int> PlayerRelocated;

        public bool TryRelocateActivePlayer(ulong actor, int destination)
        {
            if (!IsSpawned || !IsServer || Phase.Value != BoardTurnPhase.TurnEnd ||
                rules?.Active == null || rules.Active.ClientId != actor) return false;
            return TryRelocatePlayer(actor, destination);
        }

        public bool TryRelocatePlayer(ulong actor, int destination)
        {
            if (!IsSpawned || !IsServer || Phase.Value != BoardTurnPhase.TurnEnd) return false;
            var graph = maps[MapIndex.Value].Graph;
            BoardMoveRules.Player target = null;
            foreach (var player in rules.Players)
                if (player.ClientId == actor) target = player;
            if (target == null) return false;
            if ((uint)destination >= (uint)graph.Count || destination == target.Tile ||
                !graph[destination]) return false;
            target.Tile = destination;
            SyncTile(target);
            RelocatePlayerRpc(actor, destination);
            return true;
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void RelocatePlayerRpc(ulong actor, int destination) => PlayerRelocated?.Invoke(actor, destination);

        private void SyncTile(BoardMoveRules.Player player)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                BoardTurnPlayer state = Players[i];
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
                Players.Add(new BoardTurnPlayer
                {
                    ClientId = id,
                    Name = new FixedString64Bytes(FindLobbyName(id) ?? $"플레이어 {slot + 1}"),
                    Tile = maps[MapIndex.Value].Graph.StartIndex,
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
            if (Phase.Value == BoardTurnPhase.Waiting) RefreshWaitingPlayers();
        }

        private void OnClientDisconnected(ulong id)
        {
            if (!IsSpawned || NetworkManager.ShutdownInProgress) return;

            for (int i = Players.Count - 1; i >= 0; i--)
                if (Players[i].ClientId == id) Players.RemoveAt(i);

            if (Phase.Value == BoardTurnPhase.Waiting || !rules.Remove(id)) return;

            eventRunning = false;
            if (!SkipEliminated()) EndMatch();
            else if (Phase.Value != BoardTurnPhase.MapChange || rules.Active == null) StartTurn();
        }

        private void OnPhaseChanged(BoardTurnPhase _, BoardTurnPhase __) => StateChanged?.Invoke();
        private void OnActiveChanged(ulong _, ulong __) => StateChanged?.Invoke();
        private void OnNumberChanged(int _, int __) => StateChanged?.Invoke();
        private void OnPlayersChanged(NetworkListEvent<BoardTurnPlayer> _) => StateChanged?.Invoke();
    }
}
