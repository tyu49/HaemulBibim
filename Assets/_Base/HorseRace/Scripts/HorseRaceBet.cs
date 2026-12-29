using System;
using System.Collections.Generic;

namespace HorseRace
{
    /// <summary>베팅할 수 있는 우승 후보. None은 아직 안 적었거나 우승자가 없는 경우다.</summary>
    public enum HorseRaceBet : byte
    {
        None,
        Horse1,
        Horse2,
        Horse3,
        // 아래 넷은 화면에 알려 주지 않는 숨은 후보다.
        Bukang,
        Bus,
        Plane,
        Sans
    }

    public static class HorseRaceBets
    {
        private static readonly Dictionary<string, HorseRaceBet> Answers = new(StringComparer.OrdinalIgnoreCase)
        {
            ["1번마"] = HorseRaceBet.Horse1, ["1번"] = HorseRaceBet.Horse1, ["1"] = HorseRaceBet.Horse1,
            ["2번마"] = HorseRaceBet.Horse2, ["2번"] = HorseRaceBet.Horse2, ["2"] = HorseRaceBet.Horse2,
            ["3번마"] = HorseRaceBet.Horse3, ["3번"] = HorseRaceBet.Horse3, ["3"] = HorseRaceBet.Horse3,
            ["부캉이"] = HorseRaceBet.Bukang, ["부캉"] = HorseRaceBet.Bukang,
            ["버스"] = HorseRaceBet.Bus,
            ["비행기"] = HorseRaceBet.Plane,
            ["샌즈"] = HorseRaceBet.Sans, ["sans"] = HorseRaceBet.Sans
        };

        /// <summary>띄어쓰기는 무시한다. 후보에 없으면 false</summary>
        public static bool TryParse(string answer, out HorseRaceBet bet)
        {
            bet = HorseRaceBet.None;
            return answer != null && Answers.TryGetValue(string.Concat(answer.Split()), out bet);
        }

        public static string GetLabel(HorseRaceBet bet) => bet switch
        {
            HorseRaceBet.Horse1 => "1번마",
            HorseRaceBet.Horse2 => "2번마",
            HorseRaceBet.Horse3 => "3번마",
            HorseRaceBet.Bukang => "부캉이",
            HorseRaceBet.Bus => "버스",
            HorseRaceBet.Plane => "비행기",
            HorseRaceBet.Sans => "샌즈",
            _ => "없음"
        };
    }
}
