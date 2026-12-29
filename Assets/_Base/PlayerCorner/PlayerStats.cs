using System;
using Unity.Netcode;

namespace HaemulBibim.Board
{
    /// <summary>한 사람의 스탯 네 가지: 건강, 근력, 지능, 운</summary>
    public struct PlayerStats : INetworkSerializable
    {
        public int Health, Strength, Intelligence, Luck;

        public int this[StatType type]
        {
            get
            {
                switch (type)
                {
                    case StatType.Health: return Health;
                    case StatType.Strength: return Strength;
                    case StatType.Intelligence: return Intelligence;
                    case StatType.Luck: return Luck;
                    default: throw new ArgumentOutOfRangeException(nameof(type));
                }
            }
            set
            {
                switch (type)
                {
                    case StatType.Health: Health = value; break;
                    case StatType.Strength: Strength = value; break;
                    case StatType.Intelligence: Intelligence = value; break;
                    case StatType.Luck: Luck = value; break;
                    default: throw new ArgumentOutOfRangeException(nameof(type));
                }
            }
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Health);
            serializer.SerializeValue(ref Strength);
            serializer.SerializeValue(ref Intelligence);
            serializer.SerializeValue(ref Luck);
        }
    }
}
