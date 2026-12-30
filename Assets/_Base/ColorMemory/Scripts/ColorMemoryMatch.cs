using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace HaemulBibim.ColorMemory
{
    /// <summary>진행을 보여 주는 쪽. 혼자 할 때는 화면이 바로 받고, 온라인에서는 방장이 모두에게 전한다.</summary>
    public interface IColorStage
    {
        /// <summary>시작하기 전에 3, 2, 1을 센다. 0이면 시작이다.</summary>
        void Count(int number);
        void BeginRound(int round, int length);
        /// <summary>음수면 화면을 끈다.</summary>
        void ShowColor(int color);
        void Go(int length, float seconds);
        /// <summary>몇 번째 색을 입력했는지만 알린다. 무슨 색인지는 공개할 때까지 비밀이다.</summary>
        void Entered(int seat, int index);
        /// <summary>answers는 자리마다 정답 길이만큼 이어 붙인 것이고, 입력하지 못한 칸은 -1이다.</summary>
        void Reveal(int[] sequence, int[] answers, int[] totals);
        void ShowRanks(int[] ranks);
    }

    /// <summary>
    /// 첫 라운드부터 순위까지의 진행과 판정. 온라인에서는 방장만 돌린다.
    /// 모두 같은 순서를 외운다. 자리까지 맞힌 색이 많은 사람이 이기고, 같으면 입력에 걸린 시간이 짧은 사람이 이긴다.
    /// </summary>
    public sealed class ColorMemoryMatch
    {
        public const int ColorCount = 6;
        /// <summary>공개할 때 색 하나를 보여 주는 시간과 앞뒤로 쉬는 시간</summary>
        public const float RevealLead = 0.7f, RevealStep = 0.42f, RevealHold = 1.8f;

        // 라운드마다 외울 색의 수. 자리의 전구가 8개라 8을 넘길 수 없다.
        private static readonly int[] Lengths = { 4, 6, 8 };
        private static readonly float[] OnSeconds = { 0.7f, 0.6f, 0.5f };
        private const float OffSeconds = 0.18f;
        private const int CountFrom = 3;
        private const float CountLead = 0.6f, CountStep = 0.9f;
        private const float RoundLead = 1.3f, GoDelay = 0.35f;
        private const float BaseSeconds = 4f, SecondsPerColor = 1.1f;
        // 통신이 늦은 만큼 마감 뒤에도 잠깐 받아 주고, 보고한 시간이 실제와 이보다 다르면 실제 시간을 쓴다.
        private const float Tolerance = 0.4f;

        private readonly IColorStage stage;
        private readonly int seatCount;
        private readonly System.Random random = new();
        private readonly int[] counts;
        private readonly int[] totals;
        private readonly float[] times;
        private int[] sequence, answers;
        private float limit;
        private double startedAt;
        private bool isOpen;

        public ColorMemoryMatch(IColorStage stage, int seatCount)
        {
            this.stage = stage;
            this.seatCount = seatCount;
            counts = new int[seatCount];
            totals = new int[seatCount];
            times = new float[seatCount];
            Ranks = new int[seatCount];
        }

        public static int RoundCount => Lengths.Length;
        /// <summary>1부터. 맞힌 수와 시간이 모두 같으면 같은 등수다.</summary>
        public int[] Ranks { get; }

        public IEnumerator Run()
        {
            yield return new WaitForSeconds(CountLead);
            for (int number = CountFrom; number > 0; number--)
            {
                stage.Count(number);
                yield return new WaitForSeconds(CountStep);
            }
            stage.Count(0);

            for (int round = 0; round < Lengths.Length; round++)
            {
                sequence = CreateSequence(Lengths[round]);
                answers = Enumerable.Repeat(-1, seatCount * sequence.Length).ToArray();
                Array.Clear(counts, 0, seatCount);
                stage.BeginRound(round, sequence.Length);
                yield return new WaitForSeconds(RoundLead);

                foreach (int color in sequence)
                {
                    stage.ShowColor(color);
                    yield return new WaitForSeconds(OnSeconds[round]);
                    stage.ShowColor(-1);
                    yield return new WaitForSeconds(OffSeconds);
                }
                yield return new WaitForSeconds(GoDelay);

                limit = BaseSeconds + SecondsPerColor * sequence.Length;
                startedAt = Time.timeAsDouble;
                isOpen = true;
                stage.Go(sequence.Length, limit);
                while (Time.timeAsDouble - startedAt < limit + Tolerance && counts.Any(count => count < sequence.Length)) yield return null;
                isOpen = false;
                Score();
                stage.Reveal(sequence, answers, totals);
                yield return new WaitForSeconds(RevealLead + RevealStep * sequence.Length + RevealHold);
            }

            for (int seat = 0; seat < seatCount; seat++)
                Ranks[seat] = 1 + Enumerable.Range(0, seatCount).Count(other => IsAhead(other, seat));
            stage.ShowRanks(Ranks);
        }

        /// <summary>입력이 열리고 seconds초 뒤에 그 자리가 색 하나를 밟았다.</summary>
        public void Press(int seat, int color, float seconds)
        {
            if (!isOpen || seat < 0 || seat >= seatCount || color is < 0 or >= ColorCount || counts[seat] >= sequence.Length) return;
            float measured = (float)(Time.timeAsDouble - startedAt);
            if (!(Mathf.Abs(seconds - measured) <= Tolerance)) seconds = measured;
            if (seconds > limit) return;
            answers[seat * sequence.Length + counts[seat]] = color;
            stage.Entered(seat, counts[seat]++);
            // 다 넣으면 그때까지의 시간을, 못 넣으면 제한 시간을 전부 쓴 것으로 센다.
            if (counts[seat] == sequence.Length) times[seat] += Mathf.Max(0f, seconds);
        }

        private void Score()
        {
            for (int seat = 0; seat < seatCount; seat++)
            {
                if (counts[seat] < sequence.Length) times[seat] += limit;
                for (int i = 0; i < sequence.Length; i++)
                    if (answers[seat * sequence.Length + i] == sequence[i]) totals[seat]++;
            }
        }

        private bool IsAhead(int seat, int other) =>
            totals[seat] > totals[other] || totals[seat] == totals[other] && times[seat] < times[other];

        // 같은 색이 바로 이어지지 않게 고른다.
        private int[] CreateSequence(int length)
        {
            var made = new int[length];
            made[0] = random.Next(ColorCount);
            for (int i = 1; i < length; i++) made[i] = (made[i - 1] + random.Next(1, ColorCount)) % ColorCount;
            return made;
        }
    }
}
