using System;

internal class KHGLifeState
{
    public int CompletedLaps, Progress, Promotions, BonusPercent;
    public bool Married, Inherited, Rehire, Graduated;
    public int SalaryAdjustment;
    public int RewardFactor { get; private set; } = 1;
    int pendingTurns, multiplier = 1;

    public void ActivatePrime(int turns, int factor)
    {
        pendingTurns = turns;
        multiplier = factor;
    }

    public void BeginTurn()
    {
        RewardFactor = pendingTurns > 0 ? multiplier : 1;
        if (pendingTurns > 0) pendingTurns--;
    }

    public int Reward(int value) => value > 0 ? value * RewardFactor : value;

    public int RegularPay(int salary)
    {
        int pay = Math.Max(0, salary + SalaryAdjustment);
        SalaryAdjustment = 0;
        return pay;
    }

    public int Salary(int basePay) => basePay * (100 + BonusPercent) / 100;

    public bool Promote(int percent, int limit)
    {
        if (Promotions >= limit) return false;
        Promotions++;
        BonusPercent += percent;
        return true;
    }
}
