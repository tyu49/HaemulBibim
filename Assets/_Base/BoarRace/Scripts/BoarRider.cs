using System;
using System.Collections.Generic;

namespace HaemulBibim.BoarRace
{
    [Flags]
    public enum BoarInput : byte { None = 0, Left = 1, Right = 2, Whip = 4 }

    public enum BoarEvent : byte { Swing, Hit, Eat, Leap, Land, Finish, Grab, Ride }

    /// <summary>한 마리의 지금 상태. 그대로 네트워크로 보낸다.</summary>
    public struct BoarState
    {
        /// <summary>출발한 뒤 처리한 입력의 수</summary>
        public int Tick;
        public float S, X, Speed, SideSpeed;
        /// <summary>뒤처진 만큼 서버가 더해 주는 속도</summary>
        public float Pull;
        /// <summary>비틀거리는, 다시 맞지 않는, 빨라진, 채찍을 쉬는 남은 틱</summary>
        public int Stun, Guard, Boost, Cooldown;
        public int LastFruit;
        /// <summary>야생 멧돼지로 뛰어 옮겨 타는 데 남은 틱</summary>
        public int Jump;
        /// <summary>지금 타고 있거나 옮겨 타는 중인 야생 멧돼지. 처음 멧돼지면 -1</summary>
        public int Wild;
        /// <summary>결승선을 넘은 시각(틱). 아직이면 -1</summary>
        public float FinishedAt;

        public readonly bool IsFinished => FinishedAt >= 0f;
    }

    /// <summary>
    /// 혼자서 정해지는 규칙(방향, 속도, 장애물, 과일). 상태와 입력이 같으면 어디서 돌려도 결과가 같다.
    /// 그래서 내 화면은 기다리지 않고 먼저 움직이고, 방장의 상태가 오면 그 뒤의 입력만 다시 돌려 맞춘다.
    /// </summary>
    public static class BoarRider
    {
        public const int StunTicks = 42, GuardTicks = 100, BoostTicks = 55, CooldownTicks = 65, JumpTicks = 24, RideBoostTicks = 50;
        public const float BodyRadius = 0.45f, BoostSpeed = 6.5f;
        private const float SideMax = 9.5f, SideGain = 60f, SpeedGain = 13f, StunSpeed = 4.5f;
        private const float HazardReach = 0.95f, FruitReach = 1.1f, FruitRadius = 1.25f;

        public static BoarState Start(float x) => new() { X = x, LastFruit = -1, Wild = -1, FinishedAt = -1f };

        public static void Step(ref BoarState state, BoarInput input, BoarCourse course, BoarHerd herd, int seat, Action<BoarEvent, int> happened = null)
        {
            float before = state.S;
            state.Tick++;
            if (state.Stun > 0) state.Stun--;
            if (state.Guard > 0) state.Guard--;
            if (state.Boost > 0) state.Boost--;
            if (state.Cooldown > 0) state.Cooldown--;

            if (state.Jump > 0) Cross(ref state, herd, happened);
            else Gallop(ref state, input);

            if (state.IsFinished) return;
            foreach (float leap in BoarCourse.Leaps)
            {
                if (before < leap && state.S >= leap) happened?.Invoke(BoarEvent.Leap, 0);
                if (before < leap + BoarCourse.LeapLength && state.S >= leap + BoarCourse.LeapLength) happened?.Invoke(BoarEvent.Land, 0);
            }
            if ((input & BoarInput.Whip) != 0 && CanSwing(state))
            {
                state.Cooldown = CooldownTicks;
                int wild = herd.Find(state, seat);
                if (wild < 0) happened?.Invoke(BoarEvent.Swing, 0);
                else
                {
                    state.Wild = wild;
                    state.Jump = JumpTicks;
                    state.Guard = JumpTicks + 40;
                    state.Boost = 0;
                    happened?.Invoke(BoarEvent.Grab, wild);
                }
            }
            Collide(ref state, course, happened);

            if (state.S < BoarCourse.Length) return;
            // 같은 틱에 들어와도 앞선 쪽을 가릴 수 있게 넘은 순간을 소수로 남긴다.
            state.FinishedAt = state.Tick - (state.S - BoarCourse.Length) / Math.Max(0.01f, state.S - before);
            happened?.Invoke(BoarEvent.Finish, 0);
        }

        /// <summary>앞으로 달리고 옆으로 꺾는다.</summary>
        private static void Gallop(ref BoarState state, BoarInput input)
        {
            float target = state.Stun > 0 ? StunSpeed : BoarCourse.SpeedAt(state.S) + state.Pull + (state.Boost > 0 ? BoostSpeed : 0f);
            if (state.IsFinished) target = 5f;
            float gain = (state.Boost > 0 && state.Speed < target ? SpeedGain * 3f : state.Speed > target ? SpeedGain * 1.4f : SpeedGain) * BoarCourse.Step;
            state.Speed += Clamp(target - state.Speed, -gain, gain);
            state.S += state.Speed * BoarCourse.Step;

            // 옆으로. 비틀거리는 동안에는 밀린 힘이 남고 거의 꺾지 못한다.
            int turn = ((input & BoarInput.Right) != 0 ? 1 : 0) - ((input & BoarInput.Left) != 0 ? 1 : 0);
            if (state.IsFinished) turn = 0;
            float side = turn * SideMax * (state.Stun > 0 ? 0.25f : 1f), change = SideGain * (state.Stun > 0 ? 0.3f : 1f) * BoarCourse.Step;
            state.SideSpeed += Clamp(side - state.SideSpeed, -change, change);
            state.X += state.SideSpeed * BoarCourse.Step;
            float edge = BoarCourse.HalfWidth - BodyRadius;
            if (state.X > edge || state.X < -edge)
            {
                state.X = Clamp(state.X, -edge, edge);
                state.SideSpeed = 0f;
            }
        }

        // 옮겨 타는 동안에는 내려앉을 때 야생 멧돼지가 있을 자리로 곧장 날아간다. 부딪히지도 맞지도 않는다.
        private static void Cross(ref BoarState state, BoarHerd herd, Action<BoarEvent, int> happened)
        {
            WildBoar wild = herd[state.Wild];
            float age = herd.AgeAt(state.Wild, state.Tick + state.Jump - 1);
            float s = (wild.SAt(age) - state.S) / state.Jump, x = (wild.XAt(age) - state.X) / state.Jump;
            state.S += s;
            state.X += x;
            state.Speed = s * BoarCourse.TicksPerSecond;
            state.SideSpeed = x * BoarCourse.TicksPerSecond;
            if (--state.Jump > 0) return;
            state.Speed = BoarCourse.SpeedAt(state.S) + BoostSpeed;
            state.SideSpeed = 0f;
            state.Boost = RideBoostTicks;
            happened?.Invoke(BoarEvent.Ride, state.Wild);
        }

        public static bool CanSwing(in BoarState state) => state.Cooldown == 0 && state.Stun == 0 && state.Jump == 0 && !state.IsFinished;

        private static void Collide(ref BoarState state, BoarCourse course, Action<BoarEvent, int> happened)
        {
            List<Fruit> fruits = course.Fruits;
            for (int i = state.LastFruit + 1; i < fruits.Count && fruits[i].S < state.S + FruitReach; i++)
            {
                if (fruits[i].S < state.S - FruitReach || Math.Abs(fruits[i].X - state.X) > FruitRadius) continue;
                state.LastFruit = i;
                state.Boost = BoostTicks;
                happened?.Invoke(BoarEvent.Eat, i);
            }

            if (state.Guard > 0) return;
            List<Hazard> hazards = course.Hazards;
            for (int i = FirstFrom(hazards, state.S - HazardReach); i < hazards.Count && hazards[i].S < state.S + HazardReach; i++)
            {
                float away = state.X - hazards[i].XAt(state.Tick);
                if (Math.Abs(away) > hazards[i].Radius + BodyRadius) continue;
                Stagger(ref state, away >= 0f ? 3.5f : -3.5f);
                happened?.Invoke(BoarEvent.Hit, i);
                return;
            }
        }

        /// <summary>장애물에 부딪히거나 채찍에 맞는다.</summary>
        public static void Stagger(ref BoarState state, float push)
        {
            state.Stun = StunTicks;
            state.Guard = GuardTicks;
            state.Boost = 0;
            state.Speed *= 0.45f;
            state.SideSpeed = push;
        }

        /// <summary>S가 이 값 이상인 첫 장애물</summary>
        public static int FirstFrom(List<Hazard> hazards, float s)
        {
            int low = 0, high = hazards.Count;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (hazards[middle].S < s) low = middle + 1;
                else high = middle;
            }
            return low;
        }

        private static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;
    }
}
