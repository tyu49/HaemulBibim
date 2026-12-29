using System;
using System.Collections.Generic;

namespace HaemulBibim.HealthWalk
{
    public enum RunAction : byte { Left, Right, Jump, Slide }

    public enum RunState { Running, Finished, Caught }

    public enum RunEvent { Lane, Jump, Land, Slide, Turn, Hit, HitCorner, HitRusher, Drink, Finish, Caught }

    /// <summary>
    /// 한 사람의 달리기. 시드와 입력이 같으면 어느 컴퓨터에서 돌려도 결과가 같다.
    /// 그래서 내 화면은 기다리지 않고 바로 움직이고, 방장은 같은 입력으로 다시 돌려 결과를 정한다.
    /// </summary>
    public sealed class HealthWalkRunner
    {
        public const int JumpTicks = 38, SlideTicks = 40, StumbleTicks = 42, BoostTicks = 54;
        public const float JumpHeight = 0.95f;
        private const int GraceTicks = 66, BufferTicks = 10;
        private const float LanePerTick = HealthWalkCourse.Step / 0.14f;
        private const float StumbleSpeed = 0.4f, BoostSpeed = 1.25f;
        // 무리가 바짝 붙으면 겁이 나서 조금 빨라진다. 한 번 넘어진 여유는 6초쯤이면 되찾는다.
        private const float PanicGap = 8f, PanicSpeed = 1.07f;
        private const float HitLength = 0.42f, HitWidth = 0.6f, ClearHeight = 0.34f;

        private readonly HealthWalkCourse course;
        private readonly HashSet<int> drunk = new();
        private int nextHazard, nextCorner, grace, buffered = -1, bufferLeft;
        private bool hasTurned;

        public HealthWalkRunner(HealthWalkCourse course) => this.course = course;

        /// <summary>(무슨 일, 장애물이나 모퉁이의 번호)</summary>
        public event Action<RunEvent, int> Happened;

        public RunState State { get; private set; }
        public int Tick { get; private set; }
        public float S { get; private set; }
        public float PreviousS { get; private set; }
        /// <summary>-1~1. 줄을 옮기는 동안은 그 사이 값이다.</summary>
        public float X { get; private set; }
        public float PreviousX { get; private set; }
        public int Lane { get; private set; }
        /// <summary>뛰거나 미끄러지기 시작한 뒤 지난 틱. 아니면 -1</summary>
        public int JumpAge { get; private set; } = -1;
        public int SlideAge { get; private set; } = -1;
        public int StumbleLeft { get; private set; }
        public int BoostLeft { get; private set; }

        /// <summary>뒤쫓는 무리와의 거리</summary>
        public float Gap => S - HealthWalkCourse.HordeAt(Tick);

        /// <summary>지금 돌아야 하는 방향. 돌 곳이 아니거나 이미 돌았으면 0</summary>
        public int TurnNeeded =>
            nextCorner < HealthWalkCourse.Corners.Length && !hasTurned && S >= HealthWalkCourse.Corners[nextCorner].S - HealthWalkCourse.TurnWindow
                ? HealthWalkCourse.Corners[nextCorner].Direction : 0;

        public static float HeightAt(float jumpAge)
        {
            float t = jumpAge / JumpTicks;
            return t is <= 0f or >= 1f ? 0f : JumpHeight * 4f * t * (1f - t);
        }

        /// <summary>키를 눌렀다. 다음 틱부터 먹는다.</summary>
        public void Press(RunAction action)
        {
            if (State != RunState.Running) return;
            if (action is RunAction.Left or RunAction.Right)
            {
                int way = action == RunAction.Right ? 1 : -1;
                if (TurnNeeded == way)
                {
                    hasTurned = true;
                    Happened?.Invoke(RunEvent.Turn, nextCorner);
                }
                else if (Math.Abs(Lane + way) <= 1)
                {
                    Lane += way;
                    Happened?.Invoke(RunEvent.Lane, way);
                }
                return;
            }
            // 조금 일찍 눌러도 착지하자마자 이어진다.
            buffered = (int)action;
            bufferLeft = BufferTicks;
        }

        public void Step()
        {
            if (State != RunState.Running) return;
            PreviousS = S;
            PreviousX = X;
            Tick++;

            Advance();
            Move();
            CheckCorner();
            if (grace > 0) grace--;
            CheckHazards();
            CheckRushers();

            if (S >= HealthWalkCourse.Length) End(RunState.Finished, RunEvent.Finish);
            else if (Gap <= 0f) End(RunState.Caught, RunEvent.Caught);
        }

        private void End(RunState state, RunEvent what)
        {
            State = state;
            Happened?.Invoke(what, 0);
        }

        private void Move()
        {
            float speed = HealthWalkCourse.SpeedAt(S);
            if (StumbleLeft > 0) speed *= StumbleSpeed;
            else if (BoostLeft > 0) speed *= BoostSpeed;
            else if (Gap < PanicGap) speed *= PanicSpeed;
            S += speed * HealthWalkCourse.Step;
            X = X < Lane ? Math.Min(Lane, X + LanePerTick) : Math.Max(Lane, X - LanePerTick);
        }

        private void Advance()
        {
            if (StumbleLeft > 0) StumbleLeft--;
            if (BoostLeft > 0) BoostLeft--;
            if (JumpAge >= 0 && ++JumpAge >= JumpTicks)
            {
                JumpAge = -1;
                Happened?.Invoke(RunEvent.Land, 0);
            }
            if (SlideAge >= 0 && ++SlideAge >= SlideTicks) SlideAge = -1;

            if (bufferLeft <= 0) return;
            bufferLeft--;
            if (buffered == (int)RunAction.Jump && JumpAge < 0)
            {
                bufferLeft = 0;
                SlideAge = -1;
                JumpAge = 0;
                Happened?.Invoke(RunEvent.Jump, 0);
            }
            else if (buffered == (int)RunAction.Slide && SlideAge < 0)
            {
                // 공중에서 누르면 바로 내려와 미끄러진다.
                bufferLeft = 0;
                JumpAge = -1;
                SlideAge = 0;
                Happened?.Invoke(RunEvent.Slide, 0);
            }
        }

        private void CheckCorner()
        {
            if (nextCorner >= HealthWalkCourse.Corners.Length || S < HealthWalkCourse.Corners[nextCorner].S) return;
            // 못 돌면 울타리에 부딪히고 몸은 저절로 돌아간다.
            if (!hasTurned) Stumble(RunEvent.HitCorner, nextCorner);
            hasTurned = false;
            nextCorner++;
        }

        private void CheckHazards()
        {
            IReadOnlyList<Hazard> hazards = course.Hazards;
            while (nextHazard < hazards.Count && hazards[nextHazard].S < PreviousS - 1f) nextHazard++;
            for (int i = nextHazard; i < hazards.Count && hazards[i].S < S + 1f; i++)
            {
                Hazard hazard = hazards[i];
                if (S < hazard.S - HitLength || PreviousS > hazard.S + HitLength) continue;
                bool inLane = Math.Abs(X - hazard.Lane) < HitWidth;
                switch (hazard.Kind)
                {
                    case HazardKind.Bottle:
                        if (inLane && drunk.Add(i))
                        {
                            BoostLeft = BoostTicks;
                            Happened?.Invoke(RunEvent.Drink, i);
                        }
                        break;
                    case HazardKind.Low when inLane && HeightAt(JumpAge) < ClearHeight:
                    case HazardKind.Wide when HeightAt(JumpAge) < ClearHeight:
                    case HazardKind.High when SlideAge < 0:
                    case HazardKind.Block when inLane:
                        if (grace <= 0) Stumble(RunEvent.Hit, i);
                        break;
                }
            }
        }

        private void CheckRushers()
        {
            if (grace > 0) return;
            for (int i = 0; i < course.Rushers.Count; i++)
            {
                Rusher rusher = course.Rushers[i];
                if (!rusher.IsRunning(Tick) || Math.Abs(rusher.PositionAt(Tick) - S) > 0.7f || Math.Abs(X - rusher.Lane) >= HitWidth) continue;
                if (rusher.Crawls && HeightAt(JumpAge) >= ClearHeight) continue;
                Stumble(RunEvent.HitRusher, i);
                return;
            }
        }

        private void Stumble(RunEvent what, int index)
        {
            StumbleLeft = StumbleTicks;
            BoostLeft = 0;
            JumpAge = SlideAge = -1;
            grace = GraceTicks;
            Happened?.Invoke(what, index);
        }

        /// <summary>먼저 도착한 사람, 멀리 가서 잡힌 사람 순서. 1부터이고 똑같으면 같은 등수다.</summary>
        public static int[] Rank(IReadOnlyList<HealthWalkRunner> runners)
        {
            var ranks = new int[runners.Count];
            for (int i = 0; i < ranks.Length; i++)
            {
                ranks[i] = 1;
                foreach (HealthWalkRunner other in runners)
                    if (Score(other) > Score(runners[i])) ranks[i]++;
            }
            return ranks;
        }

        // 도착하면 빠를수록 높고, 못 하면 간 거리가 점수다.
        private static double Score(HealthWalkRunner runner) =>
            runner.State == RunState.Finished ? 1e6 - runner.Tick : Math.Round(runner.S, 2);
    }
}
