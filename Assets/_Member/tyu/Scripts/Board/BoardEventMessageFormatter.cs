using System.Text.RegularExpressions;

namespace HaemulBibim.Tyu.Board
{
    public static class BoardEventMessageFormatter
    {
        public const string PositiveHex = "#2E9E4F";
        public const string NegativeHex = "#D8423A";

        private static readonly Regex MoneyPattern = new(
            @"(?:[\d,]+\s*억\s*)?[\d,]+\s*만?\s*원",
            RegexOptions.Compiled);

        private static readonly Regex StatPattern = new(
            @"(건강|근력|지력)\s*([+-]\d+)",
            RegexOptions.Compiled);

        public static string Format(string message, int moneyDelta)
        {
            if (string.IsNullOrEmpty(message))
                return string.Empty;

            if (message.Contains("<color="))
                return message;

            string result = message;
            if (moneyDelta != 0)
            {
                string hex = moneyDelta > 0 ? PositiveHex : NegativeHex;
                result = MoneyPattern.Replace(result, match => $"<color={hex}>{match.Value}</color>");
            }

            result = StatPattern.Replace(result, match =>
            {
                string deltaText = match.Groups[2].Value;
                string hex = deltaText.StartsWith("+") ? PositiveHex : NegativeHex;
                return $"{match.Groups[1].Value} <color={hex}>{deltaText}</color>";
            });

            return result;
        }
    }
}
