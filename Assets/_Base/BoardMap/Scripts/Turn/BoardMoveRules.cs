using System;
using System.Collections.Generic;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 갈림길이 있는 보드의 이동 규칙. Unity와 네트워크를 모르는 순수 C#이며 서버에서만 사용한다.
    /// 이벤트와 재화는 아직 없다.
    /// </summary>
    public sealed class BoardMoveRules
    {
        public const int DiceFaces = 6;

        public sealed class Player
        {
            public ulong ClientId;
            public int Tile;
        }

        private int[][] next;
        private int startTile;
        private readonly List<Player> players = new List<Player>();
        private readonly Random random;

        public IReadOnlyList<Player> Players => players;
        public int TurnIndex { get; private set; }
        public int Round { get; private set; } = 1;
        public int Remaining { get; private set; }
        public bool StoppedAtStart { get; private set; }

        /// <summary>같은 눈이 나와서 이동을 마친 뒤 한 번 더 굴릴 수 있는 상태. 연속으로 나와도 계속 이어진다.</summary>
        public bool ExtraRoll { get; private set; }
        public Player Active => TurnIndex < players.Count ? players[TurnIndex] : null;

        /// <summary>남은 칸이 있는데 길이 갈라지는 칸에 서 있는 상태.</summary>
        public bool NeedsChoice => Active != null && Remaining > 0 && next[Active.Tile].Length > 1;

        public BoardMoveRules(int[][] next, int startTile, int seed)
        {
            this.next = next;
            this.startTile = startTile;
            random = new Random(seed);
        }

        public void Begin(IEnumerable<ulong> clientIds)
        {
            StoppedAtStart = false;
            players.Clear();
            foreach (ulong id in clientIds)
                players.Add(new Player { ClientId = id, Tile = startTile });

            TurnIndex = 0;
            Round = 1;
            Remaining = 0;
            ExtraRoll = false;
        }

        /// <summary>다음 맵으로 바꾼다. 차례와 라운드는 그대로 두고 모두 새 시작 칸에 세운다.</summary>
        public void ChangeBoard(int[][] newNext, int newStartTile)
        {
            StoppedAtStart = false;
            next = newNext;
            startTile = newStartTile;
            Remaining = 0;
            foreach (Player player in players) player.Tile = startTile;
        }

        public void Roll(out int first, out int second)
        {
            StoppedAtStart = false;
            first = random.Next(1, DiceFaces + 1);
            second = random.Next(1, DiceFaces + 1);
            Remaining = first + second;
            ExtraRoll = first == second;
        }

        /// <summary>Apply once after the final dice result is accepted, before choosing a branch or advancing.</summary>
        public void HalveRemaining()
        {
            if (Remaining > 0) Remaining = Math.Max(1, Remaining / 2);
        }

        public bool IsValidOption(int option)
        {
            return NeedsChoice && option >= 0 && option < next[Active.Tile].Length;
        }

        public int RandomOption() => random.Next(next[Active.Tile].Length);

        /// <summary>남은 칸을 다 쓰거나 갈림길에 멈출 때까지 전진하고, 밟은 칸을 순서대로 돌려준다.</summary>
        public int[] Advance(int option = 0, bool stopAtStart = false)
        {
            StoppedAtStart = false;
            var path = new List<int>();
            if (NeedsChoice && !IsValidOption(option)) return path.ToArray();

            while (Remaining > 0)
            {
                int[] exits = next[Active.Tile];
                Active.Tile = exits.Length > 1 ? exits[option] : exits[0];
                Remaining--;
                path.Add(Active.Tile);

                if (stopAtStart && Active.Tile == startTile)
                {
                    StoppedAtStart = true;
                    break;
                }
                if (NeedsChoice) break;
            }

            return path.ToArray();
        }

        /// <summary>다음 차례로 넘긴다. 같은 눈이 나왔으면 같은 사람이 그대로 이어간다.</summary>
        public void ForfeitRoll()
        {
            StoppedAtStart = false;
            Remaining = 0;
            ExtraRoll = false;
        }
        public void NextTurn()
        {
            Remaining = 0;
            if (ExtraRoll)
            {
                ExtraRoll = false;
                return;
            }

            TurnIndex++;
            WrapTurn();
        }

        /// <summary>나간 플레이어를 뺀다. 자기 차례였으면 true이고, 다음 사람이 그 자리를 이어받는다.</summary>
        public bool Remove(ulong clientId)
        {
            int index = players.FindIndex(p => p.ClientId == clientId);
            if (index < 0) return false;

            bool wasActive = index == TurnIndex;
            players.RemoveAt(index);
            if (index < TurnIndex) TurnIndex--;

            if (wasActive)
            {
                Remaining = 0;
                ExtraRoll = false;
                WrapTurn();
            }

            return wasActive;
        }

        private void WrapTurn()
        {
            if (TurnIndex < players.Count) return;

            TurnIndex = 0;
            Round++;
        }
    }
}
