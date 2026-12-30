using System;

namespace HaemulBibim.SubwayBoss
{
    /// <summary>보스의 지금 상태. 그대로 네트워크로 보낸다. 각도는 라디안이고 0이 +Z다.</summary>
    public struct BossState
    {
        public int Tick;
        public float X, Z, Yaw;
        public float Health, MaxHealth, Posture;
        public BossMove Move;
        public int MoveTick;
        /// <summary>몇 번째 동작인지. 같은 공격에 두 번 맞지 않게 하는 데 쓴다.</summary>
        public int Serial;
        /// <summary>노리는 자리와 붙잡은 자리. 없으면 -1</summary>
        public sbyte Target, Held;
        public bool IsRaged;
    }

    public enum HeroAct : byte { Free, Roll, Light1, Light2, Light3, Heavy, Drink, Revive, Stagger, Knocked, Held, Downed }

    [Flags]
    public enum HeroKeys : byte { None = 0, Roll = 1, Light = 2, Heavy = 4, Drink = 8, Revive = 16, Run = 32, Lock = 64 }

    /// <summary>한 틱 동안 누른 것</summary>
    public struct HeroInput
    {
        /// <summary>0이면 서 있고, 1~255는 움직일 방향(1이 +Z, 시계 방향)</summary>
        public byte Way;
        /// <summary>공격할 때 바라볼 방향. 같은 단위</summary>
        public byte Aim;
        public HeroKeys Keys;
        /// <summary>누를 때 화면에 보이던 보스의 틱. 방장은 이때의 보스와 견줘 맞았는지 정한다.</summary>
        public int Seen;

        public readonly bool Has(HeroKeys key) => (Keys & key) != 0;
        public static byte Pack(float yaw) => (byte)(1 + ((int)MathF.Round(yaw / BossMoves.Tau * 255f) % 255 + 255) % 255);
        public static float Unpack(byte way) => (way - 1) / 255f * BossMoves.Tau;
    }

    /// <summary>한 사람의 지금 상태. 그대로 네트워크로 보낸다.</summary>
    public struct HeroState
    {
        public int Tick;
        public float X, Z, Yaw, Speed;
        public float Health, Stamina, Breath;
        public HeroAct Act;
        public int ActTick;
        /// <summary>미리 눌러 둔 행동과 남은 틱</summary>
        public HeroKeys Queued;
        public byte QueuedWay;
        public int QueueLeft;
        /// <summary>구르는 방향, 또는 밀려나는 방향과 빠르기</summary>
        public float PushX, PushZ;
        /// <summary>모아치기를 모은 틱. 놓으면 음수가 아닌 값으로 굳는다.</summary>
        public int Charge;
        public bool IsReleased;
        public int Guard;
        public byte Flasks;
        /// <summary>쓰러진 사람을 일으킨 정도(틱)</summary>
        public int Rescue;

        public readonly bool IsUp => Act != HeroAct.Downed;
    }

    /// <summary>음표 하나, 여러 개 쏘는 음표, 퍼지는 음파, 내려찍은 충격파</summary>
    public enum ShotKind : byte { Note, Fan, Ring, Wave }

    /// <summary>날아가는 음표나 퍼지는 파동. 나온 순간만 알면 어디서든 같은 자리에 그릴 수 있다.</summary>
    public struct Shot
    {
        public int Id, Tick;
        public ShotKind Kind;
        public float X, Z, Yaw;
        /// <summary>한꺼번에 쏘는 개수와 벌어진 각도. 한 바퀴면 원형으로 퍼진다.</summary>
        public byte Count;
        public float Spread;

        public readonly bool IsRing => Kind is ShotKind.Ring or ShotKind.Wave;
        public readonly float Speed => Kind switch { ShotKind.Note => BossMoves.NoteSpeed, ShotKind.Fan => BossMoves.FanSpeed, ShotKind.Ring => BossMoves.RingSpeed, _ => BossMoves.WaveSpeed };
        public readonly float Damage => Kind switch { ShotKind.Note => BossMoves.NoteDamage, ShotKind.Fan => BossMoves.FanDamage, ShotKind.Ring => BossMoves.RingDamage, _ => BossMoves.WaveDamage };
        public readonly float Seconds => Kind switch { ShotKind.Note => BossMoves.NoteSeconds, ShotKind.Fan => BossMoves.FanSeconds, ShotKind.Ring => BossMoves.RingSeconds, _ => BossMoves.WaveSeconds };

        public readonly float Age(float tick) => (tick - Tick) * BossMoves.Step;
        public readonly bool IsOver(float tick) => Age(tick) > Seconds;
        /// <summary>퍼지는 파동의 반지름</summary>
        public readonly float Radius(float age) => (Kind == ShotKind.Wave ? BossMoves.WaveStart : 0f) + age * Speed;

        /// <summary>한꺼번에 쏜 것을 하나씩 나눈다. 번호는 차례로 이어진다.</summary>
        public readonly Shot[] Split()
        {
            var each = new Shot[Math.Max(1, (int)Count)];
            bool isFull = Spread > 6.28f;
            for (int i = 0; i < each.Length; i++)
            {
                each[i] = this;
                each[i].Id = Id + i;
                each[i].Count = 1;
                if (each.Length > 1) each[i].Yaw = isFull ? Yaw + i * Spread / each.Length : Yaw + ((float)i / (each.Length - 1) - 0.5f) * Spread;
            }
            return each;
        }

        public readonly bool Touches(int tick, float x, float z)
        {
            float age = Age(tick);
            if (age < 0f || IsOver(tick)) return false;
            if (IsRing)
            {
                float away = MathF.Sqrt((x - X) * (x - X) + (z - Z) * (z - Z));
                return MathF.Abs(away - Radius(age)) <= BossMoves.RingWidth * 0.5f + BossMoves.PlayerRadius * 0.6f;
            }
            float dx = x - X - MathF.Sin(Yaw) * age * Speed, dz = z - Z - MathF.Cos(Yaw) * age * Speed;
            float reach = BossMoves.NoteRadius + BossMoves.PlayerRadius;
            return dx * dx + dz * dz <= reach * reach;
        }
    }
}
