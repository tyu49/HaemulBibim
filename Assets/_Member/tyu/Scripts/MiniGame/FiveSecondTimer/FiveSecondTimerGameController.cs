using System;
using BoardGameRelayLobby;
using HaemulBibim.Board;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class FiveSecondTimerGameController : NetworkBehaviour, ISceneMiniGame
    {
        [Header("게임 규칙")]
        [SerializeField] private FiveSecondTimerConfig config = new FiveSecondTimerConfig
        {
            TargetSeconds = 5f,
            CountdownDuration = 3f,
            MaxDuration = 10f,
            ClearVisibleUntilSeconds = 1f,
            FullyHiddenAtSeconds = 2f,
            ResultRevealDuration = 3f,
            TieToleranceSeconds = 0.001f,
            AllSubmittedRevealDelay = 2f
        };

        [Tooltip("이 시간(초) 안에 준비하지 않은 사람은 준비한 것으로 본다. 인트로 시간을 포함한다.")]
        [SerializeField] private float readyLimitSeconds = 20f;

        [Header("고정 간격 중앙 정렬 배치")]
        [SerializeField] private Vector3 layoutOrigin = new Vector3(0f, 0.4f, 0f);
        [SerializeField] private Vector3 layoutAxis = new Vector3(-1f, 0f, 0f);
        [SerializeField] private float fixedParticipantSpacing = 2.4f;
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

        public readonly NetworkVariable<int> CurrentRound =
            new NetworkVariable<int>(1);

        public readonly NetworkVariable<bool> IsAllTiedThisRound =
            new NetworkVariable<bool>(false);

        public NetworkList<FiveSecondTimerPlayerState> Players { get; private set; }

        public static FiveSecondTimerGameController ActiveInstance { get; private set; }
        public static event Action<FiveSecondTimerGameController> ActiveInstanceChanged;
        public static System.Collections.Generic.List<FiveSecondTimerResultEntry> LastMatchResults { get; private set; }
            = new System.Collections.Generic.List<FiveSecondTimerResultEntry>(FiveSecondTimerMatchRules.MaxPlayers);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ActiveInstance = null;
            ActiveInstanceChanged = null;
            LastMatchResults = new System.Collections.Generic.List<FiveSecondTimerResultEntry>(FiveSecondTimerMatchRules.MaxPlayers);
        }

        public event Action StateChanged;
        public event Action<System.Collections.Generic.IReadOnlyList<FiveSecondTimerResultEntry>> MatchFinished;

        private FiveSecondTimerMatchRules rules;
        private IParticipantLayoutStrategy layoutStrategy;
        private IFiveSecondActionInput inputSource;
        private FiveSecondTimerPhase lastObservedPhase = FiveSecondTimerPhase.Idle;
        private int lastCountdownTickSec = -1;
        private bool layoutInitialized;
        private LobbyNetworkState subscribedLobby;
        private bool serverEliminationInProgress;
        private bool serverEliminationDoneForCurrentReveal;
        private Coroutine serverEliminationRoutine;
        private float waitedForReady;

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
            layoutStrategy = new FixedSpacingHorizontalLayout(fixedParticipantSpacing, layoutAxis);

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
            layoutStrategy = new FixedSpacingHorizontalLayout(fixedParticipantSpacing, layoutAxis);
            layoutInitialized = false;

            ActiveInstance = this;

            Phase.OnValueChanged += HandlePhaseChanged;
            EndReason.OnValueChanged += HandleEndReasonChanged;
            PhaseStartServerTime.OnValueChanged += HandleTimeChanged;
            PhaseEndServerTime.OnValueChanged += HandleTimeChanged;
            CurrentRound.OnValueChanged += HandleIntChanged;
            IsAllTiedThisRound.OnValueChanged += HandleBoolChanged;
            Players.OnListChanged += HandlePlayersChanged;

            if (IsServer)
            {
                rules = new FiveSecondTimerMatchRules(config);
                NetworkManager.OnClientConnectedCallback += HandleClientConnected;
                NetworkManager.OnClientDisconnectCallback += HandleClientDisconnected;

                RegisterAllConnectedClients();
                SyncServerRulesToNetwork();
            }

            SubscribeLobbyChanges();

            if (IsClient)
            {
                string localNickname = ResolveLocalNickname();
                if (!string.IsNullOrWhiteSpace(localNickname))
                    ReportNicknameRpc(new FixedString64Bytes(localNickname));
            }

            lastObservedPhase = Phase.Value;
            inputSource?.ClearBufferedInput();
            SyncParticipantViews(immediate: true);
            ActiveInstanceChanged?.Invoke(this);
            StateChanged?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            UnsubscribeLobbyChanges();

            Phase.OnValueChanged -= HandlePhaseChanged;
            EndReason.OnValueChanged -= HandleEndReasonChanged;
            PhaseStartServerTime.OnValueChanged -= HandleTimeChanged;
            PhaseEndServerTime.OnValueChanged -= HandleTimeChanged;
            CurrentRound.OnValueChanged -= HandleIntChanged;
            IsAllTiedThisRound.OnValueChanged -= HandleBoolChanged;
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
            FiveSecondTimerAudio.Instance?.StopPlayingTickLoop();
            HideAllSlots();
            StateChanged?.Invoke();
        }

        public void NotifyStageRigReady(FiveSecondTimerStageRig rig)
        {
            if (rig == null)
                return;

            layoutOrigin = rig.LayoutOrigin;
            layoutAxis = rig.LayoutAxis;
            fixedParticipantSpacing = rig.FixedParticipantSpacing;
            participantSlots = rig.ParticipantSlots;
            layoutStrategy = new FixedSpacingHorizontalLayout(fixedParticipantSpacing, layoutAxis);
            layoutInitialized = false;

            if (IsSpawned)
                SyncParticipantViews(immediate: true);
        }

        private void ResolveStageRigBindings()
        {
            FiveSecondTimerStageRig rig = FiveSecondTimerStageRig.Instance;
            if (rig == null)
                rig = FindAnyObjectByType<FiveSecondTimerStageRig>();

            if (rig == null)
                return;

            layoutOrigin = rig.LayoutOrigin;
            layoutAxis = rig.LayoutAxis;
            fixedParticipantSpacing = rig.FixedParticipantSpacing;
            participantSlots = rig.ParticipantSlots;
        }

        private void Update()
        {
            if (!IsSpawned)
                return;

            if (subscribedLobby == null && LobbyNetworkState.Instance != null)
            {
                SubscribeLobbyChanges();
                RefreshNicknamesFromLobby();
            }

            if (IsServer && rules != null) ReadyLateParticipants();

            if (IsServer && rules != null && !serverEliminationInProgress)
            {
                // ResultReveal 종료 시점에 탈락자가 있다면 먼저 랜덤 데스모션을 끝까지 재생한 뒤 라운드를 진행
                double now = NetworkManager.ServerTime.Time;
                if (rules.Phase == FiveSecondTimerPhase.ResultReveal
                    && !rules.IsAllTiedThisRound
                    && !serverEliminationDoneForCurrentReveal
                    && now >= rules.PhaseEndServerTime
                    && TryFindRoundLoser(out ulong loserClientId, out int loserSlot))
                {
                    StartServerEliminationSequence(loserClientId, loserSlot);
                }
                else if (rules.EvaluateTime(now))
                {
                    if (rules.Phase != FiveSecondTimerPhase.ResultReveal)
                        serverEliminationDoneForCurrentReveal = false;
                    SyncServerRulesToNetwork();
                }
            }

            ProcessLocalSpaceInput();
            UpdateLiveParticipantBoards();
            UpdateCountdownAudio();
        }

        // 자리를 비운 사람 때문에 보드게임이 멈추지 않게 한다.
        private void ReadyLateParticipants()
        {
            waitedForReady = rules.Phase == FiveSecondTimerPhase.WaitingReady ? waitedForReady + Time.unscaledDeltaTime : 0f;
            if (waitedForReady < readyLimitSeconds)
                return;

            for (int i = 0; i < rules.Participants.Count; i++)
                rules.TryMarkReady(rules.Participants[i].ClientId, NetworkManager.ServerTime.Time);
            SyncServerRulesToNetwork();
        }

        public bool TryGetRanks(out ulong[] clientIds, out int[] ranks)
        {
            clientIds = null;
            ranks = null;
            if (rules == null || rules.Phase != FiveSecondTimerPhase.Ended)
                return false;

            System.Collections.Generic.List<FiveSecondTimerResultEntry> results = rules.BuildFinalRankings();
            clientIds = results.ConvertAll(result => result.ClientId).ToArray();
            ranks = results.ConvertAll(result => result.FinalRank).ToArray();
            return true;
        }

        private void UpdateCountdownAudio()
        {
            if (!IsSpawned || Phase.Value != FiveSecondTimerPhase.Countdown)
            {
                lastCountdownTickSec = -1;
                return;
            }

            int ceilSec = Mathf.CeilToInt(CountdownRemainingSeconds);
            if (ceilSec > 0 && ceilSec != lastCountdownTickSec)
            {
                lastCountdownTickSec = ceilSec;
                FiveSecondTimerAudio.Instance?.PlayCountdownTick(ceilSec);
            }
        }

        private void UpdateLiveParticipantBoards()
        {
            if (participantSlots == null || Players == null)
                return;

            FiveSecondTimerPhase phase = Phase.Value;
            if (phase != FiveSecondTimerPhase.Countdown && phase != FiveSecondTimerPhase.Playing)
                return;

            float cdRem = CountdownRemainingSeconds;
            float elapsed = PlayElapsedSeconds;
            int activeCount = Players.Count;

            for (int i = 0; i < participantSlots.Length && i < activeCount; i++)
            {
                FiveSecondTimerParticipantView view = participantSlots[i];
                if (view != null && view.gameObject.activeSelf)
                    view.UpdateLiveBoardDisplay(phase, cdRem, elapsed, config);
            }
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

        public int CountAlivePlayers()
        {
            if (Players == null)
                return 0;

            int count = 0;
            for (int i = 0; i < Players.Count; i++)
            {
                if (!Players[i].IsEliminated)
                    count++;
            }
            return count;
        }

        public int CountReadyPlayers()
        {
            if (Players == null)
                return 0;

            int count = 0;
            for (int i = 0; i < Players.Count; i++)
            {
                if (!Players[i].IsEliminated && Players[i].IsReady)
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
                if (!Players[i].IsEliminated && Players[i].HasSubmitted)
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

        /// <summary>몸 색. 로비 없이 테스트할 때는 자리 색이다.</summary>
        public static Color BodyColorOf(ulong clientId, int slotIndex)
        {
            LobbyNetworkState lobby = LobbyNetworkState.Instance;
            return lobby != null && lobby.TryGetLook(clientId, out PlayerLook look)
                ? PlayerLookCatalog.Instance.Bodies[PlayerLookCatalog.Instance.Validate(look).Body]
                : GetSlotColor(slotIndex);
        }

        public bool TriggerLocalSpaceAction()
        {
            if (!CanPress)
                return false;

            SubmitSpaceActionRpc();
            return true;
        }

        /// <summary>지금 버저를 누를 수 있는지(준비하거나 시계를 멈출 차례)</summary>
        public bool CanPress => CheckPress();

        private bool CheckPress()
        {
            if (!IsSpawned || !IsClient)
                return false;

            if (FiveSecondTimerIntroCamera.Instance != null && FiveSecondTimerIntroCamera.Instance.IsPlaying)
                return false;

            if (FiveSecondTimerIntroGuidePopup.Instance != null && FiveSecondTimerIntroGuidePopup.Instance.IsShowing)
                return false;

            FiveSecondTimerPhase phase = Phase.Value;
            if (phase != FiveSecondTimerPhase.WaitingReady && phase != FiveSecondTimerPhase.Playing)
                return false;

            if (!TryGetLocalPlayerState(out FiveSecondTimerPlayerState localState))
                return false;

            if (phase == FiveSecondTimerPhase.WaitingReady && localState.IsReady)
                return false;

            return phase != FiveSecondTimerPhase.Playing || !localState.IsEliminated && !localState.HasSubmitted && !localState.IsTimedOut;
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
        public void ReportNicknameRpc(FixedString64Bytes nickname, RpcParams rpcParams = default)
        {
            if (!IsServer || rules == null)
                return;

            ulong senderId = rpcParams.Receive.SenderClientId;
            string lobbyName = TryFindLobbyName(senderId);
            string resolved = !string.IsNullOrWhiteSpace(lobbyName)
                ? lobbyName
                : SessionNotice.SanitizeNickname(nickname.ToString());

            // 씬 스폰 시점에 누락된 참가자가 있더라도 닉네임 보고 시 자동 등록 보강
            bool changed = rules.TryAddParticipant(senderId, resolved);
            if (rules.TryUpdateDisplayName(senderId, resolved))
                changed = true;

            if (changed)
                SyncServerRulesToNetwork();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestResetRoundRpc(RpcParams rpcParams = default)
        {
            if (!IsServer || rules == null)
                return;

            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId)
                return;

            StopServerEliminationIfRunning();
            ResetAllDefeatEffectsRpc();
            rules.ResetToWaiting();
            RegisterAllConnectedClients();
            SyncServerRulesToNetwork();
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlayEliminationEffectRpc(ulong targetClientId, byte effectType)
        {
            if (participantSlots == null || Players == null)
                return;

            for (int i = 0; i < Players.Count && i < participantSlots.Length; i++)
            {
                if (Players[i].ClientId != targetClientId)
                    continue;

                FiveSecondTimerParticipantView view = participantSlots[i];
                if (view != null)
                    view.PlayDefeatEffect((FiveSecondTimerDefeatEffectType)effectType);
                break;
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ResetAllDefeatEffectsRpc()
        {
            if (participantSlots == null)
                return;

            for (int i = 0; i < participantSlots.Length; i++)
            {
                if (participantSlots[i] != null)
                    participantSlots[i].ResetDefeatEffect();
            }
        }

        private bool TryFindRoundLoser(out ulong loserClientId, out int loserSlot)
        {
            loserClientId = 0;
            loserSlot = -1;
            if (rules == null)
                return false;

            for (int i = 0; i < rules.Participants.Count; i++)
            {
                var p = rules.Participants[i];
                if (!p.IsEliminated && p.IsRoundLoser)
                {
                    loserClientId = p.ClientId;
                    loserSlot = i;
                    return true;
                }
            }
            return false;
        }

        private static readonly FiveSecondTimerDefeatEffectType[] RandomDefeatEffectPool =
        {
            FiveSecondTimerDefeatEffectType.BlackHole,
            FiveSecondTimerDefeatEffectType.RoadRoller,
            FiveSecondTimerDefeatEffectType.AngelAscension,
            FiveSecondTimerDefeatEffectType.TruckHit
        };

        private void StartServerEliminationSequence(ulong loserClientId, int loserSlot)
        {
            StopServerEliminationIfRunning();
            serverEliminationInProgress = true;
            serverEliminationDoneForCurrentReveal = true;

            // 블랙홀/로드롤러/천사 승천/트럭 충돌 4종 중 랜덤 선택 (플레이어 순서 무관)
            var chosenEffect = RandomDefeatEffectPool[UnityEngine.Random.Range(0, RandomDefeatEffectPool.Length)];
            float waitDuration = 4.5f;
            if (participantSlots != null && loserSlot >= 0 && loserSlot < participantSlots.Length && participantSlots[loserSlot] != null)
                waitDuration = participantSlots[loserSlot].GetDefeatEffectDuration(chosenEffect);

            PlayEliminationEffectRpc(loserClientId, (byte)chosenEffect);
            serverEliminationRoutine = StartCoroutine(ServerWaitEliminationRoutine(waitDuration + 0.25f));
        }

        private System.Collections.IEnumerator ServerWaitEliminationRoutine(float duration)
        {
            yield return new WaitForSeconds(Mathf.Max(0.5f, duration));
            serverEliminationInProgress = false;
            serverEliminationRoutine = null;

            if (IsSpawned && IsServer && rules != null)
            {
                rules.EvaluateTime(NetworkManager.ServerTime.Time);
                serverEliminationDoneForCurrentReveal = false;
                SyncServerRulesToNetwork();
            }
        }

        private void StopServerEliminationIfRunning()
        {
            if (serverEliminationRoutine != null)
            {
                StopCoroutine(serverEliminationRoutine);
                serverEliminationRoutine = null;
            }
            serverEliminationInProgress = false;
            serverEliminationDoneForCurrentReveal = false;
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

            bool revealRecords = rules.Phase == FiveSecondTimerPhase.ResultReveal || rules.Phase == FiveSecondTimerPhase.Ended;

            PhaseStartServerTime.Value = rules.PhaseStartServerTime;
            PhaseEndServerTime.Value = rules.PhaseEndServerTime;
            CurrentRound.Value = rules.CurrentRound;
            IsAllTiedThisRound.Value = rules.IsAllTiedThisRound;
            EndReason.Value = rules.EndReason;
            Phase.Value = rules.Phase;

            // 인플레이스 갱신: Clear+Add 시 Count가 0→1→2로 흔들려 호스트 캐릭터가 좌우로 튀는 버그 방지
            int targetCount = rules.Participants.Count;
            while (Players.Count > targetCount)
                Players.RemoveAt(Players.Count - 1);

            for (int i = 0; i < targetCount; i++)
            {
                FiveSecondTimerParticipantRecord record = rules.Participants[i];
                var nextState = new FiveSecondTimerPlayerState
                {
                    ClientId = record.ClientId,
                    DisplayName = new FixedString64Bytes(record.DisplayName),
                    Slot = (byte)record.Slot,
                    IsReady = record.IsReady,
                    HasSubmitted = record.HasSubmitted,
                    IsTimedOut = record.IsTimedOut,
                    IsEliminated = record.IsEliminated,
                    IsRoundLoser = record.IsRoundLoser,
                    FinalRank = (byte)record.FinalRank,
                    RecordedSeconds = revealRecords ? record.RecordedSeconds : -1f,
                    AbsErrorSeconds = revealRecords ? record.AbsErrorSeconds : -1f
                };

                if (i < Players.Count)
                {
                    if (!Players[i].Equals(nextState))
                        Players[i] = nextState;
                }
                else
                {
                    Players.Add(nextState);
                }
            }

            if (rules.Phase == FiveSecondTimerPhase.Ended)
            {
                var finalResults = rules.BuildFinalRankings();
                LastMatchResults = finalResults;
                MatchFinished?.Invoke(finalResults);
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

                if (current == FiveSecondTimerPhase.Playing)
                {
                    FiveSecondTimerAudio.Instance?.StopDefeatAudio(0.15f);
                    FiveSecondTimerAudio.Instance?.PlayCountdownGo();
                }
                else
                {
                    FiveSecondTimerAudio.Instance?.StopPlayingTickLoop();

                    if (current == FiveSecondTimerPhase.WaitingPlayers || current == FiveSecondTimerPhase.Countdown)
                        FiveSecondTimerAudio.Instance?.StopDefeatAudio(0.2f);

                    if (current == FiveSecondTimerPhase.ResultReveal)
                    {
                        if (IsAllTiedThisRound.Value)
                            FiveSecondTimerAudio.Instance?.PlayAllTied();
                        else
                            FiveSecondTimerAudio.Instance?.PlayResultReveal();
                    }
                    else if (current == FiveSecondTimerPhase.Ended)
                    {
                        FiveSecondTimerAudio.Instance?.StopDefeatAudio(0.2f);
                        FiveSecondTimerAudio.Instance?.PlayMatchEnd();
                    }
                }
            }

            if (current == FiveSecondTimerPhase.Ended && !IsServer && Players != null)
            {
                var clientResults = new System.Collections.Generic.List<FiveSecondTimerResultEntry>(Players.Count);
                for (int i = 0; i < Players.Count; i++)
                {
                    FiveSecondTimerPlayerState p = Players[i];
                    clientResults.Add(new FiveSecondTimerResultEntry(
                        p.ClientId,
                        p.DisplayName.ToString(),
                        p.FinalRank > 0 ? p.FinalRank : (p.IsEliminated ? Players.Count : 1),
                        p.RecordedSeconds,
                        p.AbsErrorSeconds));
                }
                clientResults.Sort((a, b) => a.FinalRank.CompareTo(b.FinalRank));
                LastMatchResults = clientResults;
                MatchFinished?.Invoke(clientResults);
            }

            SyncParticipantViews(immediate: false);
            StateChanged?.Invoke();
        }

        private void HandleIntChanged(int _, int __) => StateChanged?.Invoke();
        private void HandleBoolChanged(bool _, bool __) => StateChanged?.Invoke();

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
            if (participantSlots == null || participantSlots.Length == 0)
            {
                ResolveStageRigBindings();
                if (participantSlots == null || participantSlots.Length == 0)
                    return;
            }

            int totalCount = Players != null ? Players.Count : 0;
            FiveSecondTimerPhase phase = CurrentPhase;
            ulong localClientId = NetworkManager != null ? NetworkManager.LocalClientId : ulong.MaxValue;

            // 탈락자가 발생해도 포디움/전광판/간격은 그대로 유지하고 캐릭터만 숨김
            for (int i = 0; i < participantSlots.Length; i++)
            {
                FiveSecondTimerParticipantView view = participantSlots[i];
                if (view == null)
                    continue;

                if (i >= totalCount)
                {
                    view.gameObject.SetActive(false);
                    continue;
                }

                bool slotImmediate = immediate;
                if (!view.gameObject.activeSelf)
                {
                    view.gameObject.SetActive(true);
                    slotImmediate = true;
                }

                FiveSecondTimerPlayerState playerState = Players[i];
                Vector3 slotPosition = layoutStrategy.CalculatePosition(i, totalCount, layoutOrigin);
                view.SetTargetPosition(slotPosition, slotImmediate);
                view.ApplyVisualState(GetSlotColor(i), phase, playerState, playerState.ClientId == localClientId);
            }

            if (totalCount > 0)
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

        private void SubscribeLobbyChanges()
        {
            LobbyNetworkState lobby = LobbyNetworkState.Instance;
            if (lobby == null || subscribedLobby == lobby)
                return;

            UnsubscribeLobbyChanges();
            subscribedLobby = lobby;
            subscribedLobby.OnLobbyStateChanged += HandleLobbyStateChanged;
        }

        private void UnsubscribeLobbyChanges()
        {
            if (subscribedLobby == null)
                return;

            subscribedLobby.OnLobbyStateChanged -= HandleLobbyStateChanged;
            subscribedLobby = null;
        }

        private void HandleLobbyStateChanged()
        {
            RefreshNicknamesFromLobby();
        }

        private void RefreshNicknamesFromLobby()
        {
            if (!IsSpawned)
                return;

            if (IsServer && rules != null)
            {
                bool changed = false;
                for (int i = 0; i < rules.Participants.Count; i++)
                {
                    ulong clientId = rules.Participants[i].ClientId;
                    string lobbyName = TryFindLobbyName(clientId);
                    if (!string.IsNullOrWhiteSpace(lobbyName) && rules.TryUpdateDisplayName(clientId, lobbyName))
                        changed = true;
                }

                if (changed)
                    SyncServerRulesToNetwork();
            }

            SyncParticipantViews(immediate: false);
            StateChanged?.Invoke();
        }

        private static string TryFindLobbyName(ulong clientId)
        {
            LobbyNetworkState lobby = LobbyNetworkState.Instance;
            if (lobby == null || lobby.Players == null)
                return null;

            for (int i = 0; i < lobby.Players.Count; i++)
            {
                LobbyPlayerState player = lobby.Players[i];
                if (player.ClientId == clientId && player.PlayerName.Length > 0)
                    return player.PlayerName.ToString();
            }

            return null;
        }

        private static string ResolveLocalNickname()
        {
            LobbyNetworkState lobby = LobbyNetworkState.Instance;
            if (lobby != null && lobby.TryGetLocalPlayer(out LobbyPlayerState localState) && localState.PlayerName.Length > 0)
                return localState.PlayerName.ToString();

            return SessionNotice.GetOrCreateNickname();
        }

        private static string ResolveDisplayName(ulong clientId, int fallbackIndex)
        {
            string lobbyName = TryFindLobbyName(clientId);
            if (!string.IsNullOrWhiteSpace(lobbyName))
                return lobbyName;

            if (NetworkManager.Singleton != null && clientId == NetworkManager.Singleton.LocalClientId)
            {
                string localNickname = SessionNotice.GetOrCreateNickname();
                if (!string.IsNullOrWhiteSpace(localNickname))
                    return localNickname;
            }

            return $"플레이어 {fallbackIndex + 1}";
        }
    }
}
