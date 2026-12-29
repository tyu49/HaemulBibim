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

        public FiveSecondTimerConfig Config => config;
        public FiveSecondTimerPhase Phase { get; private set; } = FiveSecondTimerPhase.WaitingPlayers;
        public FiveSecondTimerEndReason EndReason { get; private set; } = FiveSecondTimerEndReason.None;
        public double PhaseStartServerTime { get; private set; }
        public double PhaseEndServerTime { get; private set; }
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
                {
                    EnterCountdown(serverTime);
                }
                return true;
            }

            if (Phase == FiveSecondTimerPhase.Countdown || Phase == FiveSecondTimerPhase.Playing)
            {
                if (participants.Count < MinPlayers)
                {
                    EndRound(FiveSecondTimerEndReason.InsufficientPlayers, serverTime);
                }
                else if (Phase == FiveSecondTimerPhase.Playing && AreAllSubmitted())
                {
                    EndRound(FiveSecondTimerEndReason.AllSubmitted, serverTime);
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
            if (record == null || record.IsReady)
                return false;

            record.IsReady = true;

            if (AreAllReady())
            {
                EnterCountdown(serverTime);
            }

            return true;
        }

        public bool TrySubmitStop(ulong clientId, double serverTime)
        {
            if (Phase != FiveSecondTimerPhase.Playing)
                return false;

            FiveSecondTimerParticipantRecord record = FindParticipant(clientId);
            if (record == null || record.HasSubmitted || record.IsTimedOut)
                return false;

            double rawElapsed = serverTime - PhaseStartServerTime;
            float elapsed = (float)Math.Max(0.0, Math.Min(config.MaxDuration, rawElapsed));

            record.HasSubmitted = true;
            record.IsTimedOut = false;
            record.RecordedSeconds = elapsed;
            record.AbsErrorSeconds = Math.Abs(elapsed - config.TargetSeconds);

            if (AreAllSubmitted())
            {
                EndRound(FiveSecondTimerEndReason.AllSubmitted, serverTime);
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

                MarkUnfinishedAsTimedOut();
                EndRound(FiveSecondTimerEndReason.TimeExpired, serverTime);
                return true;
            }

            return false;
        }

        public void ResetToWaiting()
        {
            EndReason = FiveSecondTimerEndReason.None;
            PhaseStartServerTime = 0.0;
            PhaseEndServerTime = 0.0;

            for (int i = 0; i < participants.Count; i++)
            {
                FiveSecondTimerParticipantRecord record = participants[i];
                record.IsReady = false;
                record.HasSubmitted = false;
                record.IsTimedOut = false;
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
                if (participants[i].IsReady)
                    count++;
            }
            return count;
        }

        public int CountSubmitted()
        {
            int count = 0;
            for (int i = 0; i < participants.Count; i++)
            {
                if (participants[i].HasSubmitted)
                    count++;
            }
            return count;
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
            EndReason = FiveSecondTimerEndReason.None;
            Phase = FiveSecondTimerPhase.Countdown;
            PhaseStartServerTime = serverTime;
            PhaseEndServerTime = serverTime + config.CountdownDuration;
        }

        private void EnterPlaying(double serverTime)
        {
            Phase = FiveSecondTimerPhase.Playing;
            PhaseStartServerTime = serverTime;
            PhaseEndServerTime = serverTime + config.MaxDuration;

            for (int i = 0; i < participants.Count; i++)
            {
                FiveSecondTimerParticipantRecord record = participants[i];
                record.HasSubmitted = false;
                record.IsTimedOut = false;
                record.RecordedSeconds = -1f;
                record.AbsErrorSeconds = -1f;
            }
        }

        private void EndRound(FiveSecondTimerEndReason reason, double serverTime)
        {
            EndReason = reason;
            Phase = FiveSecondTimerPhase.Ended;
            PhaseStartServerTime = serverTime;
            PhaseEndServerTime = serverTime;
        }

        private void MarkUnfinishedAsTimedOut()
        {
            for (int i = 0; i < participants.Count; i++)
            {
                FiveSecondTimerParticipantRecord record = participants[i];
                if (!record.HasSubmitted)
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
                if (!participants[i].IsReady)
                    return false;
            }

            return true;
        }

        private bool AreAllSubmitted()
        {
            if (participants.Count == 0)
                return false;

            for (int i = 0; i < participants.Count; i++)
            {
                if (!participants[i].HasSubmitted)
                    return false;
            }

            return true;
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

            return new FiveSecondTimerConfig
            {
                TargetSeconds = target,
                CountdownDuration = countdown,
                MaxDuration = maxDuration,
                ClearVisibleUntilSeconds = clearUntil,
                FullyHiddenAtSeconds = hiddenAt
            };
        }
    }
}
