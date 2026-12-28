using System;
using System.Collections.Generic;
using BoardGameRelayLobby;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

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
        MapChange     // 다음 맵으로 넘어가는 컷신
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

        [Header("시간(초)")]
        [SerializeField] private float turnStartSeconds = 1.5f;
        [SerializeField] private float rollLimitSeconds = 20f;
        [SerializeField] private float branchLimitSeconds = 20f;
        [SerializeField] private float turnEndSeconds = 0.9f;
        [SerializeField] private float rollingTimeoutSeconds = 8f;
        [SerializeField] private float movingTimeoutPerTile = 1.2f;
        [SerializeField] private float mapChangeTimeoutSeconds = 60f;

        public readonly NetworkVariable<BoardTurnPhase> Phase = new NetworkVariable<BoardTurnPhase>();
        public readonly NetworkVariable<ulong> ActiveClientId = new NetworkVariable<ulong>();
        public readonly NetworkVariable<int> Round = new NetworkVariable<int>(1);
        public readonly NetworkVariable<int> Remaining = new NetworkVariable<int>();
        /// <summary>같은 눈이 나와서 한 번 더 굴리는 차례인지.</summary>
        public readonly NetworkVariable<bool> IsExtraRoll = new NetworkVariable<bool>();
        public readonly NetworkVariable<double> Deadline = new NetworkVariable<double>();

        /// <summary>지금 맵의 번호.</summary>
        public readonly NetworkVariable<int> MapIndex = new NetworkVariable<int>();
        /// <summary>지금 맵이 시작된 라운드.</summary>
        public readonly NetworkVariable<int> MapStartRound = new NetworkVariable<int>(1);

        public NetworkList<BoardTurnPlayer> Players { get; private set; }

        public event Action StateChanged;
        /// <summary>굴린 사람, 눈 두 개, 연출 시드, 보고 번호</summary>
        public event Action<ulong, int, int, int, int> RollStarted;
        /// <summary>움직이는 사람, 밟을 칸들, 주사위 합, 출발 시점의 남은 칸, 보고 번호</summary>
        public event Action<ulong, int[], int, int, int> MoveStarted;
        /// <summary>새 맵 번호, 보고 번호</summary>
        public event Action<int, int> MapChangeStarted;

        private readonly HashSet<ulong> reported = new HashSet<ulong>();
        private BoardMoveRules rules;
        private int sequence;
        private int total;
        private bool autoStart, forceNextMap;

        public IReadOnlyList<BoardEraMap> Maps => maps;
        public int StartMap => Mathf.Clamp(startMap, 0, maps.Length - 1);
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
            Players.OnListChanged += OnPlayersChanged;

            if (IsServer)
            {
                MapIndex.Value = StartMap;
                BoardGraph graph = maps[StartMap].Graph;
                rules = new BoardMoveRules(graph.BuildLinks(), graph.StartIndex, Environment.TickCount);
                NetworkManager.OnClientConnectedCallback += OnClientConnected;
                NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
                RefreshWaitingPlayers();

                // 로비를 거쳐 왔으면 버튼 없이 바로 시작한다.
                autoStart = LobbyNetworkState.Instance != null;
                if (autoStart) Deadline.Value = NetworkManager.ServerTime.Time + 1.5d;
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
                    if (autoStart && expired) BeginMatch();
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
                    if (expired) Move(rules.RandomOption());
                    break;
                case BoardTurnPhase.TurnEnd:
                    if (expired)
                    {
                        bool extra = rules.ExtraRoll;
                        rules.NextTurn();
                        StartTurn(extra);
                    }
                    break;
                case BoardTurnPhase.MapChange:
                    if (expired || AllReported()) StartTurn();
                    break;
            }
        }

        private void BeginMatch()
        {
            autoStart = false;
            RefreshWaitingPlayers();

            var ids = new List<ulong>();
            foreach (BoardTurnPlayer player in Players) ids.Add(player.ClientId);
            if (ids.Count == 0) return;

            rules.Begin(ids);
            MapStartRound.Value = rules.Round;
            Round.Value = rules.Round;

            // 첫 맵도 바다에서 떠오르는 컷신으로 시작한다. 모두 다 보면 첫 턴으로 넘어간다.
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
            Enter(BoardTurnPhase.TurnStart, turnStartSeconds);
        }

        /// <summary>맵의 수명이 끝났다. 새 맵의 시작 칸에 모두 모으고, 전원이 컷신을 다 볼 때까지 기다린다.</summary>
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

        /// <summary>12라운드를 기다리지 않고 컷신을 볼 때 쓴다. 굴리기 전이면 바로, 아니면 이번 턴이 끝난 뒤 바뀐다.</summary>
        [ContextMenu("다음 맵으로 (테스트, Play 중 방장만)")]
        public void SkipToNextMap()
        {
            if (!IsSpawned || !IsServer || !HasNextMap || Phase.Value == BoardTurnPhase.Waiting || Phase.Value == BoardTurnPhase.MapChange) return;

            forceNextMap = true;
            if (Phase.Value == BoardTurnPhase.TurnStart || Phase.Value == BoardTurnPhase.WaitForRoll) StartTurn();
        }

        private void Roll()
        {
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
            int[] path = rules.Advance(option);
            SyncTile(rules.Active);
            EnterPresentation(BoardTurnPhase.Moving, 5f + path.Length * movingTimeoutPerTile);
            PlayMoveRpc(rules.Active.ClientId, path, total, stepsLeft, sequence);
        }

        private void AfterMove()
        {
            Remaining.Value = rules.Remaining;
            if (rules.NeedsChoice) Enter(BoardTurnPhase.ChooseBranch, branchLimitSeconds);
            else Enter(BoardTurnPhase.TurnEnd, turnEndSeconds);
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

            // 컷신 중에는 끊지 않는다. 컷신이 끝나면 다음 사람부터 이어진다.
            if (Phase.Value != BoardTurnPhase.MapChange || rules.Active == null) StartTurn();
        }

        private void OnPhaseChanged(BoardTurnPhase _, BoardTurnPhase __) => StateChanged?.Invoke();
        private void OnActiveChanged(ulong _, ulong __) => StateChanged?.Invoke();
        private void OnNumberChanged(int _, int __) => StateChanged?.Invoke();
        private void OnPlayersChanged(NetworkListEvent<BoardTurnPlayer> _) => StateChanged?.Invoke();
    }
}
