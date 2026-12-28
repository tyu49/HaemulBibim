using System;

public interface IMoneyOwner
{
    int Money { get; set; }
    event Action<int> OnMoneyChanged;
    event Action OnUseAllMoney;
    void IncreaseMoney(int amount);
    void UseMoney(int amount);
}