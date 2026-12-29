using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HaemulBibim.SchoolDance
{
    /// <summary>진행 상황을 받아 보여 주는 쪽. 혼자 할 때는 화면이 바로 받고, 온라인에서는 방장이 모두에게 전한다.</summary>
    public interface IDanceStage
    {
        void BeginRound(int[] seats, int level);
        void SetTeacher(TeacherState state);
        /// <summary>dance는 춤 번호. 음수면 멈춘다.</summary>
        void SetDance(int seat, int dance);
        /// <summary>그 자리의 주인에게만 보여 준다.</summary>
        void SetGauge(int seat, float value);
        void SetClock(int secondsLeft);
        void Shoot(int[] seats);
        void Pop(int seat);
        void ShowRanks(int[] ranks);
    }

    /// <summary>
    /// 첫 판부터 순위가 다 정해질 때까지의 진행. 서버(혼자 할 때는 그 컴퓨터)에서만 돌린다.
    /// 끝까지 버틴 사람이 여럿이면 그 사람들만 한 단계 어려운 판을 다시 한다. 떨어진 사람끼리는 다시 하지 않는다.
    /// </summary>
    public sealed class SchoolDanceMatch
    {
        /// <summary>판을 시작한다고 알린 뒤 실제로 시작하기까지</summary>
        public const float FirstLead = 1f, RematchLead = 3.4f;
        // 아무도 움직이지 않으면 끝없이 비기므로 이만큼 겨루고도 비기면 같은 등수로 한다.
        private const int MaxLevel = 6;
        private const float GaugeInterval = 0.1f;
        private const float AfterRound = 2.4f;

        private readonly IDanceStage stage;
        private readonly int seatCount, danceCount;
        private readonly float roundSeconds;
        private readonly System.Random random = new();
        private readonly int[] lastDance;
        private readonly bool[] wants;

        public SchoolDanceMatch(IDanceStage stage, int seatCount, int danceCount, float roundSeconds)
        {
            this.stage = stage;
            this.seatCount = seatCount;
            this.danceCount = danceCount;
            this.roundSeconds = roundSeconds;
            Ranks = new int[seatCount];
            wants = new bool[seatCount];
            lastDance = Enumerable.Repeat(-1, seatCount).ToArray();
        }

        /// <summary>지금 겨루는 판. 판과 판 사이에는 null</summary>
        public SchoolDanceRules Round { get; private set; }
        /// <summary>1부터. 끝까지 비긴 사람들은 같은 등수다.</summary>
        public int[] Ranks { get; }
        /// <summary>자리마다 봐 줄 통신 지연(초)</summary>
        public Func<int, float> LatencyOf { get; set; } = _ => 0f;

        /// <summary>춤 키를 누르고 있는지 적어 둔다. 판이 시작되기 전이나 총을 쏘는 동안 눌러도 출 수 있을 때 바로 춘다.</summary>
        public void SetDancing(int seat, bool value)
        {
            if (seat >= 0 && seat < seatCount) wants[seat] = value;
        }

        public IEnumerator Run()
        {
            int[] seats = Enumerable.Range(0, seatCount).ToArray();
            for (int level = 0; seats.Length > 0; level++)
            {
                SchoolDanceRules round = null;
                yield return Play(seats, level, played => round = played);

                // 떨어진 사람의 순위는 바로 정하고, 끝까지 버틴 사람이 여럿일 때만 그들끼리 다시 한다.
                int[] survivors = seats.Where(seat => round.Record[seat] == SchoolDanceRules.Survived).ToArray();
                bool rematch = survivors.Length > 1 && level < MaxLevel;
                foreach (int seat in seats) Ranks[seat] = round.RankOf(seat, seats);
                seats = rematch ? survivors : Array.Empty<int>();
            }
            stage.ShowRanks(Ranks);
        }

        private IEnumerator Play(int[] seats, int level, Action<SchoolDanceRules> done)
        {
            stage.BeginRound(seats, level);
            stage.SetClock(Mathf.CeilToInt(roundSeconds));
            yield return new WaitForSeconds(level == 0 ? FirstLead : RematchLead);

            var round = new SchoolDanceRules(seatCount, seats, level, roundSeconds, random);
            foreach (int seat in seats) round.Latency[seat] = LatencyOf(seat);
            round.TeacherChanged += state =>
            {
                if (state != TeacherState.Shooting) stage.SetTeacher(state);
            };
            round.Caught += stage.Shoot;
            round.Popped += stage.Pop;
            Round = round;

            int clock = -1;
            float nextGauge = 0f;
            while (!round.IsOver)
            {
                foreach (int seat in seats)
                    if (round.SetDancing(seat, wants[seat])) stage.SetDance(seat, wants[seat] ? NextDance(seat) : -1);
                round.Tick(Mathf.Min(Time.deltaTime, 0.1f));
                int secondsLeft = Mathf.Max(0, Mathf.CeilToInt(roundSeconds - round.Elapsed));
                if (secondsLeft != clock) stage.SetClock(clock = secondsLeft);
                if ((nextGauge -= Time.deltaTime) <= 0f)
                {
                    nextGauge = GaugeInterval;
                    foreach (int seat in seats)
                        if (round.IsAlive(seat)) stage.SetGauge(seat, round.Gauge(seat));
                }
                yield return null;
            }

            Round = null;
            foreach (int seat in seats)
                if (round.Record[seat] == SchoolDanceRules.Survived) stage.SetDance(seat, -1);
            stage.SetTeacher(TeacherState.Writing);
            yield return new WaitForSeconds(AfterRound);
            done(round);
        }

        // 방금 춘 춤이 연달아 나오지 않게 고른다.
        private int NextDance(int seat)
        {
            int dance = random.Next(danceCount - 1);
            if (dance >= lastDance[seat] && lastDance[seat] >= 0) dance++;
            return lastDance[seat] = dance;
        }
    }
}
