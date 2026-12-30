using System;
using System.Collections.Generic;
using BoardGameRelayLobby;
using HaemulBibim.Board;
using HaemulBibim.BombTag;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    public sealed class BombPassGameController : MonoBehaviour, ISceneMiniGame
    {
        [Header("인원 및 규칙")]
        [SerializeField, Range(BombPassMatchRules.MinPlayers, BombPassMatchRules.MaxPlayers)]
        private int playerCount = 4;
        [SerializeField] private bool useLobbyPlayerCount = true;

        [SerializeField] private bool startFirstBombOnLocalPlayer = false;
        [SerializeField] private BombPassConfig config = new BombPassConfig
        {
            CountdownDuration = 3f,
            BombDuration = 10f,
            RoundIntervalDuration = 1.5f,
            PassCooldown = 0.4f
        };

        [Header("스테이지 및 스폰")]
        [SerializeField] private BombTagIsland island;
        [SerializeField] private bool waitForIslandIntro = true;
        [SerializeField] private BombPassIntroGuidePopup introGuidePopup;
        [SerializeField] private float introGuideDuration = 5f;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private bool useRectBoundsClamp = true;

        [Header("이동 및 감지")]
        [SerializeField] private float walkSpeed = 4.6f;
        [SerializeField] private float runSpeed = 8f;
        [SerializeField] private float passRadius = 1.8f;
        [SerializeField] private Vector2 arenaHalfExtents = new Vector2(8.5f, 8.5f);
        [SerializeField] private OverlapRadiusTargetFinder targetFinder;
        [SerializeField] private BombPassNetworkSync networkSync;

        [Header("참가자 슬롯 (최대 4명, 0번은 조작 플레이어)")]
        [SerializeField] private BombPassParticipant[] participantSlots = new BombPassParticipant[BombPassMatchRules.MaxPlayers];

        private static readonly Color[] SlotColors =
        {
            new Color(0.22f, 0.62f, 0.98f, 1f),
            new Color(0.25f, 0.80f, 0.48f, 1f),
            new Color(0.95f, 0.72f, 0.20f, 1f),
            new Color(0.72f, 0.45f, 0.95f, 1f)
        };

        private static readonly Vector3[] DefaultSpawnPositions =
        {
            new Vector3(0f, 1f, -4.5f),
            new Vector3(-4.5f, 1f, 3.5f),
            new Vector3(0f, 1f, 4.5f),
            new Vector3(4.5f, 1f, 3.5f)
        };

        private readonly List<BombPassParticipant> activeParticipants = new List<BombPassParticipant>(BombPassMatchRules.MaxPlayers);
        private readonly Dictionary<int, BombPassParticipant> participantById = new Dictionary<int, BombPassParticipant>(BombPassMatchRules.MaxPlayers);
        private readonly List<BombPassRankingEntry> clientRankings = new List<BombPassRankingEntry>(BombPassMatchRules.MaxPlayers);

        private BombPassMatchRules rules;
        private IBombPassTargetFinder activeTargetFinder;
        private bool subscribedToIsland;
        private bool isShowingIntroGuide;
        private bool isPlayingDeathSequence;
        private bool pendingMatchFinished;
        private bool isMatchOver;
        private int lastBombPasserId = BombPassMatchRules.InvalidParticipantId;
        private List<BombPassRankingEntry> pendingFinishedRankings;

        public bool IsOnline => IsNetworkMode;
        private bool IsNetworkMode => networkSync != null && networkSync.IsNetworkActive;
        private bool IsNetworkServer => IsNetworkMode && networkSync.IsServer;
        private bool IsNetworkClientOnly => IsNetworkMode && !networkSync.IsServer;

        public BombPassPhase CurrentPhase => IsNetworkMode ? (BombPassPhase)networkSync.NetPhase.Value : (rules != null ? rules.Phase : BombPassPhase.Idle);
        public int PlayerCount => IsNetworkMode && networkSync.NetPlayerCount.Value > 0 ? networkSync.NetPlayerCount.Value : playerCount;
        public int CurrentRound => IsNetworkMode ? networkSync.NetCurrentRound.Value : (rules != null ? rules.CurrentRound : 0);
        public int TotalRounds => IsNetworkMode ? networkSync.NetTotalRounds.Value : (rules != null ? rules.TotalRounds : 0);
        public float PhaseRemainingTime => IsNetworkMode ? networkSync.NetPhaseRemaining.Value : (rules != null ? rules.PhaseRemainingTime : 0f);
        public float BombRemainingTime => IsNetworkMode ? networkSync.NetBombRemaining.Value : (rules != null ? rules.BombRemainingTime : 0f);
        public float PassCooldownRemaining => rules != null ? rules.PassCooldownRemaining : 0f;
        public int BombHolderId => IsNetworkMode ? networkSync.NetBombHolderId.Value : (rules != null ? rules.BombHolderId : BombPassMatchRules.InvalidParticipantId);
        public int LocalParticipantId => IsNetworkMode ? networkSync.LocalSlotId : 0;
        public IReadOnlyList<BombPassParticipant> ActiveParticipants => activeParticipants;
        public IReadOnlyList<BombPassRankingEntry> Rankings => IsNetworkClientOnly ? clientRankings : (rules != null ? rules.Rankings : Array.Empty<BombPassRankingEntry>());

        public event Action StateChanged;
        public event Action IntroGuideShown;
        public event Action<BombPassParticipant> SlapSwingPerformed;
        public event Action<BombPassParticipant, BombPassParticipant> BombPassed;
        public event Action<BombPassParticipant, int> ParticipantEliminated;
        public event Action<IReadOnlyList<BombPassRankingEntry>> MatchFinished;

        private void Awake()
        {
            if (targetFinder == null)
                targetFinder = GetComponent<OverlapRadiusTargetFinder>();

            if (networkSync == null)
                networkSync = GetComponent<BombPassNetworkSync>();

            activeTargetFinder = targetFinder;

            // 시작 전 흰색 모델 노출 방지: 매치 시작 및 커스터마이징 완료 전까지 전원 숨김
            for (int i = 0; i < participantSlots.Length; i++)
            {
                if (participantSlots[i] != null)
                    participantSlots[i].SetModelVisible(false);
            }
        }

        public void BindNetworkSync(BombPassNetworkSync sync)
        {
            networkSync = sync;
        }

        private void Start()
        {
            if (island != null && waitForIslandIntro && !island.IsReady)
            {
                if (!subscribedToIsland)
                {
                    island.Ready += HandleIslandReady;
                    subscribedToIsland = true;
                }
                return;
            }

            BeginIntroGuideThenStart();
        }

        private void OnDestroy()
        {
            if (island != null && subscribedToIsland)
            {
                island.Ready -= HandleIslandReady;
                subscribedToIsland = false;
            }
        }

        private void HandleIslandReady()
        {
            if (island != null && subscribedToIsland)
            {
                island.Ready -= HandleIslandReady;
                subscribedToIsland = false;
            }

            BeginIntroGuideThenStart();
        }

        private void BeginIntroGuideThenStart()
        {
            if (introGuidePopup != null && introGuideDuration > 0f)
            {
                isShowingIntroGuide = true;
                IntroGuideShown?.Invoke();
                introGuidePopup.Show(introGuideDuration, () =>
                {
                    isShowingIntroGuide = false;
                    StartMatchIfAuthorized();
                });
                return;
            }

            StartMatchIfAuthorized();
        }

        private void StartMatchIfAuthorized()
        {
            // 네트워크 클라이언트 전용은 서버의 SetupMatchClientRpc를 기다린다.
            if (IsNetworkClientOnly)
                return;

            StartMatchFromCurrentSource();
        }

        public void StartMatchFromCurrentSource()
        {
            if (IsNetworkMode)
            {
                if (!IsNetworkServer)
                    return;

                CollectNetworkPlayers(out List<ulong> clientIds, out List<string> names, out List<PlayerLook> looks);
                if (clientIds.Count >= BombPassMatchRules.MinPlayers)
                {
                    StartServerNetworkMatch(clientIds, names, looks);
                    return;
                }

                // 네트워크 접속자가 1명(단독 호스트 테스트)이면 더미 슬롯을 1명 보충해 2인으로 테스트 가능하게 구성
                while (clientIds.Count < BombPassMatchRules.MinPlayers)
                {
                    int idx = clientIds.Count;
                    clientIds.Add(ulong.MaxValue - (ulong)idx);
                    names.Add($"더미 {idx}");
                    looks.Add(default);
                }

                StartServerNetworkMatch(clientIds, names, looks);
                return;
            }

            int targetCount = ResolveLocalPlayerCount(out List<string> localNames, out List<PlayerLook> localLooks);
            StartLocalMatch(targetCount, localNames, localLooks);
        }

        public void StartMatch(int requestedPlayerCount)
        {
            if (IsNetworkMode)
            {
                if (!IsNetworkServer)
                {
                    networkSync.RequestRestart(requestedPlayerCount);
                    return;
                }

                CollectNetworkPlayers(out List<ulong> clientIds, out List<string> names, out List<PlayerLook> looks);
                int clamped = Mathf.Clamp(requestedPlayerCount, BombPassMatchRules.MinPlayers, BombPassMatchRules.MaxPlayers);
                while (clientIds.Count < clamped)
                {
                    int idx = clientIds.Count;
                    clientIds.Add(ulong.MaxValue - (ulong)idx);
                    names.Add($"더미 {idx}");
                    looks.Add(default);
                }
                if (clientIds.Count > clamped)
                {
                    clientIds.RemoveRange(clamped, clientIds.Count - clamped);
                    names.RemoveRange(clamped, names.Count - clamped);
                    looks.RemoveRange(clamped, looks.Count - clamped);
                }

                StartServerNetworkMatch(clientIds, names, looks);
                return;
            }

            StartLocalMatch(requestedPlayerCount, null, null);
        }

        public void RestartMatch()
        {
            StartMatch(PlayerCount);
        }

        private void StartServerNetworkMatch(List<ulong> clientIds, List<string> names, List<PlayerLook> looks)
        {
            isPlayingDeathSequence = false;
            pendingMatchFinished = false;
            pendingFinishedRankings = null;
            lastBombPasserId = BombPassMatchRules.InvalidParticipantId;
            playerCount = Mathf.Clamp(clientIds.Count, BombPassMatchRules.MinPlayers, BombPassMatchRules.MaxPlayers);
            rules = new BombPassMatchRules(config);

            var ids = new List<int>(playerCount);
            var nameDict = new Dictionary<int, string>(playerCount);
            for (int i = 0; i < playerCount; i++)
            {
                ids.Add(i);
                nameDict[i] = names[i];
            }

            int initialHolder = startFirstBombOnLocalPlayer ? ids[0] : BombPassMatchRules.InvalidParticipantId;
            rules.StartMatch(ids, nameDict, initialHolder);

            networkSync.BeginServerMatch(clientIds, names, looks);
            networkSync.PushServerState(
                rules.Phase,
                rules.CurrentRound,
                rules.TotalRounds,
                rules.BombHolderId,
                rules.BombRemainingTime,
                rules.PhaseRemainingTime);
        }

        private void StartLocalMatch(int requestedPlayerCount, IReadOnlyList<string> customNames, IReadOnlyList<PlayerLook> customLooks)
        {
            isPlayingDeathSequence = false;
            pendingMatchFinished = false;
            pendingFinishedRankings = null;
            lastBombPasserId = BombPassMatchRules.InvalidParticipantId;
            playerCount = Mathf.Clamp(requestedPlayerCount, BombPassMatchRules.MinPlayers, BombPassMatchRules.MaxPlayers);
            rules = new BombPassMatchRules(config);

            var names = new List<string>(playerCount);
            var looks = new List<PlayerLook>(playerCount);
            for (int i = 0; i < playerCount; i++)
            {
                string displayName = customNames != null && i < customNames.Count && !string.IsNullOrWhiteSpace(customNames[i])
                    ? customNames[i]
                    : (i == 0 ? "플레이어 1" : $"더미 {i}");
                names.Add(displayName);
                looks.Add(customLooks != null && i < customLooks.Count ? customLooks[i] : PlayerLook.LoadMine());
            }

            ConfigureParticipants(playerCount, names, looks, localSlotId: 0, isNetwork: false);

            var ids = new List<int>(playerCount);
            var nameDict = new Dictionary<int, string>(playerCount);
            for (int i = 0; i < activeParticipants.Count; i++)
            {
                ids.Add(activeParticipants[i].ParticipantId);
                nameDict[activeParticipants[i].ParticipantId] = activeParticipants[i].DisplayName;
            }

            if (ids.Count < BombPassMatchRules.MinPlayers)
            {
                Debug.LogError($"BombPassGameController: 최소 {BombPassMatchRules.MinPlayers}개의 참가자 슬롯이 필요합니다.");
                return;
            }

            int initialHolder = startFirstBombOnLocalPlayer ? ids[0] : BombPassMatchRules.InvalidParticipantId;
            rules.StartMatch(ids, nameDict, initialHolder);
            SyncBombVisuals(BombHolderId);
            StateChanged?.Invoke();
        }

        public void SetupParticipantsFromNetwork(int count, IReadOnlyList<string> names, IReadOnlyList<PlayerLook> looks, int localSlotId)
        {
            clientRankings.Clear();
            playerCount = Mathf.Clamp(count, BombPassMatchRules.MinPlayers, BombPassMatchRules.MaxPlayers);
            ConfigureParticipants(playerCount, names, looks, localSlotId, isNetwork: true);
            SyncBombVisuals(BombHolderId);
            StateChanged?.Invoke();
        }

        private void ConfigureParticipants(int count, IReadOnlyList<string> names, IReadOnlyList<PlayerLook> looks, int localSlotId, bool isNetwork)
        {
            activeParticipants.Clear();
            participantById.Clear();

            Transform[] resolvedSpawns = ResolveSpawnPoints();

            for (int i = 0; i < participantSlots.Length; i++)
            {
                BombPassParticipant slot = participantSlots[i];
                if (slot == null)
                    continue;

                if (i >= count)
                {
                    slot.SetModelVisible(false);
                    slot.gameObject.SetActive(false);
                    continue;
                }

                string displayName = names != null && i < names.Count ? names[i] : $"플레이어 {i + 1}";
                Color slotColor = SlotColors[i % SlotColors.Length];
                Vector3 spawnPos = GetSpawnPosition(resolvedSpawns, i, slot);

                bool isLocalOwned = !isNetwork ? (i == 0) : (i == localSlotId);
                slot.SetControlMode(remoteControlled: isNetwork && !isLocalOwned);
                BindSlotInput(slot, isLocalOwned);

                // 커스터마이징 적용 전에는 모델을 숨긴 상태로 리셋
                slot.Configure(
                    i,
                    displayName,
                    slotColor,
                    spawnPos,
                    arenaHalfExtents,
                    walkSpeed,
                    runSpeed,
                    passRadius,
                    useRectBoundsClamp,
                    showModelAfterReset: false);

                if (looks != null && i < looks.Count && PlayerLookCatalog.Instance != null)
                {
                    slot.ApplyPlayerLook(looks[i]);
                }
                else
                {
                    slot.SetBaseColorAndShow(slotColor);
                }

                activeParticipants.Add(slot);
                participantById[i] = slot;
            }
        }

        private static void BindSlotInput(BombPassParticipant slot, bool isLocalOwned)
        {
            if (isLocalOwned)
            {
                LocalKeyboardParticipantInput localInput = slot.GetComponent<LocalKeyboardParticipantInput>();
                if (localInput == null)
                    localInput = slot.gameObject.AddComponent<LocalKeyboardParticipantInput>();
                localInput.enabled = true;

                DummyParticipantInput dummyInput = slot.GetComponent<DummyParticipantInput>();
                if (dummyInput != null)
                    dummyInput.enabled = false;

                slot.BindInputSource(localInput);
            }
            else
            {
                LocalKeyboardParticipantInput localInput = slot.GetComponent<LocalKeyboardParticipantInput>();
                if (localInput != null)
                    localInput.enabled = false;

                DummyParticipantInput dummyInput = slot.GetComponent<DummyParticipantInput>();
                if (dummyInput == null)
                    dummyInput = slot.gameObject.AddComponent<DummyParticipantInput>();
                dummyInput.enabled = true;

                slot.BindInputSource(dummyInput);
            }
        }

        public BombPassParticipant GetParticipant(int participantId)
        {
            return participantById.TryGetValue(participantId, out BombPassParticipant participant)
                ? participant
                : null;
        }

        private void Update()
        {
            if (isShowingIntroGuide || isPlayingDeathSequence)
            {
                ClearAllInputBuffers();
                return;
            }

            if (IsNetworkMode)
            {
                UpdateNetworkMode();
                return;
            }

            if (rules == null)
                return;

            if (rules.Phase == BombPassPhase.Playing)
                ProcessLocalBombPassInput();
            else
                ClearAllInputBuffers();

            BombPassTickResult tickResult = rules.Tick(Time.deltaTime);
            HandleLocalTickResult(tickResult);
        }

        private void UpdateNetworkMode()
        {
            BombPassPhase phase = CurrentPhase;
            if (phase == BombPassPhase.Playing)
            {
                int localSlot = networkSync.LocalSlotId;
                BombPassParticipant localParticipant = GetParticipant(localSlot);
                if (localParticipant != null && localParticipant.IsAlive)
                {
                    networkSync.SubmitLocalMovement(
                        localSlot,
                        localParticipant.transform.position,
                        localParticipant.ModelYaw,
                        localParticipant.Gait);

                    if (localParticipant.ConsumePassRequest())
                    {
                        networkSync.RequestSlap(localSlot);
                    }
                }
            }
            else
            {
                ClearAllInputBuffers();
            }

            if (!IsNetworkServer || rules == null)
                return;

            BombPassTickResult tickResult = rules.Tick(Time.deltaTime);
            networkSync.PushServerState(
                rules.Phase,
                rules.CurrentRound,
                rules.TotalRounds,
                rules.BombHolderId,
                rules.BombRemainingTime,
                rules.PhaseRemainingTime);

            if (tickResult.HasElimination)
            {
                int passerId = ResolveLastPasserId(tickResult.EliminatedParticipantId);
                bool hasValidPasser = passerId != BombPassMatchRules.InvalidParticipantId;
                BombPassDeathEffectType deathType = PickRandomDeathEffect(allowSplitScreenDuel: hasValidPasser);
                isPlayingDeathSequence = true;
                pendingMatchFinished = tickResult.MatchFinished;
                pendingFinishedRankings = tickResult.MatchFinished
                    ? new List<BombPassRankingEntry>(rules.Rankings)
                    : null;

                networkSync.NotifyEliminated(tickResult.EliminatedParticipantId, tickResult.EliminatedRank, deathType, passerId);
                lastBombPasserId = BombPassMatchRules.InvalidParticipantId;
                return;
            }

            if (tickResult.MatchFinished)
            {
                networkSync.NotifyMatchFinished(rules.Rankings);
            }
        }

        public bool TryExecuteSlapOnServer(int slotId)
        {
            if (!IsNetworkServer || rules == null || rules.Phase != BombPassPhase.Playing)
                return false;

            BombPassParticipant attacker = GetParticipant(slotId);
            if (attacker == null || !attacker.IsAlive || attacker.IsSlapping || attacker.IsStunned)
                return false;

            if (slotId == rules.BombHolderId && activeTargetFinder != null)
            {
                if (activeTargetFinder.TryFindClosestTarget(attacker, passRadius, out BombPassParticipant target))
                {
                    if (rules.TryPassBomb(slotId, target.ParticipantId))
                    {
                        lastBombPasserId = slotId;
                        Vector3 knockbackDir = target.CenterPosition - attacker.CenterPosition;
                        knockbackDir.y = 0f;
                        if (knockbackDir.sqrMagnitude <= 0.0001f)
                            knockbackDir = attacker.transform.forward;

                        networkSync.NotifyBombPassed(slotId, target.ParticipantId, knockbackDir.normalized);
                    }
                }
            }

            return true;
        }

        public void ApplyNetworkBombPassed(int fromSlot, int toSlot, Vector3 knockbackDir)
        {
            BombPassParticipant from = GetParticipant(fromSlot);
            BombPassParticipant to = GetParticipant(toSlot);

            if (to != null && to.IsAlive)
                to.ApplyBombReceivedKnockback(knockbackDir);

            SyncBombVisuals(toSlot);
            if (from != null && to != null)
                BombPassed?.Invoke(from, to);
            StateChanged?.Invoke();
        }

        public void ApplyNetworkEliminated(int slotId, int rank, BombPassDeathEffectType deathEffectType, int lastPasserSlotId = BombPassMatchRules.InvalidParticipantId)
        {
            BombPassParticipant eliminated = GetParticipant(slotId);
            if (eliminated != null)
            {
                BombPassParticipant passer = GetParticipant(lastPasserSlotId);
                isPlayingDeathSequence = true;
                ParticipantEliminated?.Invoke(eliminated, rank);
                eliminated.SetEliminatedWithEffect(deathEffectType, () =>
                {
                    isPlayingDeathSequence = false;
                    if (IsNetworkServer && pendingMatchFinished && pendingFinishedRankings != null)
                    {
                        var finished = pendingFinishedRankings;
                        pendingMatchFinished = false;
                        pendingFinishedRankings = null;
                        networkSync.NotifyMatchFinished(finished);
                    }
                    StateChanged?.Invoke();
                }, passer != null ? passer.transform : null);
            }
            StateChanged?.Invoke();
        }

        public void ApplyNetworkMatchFinished(IReadOnlyList<BombPassRankingEntry> rankings)
        {
            clientRankings.Clear();
            for (int i = 0; i < rankings.Count; i++)
                clientRankings.Add(rankings[i]);
            isMatchOver = true;

            MatchFinished?.Invoke(rankings);
            StateChanged?.Invoke();
        }

        public void NotifySlapSwing(int slotId)
        {
            BombPassParticipant participant = GetParticipant(slotId);
            if (participant != null)
                SlapSwingPerformed?.Invoke(participant);
        }

        public void NotifyNetworkStateChanged()
        {
            StateChanged?.Invoke();
        }

        public void SyncBombVisualsFromNetwork(int holderId)
        {
            SyncBombVisuals(holderId);
            StateChanged?.Invoke();
        }

        private void FixedUpdate()
        {
            if (CurrentPhase != BombPassPhase.Playing)
            {
                // 라운드 사이에는 숨을 고르고 가득 찬 채로 다시 시작한다.
                foreach (BombPassParticipant participant in activeParticipants)
                    participant.Rest();
                return;
            }

            if (isPlayingDeathSequence)
                return;

            for (int i = 0; i < activeParticipants.Count; i++)
            {
                activeParticipants[i].TickMovement(Time.fixedDeltaTime);
            }
        }

        public bool TryGetRanks(out ulong[] clientIds, out int[] ranks)
        {
            clientIds = null;
            ranks = null;
            if (!isMatchOver) return false;
            clientIds = new ulong[clientRankings.Count];
            ranks = new int[clientRankings.Count];
            for (int i = 0; i < ranks.Length; i++)
            {
                clientIds[i] = networkSync.ClientOf(clientRankings[i].ParticipantId);
                ranks[i] = clientRankings[i].Rank;
            }
            return true;
        }

        private void ProcessLocalBombPassInput()
        {
            BombPassParticipant holder = GetParticipant(rules.BombHolderId);
            for (int i = 0; i < activeParticipants.Count; i++)
            {
                BombPassParticipant participant = activeParticipants[i];
                if (participant == null || !participant.IsAlive)
                    continue;

                if (!participant.ConsumePassRequest())
                    continue;

                participant.TriggerSlap();
                SlapSwingPerformed?.Invoke(participant);

                if (participant != holder || activeTargetFinder == null)
                    continue;

                if (!activeTargetFinder.TryFindClosestTarget(holder, passRadius, out BombPassParticipant target))
                    continue;

                if (!rules.TryPassBomb(holder.ParticipantId, target.ParticipantId))
                    continue;

                lastBombPasserId = holder.ParticipantId;
                Vector3 knockbackDir = target.CenterPosition - holder.CenterPosition;
                knockbackDir.y = 0f;
                if (knockbackDir.sqrMagnitude <= 0.0001f)
                    knockbackDir = holder.transform.forward;

                target.ApplyBombReceivedKnockback(knockbackDir.normalized);

                SyncBombVisuals(BombHolderId);
                BombPassed?.Invoke(holder, target);
                StateChanged?.Invoke();
            }
        }

        private void HandleLocalTickResult(BombPassTickResult tickResult)
        {
            if (tickResult.HasElimination)
            {
                BombPassParticipant eliminated = GetParticipant(tickResult.EliminatedParticipantId);
                if (eliminated != null)
                {
                    int passerId = ResolveLastPasserId(tickResult.EliminatedParticipantId);
                    bool hasValidPasser = passerId != BombPassMatchRules.InvalidParticipantId;
                    BombPassParticipant passer = GetParticipant(passerId);
                    lastBombPasserId = BombPassMatchRules.InvalidParticipantId;

                    BombPassDeathEffectType deathType = PickRandomDeathEffect(allowSplitScreenDuel: hasValidPasser);
                    isPlayingDeathSequence = true;
                    bool finishAfterDeath = tickResult.MatchFinished;
                    ParticipantEliminated?.Invoke(eliminated, tickResult.EliminatedRank);
                    eliminated.SetEliminatedWithEffect(deathType, () =>
                    {
                        isPlayingDeathSequence = false;
                        if (finishAfterDeath)
                            MatchFinished?.Invoke(rules.Rankings);
                        StateChanged?.Invoke();
                    }, passer != null ? passer.transform : null);
                }
            }

            if (tickResult.BombHolderChanged)
                SyncBombVisuals(BombHolderId);

            if (tickResult.PhaseChanged || tickResult.HasElimination || tickResult.BombHolderChanged)
                StateChanged?.Invoke();

            if (!tickResult.HasElimination && tickResult.MatchFinished)
                MatchFinished?.Invoke(rules.Rankings);
        }

        private int ResolveLastPasserId(int eliminatedId)
        {
            BombPassParticipant recorded = GetParticipant(lastBombPasserId);
            if (recorded != null && recorded.ParticipantId != eliminatedId && recorded.IsAlive)
                return recorded.ParticipantId;

            return BombPassMatchRules.InvalidParticipantId;
        }

        private static BombPassDeathEffectType PickRandomDeathEffect(bool allowSplitScreenDuel)
        {
            var values = (BombPassDeathEffectType[])Enum.GetValues(typeof(BombPassDeathEffectType));
            if (allowSplitScreenDuel)
                return values[UnityEngine.Random.Range(0, values.Length)];

            var candidates = new List<BombPassDeathEffectType>(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] != BombPassDeathEffectType.SplitScreenDuel)
                    candidates.Add(values[i]);
            }

            return candidates.Count > 0
                ? candidates[UnityEngine.Random.Range(0, candidates.Count)]
                : BombPassDeathEffectType.HeadPop;
        }

        private void ClearAllInputBuffers()
        {
            for (int i = 0; i < activeParticipants.Count; i++)
                activeParticipants[i].ClearInputBuffer();
        }

        private void SyncBombVisuals(int holderId)
        {
            for (int i = 0; i < activeParticipants.Count; i++)
            {
                BombPassParticipant participant = activeParticipants[i];
                participant.SetBombHeld(participant.IsAlive && participant.ParticipantId == holderId);
            }
        }

        private void CollectNetworkPlayers(out List<ulong> clientIds, out List<string> names, out List<PlayerLook> looks)
        {
            clientIds = new List<ulong>(BombPassMatchRules.MaxPlayers);
            names = new List<string>(BombPassMatchRules.MaxPlayers);
            looks = new List<PlayerLook>(BombPassMatchRules.MaxPlayers);

            LobbyNetworkState lobby = LobbyNetworkState.Instance;
            if (useLobbyPlayerCount && lobby != null && lobby.IsSpawned && lobby.Players != null && lobby.Players.Count > 0)
            {
                int count = Mathf.Min(lobby.Players.Count, BombPassMatchRules.MaxPlayers);
                for (int i = 0; i < count; i++)
                {
                    LobbyPlayerState lp = lobby.Players[i];
                    clientIds.Add(lp.ClientId);
                    names.Add(lp.PlayerName.ToString());
                    looks.Add(lp.Look);
                }
                return;
            }

            NetworkManager nm = NetworkManager.Singleton;
            if (nm != null && nm.ConnectedClientsIds.Count > 0)
            {
                for (int i = 0; i < nm.ConnectedClientsIds.Count && i < BombPassMatchRules.MaxPlayers; i++)
                {
                    ulong cid = nm.ConnectedClientsIds[i];
                    clientIds.Add(cid);
                    names.Add($"플레이어 {i + 1}");
                    looks.Add(cid == nm.LocalClientId ? PlayerLook.LoadMine() : default);
                }
            }
        }

        private int ResolveLocalPlayerCount(out List<string> localNames, out List<PlayerLook> localLooks)
        {
            localNames = null;
            localLooks = null;

            if (!useLobbyPlayerCount)
                return playerCount;

            LobbyNetworkState lobby = LobbyNetworkState.Instance;
            if (lobby == null || !lobby.IsSpawned || lobby.Players == null || lobby.Players.Count == 0)
                return playerCount;

            int count = Mathf.Clamp(lobby.Players.Count, BombPassMatchRules.MinPlayers, BombPassMatchRules.MaxPlayers);
            localNames = new List<string>(count);
            localLooks = new List<PlayerLook>(count);
            for (int i = 0; i < count; i++)
            {
                if (i < lobby.Players.Count)
                {
                    localNames.Add(lobby.Players[i].PlayerName.ToString());
                    localLooks.Add(lobby.Players[i].Look);
                }
            }
            return count;
        }

        private Transform[] ResolveSpawnPoints()
        {
            if (spawnPoints != null && spawnPoints.Length > 0)
                return spawnPoints;

            if (island != null && island.spawns != null && island.spawns.Length > 0)
                return island.spawns;

            return null;
        }

        private static Vector3 GetSpawnPosition(Transform[] points, int index, BombPassParticipant slot)
        {
            if (points != null && index < points.Length && points[index] != null)
            {
                Vector3 pos = points[index].position;
                pos.y += slot.GetGroundedY();
                return pos;
            }

            Vector3 fallback = DefaultSpawnPositions[index % DefaultSpawnPositions.Length];
            fallback.y = slot.GetGroundedY();
            return fallback;
        }
    }
}
