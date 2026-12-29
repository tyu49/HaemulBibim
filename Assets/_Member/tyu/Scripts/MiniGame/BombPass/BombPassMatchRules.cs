using System;
using System.Collections.Generic;

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    public sealed class BombPassMatchRules
    {
        public const int MinPlayers = 2;
        public const int MaxPlayers = 4;
        public const int InvalidParticipantId = -1;

        private readonly BombPassConfig config;
        private readonly Random random;
        private readonly List<int> aliveIds = new List<int>(MaxPlayers);
        private readonly Dictionary<int, string> participantNames = new Dictionary<int, string>(MaxPlayers);
        private readonly List<BombPassRankingEntry> rankings = new List<BombPassRankingEntry>(MaxPlayers);

        private int preferredFirstHolderId = InvalidParticipantId;

        public BombPassPhase Phase { get; private set; } = BombPassPhase.Idle;
        public int TotalParticipants { get; private set; }
        public int TotalRounds => TotalParticipants > 1 ? TotalParticipants - 1 : 0;
        public int CurrentRound { get; private set; }
        public float PhaseRemainingTime { get; private set; }
        public float BombRemainingTime { get; private set; }
        public float PassCooldownRemaining { get; private set; }
        public int BombHolderId { get; private set; } = InvalidParticipantId;
        public int AliveCount => aliveIds.Count;
        public IReadOnlyList<int> AliveIds => aliveIds;
        public IReadOnlyList<BombPassRankingEntry> Rankings => rankings;

        public BombPassMatchRules(BombPassConfig config, int? seed = null)
        {
            this.config = SanitizeConfig(config);
            random = seed.HasValue ? new Random(seed.Value) : new Random();
        }

        public void StartMatch(
            IReadOnlyList<int> participantIds,
            IReadOnlyDictionary<int, string> displayNames,
            int initialBombHolderId = InvalidParticipantId)
        {
            if (participantIds == null)
                throw new ArgumentNullException(nameof(participantIds));

            if (participantIds.Count < MinPlayers || participantIds.Count > MaxPlayers)
                throw new ArgumentOutOfRangeException(
                    nameof(participantIds),
                    $"참가 인원은 최소 {MinPlayers}명에서 최대 {MaxPlayers}명이어야 합니다.");

            aliveIds.Clear();
            participantNames.Clear();
            rankings.Clear();

            for (int i = 0; i < participantIds.Count; i++)
            {
                int id = participantIds[i];
                if (aliveIds.Contains(id))
                    throw new ArgumentException($"중복된 참가자 ID입니다: {id}", nameof(participantIds));

                aliveIds.Add(id);
                string name = displayNames != null && displayNames.TryGetValue(id, out string resolved)
                    ? resolved
                    : $"플레이어 {i + 1}";
                participantNames[id] = name;
            }

            TotalParticipants = aliveIds.Count;
            CurrentRound = 1;
            BombHolderId = InvalidParticipantId;
            BombRemainingTime = config.BombDuration;
            PassCooldownRemaining = 0f;
            preferredFirstHolderId = aliveIds.Contains(initialBombHolderId)
                ? initialBombHolderId
                : InvalidParticipantId;

            if (config.CountdownDuration > 0f)
            {
                Phase = BombPassPhase.Countdown;
                PhaseRemainingTime = config.CountdownDuration;
            }
            else
            {
                BeginPlayingRound(true);
            }
        }

        public bool IsAlive(int participantId)
        {
            return aliveIds.Contains(participantId);
        }

        public string GetDisplayName(int participantId)
        {
            return participantNames.TryGetValue(participantId, out string name)
                ? name
                : $"플레이어 {participantId}";
        }

        public bool CanPassBomb(int requesterId, int targetId)
        {
            if (Phase != BombPassPhase.Playing)
                return false;

            if (requesterId != BombHolderId)
                return false;

            if (PassCooldownRemaining > 0f)
                return false;

            if (requesterId == targetId)
                return false;

            return IsAlive(targetId);
        }

        public bool TryPassBomb(int requesterId, int targetId)
        {
            if (!CanPassBomb(requesterId, targetId))
                return false;

            BombHolderId = targetId;
            PassCooldownRemaining = config.PassCooldown;
            return true;
        }

        public BombPassTickResult Tick(float deltaTime)
        {
            var result = new BombPassTickResult
            {
                EliminatedParticipantId = InvalidParticipantId,
                CurrentBombHolderId = BombHolderId
            };

            if (deltaTime <= 0f)
                return result;

            switch (Phase)
            {
                case BombPassPhase.Countdown:
                    TickCountdown(deltaTime, ref result);
                    break;
                case BombPassPhase.Playing:
                    TickPlaying(deltaTime, ref result);
                    break;
                case BombPassPhase.RoundInterval:
                    TickRoundInterval(deltaTime, ref result);
                    break;
            }

            return result;
        }

        private void TickCountdown(float deltaTime, ref BombPassTickResult result)
        {
            PhaseRemainingTime -= deltaTime;
            if (PhaseRemainingTime > 0f)
                return;

            PhaseRemainingTime = 0f;
            BeginPlayingRound(true);
            result.PhaseChanged = true;
            result.BombHolderChanged = true;
            result.CurrentBombHolderId = BombHolderId;
        }

        private void TickPlaying(float deltaTime, ref BombPassTickResult result)
        {
            if (PassCooldownRemaining > 0f)
            {
                PassCooldownRemaining = Math.Max(0f, PassCooldownRemaining - deltaTime);
            }

            BombRemainingTime -= deltaTime;
            if (BombRemainingTime > 0f)
                return;

            BombRemainingTime = 0f;
            EliminateCurrentHolder(ref result);
        }

        private void TickRoundInterval(float deltaTime, ref BombPassTickResult result)
        {
            PhaseRemainingTime -= deltaTime;
            if (PhaseRemainingTime > 0f)
                return;

            PhaseRemainingTime = 0f;
            CurrentRound++;
            BeginPlayingRound(false);
            result.PhaseChanged = true;
            result.BombHolderChanged = true;
            result.CurrentBombHolderId = BombHolderId;
        }

        private void BeginPlayingRound(bool isFirstRound)
        {
            Phase = BombPassPhase.Playing;
            BombRemainingTime = config.BombDuration;
            PassCooldownRemaining = 0f;

            if (isFirstRound && preferredFirstHolderId != InvalidParticipantId && IsAlive(preferredFirstHolderId))
            {
                BombHolderId = preferredFirstHolderId;
            }
            else
            {
                BombHolderId = PickRandomAliveParticipant();
            }
        }

        private void EliminateCurrentHolder(ref BombPassTickResult result)
        {
            int eliminatedId = BombHolderId;
            int rank = aliveIds.Count;

            aliveIds.Remove(eliminatedId);
            rankings.Add(new BombPassRankingEntry(
                eliminatedId,
                GetDisplayName(eliminatedId),
                rank,
                CurrentRound));

            BombHolderId = InvalidParticipantId;
            PassCooldownRemaining = 0f;

            result.HasElimination = true;
            result.EliminatedParticipantId = eliminatedId;
            result.EliminatedRank = rank;
            result.BombHolderChanged = true;
            result.CurrentBombHolderId = InvalidParticipantId;

            if (aliveIds.Count <= 1)
            {
                if (aliveIds.Count == 1)
                {
                    int winnerId = aliveIds[0];
                    rankings.Add(new BombPassRankingEntry(
                        winnerId,
                        GetDisplayName(winnerId),
                        1,
                        0));
                }

                rankings.Sort((a, b) => a.Rank.CompareTo(b.Rank));
                Phase = BombPassPhase.Finished;
                PhaseRemainingTime = 0f;
                result.PhaseChanged = true;
                result.MatchFinished = true;
                return;
            }

            if (config.RoundIntervalDuration > 0f)
            {
                Phase = BombPassPhase.RoundInterval;
                PhaseRemainingTime = config.RoundIntervalDuration;
                result.PhaseChanged = true;
            }
            else
            {
                CurrentRound++;
                BeginPlayingRound(false);
                result.PhaseChanged = true;
                result.BombHolderChanged = true;
                result.CurrentBombHolderId = BombHolderId;
            }
        }

        private int PickRandomAliveParticipant()
        {
            if (aliveIds.Count == 0)
                return InvalidParticipantId;

            int index = random.Next(0, aliveIds.Count);
            return aliveIds[index];
        }

        private static BombPassConfig SanitizeConfig(BombPassConfig source)
        {
            return new BombPassConfig
            {
                CountdownDuration = Math.Max(0f, source.CountdownDuration),
                BombDuration = source.BombDuration > 0.1f ? source.BombDuration : 10f,
                RoundIntervalDuration = Math.Max(0f, source.RoundIntervalDuration),
                PassCooldown = Math.Max(0f, source.PassCooldown)
            };
        }
    }
}
