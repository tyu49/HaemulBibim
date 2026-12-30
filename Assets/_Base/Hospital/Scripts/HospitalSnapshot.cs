using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Hospital
{
    public struct HospitalPose
    {
        public Vector2 Position;
        public float Yaw, Pitch, SafeLeft;
        public bool IsLit;
        public sbyte Locker;
        public byte Lives;
        public PersonState State;
    }

    /// <summary>방장이 자주 보내는 현재 상황. 하나쯤 빠져도 다음 것으로 이어지도록 늘 전체를 담는다.</summary>
    public struct HospitalSnapshot : INetworkSerializable
    {
        public HospitalPose[] People;
        public float TimeLeft, LungeWait;
        public byte Collected;
        public MonsterBody Body;

        public static HospitalSnapshot From(HospitalRules rules)
        {
            var people = new HospitalPose[rules.People.Count];
            for (int i = 0; i < people.Length; i++)
            {
                HospitalPerson person = rules.People[i];
                people[i] = new HospitalPose
                {
                    Position = person.Position, Yaw = person.Yaw, Pitch = person.Pitch, SafeLeft = person.SafeLeft, IsLit = person.IsLit,
                    Locker = (sbyte)person.Locker, Lives = (byte)Mathf.Max(0, person.Lives), State = person.State
                };
            }
            return new HospitalSnapshot { People = people, TimeLeft = rules.TimeLeft, LungeWait = rules.LungeWait, Collected = (byte)rules.Collected, Body = rules.Body };
        }

        public static HospitalSnapshot Lerp(in HospitalSnapshot a, in HospitalSnapshot b, float t)
        {
            HospitalSnapshot mixed = b;
            mixed.People = (HospitalPose[])b.People.Clone();
            for (int i = 0; i < mixed.People.Length && i < a.People.Length; i++)
            {
                HospitalPose from = a.People[i], to = b.People[i];
                // 사물함을 드나들 때는 미끄러지지 않고 바로 옮긴다.
                if (from.Locker == to.Locker) mixed.People[i].Position = Vector2.LerpUnclamped(from.Position, to.Position, t);
                mixed.People[i].Yaw = Mathf.LerpAngle(from.Yaw, to.Yaw, t);
                mixed.People[i].Pitch = Mathf.Lerp(from.Pitch, to.Pitch, t);
            }
            mixed.TimeLeft = Mathf.Lerp(a.TimeLeft, b.TimeLeft, t);
            return mixed;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            byte count = (byte)(People?.Length ?? 0);
            serializer.SerializeValue(ref count);
            if (serializer.IsReader) People = new HospitalPose[count];
            for (int i = 0; i < count; i++)
            {
                ref HospitalPose person = ref People[i];
                serializer.SerializeValue(ref person.Position);
                serializer.SerializeValue(ref person.Yaw);
                serializer.SerializeValue(ref person.Pitch);
                serializer.SerializeValue(ref person.SafeLeft);
                serializer.SerializeValue(ref person.IsLit);
                serializer.SerializeValue(ref person.Locker);
                serializer.SerializeValue(ref person.Lives);
                serializer.SerializeValue(ref person.State);
            }
            serializer.SerializeValue(ref TimeLeft);
            serializer.SerializeValue(ref LungeWait);
            serializer.SerializeValue(ref Collected);
            serializer.SerializeValue(ref Body);
        }
    }
}
