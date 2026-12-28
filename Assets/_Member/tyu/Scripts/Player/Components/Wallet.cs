using System;

namespace _Member.tyu.Scripts.Player.Wallet
{
    public class Wallet : IMoneyOwner
    {
        public int Money { get; set; }
        public event Action<int> OnMoneyChanged;
        public event Action OnUseAllMoney;
        public void IncreaseMoney(int amount)
        {
        }
        public void UseMoney(int amount)
        {
        }
    }
}