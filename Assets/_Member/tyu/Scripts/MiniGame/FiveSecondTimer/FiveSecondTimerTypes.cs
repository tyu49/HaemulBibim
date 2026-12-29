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
        Ended = 5
    }

    public enum FiveSecondTimerEndReason : byte
    {
        None = 0,
        AllSubmitted = 1,
        TimeExpired = 2,
        InsufficientPlayers = 3
    }

    [Serializable]
    public struct FiveSecondTimerConfig
    {
        public float TargetSeconds;
        public float CountdownDuration;
        public float MaxDuration;
        public float ClearVisibleUntilSeconds;
        public float FullyHiddenAtSeconds;

        public static FiveSecondTimerConfig CreateDefault()
        {
            return new FiveSecondTimerConfig
            {
                TargetSeconds = 5f,
                CountdownDuration = 3f,
                MaxDuration = 10f,
                ClearVisibleUntilSeconds = 1f,
                FullyHiddenAtSeconds = 2f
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
                && RecordedSeconds.Equals(other.RecordedSeconds)
                && AbsErrorSeconds.Equals(other.AbsErrorSeconds);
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
