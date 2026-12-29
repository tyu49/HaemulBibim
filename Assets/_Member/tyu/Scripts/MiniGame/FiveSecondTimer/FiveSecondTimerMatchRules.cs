using System;
using System.Collections.Generic;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    public sealed class FiveSecondTimerMatchRules
    {
        public const int MinPlayers = 2;
        public const int MaxPlayers = 4;

        private readonly FiveSecondTimerConfig config;
        private readonly List<FiveSecondTimerParticipantRecord> participants = new List<FiveSecondTimerParticipantRecord>(MaxPlayers);
        private bool waitingAllSubmittedReveal;

        public FiveSecondTimerConfig Config => config;
        public FiveSecondTimerPhase Phase { get; private set; } = FiveSecondTimerPhase.WaitingPlayers;
        public FiveSecondTimerEndReason EndReason { get; private set; } = FiveSecondTimerEndReason.None;
        public double PhaseStartServerTime { get; private set; }
        public double PhaseEndServerTime { get; private set; }
        public int CurrentRound { get; private set; } = 1;
        public bool IsAllTiedThisRound { get; private set; }
        public IReadOnlyList<FiveSecondTimerParticipantRecord> Participants => participants;

        public FiveSecondTimerMatchRules(FiveSecondTimerConfig sourceConfig)
        {
            config = SanitizeConfig(sourceConfig);
        }

        public bool CanAcceptNewParticipant()
        {
            if (participants.Count >= MaxPlayers)
                return false;

            return Phase == FiveSecondTimerPhase.Idle
                || Phase == FiveSecondTimerPhase.WaitingPlayers
                || Phase == FiveSecondTimerPhase.WaitingReady;
        }

        public bool TryAddParticipant(ulong clientId, string displayName)
        {
            if (!CanAcceptNewParticipant())
                return false;

            if (FindParticipant(clientId) != null)
                return false;

            int slot = participants.Count;
            string resolvedName = string.IsNullOrWhiteSpace(displayName) ? $"플레이어 {slot + 1}" : displayName;
            participants.Add(new FiveSecondTimerParticipantRecord(clientId, resolvedName, slot));
            ReassignSlots();
            RefreshWaitingPhase();
            return true;
        }

        public bool TryUpdateDisplayName(ulong clientId, string displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName))
                return false;

            FiveSecondTimerParticipantRecord record = FindParticipant(clientId);
            if (record == null || record.DisplayName == displayName)
                return false;

            record.DisplayName = displayName;
            return true;
        }

        public bool RemoveParticipant(ulong clientId, double serverTime)
        {
            int index = FindParticipantIndex(clientId);
            if (index < 0)
                return false;

            participants.RemoveAt(index);
            ReassignSlots();

            if (Phase == FiveSecondTimerPhase.WaitingPlayers || Phase == FiveSecondTimerPhase.WaitingReady)
            {
                RefreshWaitingPhase();
                if (Phase == FiveSecondTimerPhase.WaitingReady && AreAllReady())
                    EnterCountdown(serverTime);
                return true;
            }

            if (Phase == FiveSecondTimerPhase.Countdown || Phase == FiveSecondTimerPhase.Playing || Phase == FiveSecondTimerPhase.ResultReveal)
            {
                int aliveCount = CountAlive();
                if (aliveCount <= 1)
                {
                    AssignWinnerIfRemaining();
                    EndMatch(FiveSecondTimerEndReason.InsufficientPlayers, serverTime);
                }
                else if (Phase == FiveSecondTimerPhase.Playing && AreAllAliveSubmitted() && !waitingAllSubmittedReveal)
                {
                    waitingAllSubmittedReveal = true;
                    PhaseEndServerTime = serverTime + config.AllSubmittedRevealDelay;
                }
            }

            return true;
        }

        public bool TryMarkReady(ulong clientId, double serverTime)
        {
            if (Phase != FiveSecondTimerPhase.WaitingReady)
                return false;

            if (participants.Count < MinPlayers)
                return false;

            FiveSecondTimerParticipantRecord record = FindParticipant(clientId);
            if (record == null || record.IsReady || record.IsEliminated)
                return false;

            record.IsReady = true;

            if (AreAllReady())
            {
                CurrentRound = 1;
                EnterCountdown(serverTime);
            }

            return true;
        }

        public bool TrySubmitStop(ulong clientId, double serverTime)
        {
            if (Phase != FiveSecondTimerPhase.Playing)
                return false;

            FiveSecondTimerParticipantRecord record = FindParticipant(clientId);
            if (record == null || record.IsEliminated || record.HasSubmitted || record.IsTimedOut)
                return false;

            double rawElapsed = serverTime - PhaseStartServerTime;
            float elapsed = (float)Math.Max(0.0, Math.Min(config.MaxDuration, rawElapsed));

            record.HasSubmitted = true;
            record.IsTimedOut = false;
            record.RecordedSeconds = elapsed;
            record.AbsErrorSeconds = Math.Abs(elapsed - config.TargetSeconds);

            if (AreAllAliveSubmitted() && !waitingAllSubmittedReveal)
            {
                // 마지막 참가자의 Slap 애니메이션이 끝난 뒤 결과를 공개하기 위해 2초 대기
                waitingAllSubmittedReveal = true;
                PhaseEndServerTime = serverTime + config.AllSubmittedRevealDelay;
            }

            return true;
        }

        public bool EvaluateTime(double serverTime)
        {
            if (Phase == FiveSecondTimerPhase.Countdown)
            {
                if (serverTime < PhaseEndServerTime)
                    return false;

                EnterPlaying(serverTime);
                return true;
            }

            if (Phase == FiveSecondTimerPhase.Playing)
            {
                if (serverTime < PhaseEndServerTime)
                    return false;

                if (waitingAllSubmittedReveal)
                {
                    waitingAllSubmittedReveal = false;
                    EnterResultReveal(FiveSecondTimerEndReason.AllSubmitted, serverTime);
                    return true;
                }

                MarkUnfinishedAliveAsTimedOut();
                EnterResultReveal(FiveSecondTimerEndReason.TimeExpired, serverTime);
                return true;
            }

            if (Phase == FiveSecondTimerPhase.ResultReveal)
            {
                if (serverTime < PhaseEndServerTime)
                    return false;

                AdvanceAfterResultReveal(serverTime);
                return true;
            }

            return false;
        }

        public void ResetToWaiting()
        {
            waitingAllSubmittedReveal = false;
            EndReason = FiveSecondTimerEndReason.None;
            PhaseStartServerTime = 0.0;
            PhaseEndServerTime = 0.0;
            CurrentRound = 1;
            IsAllTiedThisRound = false;

            for (int i = 0; i < participants.Count; i++)
            {
                FiveSecondTimerParticipantRecord record = participants[i];
                record.IsReady = false;
                record.HasSubmitted = false;
                record.IsTimedOut = false;
                record.IsEliminated = false;
                record.IsRoundLoser = false;
                record.FinalRank = 0;
                record.RecordedSeconds = -1f;
                record.AbsErrorSeconds = -1f;
            }

            RefreshWaitingPhase();
        }

        public int CountReady()
        {
            int count = 0;
            for (int i = 0; i < participants.Count; i++)
            {
                if (!participants[i].IsEliminated && participants[i].IsReady)
                    count++;
            }
            return count;
        }

        public int CountAlive()
        {
            int count = 0;
            for (int i = 0; i < participants.Count; i++)
            {
                if (!participants[i].IsEliminated)
                    count++;
            }
            return count;
        }

        public int CountSubmitted()
        {
            int count = 0;
            for (int i = 0; i < participants.Count; i++)
            {
                if (!participants[i].IsEliminated && participants[i].HasSubmitted)
                    count++;
            }
            return count;
        }

        public List<FiveSecondTimerResultEntry> BuildFinalRankings()
        {
            var results = new List<FiveSecondTimerResultEntry>(participants.Count);
            for (int i = 0; i < participants.Count; i++)
            {
                FiveSecondTimerParticipantRecord r = participants[i];
                int rank = r.FinalRank > 0 ? r.FinalRank : (r.IsEliminated ? participants.Count : 1);
                results.Add(new FiveSecondTimerResultEntry(
                    r.ClientId,
                    r.DisplayName,
                    rank,
                    r.RecordedSeconds,
                    r.AbsErrorSeconds));
            }

            results.Sort((a, b) => a.FinalRank.CompareTo(b.FinalRank));
            return results;
        }

        public static float CalculateTimerNumberAlpha(float elapsedSeconds, FiveSecondTimerConfig timerConfig)
        {
            float clearUntil = Math.Max(0f, timerConfig.ClearVisibleUntilSeconds);
            float hiddenAt = Math.Max(clearUntil + 0.01f, timerConfig.FullyHiddenAtSeconds);

            if (elapsedSeconds <= clearUntil)
                return 1f;

            if (elapsedSeconds >= hiddenAt)
                return 0f;

            float t = (elapsedSeconds - clearUntil) / (hiddenAt - clearUntil);
            return 1f - t;
        }

        private void EnterCountdown(double serverTime)
        {
            waitingAllSubmittedReveal = false;
            EndReason = FiveSecondTimerEndReason.None;
            IsAllTiedThisRound = false;
            Phase = FiveSecondTimerPhase.Countdown;
            PhaseStartServerTime = serverTime;
            PhaseEndServerTime = serverTime + config.CountdownDuration;

            for (int i = 0; i < participants.Count; i++)
            {
                if (!participants[i].IsEliminated)
                {
                    participants[i].HasSubmitted = false;
                    participants[i].IsTimedOut = false;
                    participants[i].IsRoundLoser = false;
                    participants[i].RecordedSeconds = -1f;
                    participants[i].AbsErrorSeconds = -1f;
                }
            }
        }

        private void EnterPlaying(double serverTime)
        {
            waitingAllSubmittedReveal = false;
            Phase = FiveSecondTimerPhase.Playing;
            PhaseStartServerTime = serverTime;
            PhaseEndServerTime = serverTime + config.MaxDuration;

            for (int i = 0; i < participants.Count; i++)
            {
                FiveSecondTimerParticipantRecord record = participants[i];
                if (record.IsEliminated)
                    continue;

                record.HasSubmitted = false;
                record.IsTimedOut = false;
                record.IsRoundLoser = false;
                record.RecordedSeconds = -1f;
                record.AbsErrorSeconds = -1f;
            }
        }

        private void EnterResultReveal(FiveSecondTimerEndReason reason, double serverTime)
        {
            waitingAllSubmittedReveal = false;
            EndReason = reason;
            Phase = FiveSecondTimerPhase.ResultReveal;
            PhaseStartServerTime = serverTime;
            PhaseEndServerTime = serverTime + config.ResultRevealDuration;

            EvaluateRoundLoser();
        }

        private void EvaluateRoundLoser()
        {
            IsAllTiedThisRound = false;
            for (int i = 0; i < participants.Count; i++)
                participants[i].IsRoundLoser = false;

            var alive = new List<FiveSecondTimerParticipantRecord>(MaxPlayers);
            for (int i = 0; i < participants.Count; i++)
            {
                if (!participants[i].IsEliminated)
                    alive.Add(participants[i]);
            }

            if (alive.Count <= 1)
                return;

            // 1. 전원 시간 초과인지 확인 → 전원 동점이므로 재경기
            bool allTimedOut = true;
            for (int i = 0; i < alive.Count; i++)
            {
                if (!alive[i].IsTimedOut)
                {
                    allTimedOut = false;
                    break;
                }
            }

            if (allTimedOut)
            {
                IsAllTiedThisRound = true;
                return;
            }

            // 2. 시간 초과자 제외하고 전원 오차 차이가 0.001초 이하인지 확인
            bool anyTimedOut = false;
            float minError = float.MaxValue;
            float maxError = float.MinValue;
            for (int i = 0; i < alive.Count; i++)
            {
                if (alive[i].IsTimedOut)
                {
                    anyTimedOut = true;
                    continue;
                }

                float err = alive[i].AbsErrorSeconds;
                if (err < minError) minError = err;
                if (err > maxError) maxError = err;
            }

            if (!anyTimedOut && (maxError - minError) <= config.TieToleranceSeconds)
            {
                IsAllTiedThisRound = true;
                return;
            }

            // 3. 꼴등 선정 (시간 초과 우선, 없으면 오차 최대)
            FiveSecondTimerParticipantRecord worst = alive[0];
            for (int i = 1; i < alive.Count; i++)
            {
                FiveSecondTimerParticipantRecord candidate = alive[i];
                if (IsWorse(candidate, worst))
                    worst = candidate;
            }

            worst.IsRoundLoser = true;
        }

        private static bool IsWorse(FiveSecondTimerParticipantRecord candidate, FiveSecondTimerParticipantRecord current)
        {
            if (candidate.IsTimedOut != current.IsTimedOut)
                return candidate.IsTimedOut;

            return candidate.AbsErrorSeconds > current.AbsErrorSeconds;
        }

        private void AdvanceAfterResultReveal(double serverTime)
        {
            if (IsAllTiedThisRound)
            {
                EnterCountdown(serverTime);
                return;
            }

            int aliveBefore = CountAlive();
            for (int i = 0; i < participants.Count; i++)
            {
                FiveSecondTimerParticipantRecord r = participants[i];
                if (!r.IsEliminated && r.IsRoundLoser)
                {
                    r.IsEliminated = true;
                    r.IsRoundLoser = false;
                    r.FinalRank = aliveBefore;
                    break;
                }
            }

            int aliveAfter = CountAlive();
            if (aliveAfter <= 1)
            {
                AssignWinnerIfRemaining();
                EndMatch(FiveSecondTimerEndReason.LastSurvivor, serverTime);
                return;
            }

            CurrentRound++;
            EnterCountdown(serverTime);
        }

        private void AssignWinnerIfRemaining()
        {
            for (int i = 0; i < participants.Count; i++)
            {
                if (!participants[i].IsEliminated && participants[i].FinalRank == 0)
                    participants[i].FinalRank = 1;
            }
        }

        private void EndMatch(FiveSecondTimerEndReason reason, double serverTime)
        {
            waitingAllSubmittedReveal = false;
            EndReason = reason;
            Phase = FiveSecondTimerPhase.Ended;
            PhaseStartServerTime = serverTime;
            PhaseEndServerTime = serverTime;
            IsAllTiedThisRound = false;
        }

        private void MarkUnfinishedAliveAsTimedOut()
        {
            for (int i = 0; i < participants.Count; i++)
            {
                FiveSecondTimerParticipantRecord record = participants[i];
                if (!record.IsEliminated && !record.HasSubmitted)
                {
                    record.IsTimedOut = true;
                    record.RecordedSeconds = -1f;
                    record.AbsErrorSeconds = float.MaxValue;
                }
            }
        }

        private void RefreshWaitingPhase()
        {
            if (participants.Count < MinPlayers)
            {
                Phase = FiveSecondTimerPhase.WaitingPlayers;
                for (int i = 0; i < participants.Count; i++)
                    participants[i].IsReady = false;
            }
            else
            {
                Phase = FiveSecondTimerPhase.WaitingReady;
            }
        }

        private bool AreAllReady()
        {
            if (participants.Count < MinPlayers)
                return false;

            for (int i = 0; i < participants.Count; i++)
            {
                if (!participants[i].IsEliminated && !participants[i].IsReady)
                    return false;
            }

            return true;
        }

        private bool AreAllAliveSubmitted()
        {
            int alive = 0;
            for (int i = 0; i < participants.Count; i++)
            {
                if (participants[i].IsEliminated)
                    continue;

                alive++;
                if (!participants[i].HasSubmitted)
                    return false;
            }

            return alive > 0;
        }

        private void ReassignSlots()
        {
            for (int i = 0; i < participants.Count; i++)
                participants[i].Slot = i;
        }

        private FiveSecondTimerParticipantRecord FindParticipant(ulong clientId)
        {
            int index = FindParticipantIndex(clientId);
            return index >= 0 ? participants[index] : null;
        }

        private int FindParticipantIndex(ulong clientId)
        {
            for (int i = 0; i < participants.Count; i++)
            {
                if (participants[i].ClientId == clientId)
                    return i;
            }
            return -1;
        }

        private static FiveSecondTimerConfig SanitizeConfig(FiveSecondTimerConfig source)
        {
            float target = source.TargetSeconds > 0.1f ? source.TargetSeconds : 5f;
            float countdown = Math.Max(0f, source.CountdownDuration);
            float maxDuration = source.MaxDuration > target ? source.MaxDuration : Math.Max(10f, target * 2f);
            float clearUntil = Math.Max(0f, Math.Min(source.ClearVisibleUntilSeconds, maxDuration));
            float hiddenAt = Math.Max(clearUntil + 0.05f, Math.Min(source.FullyHiddenAtSeconds, maxDuration));
            float revealDuration = source.ResultRevealDuration > 0.1f ? source.ResultRevealDuration : 3f;
            float tieTolerance = source.TieToleranceSeconds >= 0f ? source.TieToleranceSeconds : 0.001f;
            float allSubmittedDelay = source.AllSubmittedRevealDelay > 0f ? source.AllSubmittedRevealDelay : 2f;

            return new FiveSecondTimerConfig
            {
                TargetSeconds = target,
                CountdownDuration = countdown,
                MaxDuration = maxDuration,
                ClearVisibleUntilSeconds = clearUntil,
                FullyHiddenAtSeconds = hiddenAt,
                ResultRevealDuration = revealDuration,
                TieToleranceSeconds = tieTolerance,
                AllSubmittedRevealDelay = allSubmittedDelay
            };
        }
    }
}
