using System;
using System.Collections.Generic;

namespace HaemulBibim.HealthWalk
{
    public enum HazardKind
    {
        /// <summary>한 줄을 막는 낮은 장애물. 뛰어넘는다.</summary>
        Low,
        /// <summary>길 전체를 막는 낮은 장애물. 뛰어넘는다.</summary>
        Wide,
        /// <summary>길 전체를 막지만 아래가 비었다. 미끄러져 지나간다.</summary>
        High,
        /// <summary>한 줄을 막는 높은 장애물. 비켜 간다.</summary>
        Block,
        /// <summary>마시면 잠깐 빨라진다.</summary>
        Bottle
    }

    public readonly struct Hazard
    {
        public readonly HazardKind Kind;
        public readonly float S;
        /// <summary>-1 왼쪽, 0 가운데, 1 오른쪽. 길 전체를 막는 것은 0이다.</summary>
        public readonly int Lane;

        public Hazard(HazardKind kind, float s, int lane)
        {
            Kind = kind;
            S = s;
            Lane = lane;
        }
    }

    /// <summary>무리에서 튀어나와 한 줄로 앞질러 가는 선생님. 비키거나, 네발로 기어오면 뛰어넘는다.</summary>
    public readonly struct Rusher
    {
        public const float Lead = 3.4f;
        // 앞질러 간 뒤 이만큼 지나면 길 밖으로 튕겨 나간다.
        public const float Overrun = 1.6f;
        private const float ExtraSpeed = 6.5f;

        public readonly int MeetTick;
        public readonly int Lane;
        public readonly bool Crawls;
        private readonly float meetS, speed;

        public Rusher(int meetTick, float meetS, float paceSpeed, int lane, bool crawls)
        {
            MeetTick = meetTick;
            Lane = lane;
            Crawls = crawls;
            this.meetS = meetS;
            speed = paceSpeed + ExtraSpeed;
        }

        /// <summary>한 번도 넘어지지 않은 사람과 만나는 순간이 0이다.</summary>
        public float Age(float tick) => (tick - MeetTick) * HealthWalkCourse.Step;
        public bool IsRunning(float tick) => Age(tick) is > -Lead and < Overrun;
        public float PositionAt(float tick) => meetS + speed * Age(tick);
    }

    /// <summary>길에 있는 90도 모퉁이. Direction이 1이면 오른쪽</summary>
    public readonly struct Corner
    {
        public readonly float S;
        public readonly int Direction;

        public Corner(float s, int direction)
        {
            S = s;
            Direction = direction;
        }
    }

    /// <summary>
    /// 코스의 모양, 달리는 속도, 장애물 자리. Unity를 모르는 순수 C#이다.
    /// 같은 시드면 어느 컴퓨터에서나 같은 코스가 나오고, 뒤쫓는 무리의 위치도 시간만으로 정해진다.
    /// </summary>
    public sealed class HealthWalkCourse
    {
        public const int TicksPerSecond = 60;
        public const float Step = 1f / TicksPerSecond;
        public const float CornerRadius = 5f;
        public const float ArcLength = CornerRadius * 1.5707964f;
        /// <summary>모퉁이 앞에서 방향키가 도는 키로 바뀌는 거리</summary>
        public const float TurnWindow = 13f;

        /// <summary>직선의 길이와 그 끝에서 도는 방향</summary>
        public static readonly (float length, int turn)[] Legs =
        {
            (90f, 1), (70f, -1), (90f, -1), (60f, 1), (90f, 1), (70f, -1), (110f, 0)
        };

        /// <summary>해변, 마을, 언덕이 바뀌는 자리</summary>
        public const float TownStart = 178f, HillStart = 372f;

        public static readonly float Length;
        public static readonly Corner[] Corners;

        // 처음의 여유와 끝의 여유. 갈수록 무리가 바짝 붙는다.
        private const float FirstGap = 12f, LastGap = 8.5f;
        private const float StartSpeed = 8.2f, EndSpeed = 12f;

        private static readonly float[] Pace;

        private readonly List<Hazard> hazards = new();
        private readonly List<Rusher> rushers = new();
        private readonly Random random;

        static HealthWalkCourse()
        {
            var corners = new List<Corner>();
            float s = 0f;
            foreach ((float length, int turn) in Legs)
            {
                s += length;
                if (turn == 0) continue;
                corners.Add(new Corner(s, turn));
                s += ArcLength;
            }
            Length = s;
            Corners = corners.ToArray();

            var pace = new List<float>();
            for (float at = 0f; at < Length + 40f; at += SpeedAt(at) * Step) pace.Add(at);
            Pace = pace.ToArray();
        }

        public HealthWalkCourse(int seed)
        {
            random = new Random(seed);
            PlaceRushers();
            PlaceHazards();
        }

        public IReadOnlyList<Hazard> Hazards => hazards;
        public IReadOnlyList<Rusher> Rushers => rushers;

        /// <summary>그 자리에서 달리는 속도. 갈수록 빨라진다.</summary>
        public static float SpeedAt(float s)
        {
            float speed = StartSpeed + (EndSpeed - StartSpeed) * Math.Clamp(s / Length, 0f, 1f);
            return Math.Min(speed, 3f + 6f * Math.Max(0f, s));
        }

        /// <summary>한 번도 넘어지지 않고 물도 마시지 않은 사람의 위치</summary>
        public static float PaceAt(float tick)
        {
            if (tick <= 0f) return tick * Step * StartSpeed;
            int index = (int)tick;
            if (index >= Pace.Length - 1) return Pace[^1];
            return Pace[index] + (Pace[index + 1] - Pace[index]) * (tick - index);
        }

        /// <summary>뒤쫓는 무리의 맨 앞. 출발 전에는 입구 건물 안에 있다.</summary>
        public static float HordeAt(float tick)
        {
            float pace = PaceAt(tick);
            return pace - (FirstGap + (LastGap - FirstGap) * Math.Clamp(pace / Length, 0f, 1f));
        }

        private static int TickAt(float s)
        {
            int index = Array.BinarySearch(Pace, s);
            return index >= 0 ? index : ~index;
        }

        private void PlaceRushers()
        {
            foreach (float at in new[] { 122f, 212f, 290f, 400f, 478f, 575f })
            {
                float s = at + (float)random.NextDouble() * 8f;
                rushers.Add(new Rusher(TickAt(s), s, SpeedAt(s), random.Next(-1, 2), rushers.Count % 2 == 0));
            }
        }

        private void PlaceHazards()
        {
            // 처음 셋은 뛰어넘기, 미끄러지기, 비켜 가기를 하나씩 익히게 한다.
            hazards.Add(new Hazard(HazardKind.Wide, 26f, 0));
            hazards.Add(new Hazard(HazardKind.High, 42f, 0));
            hazards.Add(new Hazard(HazardKind.Block, 57f, 0));
            hazards.Add(new Hazard(HazardKind.Bottle, 57f, random.Next(2) * 2 - 1));

            int bottles = 1, last = -1;
            for (float s = 72f; s < Length - 22f; s += Spacing(s))
            {
                if (IsReserved(ref s)) continue;
                int pattern;
                do pattern = random.Next(6); while (pattern == last);
                last = pattern;
                Place(pattern, s);

                // 물은 장애물 바로 뒤, 피하기 귀찮은 줄에 놓는다.
                if (bottles >= 5 || s < 90f + bottles * 105f) continue;
                hazards.Add(new Hazard(HazardKind.Bottle, s + 4.5f, random.Next(-1, 2)));
                bottles++;
            }
            hazards.Sort((a, b) => a.S.CompareTo(b.S));
        }

        private static float Spacing(float s) => SpeedAt(s) * (1.45f - 0.45f * s / Length);

        // 모퉁이와 앞질러 가는 선생님을 만나는 곳은 비워 둔다. 빈 곳이 끝난 자리로 s를 옮긴다.
        private bool IsReserved(ref float s)
        {
            foreach (Corner corner in Corners)
            {
                if (s <= corner.S - TurnWindow - 2f || s >= corner.S + ArcLength + 7f) continue;
                s = corner.S + ArcLength + 7f - Spacing(s) + 0.01f;
                return true;
            }
            foreach (Rusher rusher in rushers)
            {
                float meet = rusher.PositionAt(rusher.MeetTick);
                if (s <= meet - 12f || s >= meet + 9f) continue;
                s = meet + 9f - Spacing(s) + 0.01f;
                return true;
            }
            return false;
        }

        private void Place(int pattern, float s)
        {
            int lane = random.Next(-1, 2), other = lane == 1 ? -1 : lane + 1, rest = -lane - other;
            switch (pattern)
            {
                case 0:
                    hazards.Add(new Hazard(HazardKind.Wide, s, 0));
                    break;
                case 1:
                    hazards.Add(new Hazard(HazardKind.High, s, 0));
                    break;
                case 2:
                    hazards.Add(new Hazard(HazardKind.Block, s, lane));
                    hazards.Add(new Hazard(HazardKind.Block, s, other));
                    break;
                case 3:
                    // 뛰어넘어야만 지나갈 수 있는 한 줄
                    hazards.Add(new Hazard(HazardKind.Block, s, lane));
                    hazards.Add(new Hazard(HazardKind.Block, s, other));
                    hazards.Add(new Hazard(HazardKind.Low, s, rest));
                    break;
                case 4:
                    hazards.Add(new Hazard(HazardKind.Block, s, lane));
                    hazards.Add(new Hazard(HazardKind.Low, s, other));
                    break;
                default:
                    hazards.Add(new Hazard(HazardKind.Low, s, lane));
                    hazards.Add(new Hazard(HazardKind.Low, s, other));
                    break;
            }
        }
    }
}
