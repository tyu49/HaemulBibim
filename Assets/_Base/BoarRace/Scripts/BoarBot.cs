using System;

namespace HaemulBibim.BoarRace
{
    /// <summary>혼자 해 볼 때 함께 달리는 상대. 보이는 장애물을 피하고, 채찍이 닿으면 조금 있다가 휘두른다.</summary>
    public sealed class BoarBot
    {
        private const float Sight = 24f;

        private readonly BoarCourse course;
        private readonly Random random;
        private readonly float skill;
        private float wanted;
        private int nextLook, whipAt = -1;

        /// <summary>skill은 0~1. 낮을수록 장애물을 자주 놓치고 채찍이 늦다.</summary>
        public BoarBot(BoarCourse course, float skill, int seed)
        {
            this.course = course;
            this.skill = skill;
            random = new Random(seed);
        }

        public BoarInput Think(BoarState state, int seat, int count, Func<int, BoarState> stateOf, BoarHerd herd)
        {
            if (state.Tick >= nextLook)
            {
                nextLook = state.Tick + 10 + random.Next(12);
                Look(state);
            }
            BoarInput input = BoarInput.None;
            float gap = wanted - (state.X + state.SideSpeed * 0.08f);
            if (gap > 0.3f) input |= BoarInput.Right;
            else if (gap < -0.3f) input |= BoarInput.Left;

            if (!BoarRider.CanSwing(state) || herd.Find(state, seat) < 0 && BoarRaceMatch.FindTarget(seat, count, stateOf, other => other.S) < 0) whipAt = -1;
            else if (whipAt < 0) whipAt = state.Tick + 8 + random.Next((int)(70 - 45 * skill));
            else if (state.Tick >= whipAt)
            {
                whipAt = -1;
                input |= BoarInput.Whip;
            }
            return input;
        }

        private void Look(BoarState state)
        {
            float best = float.MaxValue;
            float edge = BoarCourse.HalfWidth - 0.8f;
            for (float x = -edge; x <= edge; x += 0.65f)
            {
                float cost = Math.Abs(x - state.X) * 0.5f + Math.Abs(x) * 0.06f + (float)random.NextDouble() * 0.4f;
                for (int i = BoarRider.FirstFrom(course.Hazards, state.S); i < course.Hazards.Count && course.Hazards[i].S < state.S + Sight; i++)
                {
                    Hazard hazard = course.Hazards[i];
                    // 같은 장애물은 끝까지 못 본 것으로 친다.
                    if ((i * 7919 + (int)(skill * 1000)) % 100 > 72 + 25 * skill) continue;
                    float ahead = hazard.S - state.S;
                    float at = hazard.XAt(state.Tick + ahead / Math.Max(8f, state.Speed) * BoarCourse.TicksPerSecond);
                    float clear = Math.Abs(at - x) - hazard.Radius - BoarRider.BodyRadius;
                    if (clear < 0.35f) cost += (Sight - ahead + 6f) * (0.35f - clear);
                }
                foreach (Fruit fruit in course.Fruits)
                    if (fruit.S > state.S && fruit.S < state.S + Sight && Math.Abs(fruit.X - x) < 1f) cost -= 2.5f * skill;
                if (cost >= best) continue;
                best = cost;
                wanted = x;
            }
        }
    }
}
