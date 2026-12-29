using System;
using System.Collections.Generic;
using System.Linq;

namespace HaemulBibim.SchoolDance
{
    public enum TeacherState : byte { Writing, Halting, Watching, Shooting }

    /// <summary>한 판의 난이도. 재경기를 할수록 어려워진다.</summary>
    [Serializable]
    public struct DanceDifficulty
    {
        /// <summary>1초에 줄어드는 게이지(가득이 1)</summary>
        public float Drain;
        /// <summary>춤추는 동안 1초에 차는 게이지. 줄어드는 양은 따로 뺀다.</summary>
        public float Fill;
        /// <summary>분필을 멈춘 뒤 돌아보기까지의 예고 시간. 박자를 외울 수 없게 매번 다르다.</summary>
        public float HaltMin, HaltMax;
        public float WriteMin, WriteMax, WatchMin, WatchMax;
        /// <summary>멈칫하고도 돌아보지 않을 확률</summary>
        public float FakeChance;

        public static DanceDifficulty Of(int level)
        {
            float Shrink(float rate) => (float)Math.Pow(rate, level);
            return new DanceDifficulty
            {
                Drain = 0.245f * (float)Math.Pow(1.09, level),
                Fill = 0.42f,
                HaltMin = 0.28f * Shrink(0.95f),
                HaltMax = 0.5f * Shrink(0.93f),
                WriteMin = 0.9f * Shrink(0.93f),
                WriteMax = 3.4f * Shrink(0.92f),
                WatchMin = 1f,
                WatchMax = 2.4f,
                FakeChance = 0.3f
            };
        }
    }

    /// <summary>
    /// 한 판의 규칙. 서버(혼자 할 때는 그 컴퓨터)에서만 돌린다. Unity와 NGO를 모른다.
    /// 선생님이 총을 쏘는 동안에는 시간과 게이지가 멈춘다.
    /// </summary>
    public sealed class SchoolDanceRules
    {
        public const float DrawSeconds = 0.75f, ShotSeconds = 0.8f, HolsterSeconds = 1f;
        /// <summary>끝까지 살아남은 사람의 기록</summary>
        public const int Survived = int.MaxValue;
        private const float StartGauge = 0.6f;
        // 돌아본 직후에 손을 떼는 사람을 봐 주는 시간
        private const float Grace = 0.15f;

        private readonly DanceDifficulty difficulty;
        private readonly float duration;
        private readonly Random random;
        private readonly bool[] alive, dancing;
        private readonly float[] gauge;
        private readonly int startCount;
        private float left, watched;

        /// <summary>서버와의 왕복 시간(초). 그만큼 늦게 들어온 입력을 봐 준다.</summary>
        public readonly float[] Latency;
        /// <summary>자리마다 버틴 초. 살아남으면 Survived</summary>
        public readonly int[] Record;

        // 떨어진 정확한 시각. 게이지는 떨어질 때의 값이 gauge에 그대로 남는다.
        private readonly float[] outTime;

        public event Action<TeacherState> TeacherChanged;
        public event Action<int[]> Caught;
        public event Action<int> Popped;

        public TeacherState Teacher { get; private set; } = TeacherState.Writing;
        public float Elapsed { get; private set; }
        public bool IsOver { get; private set; }

        public SchoolDanceRules(int seatCount, IReadOnlyCollection<int> players, int level, float duration, Random random)
        {
            difficulty = DanceDifficulty.Of(level);
            this.duration = duration;
            this.random = random;
            alive = new bool[seatCount];
            dancing = new bool[seatCount];
            gauge = new float[seatCount];
            Latency = new float[seatCount];
            Record = new int[seatCount];
            outTime = new float[seatCount];
            foreach (int seat in players)
            {
                alive[seat] = true;
                gauge[seat] = StartGauge;
            }
            startCount = players.Count;
            left = Between(difficulty.WriteMin, difficulty.WriteMax) + 0.8f;
        }

        public bool IsAlive(int seat) => alive[seat];
        public bool IsDancing(int seat) => dancing[seat];
        public float Gauge(int seat) => gauge[seat];

        /// <summary>실제로 바뀌었으면 true. 총을 쏘는 동안에는 새로 출 수 없다.</summary>
        public bool SetDancing(int seat, bool value)
        {
            if (IsOver || !alive[seat] || dancing[seat] == value || (value && Teacher == TeacherState.Shooting)) return false;
            dancing[seat] = value;
            return true;
        }

        public void Tick(float delta)
        {
            if (IsOver) return;
            left -= delta;
            if (Teacher == TeacherState.Shooting)
            {
                if (left <= 0f && !EndIfDecided()) Enter(TeacherState.Writing);
                return;
            }

            Elapsed += delta;
            for (int seat = 0; seat < alive.Length; seat++)
            {
                if (!alive[seat]) continue;
                gauge[seat] = Math.Min(1f, gauge[seat] + ((dancing[seat] ? difficulty.Fill : 0f) - difficulty.Drain) * delta);
                if (gauge[seat] > 0f) continue;
                gauge[seat] = 0f;
                Out(seat);
                Popped?.Invoke(seat);
            }

            if (Teacher == TeacherState.Watching)
            {
                watched += delta;
                if (Look()) return;
            }
            if (Elapsed >= duration || EndIfDecided())
            {
                Finish();
                return;
            }
            if (left <= 0f) Advance();
        }

        private bool Look()
        {
            bool found = false;
            for (int seat = 0; seat < alive.Length; seat++) found |= alive[seat] && dancing[seat] && watched > Grace + Latency[seat];
            if (!found) return false;

            // 한 명이라도 걸리면 그때 추고 있던 사람은 모두 걸린 것이다.
            int[] victims = Enumerable.Range(0, alive.Length).Where(seat => alive[seat] && dancing[seat]).ToArray();
            foreach (int seat in victims) Out(seat);
            Enter(TeacherState.Shooting);
            left = DrawSeconds + ShotSeconds * victims.Length + HolsterSeconds;
            Caught?.Invoke(victims);
            return true;
        }

        private void Advance()
        {
            switch (Teacher)
            {
                case TeacherState.Writing: Enter(TeacherState.Halting); break;
                case TeacherState.Halting: Enter(random.NextDouble() < difficulty.FakeChance ? TeacherState.Writing : TeacherState.Watching); break;
                default: Enter(TeacherState.Writing); break;
            }
        }

        private void Enter(TeacherState state)
        {
            Teacher = state;
            watched = 0f;
            left = state switch
            {
                TeacherState.Writing => Between(difficulty.WriteMin, difficulty.WriteMax),
                TeacherState.Halting => Between(difficulty.HaltMin, difficulty.HaltMax),
                TeacherState.Watching => Between(difficulty.WatchMin, difficulty.WatchMax),
                _ => left
            };
            TeacherChanged?.Invoke(state);
        }

        private void Out(int seat)
        {
            alive[seat] = dancing[seat] = false;
            Record[seat] = (int)Elapsed;
            outTime[seat] = Elapsed;
        }

        // 여럿이 겨루다 한 명만 남으면 바로 끝난다. 혼자 하면 끝까지 버텨야 한다.
        private bool EndIfDecided()
        {
            int count = alive.Count(value => value);
            if (count > 1 || (count == 1 && startCount == 1)) return false;
            Finish();
            return true;
        }

        private void Finish()
        {
            if (IsOver) return;
            IsOver = true;
            for (int seat = 0; seat < alive.Length; seat++)
            {
                if (alive[seat]) Record[seat] = Survived;
                dancing[seat] = false;
            }
        }

        /// <summary>
        /// 판이 끝난 뒤 among 안에서의 등수(1부터). 오래 버틴 순서고, 같은 초에 떨어졌으면 게이지가 많이 남은 순서다.
        /// 게이지까지 같으면(둘 다 다 닳은 경우) 조금이라도 늦게 떨어진 쪽이 앞선다.
        /// </summary>
        public int RankOf(int seat, IEnumerable<int> among) => 1 + among.Count(other => IsAhead(other, seat));

        private bool IsAhead(int a, int b)
        {
            if (Record[a] != Record[b]) return Record[a] > Record[b];
            if (Record[a] == Survived) return false;
            if (gauge[a] != gauge[b]) return gauge[a] > gauge[b];
            return outTime[a] > outTime[b];
        }

        private float Between(float min, float max) => min + (max - min) * (float)random.NextDouble();
    }
}
