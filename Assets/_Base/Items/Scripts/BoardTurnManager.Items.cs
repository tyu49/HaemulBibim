using System;
using Unity.Netcode;

namespace HaemulBibim.Board
{
    /// <summary>턴 진행이 아이템 쪽에 묻는 것들. 서버에서만 부른다.</summary>
    public interface IBoardTurnItems
    {
        /// <summary>감옥에 갇혀 이번 차례를 쉬면 true. 남은 횟수도 하나 줄인다.</summary>
        bool TakeJailTurn(ulong clientId);
        /// <summary>주사위를 다시 굴릴 수 있는지</summary>
        bool CanReroll(ulong clientId);
        /// <summary>주사위 합을 받아 실제로 움직일 칸 수를 돌려준다.</summary>
        int AdjustSteps(ulong clientId, int steps);
    }

    /// <summary>아이템, 은행, 감옥이 턴 진행에 끼어드는 부분</summary>
    public sealed partial class BoardTurnManager
    {
        private const float RerollSeconds = 6f, JailedSeconds = 1.6f;

        public IBoardTurnItems Items { get; set; }

        /// <summary>갇혀 있으면 굴리지 않고 차례를 끝낸다.</summary>
        private bool SkipJailedTurn()
        {
            if (Items == null || !Items.TakeJailTurn(rules.Active.ClientId)) return false;
            rules.CancelExtraRoll();
            Enter(BoardTurnPhase.TurnEnd, JailedSeconds);
            return true;
        }

        /// <summary>주사위가 멈춘 뒤, 다시 굴릴 수 있는 사람에게 잠깐 고를 시간을 준다.</summary>
        private bool OfferReroll()
        {
            if (Items == null || !Items.CanReroll(rules.Active.ClientId)) return false;
            Enter(BoardTurnPhase.Reroll, RerollSeconds);
            return true;
        }

        private void ApplyItemSteps()
        {
            if (Items == null) return;
            int steps = Items.AdjustSteps(rules.Active.ClientId, rules.Remaining);
            if (steps == rules.Remaining) return;
            rules.SetRemaining(steps);
            Remaining.Value = steps;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void KeepRollRpc(RpcParams rpc = default)
        {
            if (Phase.Value == BoardTurnPhase.Reroll && IsActiveSender(rpc)) AfterRoll();
        }

        // ---------- 서버 전용 ----------

        public void Reroll()
        {
            if (IsServer && Phase.Value == BoardTurnPhase.Reroll) Roll();
        }

        /// <summary>이번 차례에 같은 눈으로 얻은 한 번 더 굴리기를 없앤다.</summary>
        public void CancelExtraRoll() => rules.CancelExtraRoll();

        /// <summary>주사위를 굴리기 전에 쓸 시간을 조금 더 준다.</summary>
        public void KeepRollTime(float seconds)
        {
            double until = NetworkManager.ServerTime.Time + seconds;
            if (Phase.Value == BoardTurnPhase.WaitForRoll && Deadline.Value < until) Deadline.Value = until;
        }

        /// <summary>굴리기 전이나 도착한 뒤에 차례를 멈춘다. resume을 부르면 멈춘 단계로 돌아간다.</summary>
        public bool TryPauseTurn(out Action resume)
        {
            resume = null;
            BoardTurnPhase paused = Phase.Value;
            if (!IsServer || paused != BoardTurnPhase.WaitForRoll && paused != BoardTurnPhase.TurnEnd) return false;
            ulong actor = rules.Active.ClientId;
            Enter(BoardTurnPhase.MiniGame, 0f);
            resume = () =>
            {
                if (IsSpawned && Phase.Value == BoardTurnPhase.MiniGame && rules.Active != null && rules.Active.ClientId == actor)
                    Enter(paused, paused == BoardTurnPhase.TurnEnd ? turnEndSeconds : rollLimitSeconds);
            };
            return true;
        }

        /// <summary>누구든 지금 맵의 다른 칸으로 바로 옮긴다. 그 칸의 이벤트는 일어나지 않는다.</summary>
        public void Relocate(ulong clientId, int tile)
        {
            if (!IsServer || (uint)tile >= (uint)maps[MapIndex.Value].Graph.Count) return;
            foreach (BoardMoveRules.Player player in rules.Players)
            {
                if (player.ClientId != clientId || player.Tile == tile) continue;
                player.Tile = tile;
                SyncTile(player);
                RelocatePlayerRpc(clientId, tile);
            }
        }
    }
}
