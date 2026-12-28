using System.Collections.Generic;

public class StatHolder : IStatOwner
{
    public Dictionary<StatType, int> Stats { get; }
}