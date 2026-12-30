using System;
using System.Collections.Generic;
using Unity.Netcode;

namespace HaemulBibim.Board
{
    // 말풍선. 정해진 문구의 번호만 주고받고, 누가 말했는지는 서버가 확인한다. 턴 진행에는 관여하지 않는다.
    public sealed partial class BoardTurnManager
    {
        /// <summary>순서가 네트워크 번호다. 새 문구는 맨 뒤에 넣는다.</summary>
        public static readonly string[] SpeechLines =
        {
            "행운을 빌어요!", "잘했어요!", "와우!", "고마워요!", "멋진 한 판이군요!", "이런!"
        };

        private const double SpeechInterval = 1.2;
        private readonly Dictionary<ulong, double> nextSpeech = new Dictionary<ulong, double>();

        /// <summary>말한 사람의 자리, 문구 번호</summary>
        public event Action<int, int> SpeechSaid;

        public bool CanSpeak => IsSpawned && !IsLoading.Value &&
            Phase.Value != BoardTurnPhase.Waiting && Phase.Value != BoardTurnPhase.MapChange;

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SpeakRpc(byte line, RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            int slot = SlotOf(sender);
            double now = NetworkManager.ServerTime.Time;
            if (line >= SpeechLines.Length || slot < 0 || !CanSpeak) return;
            if (nextSpeech.TryGetValue(sender, out double allowed) && now < allowed) return;
            nextSpeech[sender] = now + SpeechInterval;
            PlaySpeechRpc((byte)slot, line);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlaySpeechRpc(byte slot, byte line) => SpeechSaid?.Invoke(slot, line);
    }
}
