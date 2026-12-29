using System;
using Unity.Collections;
using Unity.Netcode;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    public enum FiveSecondTimerPhase : byte
    {
        Idle = 0,
        WaitingPlayers = 1,
        WaitingReady = 2,
        Countdown = 3,
        Playing = 4,
        ResultReveal = 5,
        Ended = 6
    }

    public enum FiveSecondTimerEndReason : byte
    {
        None = 0,
        AllSubmitted = 1,
        TimeExpired = 2,
        InsufficientPlayers = 3,
        LastSurvivor = 4
    }

    [Serializable]
    public struct FiveSecondTimerConfig
    {
        public float TargetSeconds;
        public float CountdownDuration;
        public float MaxDuration;
        public float ClearVisibleUntilSeconds;
        public float FullyHiddenAtSeconds;
        public float ResultRevealDuration;
        public float TieToleranceSeconds;
        public float AllSubmittedRevealDelay;

        public static FiveSecondTimerConfig CreateDefault()
        {
            return new FiveSecondTimerConfig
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
        }
    }

    public struct FiveSecondTimerPlayerState : INetworkSerializable, IEquatable<FiveSecondTimerPlayerState>
    {
        public ulong ClientId;
        public FixedString64Bytes DisplayName;
        public byte Slot;
        public bool IsReady;
        public bool HasSubmitted;
        public bool IsTimedOut;
        public bool IsEliminated;
        public bool IsRoundLoser;
        public byte FinalRank;
        public float RecordedSeconds;
        public float AbsErrorSeconds;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref DisplayName);
            serializer.SerializeValue(ref Slot);
            serializer.SerializeValue(ref IsReady);
            serializer.SerializeValue(ref HasSubmitted);
            serializer.SerializeValue(ref IsTimedOut);
            serializer.SerializeValue(ref IsEliminated);
            serializer.SerializeValue(ref IsRoundLoser);
            serializer.SerializeValue(ref FinalRank);
            serializer.SerializeValue(ref RecordedSeconds);
            serializer.SerializeValue(ref AbsErrorSeconds);
        }

        public bool Equals(FiveSecondTimerPlayerState other)
        {
            return ClientId == other.ClientId
                && DisplayName.Equals(other.DisplayName)
                && Slot == other.Slot
                && IsReady == other.IsReady
                && HasSubmitted == other.HasSubmitted
                && IsTimedOut == other.IsTimedOut
                && IsEliminated == other.IsEliminated
                && IsRoundLoser == other.IsRoundLoser
                && FinalRank == other.FinalRank
                && RecordedSeconds.Equals(other.RecordedSeconds)
                && AbsErrorSeconds.Equals(other.AbsErrorSeconds);
        }
    }

    public readonly struct FiveSecondTimerResultEntry
    {
        public ulong ClientId { get; }
        public string DisplayName { get; }
        public int FinalRank { get; }
        public float LastRecordedSeconds { get; }
        public float LastAbsErrorSeconds { get; }
        public bool IsWinner => FinalRank == 1;

        public FiveSecondTimerResultEntry(
            ulong clientId,
            string displayName,
            int finalRank,
            float lastRecordedSeconds,
            float lastAbsErrorSeconds)
        {
            ClientId = clientId;
            DisplayName = displayName;
            FinalRank = finalRank;
            LastRecordedSeconds = lastRecordedSeconds;
            LastAbsErrorSeconds = lastAbsErrorSeconds;
        }
    }

    public sealed class FiveSecondTimerParticipantRecord
    {
        public ulong ClientId { get; }
        public string DisplayName { get; set; }
        public int Slot { get; set; }
        public bool IsReady { get; set; }
        public bool HasSubmitted { get; set; }
        public bool IsTimedOut { get; set; }
        public bool IsEliminated { get; set; }
        public bool IsRoundLoser { get; set; }
        public int FinalRank { get; set; }
        public float RecordedSeconds { get; set; } = -1f;
        public float AbsErrorSeconds { get; set; } = -1f;

        public FiveSecondTimerParticipantRecord(ulong clientId, string displayName, int slot)
        {
            ClientId = clientId;
            DisplayName = displayName;
            Slot = slot;
        }
    }
}
