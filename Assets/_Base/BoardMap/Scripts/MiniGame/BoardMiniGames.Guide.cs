using System.Collections;
using System.Collections.Generic;
using HaemulBibim.Tutorial;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Board
{
    // 한 판에서 처음 하는 미니게임이면 들어가기 전에 안내 창을 띄운다.
    // 모두 준비하거나 시간이 다 되면 서버가 닫고 그다음에 씬을 열므로, 사람마다 시작 시점이 어긋나지 않는다.
    public sealed partial class BoardMiniGames
    {
        private const float GuideSeconds = 20f;

        private static BoardMiniGames active;
        private readonly HashSet<string> guided = new();
        private readonly HashSet<ulong> guideReady = new();
        private int guideTicket;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetGuide() => active = null;

        /// <summary>서버에서만 부른다. 이번 판에 이미 보여 준 안내면 바로 끝난다.</summary>
        public static IEnumerator GuideOnce(string key)
        {
            if (active != null && active.IsSpawned && active.IsServer) yield return active.Guide(key);
        }

        private IEnumerator Guide(string key)
        {
            if (!MiniGameGuide.Has(key) || !guided.Add(key)) yield break;
            guideReady.Clear();
            ShowGuideRpc(key, ++guideTicket);
            double limit = Time.realtimeSinceStartupAsDouble + GuideSeconds;
            int shown = -1;
            while (IsSpawned && Time.realtimeSinceStartupAsDouble < limit)
            {
                int ready = 0, total = 0;
                foreach (BoardTurnPlayer player in board.Players)
                {
                    total++;
                    if (guideReady.Contains(player.ClientId)) ready++;
                }
                if (ready >= total) break;
                if (shown != ready * 10 + total)
                {
                    shown = ready * 10 + total;
                    GuideCountRpc(ready, total);
                }
                yield return null;
            }
            if (IsSpawned) HideGuideRpc();
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ShowGuideRpc(string key, int ticket) => MiniGameGuide.Show(key, GuideSeconds, () => GuideReadyRpc(ticket));

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void GuideReadyRpc(int ticket, RpcParams rpc = default)
        {
            if (ticket == guideTicket) guideReady.Add(rpc.Receive.SenderClientId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void GuideCountRpc(int ready, int total) => MiniGameGuide.SetCount(ready, total);

        [Rpc(SendTo.ClientsAndHost)]
        private void HideGuideRpc() => MiniGameGuide.Hide();
    }
}
