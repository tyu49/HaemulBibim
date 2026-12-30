using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Board
{
    // 특수 주사위. 차례마다 서버가 낮은 확률로 정하고, 나온 사람은 두 눈을 직접 골라 굴린다.
    public sealed partial class BoardTurnManager
    {
        [Header("특수 주사위")]
        [Tooltip("굴릴 차례마다 특수 주사위가 나올 확률(%)")]
        [SerializeField, Range(0f, 100f)] private float specialDicePercent = 8f;

        /// <summary>지금 차례인 사람이 두 눈을 고르는 중인지.</summary>
        public readonly NetworkVariable<bool> IsSpecialDice = new NetworkVariable<bool>();

        /// <summary>눈을 고르지 않고 시간이 지나면 보통 주사위처럼 굴러간다.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestSpecialRollRpc(int first, int second, RpcParams rpc = default)
        {
            if (Phase.Value != BoardTurnPhase.WaitForRoll || !IsSpecialDice.Value || !IsActiveSender(rpc)) return;
            if (first < 1 || first > BoardMoveRules.DiceFaces || second < 1 || second > BoardMoveRules.DiceFaces) return;
            rules.SetRoll(first, second);
            StartRoll(first, second, true);
        }

        /// <summary>서버 전용. 황금 주사위 아이템이 이번 굴림을 특수 주사위로 바꾼다.</summary>
        public void GrantSpecialDice()
        {
            if (IsServer && Phase.Value == BoardTurnPhase.WaitForRoll) IsSpecialDice.Value = true;
        }

        private void WaitForRoll()
        {
            IsSpecialDice.Value = Random.Range(0f, 100f) < specialDicePercent;
            Enter(BoardTurnPhase.WaitForRoll, rollLimitSeconds);
        }
    }
}
