using System;
using Unity.Collections;
using Unity.Netcode;

namespace HaemulBibim.TurnFlow
{
    /// <summary>
    /// NetworkList로 모든 클라이언트에 자동 동기화되는 플레이어 턴 상태 구조체
    /// </summary>
    public struct TurnPlayerNetState : INetworkSerializable, IEquatable<TurnPlayerNetState>
    {
        public ulong ClientId;
        public FixedString64Bytes DisplayName;
        public int TileIndex;
        public int Score;
        public int LapCount;
        public byte ColorIndex;
        public bool HasRolledThisTurn;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref DisplayName);
            serializer.SerializeValue(ref TileIndex);
            serializer.SerializeValue(ref Score);
            serializer.SerializeValue(ref LapCount);
            serializer.SerializeValue(ref ColorIndex);
            serializer.SerializeValue(ref HasRolledThisTurn);
        }

        public bool Equals(TurnPlayerNetState other)
        {
            return ClientId == other.ClientId
                   && DisplayName.Equals(other.DisplayName)
                   && TileIndex == other.TileIndex
                   && Score == other.Score
                   && LapCount == other.LapCount
                   && ColorIndex == other.ColorIndex
                   && HasRolledThisTurn == other.HasRolledThisTurn;
        }

        public override bool Equals(object obj)
        {
            return obj is TurnPlayerNetState other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = ClientId.GetHashCode();
                hash = (hash * 397) ^ DisplayName.GetHashCode();
                hash = (hash * 397) ^ TileIndex;
                hash = (hash * 397) ^ Score;
                hash = (hash * 397) ^ LapCount;
                hash = (hash * 397) ^ ColorIndex;
                hash = (hash * 397) ^ HasRolledThisTurn.GetHashCode();
                return hash;
            }
        }
    }
}
