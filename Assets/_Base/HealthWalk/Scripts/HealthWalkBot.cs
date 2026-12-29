using System;
using System.Collections.Generic;

namespace HaemulBibim.HealthWalk
{
    /// <summary>혼자 해 볼 때 함께 달리는 봇. 앞을 보고 키를 누르며, 가끔 못 보고 지나친다.</summary>
    public sealed class HealthWalkBot
    {
        private readonly HealthWalkRunner runner;
        private readonly HealthWalkCourse course;
        private readonly Random random;
        private readonly float carelessness;
        private float ignoredUntil = -1f, judged = -1f;
        private int ignoredTurn = -1;

        /// <summary>carelessness는 장애물 하나를 못 볼 확률</summary>
        public HealthWalkBot(HealthWalkRunner runner, HealthWalkCourse course, int seed, float carelessness)
        {
            this.runner = runner;
            this.course = course;
            this.carelessness = carelessness;
            random = new Random(seed);
        }

        public void Think(Action<RunAction> press)
        {
            if (runner.State != RunState.Running || runner.StumbleLeft > 0) return;
            if (Turn(press)) return;
            float speed = HealthWalkCourse.SpeedAt(runner.S);
            if (Dodge(press)) return;

            Hazard? near = null;
            foreach (Hazard hazard in course.Hazards)
                if (hazard.Kind != HazardKind.Bottle && hazard.S > runner.S + 0.3f)
                {
                    near = hazard;
                    break;
                }
            if (near is not { } first || first.S - runner.S > speed * 1.1f) return;
            if (judged != first.S)
            {
                judged = first.S;
                if (random.NextDouble() < carelessness) ignoredUntil = first.S;
            }
            if (first.S <= ignoredUntil) return;

            var blocked = new bool[3];
            var low = new bool[3];
            foreach (Hazard hazard in course.Hazards)
            {
                if (Math.Abs(hazard.S - first.S) > 0.1f) continue;
                if (hazard.Kind == HazardKind.Block) blocked[hazard.Lane + 1] = true;
                if (hazard.Kind == HazardKind.Low) low[hazard.Lane + 1] = true;
            }
            int lane = runner.Lane + 1;
            if (blocked[lane])
            {
                int best = lane;
                for (int i = 0; i < 3; i++)
                    if (!blocked[i] && (best == lane || Math.Abs(i - lane) < Math.Abs(best - lane))) best = i;
                press(best > lane ? RunAction.Right : RunAction.Left);
                return;
            }
            if (first.S - runner.S > speed * 0.27f) return;
            if ((first.Kind == HazardKind.Wide || low[lane]) && runner.JumpAge < 0) press(RunAction.Jump);
            else if (first.Kind == HazardKind.High && runner.SlideAge < 0) press(RunAction.Slide);
        }

        private bool Turn(Action<RunAction> press)
        {
            int way = runner.TurnNeeded;
            if (way == 0) return false;
            int id = (int)(runner.S / 40f);
            if (ignoredTurn == id) return true;
            if (random.NextDouble() < carelessness * 0.3f)
            {
                ignoredTurn = id;
                return true;
            }
            if (random.NextDouble() < 0.08f) press(way > 0 ? RunAction.Right : RunAction.Left);
            return true;
        }

        private bool Dodge(Action<RunAction> press)
        {
            IReadOnlyList<Rusher> rushers = course.Rushers;
            foreach (Rusher rusher in rushers)
            {
                if (!rusher.IsRunning(runner.Tick) || rusher.Lane != runner.Lane) continue;
                float behind = runner.S - rusher.PositionAt(runner.Tick);
                if (behind is < 0f or > 8f) continue;
                press(runner.Lane > 0 ? RunAction.Left : runner.Lane < 0 ? RunAction.Right : random.Next(2) == 0 ? RunAction.Left : RunAction.Right);
                return true;
            }
            return false;
        }
    }
}
