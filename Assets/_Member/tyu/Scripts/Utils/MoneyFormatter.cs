public static class MoneyFormatter
{
    private const long Jo = 100_000_000L; // 1 = 1만 기준 1조
    private const long Eok = 10_000L;     // 1 = 1만 기준 1억

    public static string Format(long amount)
    {
        if (amount == 0)
            return "0";

        bool isNegative = amount < 0;
        long abs = isNegative ? -amount : amount;
        string sign = isNegative ? "-" : string.Empty;

        if (abs >= Jo)
            return sign + FormatWithUnit(abs, Jo, "조");

        if (abs >= Eok)
            return sign + FormatWithUnit(abs, Eok, "억");

        return sign + abs + "만";
    }

    private static string FormatWithUnit(long abs, long unit, string unitLabel)
    {
        long whole = abs / unit;
        long fraction = (abs % unit) * 100L / unit; // 소수 둘째 자리 아래 버림

        if (fraction == 0)
            return whole + unitLabel;

        string fractionText = fraction.ToString("D2").TrimEnd('0');
        return $"{whole}.{fractionText}{unitLabel}";
    }
}
