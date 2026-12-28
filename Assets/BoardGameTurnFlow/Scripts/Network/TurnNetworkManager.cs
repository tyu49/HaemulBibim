using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HaemulBibim.TurnFlow
{
    /// <summary>
    /// Layer 2: 서버 권한(Server-Authoritative) NGO 3.x 네트워크 턴 매니저.
    /// - Host도 참가자와 100% 동일한 ServerRpc 경로로 입력을 전송합니다.
    /// - 모든 난수·턴 전환·타이머 판정은 서버(IsServer)에서만 실행됩니다.
    /// - 추후 라운드 종료 시 Additive Scene 미니게임 연동을 위해 OnRoundCompletedServer 이벤트를 제공합니다.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class TurnNetworkManager : NetworkBehaviour
    {
        [Header("턴 룰 설정")]
        [SerializeField] private TurnConfig _config = new TurnConfig
        {
            BoardSize = 16,
            MaxRounds = 5,
            TargetScore = 150,
            LapBonusScore = 25,
            RoundBonusScore = 10,
            TurnStartBannerSeconds = 1.1f,
            RollTimeLimitSeconds = 20f,
            MoveAnimSafetyTimeoutSeconds = 3.5f,
            EndTurnTimeLimitSeconds = 10f,
            RoundBonusDisplaySeconds = 1.8f
        };

        [SerializeField] private bool _shuffleTurnOrderOnStart = false;
        [SerializeField] private string _mainMenuSceneName = "MainMenu";

        // 지속 상태 동기화 (Server Write, Everyone Read)
        public readonly NetworkVariable<TurnPhase> CurrentPhase = new NetworkVariable<TurnPhase>(
            TurnPhase.WaitingToStart,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> CurrentRound = new NetworkVariable<int>(
            1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> MaxRounds = new NetworkVariable<int>(
            5,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> ActiveTurnIndex = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<ulong> ActivePlayerClientId = new NetworkVariable<ulong>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> LastDiceValue = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<double> PhaseDeadlineServerTime = new NetworkVariable<double>(
            0d,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<ulong> WinnerClientId = new NetworkVariable<ulong>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<FixedString128Bytes> StatusBanner = new NetworkVariable<FixedString128Bytes>(
            new FixedString128Bytes("세션 연결 대기 중..."),
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkList<TurnPlayerNetState> Players { get; private set; }

        // Layer 3(UI/연출) 구독용 인스턴스 이벤트 (정적 멤버 미사용으로 Unity 6.7 UAL 경고 회피)
        public event Action StateChanged;
        public event Action<ulong, int, int, int, int, TileEffectType, string> TurnActionResolved;
        public event Action<string> LogMessageReceived;

        /// <summary>
        /// 라운드가 끝났을 때 서버에서만 발생하는 훅.
        /// 추후 Additive 미니게임 씬을 띄울 때 이 이벤트를 구독해 확장할 수 있습니다.
        /// </summary>
        public event Action<int> OnRoundCompletedServer;

        // 서버 전용 내부 상태
        private TurnRulesEngine _rules;
        private readonly HashSet<ulong> _animReportedClients = new HashSet<ulong>();
        private bool _pendingWinAfterAnim;
        private bool _autoStartScheduled;
        private double _autoStartTargetTime;

        public TurnConfig Config => _config;

        private void Awake()
        {
            Players = new NetworkList<TurnPlayerNetState>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            CurrentPhase.OnValueChanged += HandlePhaseChanged;
            CurrentRound.OnValueChanged += HandleIntChanged;
            MaxRounds.OnValueChanged += HandleIntChanged;
            ActiveTurnIndex.OnValueChanged += HandleIntChanged;
            ActivePlayerClientId.OnValueChanged += HandleUlongChanged;
            LastDiceValue.OnValueChanged += HandleIntChanged;
            PhaseDeadlineServerTime.OnValueChanged += HandleDoubleChanged;
            WinnerClientId.OnValueChanged += HandleUlongChanged;
            StatusBanner.OnValueChanged += HandleBannerChanged;
            Players.OnListChanged += HandlePlayersListChanged;

            if (IsServer)
            {
                if (_config.BoardSize < 8)
                {
                    _config = TurnConfig.CreateDefault();
                }

                MaxRounds.Value = _config.MaxRounds;
                _rules = new TurnRulesEngine(_config);

                if (NetworkManager.Singleton != null)
                {
                    NetworkManager.Singleton.OnClientConnectedCallback += HandleServerClientConnected;
                    NetworkManager.Singleton.OnClientDisconnectCallback += HandleServerClientDisconnected;
                }

                RefreshWaitingRoomPlayerListServer();

                // 로비(LobbyNetworkState)에서 넘어왔거나 2명 이상 이미 연결된 경우 0.8초 후 자동 시작
                bool cameFromLobby = DetectLobbyNetworkState() != null;
                if (cameFromLobby || (NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClientsIds.Count >= 2))
                {
                    _autoStartScheduled = true;
                    _autoStartTargetTime = GetServerTime() + 0.8d;
                    StatusBanner.Value = new FixedString128Bytes("플레이어 동기화 중... 곧 턴을 시작합니다.");
                }
                else
                {
                    CurrentPhase.Value = TurnPhase.WaitingToStart;
                    StatusBanner.Value = new FixedString128Bytes("단독 테스트 대기 중 (Host가 시작 버튼을 눌러주세요)");
                }
            }

            NotifyStateChanged();
        }

        public override void OnNetworkDespawn()
        {
            CurrentPhase.OnValueChanged -= HandlePhaseChanged;
            CurrentRound.OnValueChanged -= HandleIntChanged;
            MaxRounds.OnValueChanged -= HandleIntChanged;
            ActiveTurnIndex.OnValueChanged -= HandleIntChanged;
            ActivePlayerClientId.OnValueChanged -= HandleUlongChanged;
            LastDiceValue.OnValueChanged -= HandleIntChanged;
            PhaseDeadlineServerTime.OnValueChanged -= HandleDoubleChanged;
            WinnerClientId.OnValueChanged -= HandleUlongChanged;
            StatusBanner.OnValueChanged -= HandleBannerChanged;
            Players.OnListChanged -= HandlePlayersListChanged;

            if (IsServer && NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback -= HandleServerClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleServerClientDisconnected;
            }

            base.OnNetworkDespawn();
        }

        public override void OnDestroy()
        {
            Players?.Dispose();
            base.OnDestroy();
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned || _rules == null)
            {
                return;
            }

            double now = GetServerTime();

            if (CurrentPhase.Value == TurnPhase.WaitingToStart)
            {
                if (_autoStartScheduled && now >= _autoStartTargetTime)
                {
                    _autoStartScheduled = false;
                    BeginMatchServer();
                }
                return;
            }

            switch (CurrentPhase.Value)
            {
                case TurnPhase.TurnStart:
                    if (now >= PhaseDeadlineServerTime.Value)
                    {
                        EnterWaitForRollServer();
                    }
                    break;

                case TurnPhase.WaitForRoll:
                    if (now >= PhaseDeadlineServerTime.Value)
                    {
                        // 시간 초과 시 서버가 자동으로 주사위를 굴려 게임 멈춤(AFK) 방지
                        ExecuteRollInternalServer(ActivePlayerClientId.Value, isAutoTimeout: true);
                    }
                    break;

                case TurnPhase.ResolvingMove:
                    if (HaveAllConnectedClientsReportedAnim() || now >= PhaseDeadlineServerTime.Value)
                    {
                        FinishResolvingMoveServer();
                    }
                    break;

                case TurnPhase.WaitForEndTurn:
                    if (now >= PhaseDeadlineServerTime.Value)
                    {
                        ExecuteEndTurnInternalServer(isAutoTimeout: true);
                    }
                    break;

                case TurnPhase.RoundBonus:
                    if (now >= PhaseDeadlineServerTime.Value)
                    {
                        EnterTurnStartServer();
                    }
                    break;
            }
        }

        // =====================================================================
        // Host = Client 공통 RPC 인터페이스 (NGO 3.x)
        // =====================================================================

        /// <summary>
        /// 대기 상태(WaitingToStart)에서 방장이 게임 시작을 요청합니다.
        /// </summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestStartMatchRpc(RpcParams rpcParams = default)
        {
            if (!IsServer)
            {
                return;
            }

            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != NetworkManager.ServerClientId)
            {
                return;
            }

            if (CurrentPhase.Value != TurnPhase.WaitingToStart)
            {
                return;
            }

            _autoStartScheduled = false;
            BeginMatchServer();
        }

        /// <summary>
        /// 플레이어(호스트 포함)가 주사위 굴리기 의도(Intent)를 서버에 전달합니다.
        /// </summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestRollDiceRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || _rules == null)
            {
                return;
            }

            ulong sender = rpcParams.Receive.SenderClientId;
            if (!_rules.CanRoll(sender, CurrentPhase.Value))
            {
                return;
            }

            ExecuteRollInternalServer(sender, isAutoTimeout: false);
        }

        /// <summary>
        /// 플레이어(호스트 포함)가 자신의 턴 종료 의도(Intent)를 서버에 전달합니다.
        /// </summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestEndTurnRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || _rules == null)
            {
                return;
            }

            ulong sender = rpcParams.Receive.SenderClientId;
            if (!_rules.CanEndTurn(sender, CurrentPhase.Value))
            {
                return;
            }

            ExecuteEndTurnInternalServer(isAutoTimeout: false);
        }

        /// <summary>
        /// 각 클라이언트(호스트 포함)가 말 이동 애니메이션 완료를 서버에 보고합니다.
        /// </summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ReportMoveAnimationDoneRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || CurrentPhase.Value != TurnPhase.ResolvingMove)
            {
                return;
            }

            _animReportedClients.Add(rpcParams.Receive.SenderClientId);
            if (HaveAllConnectedClientsReportedAnim())
            {
                FinishResolvingMoveServer();
            }
        }

        /// <summary>
        /// 게임 종료 후 방장이 재시작을 요청합니다.
        /// </summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestRestartMatchRpc(RpcParams rpcParams = default)
        {
            if (!IsServer)
            {
                return;
            }

            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId)
            {
                return;
            }

            BeginMatchServer();
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BroadcastTurnEffectClientRpc(
            ulong actorClientId,
            int diceValue,
            int fromTile,
            int toTile,
            int scoreDelta,
            TileEffectType effectType,
            FixedString128Bytes summaryText)
        {
            string message = summaryText.ToString();
            TurnActionResolved?.Invoke(actorClientId, diceValue, fromTile, toTile, scoreDelta, effectType, message);
            LogMessageReceived?.Invoke(message);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BroadcastLogClientRpc(FixedString128Bytes logText)
        {
            LogMessageReceived?.Invoke(logText.ToString());
        }

        // =====================================================================
        // 서버 전용 FSM 로직 (if (IsServer))
        // =====================================================================

        private void HandleServerClientConnected(ulong clientId)
        {
            if (!IsServer)
            {
                return;
            }

            if (CurrentPhase.Value == TurnPhase.WaitingToStart)
            {
                RefreshWaitingRoomPlayerListServer();
                BroadcastLogClientRpc(new FixedString128Bytes($"플레이어 {clientId + 1} 참가 완료"));
            }
        }

        private void HandleServerClientDisconnected(ulong clientId)
        {
            if (!IsServer)
            {
                return;
            }

            // Lobby -> GameScene 구조에서는 RelaySessionManager가 이탈 시 전원 메인 메뉴 복귀를 담당합니다.
            // 단독 테스트 모드에서는 대기 리스트만 갱신하거나 게임 중이면 로그를 남깁니다.
            if (CurrentPhase.Value == TurnPhase.WaitingToStart)
            {
                RefreshWaitingRoomPlayerListServer();
            }
            else
            {
                BroadcastLogClientRpc(new FixedString128Bytes($"플레이어 {clientId + 1} 연결 끊김"));
            }
        }

        private void RefreshWaitingRoomPlayerListServer()
        {
            if (!IsServer || NetworkManager.Singleton == null)
            {
                return;
            }

            Players.Clear();
            var connectedIds = NetworkManager.Singleton.ConnectedClientsIds;
            for (int i = 0; i < connectedIds.Count; i++)
            {
                ulong cid = connectedIds[i];
                string displayName = ResolvePlayerDisplayNameServer(cid, i);
                Players.Add(new TurnPlayerNetState
                {
                    ClientId = cid,
                    DisplayName = new FixedString64Bytes(TruncateUtf8Safe(displayName, 40)),
                    TileIndex = 0,
                    Score = 0,
                    LapCount = 0,
                    ColorIndex = (byte)(i % 4),
                    HasRolledThisTurn = false
                });
            }
        }

        private void BeginMatchServer()
        {
            if (!IsServer || NetworkManager.Singleton == null)
            {
                return;
            }

            var participants = new List<(ulong clientId, string displayName)>();
            var connectedIds = NetworkManager.Singleton.ConnectedClientsIds;

            for (int i = 0; i < connectedIds.Count; i++)
            {
                ulong cid = connectedIds[i];
                participants.Add((cid, ResolvePlayerDisplayNameServer(cid, i)));
            }

            if (participants.Count == 0)
            {
                return;
            }

            int seed = Environment.TickCount ^ (int)(DateTime.UtcNow.Ticks & 0x7FFFFFFF);
            _rules.InitializeMatch(participants, seed, _shuffleTurnOrderOnStart);

            _pendingWinAfterAnim = false;
            _animReportedClients.Clear();
            LastDiceValue.Value = 0;
            WinnerClientId.Value = 0;
            MaxRounds.Value = _rules.Config.MaxRounds;

            SyncPlayersFromRulesServer();
            BroadcastLogClientRpc(new FixedString128Bytes($"=== 게임 시작! ({participants.Count}인 / 목표 {_rules.Config.TargetScore}점 또는 {_rules.Config.MaxRounds}라운드) ==="));
            EnterTurnStartServer();
        }

        private void EnterTurnStartServer()
        {
            var active = _rules.ActivePlayer;
            if (active == null)
            {
                return;
            }

            CurrentRound.Value = _rules.CurrentRound;
            ActiveTurnIndex.Value = _rules.CurrentTurnIndex;
            ActivePlayerClientId.Value = active.ClientId;
            CurrentPhase.Value = TurnPhase.TurnStart;
            PhaseDeadlineServerTime.Value = GetServerTime() + _rules.Config.TurnStartBannerSeconds;
            StatusBanner.Value = new FixedString128Bytes(TruncateUtf8Safe($"[라운드 {_rules.CurrentRound}] {active.DisplayName}의 턴 시작!", 90));
            SyncPlayersFromRulesServer();
        }

        private void EnterWaitForRollServer()
        {
            var active = _rules.ActivePlayer;
            if (active == null)
            {
                return;
            }

            CurrentPhase.Value = TurnPhase.WaitForRoll;
            PhaseDeadlineServerTime.Value = GetServerTime() + _rules.Config.RollTimeLimitSeconds;
            StatusBanner.Value = new FixedString128Bytes(TruncateUtf8Safe($"{active.DisplayName}: 주사위를 굴려주세요!", 90));
        }

        private void ExecuteRollInternalServer(ulong clientId, bool isAutoTimeout)
        {
            if (!_rules.ExecuteRoll(clientId, out TurnStepResult step))
            {
                return;
            }

            _animReportedClients.Clear();
            _pendingWinAfterAnim = step.ReachedTargetScore;

            LastDiceValue.Value = step.DiceValue;
            CurrentPhase.Value = TurnPhase.ResolvingMove;
            PhaseDeadlineServerTime.Value = GetServerTime() + _rules.Config.MoveAnimSafetyTimeoutSeconds;

            string prefix = isAutoTimeout ? "[시간초과 자동] " : string.Empty;
            string fullSummary = TruncateUtf8Safe(prefix + step.SummaryText, 110);
            StatusBanner.Value = new FixedString128Bytes(fullSummary);

            SyncPlayersFromRulesServer();

            BroadcastTurnEffectClientRpc(
                step.ActorClientId,
                step.DiceValue,
                step.FromTile,
                step.ToTile,
                step.ScoreDelta,
                step.TileEffect,
                new FixedString128Bytes(fullSummary));
        }

        private void FinishResolvingMoveServer()
        {
            if (CurrentPhase.Value != TurnPhase.ResolvingMove)
            {
                return;
            }

            if (_pendingWinAfterAnim)
            {
                ulong winner = ActivePlayerClientId.Value;
                EnterGameOverServer(winner, "목표 점수 달성!");
                return;
            }

            var active = _rules.ActivePlayer;
            CurrentPhase.Value = TurnPhase.WaitForEndTurn;
            PhaseDeadlineServerTime.Value = GetServerTime() + _rules.Config.EndTurnTimeLimitSeconds;
            StatusBanner.Value = new FixedString128Bytes(TruncateUtf8Safe($"{active.DisplayName}: 결과를 확인하고 턴을 종료하세요.", 90));
        }

        private void ExecuteEndTurnInternalServer(bool isAutoTimeout)
        {
            if (isAutoTimeout && _rules.ActivePlayer != null)
            {
                BroadcastLogClientRpc(new FixedString128Bytes(TruncateUtf8Safe($"{_rules.ActivePlayer.DisplayName} 턴 자동 종료", 90)));
            }

            _rules.AdvanceTurn(out bool roundCompleted, out bool matchFinished, out ulong winnerId);

            if (matchFinished)
            {
                EnterGameOverServer(winnerId, "모든 라운드 종료!");
                return;
            }

            if (roundCompleted)
            {
                int finishedRound = _rules.CurrentRound - 1;
                _rules.ApplyRoundBonusAll(out int bonus);
                SyncPlayersFromRulesServer();

                CurrentPhase.Value = TurnPhase.RoundBonus;
                CurrentRound.Value = _rules.CurrentRound;
                PhaseDeadlineServerTime.Value = GetServerTime() + _rules.Config.RoundBonusDisplaySeconds;

                string msg = $"라운드 {finishedRound} 종료! 전원 보너스 +{bonus}점 (미니게임 연결 지점)";
                StatusBanner.Value = new FixedString128Bytes(TruncateUtf8Safe(msg, 110));
                BroadcastLogClientRpc(new FixedString128Bytes(TruncateUtf8Safe(msg, 110)));

                OnRoundCompletedServer?.Invoke(finishedRound);
                return;
            }

            EnterTurnStartServer();
        }

        private void EnterGameOverServer(ulong winnerId, string reason)
        {
            WinnerClientId.Value = winnerId;
            CurrentPhase.Value = TurnPhase.GameOver;
            PhaseDeadlineServerTime.Value = 0d;

            var winner = _rules.FindPlayer(winnerId);
            string winnerName = winner != null ? winner.DisplayName : $"Player {winnerId + 1}";
            string banner = TruncateUtf8Safe($"게임 종료 ({reason}) 승자: {winnerName}!", 110);
            StatusBanner.Value = new FixedString128Bytes(banner);
            BroadcastLogClientRpc(new FixedString128Bytes(banner));
            SyncPlayersFromRulesServer();
        }

        private void SyncPlayersFromRulesServer()
        {
            var aliveIds = new HashSet<ulong>();
            for (int i = 0; i < _rules.Players.Count; i++)
            {
                aliveIds.Add(_rules.Players[i].ClientId);
            }

            for (int i = Players.Count - 1; i >= 0; i--)
            {
                if (!aliveIds.Contains(Players[i].ClientId))
                {
                    Players.RemoveAt(i);
                }
            }

            for (int i = 0; i < _rules.Players.Count; i++)
            {
                var p = _rules.Players[i];
                var updated = new TurnPlayerNetState
                {
                    ClientId = p.ClientId,
                    DisplayName = new FixedString64Bytes(TruncateUtf8Safe(p.DisplayName, 40)),
                    TileIndex = p.TileIndex,
                    Score = p.Score,
                    LapCount = p.LapCount,
                    ColorIndex = p.ColorIndex,
                    HasRolledThisTurn = p.HasRolledThisTurn
                };

                int existingIndex = -1;
                for (int j = 0; j < Players.Count; j++)
                {
                    if (Players[j].ClientId == p.ClientId)
                    {
                        existingIndex = j;
                        break;
                    }
                }

                if (existingIndex >= 0)
                {
                    if (!Players[existingIndex].Equals(updated))
                    {
                        Players[existingIndex] = updated;
                    }
                }
                else
                {
                    Players.Add(updated);
                }
            }
        }

        private bool HaveAllConnectedClientsReportedAnim()
        {
            if (NetworkManager.Singleton == null)
            {
                return true;
            }

            var connectedIds = NetworkManager.Singleton.ConnectedClientsIds;
            for (int i = 0; i < connectedIds.Count; i++)
            {
                if (!_animReportedClients.Contains(connectedIds[i]))
                {
                    return false;
                }
            }
            return connectedIds.Count > 0;
        }

        // =====================================================================
        // 유틸리티 및 기존 LobbyNetworkState 안전 연동(리플렉션)
        // =====================================================================

        public double GetServerTime()
        {
            if (NetworkManager.Singleton != null)
            {
                return NetworkManager.Singleton.ServerTime.Time;
            }
            return Time.unscaledTimeAsDouble;
        }

        public float GetRemainingPhaseSeconds()
        {
            if (PhaseDeadlineServerTime.Value <= 0d)
            {
                return 0f;
            }
            double rem = PhaseDeadlineServerTime.Value - GetServerTime();
            return rem > 0d ? (float)rem : 0f;
        }

        public bool IsLocalPlayersTurn()
        {
            return NetworkManager.Singleton != null
                   && IsSpawned
                   && NetworkManager.Singleton.LocalClientId == ActivePlayerClientId.Value;
        }

        public TileEffectType GetBoardTileEffect(int tileIndex)
        {
            if (_rules != null)
            {
                return _rules.GetTileEffect(tileIndex);
            }

            // 클라이언트에서도 동일한 보드 레이아웃 조회용
            var preview = new TurnRulesEngine(_config);
            return preview.GetTileEffect(tileIndex);
        }

        public void LeaveToMainMenuLocal()
        {
            if (NetworkManager.Singleton != null &&
                (NetworkManager.Singleton.IsListening || NetworkManager.Singleton.IsClient || NetworkManager.Singleton.IsServer))
            {
                NetworkManager.Singleton.Shutdown();
            }

            if (Application.CanStreamedLevelBeLoaded(_mainMenuSceneName))
            {
                SceneManager.LoadScene(_mainMenuSceneName, LoadSceneMode.Single);
            }
            else
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name, LoadSceneMode.Single);
            }
        }

        private string ResolvePlayerDisplayNameServer(ulong clientId, int slotIndex)
        {
            if (TryGetLobbyNickname(clientId, out string lobbyName) && !string.IsNullOrWhiteSpace(lobbyName))
            {
                return lobbyName;
            }

            if (NetworkManager.Singleton != null && clientId == NetworkManager.ServerClientId)
            {
                return $"방장 (P{slotIndex + 1})";
            }

            return $"플레이어 {slotIndex + 1}";
        }

        private static NetworkBehaviour DetectLobbyNetworkState()
        {
            var behaviours = FindObjectsByType<NetworkBehaviour>(FindObjectsSortMode.None);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] != null && behaviours[i].GetType().Name == "LobbyNetworkState")
                {
                    return behaviours[i];
                }
            }
            return null;
        }

        private static bool TryGetLobbyNickname(ulong clientId, out string nickname)
        {
            nickname = null;
            var lobbyState = DetectLobbyNetworkState();
            if (lobbyState == null)
            {
                return false;
            }

            try
            {
                Type t = lobbyState.GetType();
                object playersObj = t.GetProperty("Players", BindingFlags.Public | BindingFlags.Instance)?.GetValue(lobbyState)
                                    ?? t.GetField("Players", BindingFlags.Public | BindingFlags.Instance)?.GetValue(lobbyState);

                if (playersObj is IEnumerable enumerable)
                {
                    foreach (object entry in enumerable)
                    {
                        if (entry == null) continue;
                        Type et = entry.GetType();
                        object idObj = et.GetField("ClientId")?.GetValue(entry) ?? et.GetProperty("ClientId")?.GetValue(entry);
                        if (idObj is ulong entryId && entryId == clientId)
                        {
                            object nameObj = et.GetField("Nickname")?.GetValue(entry)
                                             ?? et.GetProperty("Nickname")?.GetValue(entry)
                                             ?? et.GetField("PlayerName")?.GetValue(entry)
                                             ?? et.GetProperty("PlayerName")?.GetValue(entry)
                                             ?? et.GetField("DisplayName")?.GetValue(entry)
                                             ?? et.GetProperty("DisplayName")?.GetValue(entry);

                            if (nameObj != null)
                            {
                                string s = nameObj.ToString();
                                if (!string.IsNullOrWhiteSpace(s))
                                {
                                    nickname = s;
                                    return true;
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                // LobbyNetworkState 내부 구조가 다르더라도 안전하게 기본 닉네임으로 폴백
            }

            return false;
        }

        private static string TruncateUtf8Safe(string text, int maxChars)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            return text.Length <= maxChars ? text : text.Substring(0, maxChars);
        }

        private void HandlePhaseChanged(TurnPhase previousValue, TurnPhase newValue) => NotifyStateChanged();
        private void HandleIntChanged(int previousValue, int newValue) => NotifyStateChanged();
        private void HandleUlongChanged(ulong previousValue, ulong newValue) => NotifyStateChanged();
        private void HandleDoubleChanged(double previousValue, double newValue) => NotifyStateChanged();
        private void HandleBannerChanged(FixedString128Bytes previousValue, FixedString128Bytes newValue) => NotifyStateChanged();
        private void HandlePlayersListChanged(NetworkListEvent<TurnPlayerNetState> changeEvent) => NotifyStateChanged();

        private void NotifyStateChanged()
        {
            StateChanged?.Invoke();
        }
    }
}
