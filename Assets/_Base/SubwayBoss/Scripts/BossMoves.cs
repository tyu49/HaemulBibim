using System;

namespace HaemulBibim.SubwayBoss
{
    public enum BossMove : byte { Rest, Combo, Slam, Thrust, Notes, Spin, Rings, Grab, Beat, Rage, Broken, Dead, Leap, Gather, Fan, Burst, Flurry, Cyclone }

    /// <summary>맞은 사람에게 생기는 일</summary>
    public enum Impact : byte { Stagger, Knock, Grab }

    public enum StrikeShape : byte
    {
        /// <summary>보스 앞으로 벌어진 부채꼴</summary>
        Arc,
        /// <summary>보스 앞쪽 한 점을 둘러싼 원</summary>
        Circle,
        /// <summary>보스 앞으로 뻗은 띠</summary>
        Line
    }

    /// <summary>공격 하나가 닿는 때와 자리. 시간은 초, 거리는 미터다.</summary>
    public sealed class Strike
    {
        public StrikeShape Shape;
        public float From, To, Reach, HalfAngle, Width, Ahead, Damage;
        public Impact Impact;
    }

    /// <summary>동작 중에 앞으로(음수면 뒤로) 움직이는 구간</summary>
    public readonly struct Dash
    {
        public readonly float From, To, Speed;
        public Dash(float from, float to, float speed) { From = from; To = to; Speed = speed; }
    }

    /// <summary>동작 하나의 시간표. 화면의 동작(build_moves.py)과 같은 길이로 만든다.</summary>
    public sealed class MoveData
    {
        public float Seconds;
        public Strike[] Strikes = Array.Empty<Strike>();
        public Dash[] Dashes = Array.Empty<Dash>();
        /// <summary>이 구간에서만 겨눈 사람 쪽으로 몸을 돌린다. Speed는 1초에 도는 각도</summary>
        public Dash[] Turns = Array.Empty<Dash>();
        /// <summary>음표나 음파를 내보내는 순간</summary>
        public float[] Shots = Array.Empty<float>();
        /// <summary>뛰어올라 봉이 닿지 않는 구간</summary>
        public Dash Air;
        /// <summary>끝나고 쉬는 시간을 더하거나 뺀다.</summary>
        public float Rest;

        public int Ticks => (int)MathF.Round(Seconds * BossMoves.TicksPerSecond);
    }

    /// <summary>
    /// 단소살인마의 공격 목록. 엘든링의 보스처럼 막타를 늦추고, 들고 버티다가 내려쳐서
    /// 보이자마자 구르면 맞고 박자를 외우면 피할 수 있게 했다.
    /// </summary>
    public static class BossMoves
    {
        public const int TicksPerSecond = 50;
        public const float Step = 1f / TicksPerSecond;
        public const float Tau = MathF.PI * 2f;
        /// <summary>다닐 수 있는 원의 반지름과 두 몸의 반지름</summary>
        public const float Arena = 12.5f, BossRadius = 0.95f, PlayerRadius = 0.35f;
        /// <summary>쌍절곤은 휘두르는 공격이 이만큼 더 멀리 닿는다.</summary>
        public const float LongReach = 1.4f;
        public const float NoteSpeed = 10.5f, NoteRadius = 0.5f, NoteDamage = 14f, NoteSeconds = 2.6f;
        /// <summary>한꺼번에 여러 개 쏘는 음표는 조금 느리다.</summary>
        public const float FanSpeed = 8.5f, FanDamage = 11f, FanSeconds = 3f;
        public const float RingSpeed = 9.5f, RingWidth = 0.55f, RingDamage = 22f, RingSeconds = 2.7f;
        /// <summary>내려찍은 자리에서 퍼지는 충격파. 바로 옆에서 피한 사람은 다시 맞지 않게 떨어진 곳부터 시작한다.</summary>
        public const float WaveSpeed = 11f, WaveStart = 2.7f, WaveDamage = 12f, WaveSeconds = 0.7f;
        /// <summary>기를 모으는 세 가지 길이(초). 오래 모을수록 많이 쏜다.</summary>
        public static readonly float[] GatherSeconds = { 1.1f, 1.9f, 2.9f };

        private static Strike Arc(float at, float reach, float half, float damage, Impact impact = Impact.Stagger) =>
            new() { Shape = StrikeShape.Arc, From = at, To = at + 0.12f, Reach = reach, HalfAngle = half, Damage = damage, Impact = impact };
        private static Strike Circle(float at, float ahead, float reach, float damage, Impact impact = Impact.Knock) =>
            new() { Shape = StrikeShape.Circle, From = at, To = at + 0.12f, Ahead = ahead, Reach = reach, Damage = damage, Impact = impact };
        private static Strike Line(float at, float to, float reach, float width, float damage, Impact impact = Impact.Knock) =>
            new() { Shape = StrikeShape.Line, From = at, To = to, Reach = reach, Width = width, Damage = damage, Impact = impact };
        private static T[] List<T>(params T[] items) => items;

        private static readonly MoveData[] Table = Build();

        public static MoveData Of(BossMove move) => Table[(int)move];

        private static MoveData[] Build()
        {
            var table = new MoveData[Enum.GetValues(typeof(BossMove)).Length];
            table[(int)BossMove.Rest] = new MoveData { Seconds = 60f };
            // 크게 두 번 휘두른 뒤 막타가 한 박자 늦다.
            table[(int)BossMove.Combo] = new MoveData
            {
                Seconds = 3.3f, Rest = 0.15f,
                Strikes = List(Arc(0.72f, 4.6f, 100f, 18f), Arc(1.3f, 4.6f, 100f, 18f), Circle(2.36f, 2.5f, 2.4f, 30f)),
                Dashes = List(new Dash(0.52f, 0.76f, 8f), new Dash(1.1f, 1.34f, 8f), new Dash(2.12f, 2.36f, 11f)),
                Turns = List(new Dash(0f, 0.62f, 300f), new Dash(0.84f, 1.2f, 220f), new Dash(1.42f, 2.12f, 200f))
            };
            // 웅크려 기를 모으고 높이 뛰어올라 내려찍는다. 찍은 자리에서 충격파가 퍼진다.
            table[(int)BossMove.Slam] = new MoveData
            {
                Seconds = 3f, Rest = 0.3f, Air = new Dash(1.2f, 1.68f, 0f),
                Strikes = List(Circle(1.72f, 1.9f, 3f, 36f)),
                Dashes = List(new Dash(1.18f, 1.68f, 15f)),
                Turns = List(new Dash(0f, 1.18f, 240f), new Dash(1.18f, 1.5f, 120f)),
                Shots = List(1.74f)
            };
            // 2페이즈: 쉬지 않고 다시 뛰어오른다.
            table[(int)BossMove.Leap] = new MoveData
            {
                Seconds = 1.9f, Rest = 0.45f, Air = new Dash(0.36f, 0.86f, 0f),
                Strikes = List(Circle(0.9f, 1.9f, 2.8f, 30f)),
                Dashes = List(new Dash(0.34f, 0.86f, 15f)),
                Turns = List(new Dash(0f, 0.34f, 420f), new Dash(0.34f, 0.66f, 120f)),
                Shots = List(0.92f)
            };
            // 기를 크게 모은다. 언제 끝날지는 GatherSeconds 중에서 방장이 고른다.
            table[(int)BossMove.Gather] = new MoveData { Seconds = 3.2f, Turns = List(new Dash(0f, 3.2f, 150f)) };
            // 크게 휘두를 때마다 부채꼴로 쏟아 낸다.
            table[(int)BossMove.Fan] = new MoveData { Seconds = 3.2f, Rest = 0.2f, Shots = List(0.18f, 0.72f, 1.26f, 1.8f), Turns = List(new Dash(0f, 1.8f, 200f)) };
            // 단소로 땅을 찍을 때마다 사방으로 퍼진다.
            table[(int)BossMove.Burst] = new MoveData { Seconds = 3.3f, Rest = 0.2f, Shots = List(0.2f, 0.8f, 1.4f, 2f) };
            // 2페이즈: 쌍절곤을 번갈아 휘둘러 몰아친 뒤 뛰어 찍는다.
            table[(int)BossMove.Flurry] = new MoveData
            {
                Seconds = 4f, Rest = 0.35f,
                Strikes = List(Arc(0.8f, 4.4f, 95f, 9f), Arc(1.1f, 4.4f, 95f, 9f), Arc(1.4f, 4.4f, 95f, 9f), Arc(1.7f, 4.4f, 95f, 9f), Circle(2.7f, 1.7f, 3f, 26f)),
                Dashes = List(new Dash(0.66f, 0.84f, 9f), new Dash(0.98f, 1.12f, 9f), new Dash(1.28f, 1.42f, 9f), new Dash(1.58f, 1.72f, 9f), new Dash(2.4f, 2.68f, 13f)),
                Turns = List(new Dash(0f, 0.7f, 320f), new Dash(0.84f, 1.6f, 160f), new Dash(1.8f, 2.4f, 220f)),
                Shots = List(2.72f)
            };
            table[(int)BossMove.Thrust] = new MoveData
            {
                Seconds = 2.2f, Rest = 0.1f,
                Strikes = List(Line(0.8f, 1.12f, 4.1f, 0.65f, 28f)),
                Dashes = List(new Dash(0f, 0.3f, -2.5f), new Dash(0.78f, 1.12f, 23f)),
                Turns = List(new Dash(0f, 0.66f, 320f))
            };
            // 뒤로 물러나며 음표를 세 번 날린다.
            table[(int)BossMove.Notes] = new MoveData
            {
                Seconds = 2.3f, Rest = -0.2f,
                Dashes = List(new Dash(0.1f, 0.45f, -11f)),
                Turns = List(new Dash(0f, 1.6f, 260f)),
                Shots = List(0.84f, 1.18f, 1.52f)
            };
            table[(int)BossMove.Spin] = new MoveData
            {
                Seconds = 2.35f, Rest = 0.15f,
                Strikes = List(Circle(0.7f, 0f, 4.5f, 20f, Impact.Stagger), Circle(1.3f, 0f, 4.8f, 27f)),
                Dashes = List(new Dash(0.94f, 1.3f, 5f)),
                Turns = List(new Dash(0f, 0.5f, 200f))
            };
            // 단소를 불면 퍼지는 음파가 세 번 지나간다. 굴러서 통과한다.
            table[(int)BossMove.Rings] = new MoveData { Seconds = 4.1f, Rest = 0.3f, Shots = List(1.1f, 1.86f, 2.9f), Turns = List(new Dash(0f, 0.8f, 160f)) };
            table[(int)BossMove.Grab] = new MoveData
            {
                Seconds = 2.5f, Rest = 0.3f,
                Strikes = List(Line(1.06f, 1.3f, 2.5f, 0.8f, 0f, Impact.Grab)),
                Dashes = List(new Dash(1.02f, 1.28f, 18f)),
                Turns = List(new Dash(0f, 0.92f, 260f))
            };
            // 잡은 사람을 들고 단소로 두드린 뒤 던진다.
            table[(int)BossMove.Beat] = new MoveData { Seconds = 2.4f, Rest = 0.3f };
            // 2페이즈로 들어가는 컷신. 단소 세 자루가 이어져 쌍절곤이 된다. 이동안은 아무도 다치지 않는다.
            table[(int)BossMove.Rage] = new MoveData { Seconds = 6.9f };
            table[(int)BossMove.Broken] = new MoveData { Seconds = 4.6f };
            // 2페이즈: 머리 위에서 돌리다가 온몸으로 돌며 다가온다.
            table[(int)BossMove.Cyclone] = new MoveData
            {
                Seconds = 3.7f, Rest = 0.4f,
                Strikes = List(Circle(1.1f, 0f, 4.3f, 11f, Impact.Stagger), Circle(1.55f, 0f, 4.3f, 11f, Impact.Stagger), Circle(2f, 0f, 4.3f, 11f, Impact.Stagger), Circle(2.45f, 0f, 4.6f, 20f)),
                Dashes = List(new Dash(1f, 2.5f, 4.6f)),
                Turns = List(new Dash(0f, 2.3f, 150f))
            };
            table[(int)BossMove.Dead] = new MoveData { Seconds = 60f };
            return table;
        }

        /// <summary>높이 떠 있어 때릴 수 없는지</summary>
        public static bool IsAloft(in BossState boss)
        {
            Dash air = Of(boss.Move).Air;
            return boss.MoveTick > air.From * TicksPerSecond && boss.MoveTick < air.To * TicksPerSecond;
        }

        /// <summary>이 틱에 공격이 닿는 중인지</summary>
        public static bool IsLive(Strike strike, int moveTick) => moveTick >= strike.From * TicksPerSecond && moveTick <= strike.To * TicksPerSecond;

        /// <summary>x, z에 선 사람에게 닿는 자리인지</summary>
        public static bool Reaches(Strike strike, in BossState boss, float x, float z)
        {
            float sin = MathF.Sin(boss.Yaw), cos = MathF.Cos(boss.Yaw), dx = x - boss.X, dz = z - boss.Z;
            float ahead = dx * sin + dz * cos, side = dx * cos - dz * sin;
            float reach = strike.Reach + PlayerRadius + (boss.IsRaged && strike.Shape != StrikeShape.Line && strike.Ahead == 0f ? LongReach : 0f);
            switch (strike.Shape)
            {
                case StrikeShape.Circle:
                    ahead -= strike.Ahead;
                    return ahead * ahead + side * side <= Square(reach);
                case StrikeShape.Line:
                    return ahead > -0.2f && ahead <= reach && MathF.Abs(side) <= strike.Width + PlayerRadius;
                default:
                    float distance = ahead * ahead + side * side;
                    return distance <= Square(reach) && (distance < 1.4f || MathF.Abs(MathF.Atan2(side, ahead)) * 57.29578f <= strike.HalfAngle);
            }
        }

        private static float Square(float value) => value * value;
    }
}
