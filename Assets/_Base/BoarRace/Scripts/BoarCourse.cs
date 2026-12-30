using System;
using System.Collections.Generic;

namespace HaemulBibim.BoarRace
{
    public enum HazardKind : byte { Cactus, Rock, Skull, Wagon, Weed }

    public readonly struct Hazard
    {
        public readonly HazardKind Kind;
        public readonly float S, X, Size;
        /// <summary>구르는 덤불이 한 번 오가는 틱과 시작 위치</summary>
        private readonly float period, phase;

        public Hazard(HazardKind kind, float s, float x, float size, float period = 0f, float phase = 0f)
        {
            Kind = kind;
            S = s;
            X = x;
            Size = size;
            this.period = period;
            this.phase = phase;
        }

        /// <summary>좌우로 부딪히는 반지름</summary>
        public float Radius => Kind switch { HazardKind.Cactus => 0.42f, HazardKind.Rock => 0.8f, HazardKind.Skull => 0.85f, HazardKind.Wagon => 1.6f, _ => 0.6f } * Size;

        public float XAt(float tick)
        {
            if (Kind != HazardKind.Weed) return X;
            float t = tick / period + phase;
            t -= (float)Math.Floor(t);
            return (t < 0.5f ? t * 4f - 1f : 3f - t * 4f) * (BoarCourse.HalfWidth - 0.5f);
        }
    }

    public readonly struct Fruit
    {
        public readonly float S, X;
        public Fruit(float s, float x) { S = s; X = x; }
    }

    /// <summary>경주로. 시드가 같으면 모두 같은 코스를 달린다. Unity를 모르는 순수 C#이다.</summary>
    public sealed class BoarCourse
    {
        public const int TicksPerSecond = 50;
        public const float Step = 1f / TicksPerSecond;
        public const float Length = 900f, HalfWidth = 6.5f;
        /// <summary>처음과 끝의 속도(m/s)</summary>
        public const float StartSpeed = 14.5f, EndSpeed = 18.5f;
        private const float FirstRow = 48f, FirstGap = 17f, LastGap = 12.5f;
        /// <summary>모두의 평균 위치가 여기를 지나면 그 앞쪽에 야생 멧돼지가 뛰어든다. 셋 이상이면 좌우에서 한 마리씩 온다.</summary>
        public static readonly float[] WildCalls = { 72f, 155f, 312f, 440f, 655f, 750f };
        private const float WildLead = 38f;
        private const float LeapClearBefore = 14f, LeapClearAfter = 16f;

        /// <summary>달리던 그대로 날아 건너는 골짜기의 시작점</summary>
        public static readonly float[] Leaps = { 300f, 640f };
        public const float LeapLength = 30f, LeapHeight = 3.6f;

        private static readonly float[] Slots = { -5f, -2.5f, 0f, 2.5f, 5f };

        public readonly List<Hazard> Hazards = new();
        public readonly List<Fruit> Fruits = new();
        public readonly List<WildBoar> Wilds = new();

        public static float SpeedAt(float s) => StartSpeed + (EndSpeed - StartSpeed) * Math.Min(1f, Math.Max(0f, s / Length));

        /// <summary>골짜기 위를 날고 있을 때의 높이. 땅에 있으면 0</summary>
        public static float LeapAt(float s)
        {
            foreach (float start in Leaps)
            {
                float t = (s - start) / LeapLength;
                if (t is > 0f and < 1f) return LeapHeight * 4f * t * (1f - t);
            }
            return 0f;
        }

        public BoarCourse(int seed)
        {
            var random = new Random(seed);
            float Next(float a, float b) => a + (b - a) * (float)random.NextDouble();
            int row = 0;
            for (float s = FirstRow; s < Length - 22f; s += FirstGap + (LastGap - FirstGap) * (s / Length), row++)
            {
                bool nearLeap = false;
                foreach (float leap in Leaps) nearLeap |= s > leap - LeapClearBefore && s < leap + LeapLength + LeapClearAfter;
                if (nearLeap) continue;

                if (row % 5 == 4)
                {
                    int weeds = s > Length * 0.45f ? 2 : 1;
                    float start = Next(0f, 1f);
                    for (int i = 0; i < weeds; i++) Hazards.Add(new Hazard(HazardKind.Weed, s + i * 3.5f, 0f, Next(1f, 1.25f), Next(170f, 230f), start + i * 0.5f));
                }
                else
                {
                    // 다섯 자리 가운데 둘 이상은 언제나 비운다.
                    int count = s < 130f ? 2 : random.NextDouble() < 0.35 + 0.4 * s / Length ? 3 : 2;
                    var open = new List<int> { 0, 1, 2, 3, 4 };
                    if (count == 3 && random.NextDouble() < 0.35)
                    {
                        int left = random.Next(4);
                        Hazards.Add(new Hazard(HazardKind.Wagon, s, (Slots[left] + Slots[left + 1]) * 0.5f, 1f));
                        open.Remove(left);
                        open.Remove(left + 1);
                        count = 1;
                    }
                    for (int i = 0; i < count; i++)
                    {
                        int slot = open[random.Next(open.Count)];
                        open.Remove(slot);
                        double roll = random.NextDouble();
                        HazardKind kind = roll < 0.5 ? HazardKind.Cactus : roll < 0.82 ? HazardKind.Rock : HazardKind.Skull;
                        Hazards.Add(new Hazard(kind, s + Next(-1.6f, 1.6f), Slots[slot] + Next(-0.45f, 0.45f), Next(0.9f, 1.2f)));
                    }
                }
                if (row % 3 == 1) Fruits.Add(new Fruit(s + 7f, Slots[random.Next(Slots.Length)] * 0.92f));
            }
            Hazards.Sort((a, b) => a.S.CompareTo(b.S));
            // 부딪힌 것과 먹은 것을 번호로 기억하므로 앞에서부터 차례대로 둔다.
            Fruits.Sort((a, b) => a.S.CompareTo(b.S));
            foreach (float call in WildCalls)
            {
                float from = call + WildLead + Next(0f, 6f);
                int first = random.Next(2) == 0 ? -1 : 1;
                Wilds.Add(new WildBoar(from, first, Hazards));
                Wilds.Add(new WildBoar(from + 6f, -first, Hazards));
            }
        }
    }
}
