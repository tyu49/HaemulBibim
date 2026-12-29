using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

// Local adapter: share tyu's dictionary when available, otherwise keep one per player.
// Weak player keys expire with their scene objects.
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class KHGStats : IStatOwner
{
    static readonly ConditionalWeakTable<IPlayer, KHGStats> ByPlayer = new();
    public const int Initial = 5;
    public const int Maximum = 100;
    public Dictionary<StatType, int> Stats { get; }
    public string LastMessage { get; private set; }
    public bool HospitalPending { get; private set; }

    public static KHGStats For(IPlayer player) =>
        ByPlayer.GetValue(player, p => new KHGStats(p.MyStatHolder?.Stats));

    public KHGStats(Dictionary<StatType, int> source = null)
    {
        Stats = source ?? new Dictionary<StatType, int>();
        foreach (var type in new[] { StatType.Health, StatType.Strength, StatType.Intelligence })
            if (!Stats.ContainsKey(type)) Stats[type] = Initial;
    }

    public void IncreaseStat(StatType type, int value)
    {
        if (value > 0 && Stats[type] < Maximum)
            Stats[type] += Math.Min(Maximum - Stats[type], value);
    }

    public void DecreaseStat(StatType type, int value)
    {
        if (value <= 0) return;
        int before = Stats[type];
        Stats[type] = Math.Max(0, before - value);
        if (type == StatType.Health && before > 0 && Stats[type] == 0)
            HospitalPending = true;
    }

    public static bool IsStat(BoardEventSO card) => card && card.EventType &&
        (card.EventType.EventType == BoardEventType.StatUp ||
         card.EventType.EventType == BoardEventType.StatDown);

    public string Resolve(BoardEventSO card, int seed)
    {
        if (!IsStat(card)) return null;
        return Apply(card.Description, card.StatType, card.StatTarget, card.Amount,
            card.EventType.EventType == BoardEventType.StatUp, seed);
    }

    public string Apply(string description, StatType first, KHGStatTarget target,
                        int amount, bool gain, int seed)
    {
        if (target == KHGStatTarget.Random)
        {
            int roll = new Random(seed).Next(3);
            first = roll == 0 ? StatType.Health : roll == 1 ? StatType.Strength : StatType.Intelligence;
        }
        string result = Change(first, amount, gain);
        if (target == KHGStatTarget.WithHealth && first != StatType.Health)
            result += " · " + Change(StatType.Health, amount, gain);
        LastMessage = string.IsNullOrWhiteSpace(description) ? result : description + "   " + result;
        return LastMessage;
    }

    string Change(StatType type, int amount, bool gain)
    {
        IStatOwner owner = this;
        int before = owner.GetStat(type);
        if (gain) owner.IncreaseStat(type, amount);
        else owner.DecreaseStat(type, amount);
        int delta = owner.GetStat(type) - before;
        string label = type switch
        {
            StatType.Health => "건강",
            StatType.Strength => "근력",
            StatType.Intelligence => "지력",
            _ => type.ToString()
        };
        return label + (delta == 0 ? " 변화 없음" : delta > 0 ? " +" + delta : " " + delta);
    }
}

public enum KHGStatTarget { Single, WithHealth, Random }
