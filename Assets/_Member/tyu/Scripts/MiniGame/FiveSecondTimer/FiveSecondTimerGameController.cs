using System;
using BoardGameRelayLobby;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class FiveSecondTimerGameController : NetworkBehaviour
    {
        [Header("게임 규칙")]
        [SerializeField] private FiveSecondTimerConfig config = new FiveSecondTimerConfig
        {
            TargetSeconds = 5f,
            CountdownDuration = 3f,
            MaxDuration = 10f,
            ClearVisibleUntilSeconds = 1f,
            FullyHiddenAtSeconds = 2f
        };

        [Header("고정 간격 중앙 정렬 배치")]
        [SerializeField] private Vector3 layoutOrigin = new Vector3(0f, 1f, 0f);
        [SerializeField] private float fixedParticipantSpacing = 3.2f;
        [SerializeField] private FiveSecondTimerParticipantView[] participantSlots = new FiveSecondTimerParticipantView[FiveSecondTimerMatchRules.MaxPlayers];

        [Header("입력")]
        [SerializeField] private LocalSpaceInputSource localSpaceInput;

        private static readonly Color[] SlotColors =
        {
            new Color(0.22f, 0.62f, 0.98f, 1f),
            new Color(0.95f, 0.42f, 0.34f, 1f),
            new Color(0.25f, 0.80f, 0.48f, 1f),
            new Color(0.95f, 0.74f, 0.20f, 1f)
        };

        public readonly NetworkVariable<FiveSecondTimerPhase> Phase =
            new NetworkVariable<FiveSecondTimerPhase>(FiveSecondTimerPhase.Idle);

        public readonly NetworkVariable<FiveSecondTimerEndReason> EndReason =
            new NetworkVariable<FiveSecondTimerEndReason>(FiveSecondTimerEndReason.None);

        public readonly NetworkVariable<double> PhaseStartServerTime =
            new NetworkVariable<double>(0.0);

        public readonly NetworkVariable<double> PhaseEndServerTime =
            new NetworkVariable<double>(0.0);

        public NetworkList<FiveSecondTimerPlayerState> Players { get; private set; }

        public static FiveSecondTimerGameController ActiveInstance { get; private set; }
        public static event Action<FiveSecondTimerGameController> ActiveInstanceChanged;

        public event Action StateChanged;

        private FiveSecondTimerMatchRules rules;
        private IParticipantLayoutStrategy layoutStrategy;
        private IFiveSecondActionInput inputSource;
        private FiveSecondTimerPhase lastObservedPhase = FiveSecondTimerPhase.Idle;
        private bool layoutInitialized;

        public FiveSecondTimerConfig Config => config;
        public FiveSecondTimerPhase CurrentPhase => IsSpawned ? Phase.Value : FiveSecondTimerPhase.Idle;
        public FiveSecondTimerEndReason CurrentEndReason => IsSpawned ? EndReason.Value : FiveSecondTimerEndReason.None;
        public int ActivePlayerCount => Players != null ? Players.Count : 0;

        public float CountdownRemainingSeconds
        {
            get
            {
                if (!IsSpawned || Phase.Value != FiveSecondTimerPhase.Countdown)
                    return 0f;

                double remaining = PhaseEndServerTime.Value - NetworkManager.ServerTime.Time;
                return Mathf.Max(0f, (float)remaining);
            }
        }

        public float PlayElapsedSeconds
        {
            get
            {
                if (!IsSpawned || Phase.Value != FiveSecondTimerPhase.Playing)
                    return 0f;

                double elapsed = NetworkManager.ServerTime.Time - PhaseStartServerTime.Value;
                return Mathf.Clamp((float)elapsed, 0f, config.MaxDuration);
            }
        }

        public float PlayRemainingSeconds
        {
            get
            {
                if (!IsSpawned || Phase.Value != FiveSecondTimerPhase.Playing)
                    return 0f;

                double remaining = PhaseEndServerTime.Value - NetworkManager.ServerTime.Time;
                return Mathf.Max(0f, (float)remaining);
            }
        }

        private void Awake()
        {
            Players = new NetworkList<FiveSecondTimerPlayerState>();
            layoutStrategy = new FixedSpacingHorizontalLayout(fixedParticipantSpacing);

            if (localSpaceInput == null)
                localSpaceInput = GetComponent<LocalSpaceInputSource>();

            inputSource = localSpaceInput;
            HideAllSlots();
        }

        public override void OnDestroy()
        {
            Players?.Dispose();
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            ResolveStageRigBindings();
            layoutStrategy = new FixedSpacingHorizontalLayout(fixedParticipantSpacing);
            layoutInitialized = false;

            ActiveInstance = this;

            Phase.OnValueChanged += HandlePhaseChanged;
            EndReason.OnValueChanged += HandleEndReasonChanged;
            PhaseStartServerTime.OnValueChanged += HandleTimeChanged;
            PhaseEndServerTime.OnValueChanged += HandleTimeChanged;
            Players.OnListChanged += HandlePlayersChanged;

            if (IsServer)
            {
                rules = new FiveSecondTimerMatchRules(config);
                NetworkManager.OnClientConnectedCallback += HandleClientConnected;
                NetworkManager.OnClientDisconnectCallback += HandleClientDisconnected;

                RegisterAllConnectedClients();
                SyncServerRulesToNetwork();
            }

            lastObservedPhase = Phase.Value;
            inputSource?.ClearBufferedInput();
            SyncParticipantViews(immediate: true);
            ActiveInstanceChanged?.Invoke(this);
            StateChanged?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            Phase.OnValueChanged -= HandlePhaseChanged;
            EndReason.OnValueChanged -= HandleEndReasonChanged;
            PhaseStartServerTime.OnValueChanged -= HandleTimeChanged;
            PhaseEndServerTime.OnValueChanged -= HandleTimeChanged;
            Players.OnListChanged -= HandlePlayersChanged;

            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= HandleClientConnected;
                NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            }

            if (ActiveInstance == this)
            {
                ActiveInstance = null;
                ActiveInstanceChanged?.Invoke(null);
            }

            inputSource?.ClearBufferedInput();
            HideAllSlots();
            StateChanged?.Invoke();
        }

        private void ResolveStageRigBindings()
        {
            FiveSecondTimerStageRig rig = FiveSecondTimerStageRig.Instance;
            if (rig == null)
                rig = FindAnyObjectByType<FiveSecondTimerStageRig>();

            if (rig == null)
                return;

            layoutOrigin = rig.LayoutOrigin;
            fixedParticipantSpacing = rig.FixedParticipantSpacing;
            participantSlots = rig.ParticipantSlots;
        }

        private void Update()
        {
            if (!IsSpawned)
                return;

            if (IsServer && rules != null)
            {
                if (rules.EvaluateTime(NetworkManager.ServerTime.Time))
                {
                    SyncServerRulesToNetwork();
                }
            }

            ProcessLocalSpaceInput();
        }

        public bool TryGetLocalPlayerState(out FiveSecondTimerPlayerState state)
        {
            state = default;
            if (!IsSpawned || NetworkManager == null || Players == null)
                return false;

            ulong localId = NetworkManager.LocalClientId;
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ClientId == localId)
                {
                    state = Players[i];
                    return true;
                }
            }

            return false;
        }

        public int CountReadyPlayers()
        {
            if (Players == null)
                return 0;

            int count = 0;
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].IsReady)
                    count++;
            }
            return count;
        }

        public int CountSubmittedPlayers()
        {
            if (Players == null)
                return 0;

            int count = 0;
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].HasSubmitted)
                    count++;
            }
            return count;
        }

        public FiveSecondTimerParticipantView GetParticipantView(int slotIndex)
        {
            if (participantSlots == null || slotIndex < 0 || slotIndex >= participantSlots.Length)
                return null;

            return participantSlots[slotIndex];
        }

        public static Color GetSlotColor(int slotIndex)
        {
            if (slotIndex < 0)
                return SlotColors[0];
            return SlotColors[slotIndex % SlotColors.Length];
        }

        public bool TriggerLocalSpaceAction()
        {
            if (!IsSpawned || !IsClient)
                return false;

            FiveSecondTimerPhase phase = Phase.Value;
            if (phase != FiveSecondTimerPhase.WaitingReady && phase != FiveSecondTimerPhase.Playing)
                return false;

            if (!TryGetLocalPlayerState(out FiveSecondTimerPlayerState localState))
                return false;

            if (phase == FiveSecondTimerPhase.WaitingReady && localState.IsReady)
                return false;

            if (phase == FiveSecondTimerPhase.Playing && (localState.HasSubmitted || localState.IsTimedOut))
                return false;

            SubmitSpaceActionRpc();
            return true;
        }

        public void RequestRestartRound()
        {
            if (!IsSpawned || !IsServer)
                return;

            RequestResetRoundRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SubmitSpaceActionRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || rules == null)
                return;

            ulong senderId = rpcParams.Receive.SenderClientId;
            double now = NetworkManager.ServerTime.Time;
            bool changed = false;

            if (rules.Phase == FiveSecondTimerPhase.WaitingReady)
            {
                changed = rules.TryMarkReady(senderId, now);
            }
            else if (rules.Phase == FiveSecondTimerPhase.Playing)
            {
                changed = rules.TrySubmitStop(senderId, now);
            }

            if (changed)
            {
                SyncServerRulesToNetwork();
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestResetRoundRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || rules == null)
                return;

            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId)
                return;

            rules.ResetToWaiting();
            RegisterAllConnectedClients();
            SyncServerRulesToNetwork();
        }

        private void ProcessLocalSpaceInput()
        {
            if (inputSource == null)
                return;

            FiveSecondTimerPhase phase = Phase.Value;
            if (phase != FiveSecondTimerPhase.WaitingReady && phase != FiveSecondTimerPhase.Playing)
            {
                inputSource.ClearBufferedInput();
                return;
            }

            if (!inputSource.ConsumeSpacePressed())
                return;

            TriggerLocalSpaceAction();
        }

        private void RegisterAllConnectedClients()
        {
            if (NetworkManager == null || rules == null)
                return;

            for (int i = 0; i < NetworkManager.ConnectedClientsIds.Count; i++)
            {
                ulong clientId = NetworkManager.ConnectedClientsIds[i];
                string displayName = ResolveDisplayName(clientId, rules.Participants.Count);
                rules.TryAddParticipant(clientId, displayName);
            }
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (!IsServer || rules == null)
                return;

            string displayName = ResolveDisplayName(clientId, rules.Participants.Count);
            if (rules.TryAddParticipant(clientId, displayName))
            {
                SyncServerRulesToNetwork();
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (!IsServer || rules == null || NetworkManager == null || NetworkManager.ShutdownInProgress)
                return;

            if (rules.RemoveParticipant(clientId, NetworkManager.ServerTime.Time))
            {
                SyncServerRulesToNetwork();
            }
        }

        private void SyncServerRulesToNetwork()
        {
            if (!IsServer || rules == null)
                return;

            bool revealRecords = rules.Phase == FiveSecondTimerPhase.Ended;

            PhaseStartServerTime.Value = rules.PhaseStartServerTime;
            PhaseEndServerTime.Value = rules.PhaseEndServerTime;
            EndReason.Value = rules.EndReason;
            Phase.Value = rules.Phase;

            Players.Clear();
            for (int i = 0; i < rules.Participants.Count; i++)
            {
                FiveSecondTimerParticipantRecord record = rules.Participants[i];
                Players.Add(new FiveSecondTimerPlayerState
                {
                    ClientId = record.ClientId,
                    DisplayName = new FixedString64Bytes(record.DisplayName),
                    Slot = (byte)record.Slot,
                    IsReady = record.IsReady,
                    HasSubmitted = record.HasSubmitted,
                    IsTimedOut = record.IsTimedOut,
                    RecordedSeconds = revealRecords ? record.RecordedSeconds : -1f,
                    AbsErrorSeconds = revealRecords ? record.AbsErrorSeconds : -1f
                });
            }

            SyncParticipantViews(immediate: !layoutInitialized);
            StateChanged?.Invoke();
        }

        private void HandlePhaseChanged(FiveSecondTimerPhase previous, FiveSecondTimerPhase current)
        {
            if (lastObservedPhase != current)
            {
                lastObservedPhase = current;
                inputSource?.ClearBufferedInput();
            }

            SyncParticipantViews(immediate: false);
            StateChanged?.Invoke();
        }

        private void HandleEndReasonChanged(FiveSecondTimerEndReason _, FiveSecondTimerEndReason __)
        {
            StateChanged?.Invoke();
        }

        private void HandleTimeChanged(double _, double __)
        {
            StateChanged?.Invoke();
        }

        private void HandlePlayersChanged(NetworkListEvent<FiveSecondTimerPlayerState> _)
        {
            SyncParticipantViews(immediate: !layoutInitialized);
            StateChanged?.Invoke();
        }

        private void SyncParticipantViews(bool immediate)
        {
            if (participantSlots == null)
                return;

            int activeCount = Players != null ? Players.Count : 0;
            FiveSecondTimerPhase phase = CurrentPhase;

            for (int i = 0; i < participantSlots.Length; i++)
            {
                FiveSecondTimerParticipantView view = participantSlots[i];
                if (view == null)
                    continue;

                if (i >= activeCount)
                {
                    view.gameObject.SetActive(false);
                    continue;
                }

                FiveSecondTimerPlayerState playerState = Players[i];
                if (!view.gameObject.activeSelf)
                {
                    view.gameObject.SetActive(true);
                    immediate = true;
                }

                Vector3 slotPosition = layoutStrategy.CalculatePosition(i, activeCount, layoutOrigin);
                view.SetTargetPosition(slotPosition, immediate);
                view.ApplyVisualState(GetSlotColor(i), phase, playerState);
            }

            if (activeCount > 0)
                layoutInitialized = true;
        }

        private void HideAllSlots()
        {
            if (participantSlots == null)
                return;

            for (int i = 0; i < participantSlots.Length; i++)
            {
                if (participantSlots[i] != null)
                    participantSlots[i].gameObject.SetActive(false);
            }
        }

        private static string ResolveDisplayName(ulong clientId, int fallbackIndex)
        {
            LobbyNetworkState lobby = LobbyNetworkState.Instance;
            if (lobby != null)
            {
                for (int i = 0; i < lobby.Players.Count; i++)
                {
                    LobbyPlayerState player = lobby.Players[i];
                    if (player.ClientId == clientId && player.PlayerName.Length > 0)
                        return player.PlayerName.ToString();
                }
            }

            return $"플레이어 {fallbackIndex + 1}";
        }
    }
}
