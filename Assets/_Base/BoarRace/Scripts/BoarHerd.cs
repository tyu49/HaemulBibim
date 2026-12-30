using System;
using System.Collections.Generic;

namespace HaemulBibim.BoarRace
{
    /// <summary>길에 끼어들어 앞쪽으로 달려가는 야생 멧돼지 한 마리의 길. 장애물 사이로만 지난다.</summary>
    public sealed class WildBoar
    {
        /// <summary>달리는 속도(m/s)와 거리(m). 경주하는 쪽보다 느려서 뒤에서 따라잡는다.</summary>
        public const float Speed = 8.5f, Run = 80f;
        public const int LifeTicks = (int)(Run / Speed * BoarCourse.TicksPerSecond);
        /// <summary>길가에서 뛰어드는 시간(틱)</summary>
        public const float EnterTicks = 45f;
        private const float Cell = 4f, Side = 0.5f, Clear = 0.8f;
        private const int Lanes = 21, Middle = Lanes / 2;

        public readonly float From;
        private readonly float[] lane;
        private readonly float edge;

        /// <summary>side는 뛰어드는 쪽이다. -1이 왼쪽, 1이 오른쪽</summary>
        public WildBoar(float from, int side, List<Hazard> hazards)
        {
            From = from;
            edge = side * (BoarCourse.HalfWidth + 5f);
            int count = (int)(Run / Cell) + 2;
            lane = new float[count];

            // 옆으로 조금씩만 움직이면서 장애물을 모두 비켜 가는 길을 고른다.
            var cost = new float[count, Lanes];
            var back = new int[count, Lanes];
            for (int i = 0; i < count; i++)
                for (int j = 0; j < Lanes; j++)
                {
                    float best = i == 0 ? 0f : float.MaxValue, x = (j - Middle) * Side;
                    for (int k = 0; i > 0 && k < Lanes; k++)
                    {
                        float moved = cost[i - 1, k] + (j - k) * (j - k);
                        if (moved >= best) continue;
                        best = moved;
                        back[i, j] = k;
                    }
                    foreach (Hazard hazard in hazards)
                        if (hazard.Kind != HazardKind.Weed && Math.Abs(hazard.S - from - i * Cell) < Cell && Math.Abs(hazard.X - x) < hazard.Radius + Clear) best += 5000f;
                    cost[i, j] = best + Math.Abs(x - side * 2.6f) * 0.12f;
                }
            int at = 0;
            for (int j = 1; j < Lanes; j++)
                if (cost[count - 1, j] < cost[count - 1, at]) at = j;
            for (int i = count - 1; i >= 0; at = back[i, at], i--) lane[i] = (at - Middle) * Side;
        }

        /// <summary>age는 나타난 뒤 지난 틱이다. 끝까지 달리면 다시 길가로 빠져나간다.</summary>
        public float SAt(float age) => From + Speed * age * BoarCourse.Step;

        public float XAt(float age)
        {
            float u = Math.Max(0f, Math.Min(lane.Length - 1.001f, age * BoarCourse.Step * Speed / Cell));
            int i = (int)u;
            float x = lane[i] + (lane[i + 1] - lane[i]) * Smooth(u - i);
            float outside = Math.Max(1f - age / EnterTicks, (age - LifeTicks) / EnterTicks);
            return outside <= 0f ? x : x + (edge - x) * Smooth(Math.Min(1f, outside));
        }

        public static bool IsVisible(float age) => age >= 0f && age < LifeTicks + EnterTicks;

        private static float Smooth(float t) => t * t * (3f - 2f * t);
    }

    /// <summary>야생 멧돼지가 언제 나타났고 누가 타고 갔는지. 방장이 정하고 모두가 같은 내용을 갖는다.</summary>
    public sealed class BoarHerd
    {
        public const float Ahead = 12f, Behind = 1.5f, Side = 5f;

        private readonly List<WildBoar> wilds;
        private readonly int[] started, owners;

        public BoarHerd(BoarCourse course)
        {
            wilds = course.Wilds;
            started = new int[wilds.Count];
            owners = new int[wilds.Count];
            Array.Fill(started, -1);
            Array.Fill(owners, -1);
        }

        public int Count => wilds.Count;
        public WildBoar this[int index] => wilds[index];
        public bool HasStarted(int index) => started[index] >= 0;
        public void Start(int index, int tick) => started[index] = tick;
        public void Take(int index, int seat) => owners[index] = seat;
        public int OwnerOf(int index) => owners[index];
        public float AgeAt(int index, float tick) => started[index] < 0 ? -1f : tick - started[index];

        /// <summary>지금 채찍이 닿는 야생 멧돼지. 없으면 -1. 남이 먼저 탄 것은 잡지 못한다.</summary>
        public int Find(in BoarState state, int seat)
        {
            int best = -1;
            float nearest = float.MaxValue;
            for (int i = 0; i < wilds.Count; i++)
            {
                float age = AgeAt(i, state.Tick);
                if (age < WildBoar.EnterTicks || age > WildBoar.LifeTicks - BoarRider.JumpTicks || i <= state.Wild || owners[i] >= 0 && owners[i] != seat) continue;
                float ahead = wilds[i].SAt(age) - state.S, side = Math.Abs(wilds[i].XAt(age) - state.X);
                if (ahead > Ahead || ahead < -Behind || side > Side) continue;
                float distance = ahead * ahead + side * side;
                if (distance >= nearest) continue;
                nearest = distance;
                best = i;
            }
            return best;
        }
    }
}
