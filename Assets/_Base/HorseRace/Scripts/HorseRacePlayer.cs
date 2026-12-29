using System.Collections.Generic;
using HaemulBibim.Board;

namespace HorseRace
{
    /// <summary>경마장에 앉는 한 사람. 게임과 연결할 때 HorseRaceGame.BeginBetting에 넘긴다.</summary>
    public sealed class HorseRacePlayer
    {
        public string Name;
        public PlayerLook Look;
        /// <summary>이 컴퓨터에서 답을 입력하는 사람</summary>
        public bool IsLocal;

        public HorseRaceBet Bet { get; internal set; }
        /// <summary>결과로 받거나 잃은 돈. 1이 1만이다. 0이면 표시하지 않는다.</summary>
        public int Reward { get; internal set; }
    }

    /// <summary>경주가 끝난 뒤 알려 주는 결과. 우승자가 없으면 Winner는 None이고 아무도 맞히지 못한다.</summary>
    public sealed class HorseRaceResult
    {
        public HorseRaceBet Winner { get; }
        public IReadOnlyList<HorseRacePlayer> Players { get; }

        public HorseRaceResult(HorseRaceBet winner, IReadOnlyList<HorseRacePlayer> players)
        {
            Winner = winner;
            Players = players;
        }

        public bool IsCorrect(HorseRacePlayer player) => Winner != HorseRaceBet.None && player.Bet == Winner;
    }
}
