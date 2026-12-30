using System;
using UnityEngine;

namespace HaemulBibim.Hospital
{
    /// <summary>양쪽의 보상. 돈은 1이 1만이고, 잃을 때는 가진 만큼까지만 잃는다.</summary>
    [Serializable]
    public sealed class HospitalRewards
    {
        [Header("탈출하는 쪽")]
        public int escapeMoney = 20;
        public int escapeHealth = 2;
        [Tooltip("다쳐 쓰러져 있거나 시간 안에 못 나갔을 때")]
        public int caughtMoney = -20;

        [Header("괴물")]
        [Tooltip("모두 막았을 때")]
        public int stopAllMoney = 20;
        [Tooltip("몇 명만 막았을 때")]
        public int stopSomeMoney = 10;
        [Tooltip("한 명도 못 막았을 때")]
        public int stopNoneMoney = -20;

        public int MoneyOf(HospitalRules rules, int seat)
        {
            if (seat != rules.MonsterSeat) return rules.HasEscaped(seat) ? escapeMoney : caughtMoney;
            int people = rules.People.Count - 1;
            return rules.Stopped == people ? stopAllMoney : rules.Stopped > 0 ? stopSomeMoney : stopNoneMoney;
        }

        public int HealthOf(HospitalRules rules, int seat) => seat != rules.MonsterSeat && rules.HasEscaped(seat) ? escapeHealth : 0;
    }
}
