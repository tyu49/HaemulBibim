using System;
using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    public sealed class BombPassGameController : MonoBehaviour
    {
        [Header("인원 및 규칙")]
        [SerializeField, Range(BombPassMatchRules.MinPlayers, BombPassMatchRules.MaxPlayers)]
        private int playerCount = 4;

        [SerializeField] private bool startFirstBombOnLocalPlayer = true;
        [SerializeField] private BombPassConfig config = new BombPassConfig
        {
            CountdownDuration = 3f,
            BombDuration = 10f,
            RoundIntervalDuration = 1.5f,
            PassCooldown = 0.4f
        };

        [Header("이동 및 감지")]
        [SerializeField] private float moveSpeed = 6.5f;
        [SerializeField] private float passRadius = 1.37f;
        [SerializeField] private Vector2 arenaHalfExtents = new Vector2(8.5f, 8.5f);
        [SerializeField] private OverlapRadiusTargetFinder targetFinder;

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

        private BombPassMatchRules rules;
        private IBombPassTargetFinder activeTargetFinder;

        public BombPassPhase CurrentPhase => rules != null ? rules.Phase : BombPassPhase.Idle;
        public int PlayerCount => playerCount;
        public int CurrentRound => rules != null ? rules.CurrentRound : 0;
        public int TotalRounds => rules != null ? rules.TotalRounds : 0;
        public float PhaseRemainingTime => rules != null ? rules.PhaseRemainingTime : 0f;
        public float BombRemainingTime => rules != null ? rules.BombRemainingTime : 0f;
        public float PassCooldownRemaining => rules != null ? rules.PassCooldownRemaining : 0f;
        public int BombHolderId => rules != null ? rules.BombHolderId : BombPassMatchRules.InvalidParticipantId;
        public IReadOnlyList<BombPassParticipant> ActiveParticipants => activeParticipants;
        public IReadOnlyList<BombPassRankingEntry> Rankings => rules != null ? rules.Rankings : Array.Empty<BombPassRankingEntry>();

        public event Action StateChanged;
        public event Action<BombPassParticipant, BombPassParticipant> BombPassed;
        public event Action<BombPassParticipant, int> ParticipantEliminated;
        public event Action<IReadOnlyList<BombPassRankingEntry>> MatchFinished;

        private void Awake()
        {
            if (targetFinder == null)
                targetFinder = GetComponent<OverlapRadiusTargetFinder>();

            activeTargetFinder = targetFinder;
        }

        private void Start()
        {
            StartMatch(playerCount);
        }

        public void StartMatch(int requestedPlayerCount)
        {
            playerCount = Mathf.Clamp(requestedPlayerCount, BombPassMatchRules.MinPlayers, BombPassMatchRules.MaxPlayers);
            rules = new BombPassMatchRules(config);

            activeParticipants.Clear();
            participantById.Clear();

            var ids = new List<int>(playerCount);
            var names = new Dictionary<int, string>(playerCount);

            for (int i = 0; i < participantSlots.Length; i++)
            {
                BombPassParticipant slot = participantSlots[i];
                if (slot == null)
                    continue;

                if (i >= playerCount)
                {
                    slot.gameObject.SetActive(false);
                    continue;
                }

                string displayName = i == 0 ? "플레이어 1" : $"더미 {i}";
                Color slotColor = SlotColors[i % SlotColors.Length];
                Vector3 spawnPos = DefaultSpawnPositions[i % DefaultSpawnPositions.Length];
                spawnPos.y = slot.GetGroundedY();

                slot.Configure(
                    i,
                    displayName,
                    slotColor,
                    spawnPos,
                    arenaHalfExtents,
                    moveSpeed,
                    passRadius);

                activeParticipants.Add(slot);
                participantById[i] = slot;
                ids.Add(i);
                names[i] = displayName;
            }

            if (ids.Count < BombPassMatchRules.MinPlayers)
            {
                Debug.LogError($"BombPassGameController: 최소 {BombPassMatchRules.MinPlayers}개의 참가자 슬롯이 필요합니다.");
                return;
            }

            int initialHolder = startFirstBombOnLocalPlayer ? ids[0] : BombPassMatchRules.InvalidParticipantId;
            rules.StartMatch(ids, names, initialHolder);
            SyncBombVisuals();
            StateChanged?.Invoke();
        }

        public void RestartMatch()
        {
            StartMatch(playerCount);
        }

        public BombPassParticipant GetParticipant(int participantId)
        {
            return participantById.TryGetValue(participantId, out BombPassParticipant participant)
                ? participant
                : null;
        }

        private void Update()
        {
            if (rules == null)
                return;

            if (rules.Phase == BombPassPhase.Playing)
            {
                ProcessBombPassInput();
            }
            else
            {
                ClearAllInputBuffers();
            }

            BombPassTickResult tickResult = rules.Tick(Time.deltaTime);

            if (tickResult.HasElimination)
            {
                BombPassParticipant eliminated = GetParticipant(tickResult.EliminatedParticipantId);
                if (eliminated != null)
                {
                    eliminated.SetEliminated();
                    ParticipantEliminated?.Invoke(eliminated, tickResult.EliminatedRank);
                }
            }

            if (tickResult.BombHolderChanged)
            {
                SyncBombVisuals();
            }

            if (tickResult.PhaseChanged || tickResult.HasElimination || tickResult.BombHolderChanged)
            {
                StateChanged?.Invoke();
            }

            if (tickResult.MatchFinished)
            {
                MatchFinished?.Invoke(rules.Rankings);
            }
        }

        private void FixedUpdate()
        {
            if (rules == null || rules.Phase != BombPassPhase.Playing)
                return;

            for (int i = 0; i < activeParticipants.Count; i++)
            {
                activeParticipants[i].TickMovement(Time.fixedDeltaTime);
            }
        }

        private void ProcessBombPassInput()
        {
            BombPassParticipant holder = GetParticipant(rules.BombHolderId);
            if (holder == null || !holder.IsAlive)
                return;

            if (!holder.ConsumePassRequest())
                return;

            if (activeTargetFinder == null)
                return;

            if (!activeTargetFinder.TryFindClosestTarget(holder, passRadius, out BombPassParticipant target))
                return;

            if (!rules.TryPassBomb(holder.ParticipantId, target.ParticipantId))
                return;

            Vector3 knockbackDir = target.CenterPosition - holder.CenterPosition;
            knockbackDir.y = 0f;
            if (knockbackDir.sqrMagnitude <= 0.0001f)
                knockbackDir = holder.transform.forward;

            target.ApplyBombReceivedKnockback(knockbackDir.normalized);

            SyncBombVisuals();
            BombPassed?.Invoke(holder, target);
            StateChanged?.Invoke();
        }

        private void ClearAllInputBuffers()
        {
            for (int i = 0; i < activeParticipants.Count; i++)
            {
                activeParticipants[i].ClearInputBuffer();
            }
        }

        private void SyncBombVisuals()
        {
            int holderId = BombHolderId;
            for (int i = 0; i < activeParticipants.Count; i++)
            {
                BombPassParticipant participant = activeParticipants[i];
                participant.SetBombHeld(participant.IsAlive && participant.ParticipantId == holderId);
            }
        }
    }
}
