using System;
using UnityEngine;

namespace HaemulBibim.Court
{
    /// <summary>판결 하나. 자리 0은 고소한 사람, 1은 고소당한 사람이다.</summary>
    public readonly struct CourtVerdict
    {
        public const int Draw = -1;

        /// <summary>변호사비를 더 낸 자리. 처음에는 언제나 이쪽이 이긴 것으로 판결한다. 같으면 Draw</summary>
        public readonly int Favored;
        /// <summary>마지막에 이긴 자리. 같으면 Draw</summary>
        public readonly int Winner;
        /// <summary>자리마다 늘거나 줄어드는 돈</summary>
        public readonly int Delta0, Delta1;

        public CourtVerdict(int favored, int winner, int delta0, int delta1)
        {
            Favored = favored;
            Winner = winner;
            Delta0 = delta0;
            Delta1 = delta1;
        }

        public bool IsDraw => Favored == Draw;
        /// <summary>돈을 적게 낸 쪽이 판결을 뒤집었다.</summary>
        public bool IsOverturned => Favored != Winner;
        public int DeltaOf(int seat) => seat == 0 ? Delta0 : Delta1;
    }

    /// <summary>소송 규칙. 서버만 부르고, 혼자 테스트할 때는 CourtGame이 대신 부른다.</summary>
    public static class CourtRules
    {
        /// <summary>변호사의 등급이 바뀌는 비용(만 원). 겉모습만 다르고 승패는 금액으로 정한다.</summary>
        private static readonly int[] TierFees = { 1, 10, 30, 60 };

        public static int TierCount => TierFees.Length;

        /// <summary>0부터 시작하는 변호사 등급. 돈을 내지 않았으면 -1</summary>
        public static int TierOf(int fee)
        {
            int tier = -1;
            while (tier + 1 < TierFees.Length && fee >= TierFees[tier + 1]) tier++;
            return tier;
        }

        /// <summary>
        /// 이긴 사람은 자기 비용을 돌려받고 상대 비용의 percent%를 더 받는다. 진 사람은 낸 비용을 잃는다. 같은 금액이면 둘 다 돌려받는다.
        /// roll은 0~1의 난수이고 upsetChance보다 작으면 판결이 뒤집힌다.
        /// </summary>
        public static CourtVerdict Judge(int fee0, int fee1, int percent, float upsetChance, float roll)
        {
            if (fee0 < 0 || fee1 < 0) throw new ArgumentOutOfRangeException(nameof(fee0));
            if (fee0 == fee1) return new CourtVerdict(CourtVerdict.Draw, CourtVerdict.Draw, 0, 0);
            int favored = fee0 > fee1 ? 0 : 1;
            int winner = roll < upsetChance ? 1 - favored : favored;
            int lost = winner == 0 ? fee1 : fee0;
            int gained = (int)((long)lost * Mathf.Max(0, percent) / 100);
            return winner == 0 ? new CourtVerdict(favored, 0, gained, -lost) : new CourtVerdict(favored, 1, -lost, gained);
        }
    }
}
