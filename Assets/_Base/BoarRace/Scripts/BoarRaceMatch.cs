using System;
using System.Collections.Generic;
using System.Linq;

namespace HaemulBibim.BoarRace
{
    /// <summary>경주의 진행을 화면에 전한다. 혼자 할 때는 게임이 바로 받고, 온라인에서는 보드 연결부가 모두에게 보낸다.</summary>
    public interface IBoarStage
    {
        void Snapshot(BoarState[] states);
        void Happened(int seat, BoarEvent what, int index);
        /// <summary>채찍을 휘둘렀다. 맞은 사람이 없으면 target은 -1</summary>
        void Whipped(int seat, int target);
        /// <summary>야생 멧돼지가 tick에 나타난다.</summary>
        void Appeared(int index, int tick);
        void Finished(int[] ranks);
    }

    /// <summary>
    /// 서버가 돌리는 경주. 참가자는 누른 키만 보내고 위치, 부딪힘, 채찍, 순위는 모두 여기서 정한다.
    /// </summary>
    public sealed class BoarRaceMatch
    {
        public const float WhipAhead = 8.5f, WhipBehind = 3f, WhipSide = 4.4f;
        private const int SnapshotEvery = 3, WaitTicks = 25, FirstWaitTicks = 150, MaxLead = 12, WildNotice = 40;
        private const float WhipPush = 7.5f, MaxPull = 5.5f, PullPerMeter = 0.16f;
        /// <summary>1등이 들어온 뒤 남은 사람을 기다리는 시간과 전체 제한 시간(틱)</summary>
        private const int AfterFirst = 12 * BoarCourse.TicksPerSecond, Limit = 110 * BoarCourse.TicksPerSecond;

        private sealed class Seat
        {
            public readonly Queue<BoarInput> Inputs = new();
            public BoarState State;
            public int Expected, Waited;
            public BoarBot Bot;
        }

        private readonly Seat[] seats;
        private readonly BoarCourse course;
        private readonly BoarHerd herd;
        private readonly IBoarStage stage;
        private readonly bool[] swung;
        private float left;
        private int tick, firstFinish = -1;

        public bool IsOver { get; private set; }
        public int[] Ranks { get; private set; }

        public BoarRaceMatch(IBoarStage stage, BoarCourse course, int players)
        {
            this.stage = stage;
            this.course = course;
            herd = new BoarHerd(course);
            seats = Enumerable.Range(0, players).Select(i => new Seat { State = BoarRider.Start(StartX(i, players)) }).ToArray();
            swung = new bool[players];
        }

        public static float StartX(int seat, int players) => (seat - (players - 1) * 0.5f) * 2.7f;

        public void AddBot(int seat, float skill, int seed) => seats[seat].Bot = new BoarBot(course, skill, seed);

        /// <summary>first는 inputs[0]이 몇 번째 틱의 입력인지다. 이미 지나간 것은 버린다.</summary>
        public void Feed(int seat, int first, BoarInput[] inputs)
        {
            if (IsOver || seat < 0 || seat >= seats.Length || inputs == null || inputs.Length > 60) return;
            Seat target = seats[seat];
            for (int i = 0; i < inputs.Length; i++)
            {
                if (first + i != target.Expected) continue;
                target.Expected++;
                target.Inputs.Enqueue(inputs[i]);
            }
        }

        /// <summary>실제로 흐른 시간만큼 돌린다.</summary>
        public void Advance(float seconds)
        {
            left += Math.Min(seconds, 0.5f) * BoarCourse.TicksPerSecond;
            for (; left >= 1f && !IsOver; left--) Step();
        }

        private void Step()
        {
            tick++;
            Pull();
            CallWilds();
            for (int i = 0; i < seats.Length; i++) StepSeat(i);
            for (int i = 0; i < seats.Length; i++)
            {
                if (!swung[i]) continue;
                swung[i] = false;
                Whip(i);
            }
            Bump();
            if (tick % SnapshotEvery == 0) stage.Snapshot(Array.ConvertAll(seats, seat => seat.State));

            if (firstFinish < 0 && seats.Any(seat => seat.State.IsFinished)) firstFinish = tick;
            if (seats.All(seat => seat.State.IsFinished) || tick > Limit || firstFinish >= 0 && tick > firstFinish + AfterFirst) End();
        }

        private void StepSeat(int index)
        {
            Seat seat = seats[index];
            if (seat.Bot != null)
            {
                Run(index, seat.Bot.Think(seat.State, index, seats.Length, i => seats[i].State, herd));
                return;
            }
            // 밀린 입력은 조금씩 더 돌려 따라잡는다. 흐른 시간보다 앞서 달릴 수는 없다.
            int count = seat.Inputs.Count > 25 ? 4 : seat.Inputs.Count > 5 ? 2 : 1;
            for (; count > 0 && seat.Inputs.Count > 0 && seat.State.Tick < tick + MaxLead; count--)
            {
                seat.Waited = 0;
                Run(index, seat.Inputs.Dequeue());
            }
            if (count == 0 || seat.Inputs.Count > 0 || seat.State.Tick >= tick) return;

            // 입력이 끊긴 사람은 잠깐 기다렸다가 손을 뗀 것으로 보고 달리게 한다.
            if (++seat.Waited <= (seat.State.Tick == 0 ? FirstWaitTicks : WaitTicks)) return;
            Run(index, BoarInput.None);
            seat.Expected = seat.State.Tick;
        }

        private void Run(int index, BoarInput input)
        {
            BoarRider.Step(ref seats[index].State, input, course, herd, index, (what, item) =>
            {
                if (what == BoarEvent.Grab) herd.Take(item, index);
                if (what == BoarEvent.Swing) swung[index] = true;
                else stage.Happened(index, what, item);
            });
        }

        // 연결이 느려 덜 돌린 사람은 그만큼 앞에 있는 것으로 보고 거리를 잰다.
        private float Position(BoarState state) => state.S + state.Speed * Math.Max(0, Math.Min(25, tick - state.Tick)) * BoarCourse.Step;

        // 뒤처질수록 조금 빨라져 다시 채찍이 닿는 거리로 돌아온다.
        private void Pull()
        {
            float lead = seats.Max(seat => Position(seat.State));
            foreach (Seat seat in seats) seat.State.Pull = Math.Min(MaxPull, Math.Max(0f, lead - Position(seat.State) - 3f) * PullPerMeter);
        }

        // 모두의 한가운데가 다가오면 불러, 앞선 사람만 차지하지 않게 한다. 늦게 듣는 컴퓨터도 같은 때부터 움직이게 조금 뒤의 시각으로 정한다.
        private void CallWilds()
        {
            float middle = seats.Average(seat => seat.State.S);
            for (int i = 0; i < herd.Count; i++)
            {
                if (herd.HasStarted(i) || middle < BoarCourse.WildCalls[i / 2] || i % 2 == 1 && seats.Length < 3) continue;
                herd.Start(i, tick + WildNotice);
                stage.Appeared(i, tick + WildNotice);
            }
        }

        private void Whip(int index)
        {
            int target = FindTarget(index, seats.Length, i => seats[i].State, Position);
            stage.Whipped(index, target);
            if (target < 0) return;
            float away = seats[target].State.X - seats[index].State.X;
            BoarRider.Stagger(ref seats[target].State, away >= 0f ? WhipPush : -WhipPush);
            // 때린 쪽은 잠깐 빨라진다.
            seats[index].State.Boost = Math.Max(seats[index].State.Boost, 28);
        }

        /// <summary>채찍이 닿는 사람 가운데 가장 가까운 자리. 없으면 -1</summary>
        public static int FindTarget(int index, int count, Func<int, BoarState> stateOf, Func<BoarState, float> positionOf)
        {
            BoarState me = stateOf(index);
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                BoarState other = stateOf(i);
                if (i == index || other.IsFinished || other.Guard > 0) continue;
                float ahead = positionOf(other) - positionOf(me), side = Math.Abs(other.X - me.X);
                if (ahead > WhipAhead || ahead < -WhipBehind || side > WhipSide) continue;
                float distance = ahead * ahead + side * side;
                if (distance >= bestDistance) continue;
                best = i;
                bestDistance = distance;
            }
            return best;
        }

        // 몸이 겹치면 서로 옆으로 밀어낸다.
        private void Bump()
        {
            for (int i = 0; i < seats.Length; i++)
                for (int j = i + 1; j < seats.Length; j++)
                {
                    ref BoarState a = ref seats[i].State;
                    ref BoarState b = ref seats[j].State;
                    if (a.IsFinished || b.IsFinished || a.Jump > 0 || b.Jump > 0 || Math.Abs(Position(a) - Position(b)) > 1.7f) continue;
                    float gap = b.X - a.X, overlap = 1.15f - Math.Abs(gap);
                    if (overlap <= 0f) continue;
                    float push = (gap >= 0f ? 1f : -1f) * overlap * 0.12f, edge = BoarCourse.HalfWidth - BoarRider.BodyRadius;
                    a.X = Math.Max(-edge, Math.Min(edge, a.X - push));
                    b.X = Math.Max(-edge, Math.Min(edge, b.X + push));
                }
        }

        private void End()
        {
            IsOver = true;
            Ranks = Rank(Array.ConvertAll(seats, seat => seat.State));
            stage.Snapshot(Array.ConvertAll(seats, seat => seat.State));
            stage.Finished(Ranks);
        }

        /// <summary>먼저 들어온 순서, 그다음은 멀리 간 순서. 똑같으면 같은 등수다.</summary>
        public static int[] Rank(BoarState[] states)
        {
            static bool Ahead(BoarState a, BoarState b) => a.IsFinished != b.IsFinished ? a.IsFinished : a.IsFinished ? a.FinishedAt < b.FinishedAt : a.S > b.S;
            return Array.ConvertAll(states, mine => 1 + states.Count(other => Ahead(other, mine)));
        }
    }
}
