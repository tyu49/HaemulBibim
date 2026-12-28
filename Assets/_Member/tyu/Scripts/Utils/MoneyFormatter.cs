public static class MoneyFormatter
{
    private const long Jo = 1_000_000_000_000L;
    private const long Eok = 100_000_000L;
    private const long Man = 10_000L;

    public static string Format(long amount, bool includeWonSuffix = true)
    {
        string suffix = includeWonSuffix ? "원" : string.Empty;

        if (amount == 0)
            return "0" + suffix;

        bool isNegative = amount < 0;
        long abs = isNegative ? -amount : amount;
        string sign = isNegative ? "-" : string.Empty;

        if (abs >= Jo)
            return sign + FormatWithUnit(abs, Jo, "조") + suffix;

        if (abs >= Eok)
            return sign + FormatWithUnit(abs, Eok, "억") + suffix;

        if (abs >= Man)
            return sign + FormatWithUnit(abs, Man, "만") + suffix;

        return sign + abs + suffix;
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
