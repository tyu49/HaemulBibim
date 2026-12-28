using System.Collections.Generic;
using UnityEngine;

public interface IStatOwner
{
    Dictionary<StatType, int> Stats { get; }
    void IncreaseStat(StatType type, int value)
    {
        Stats[type] += value;
    }
    void DecreaseStat(StatType type, int value)
    {
        Stats[type] = Mathf.Min(0, Stats[type] - value);
    }
    int GetStat(StatType type) => Stats[type];
}