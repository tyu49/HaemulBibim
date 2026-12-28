using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace BoardGameRelayLobby
{
    /// <summary>
    /// GameScene에서 서버 권한(Server-Authoritative) 턴제 보드게임 패턴을 즉시 검증할 수 있는 샘플 컨트롤러입니다.
    /// - 호스트와 참가자 모두 동일한 RequestRollDiceRpc(SendTo.Server)로 주사위 굴림을 요청합니다.
    /// - 서버만 현재 턴 소유자 검증 및 난수 생성을 수행합니다.
    /// </summary>
    public class BoardGameSampleController : NetworkBehaviour
    {
        public static BoardGameSampleController Instance { get; private set; }

        public NetworkVariable<int> CurrentTurnIndex = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<int> LastDiceValue = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<FixedString128Bytes> LastActionLog = new NetworkVariable<FixedString128Bytes>(
            new FixedString128Bytes("게임이 시작되었습니다! 첫 번째 플레이어부터 주사위를 굴려 보세요."),
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public event Action OnGameStateChanged;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            Instance = this;

            CurrentTurnIndex.OnValueChanged += HandleIntChanged;
            LastDiceValue.OnValueChanged += HandleIntChanged;
            LastActionLog.OnValueChanged += HandleLogChanged;

            if (IsServer)
            {
                CurrentTurnIndex.Value = 0;
                LastDiceValue.Value = 0;
                LastActionLog.Value = new FixedString128Bytes("게임이 시작되었습니다! 현재 턴 플레이어가 주사위를 굴릴 수 있습니다.");
            }

            OnGameStateChanged?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            CurrentTurnIndex.OnValueChanged -= HandleIntChanged;
            LastDiceValue.OnValueChanged -= HandleIntChanged;
            LastActionLog.OnValueChanged -= HandleLogChanged;

            if (Instance == this)
                Instance = null;

            base.OnNetworkDespawn();
        }

        private void HandleIntChanged(int _, int __) => OnGameStateChanged?.Invoke();
        private void HandleLogChanged(FixedString128Bytes _, FixedString128Bytes __) => OnGameStateChanged?.Invoke();

        public bool IsLocalPlayersTurn()
        {
            if (LobbyNetworkState.Instance == null || NetworkManager.Singleton == null)
                return false;

            var players = LobbyNetworkState.Instance.Players;
            if (players == null || players.Count == 0)
                return false;

            int idx = CurrentTurnIndex.Value % players.Count;
            return players[idx].ClientId == NetworkManager.Singleton.LocalClientId;
        }

        public string GetCurrentTurnPlayerName()
        {
            if (LobbyNetworkState.Instance == null)
                return "-";

            var players = LobbyNetworkState.Instance.Players;
            if (players == null || players.Count == 0)
                return "-";

            int idx = CurrentTurnIndex.Value % players.Count;
            return players[idx].PlayerName.ToString();
        }

        /// <summary>
        /// 호스트와 참가자가 완전히 동일하게 호출하는 서버 권한 주사위 굴림 요청 RPC입니다.
        /// </summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestRollDiceRpc(RpcParams rpcParams = default)
        {
            if (LobbyNetworkState.Instance == null)
                return;

            var players = LobbyNetworkState.Instance.Players;
            if (players == null || players.Count == 0)
                return;

            int idx = CurrentTurnIndex.Value % players.Count;
            ulong senderId = rpcParams.Receive.SenderClientId;

            // 서버에서 실제 턴 소유자 검증
            if (players[idx].ClientId != senderId)
            {
                Debug.LogWarning($"[BoardGameSampleController] 턴이 아닌 플레이어({senderId})의 주사위 요청을 차단했습니다.");
                return;
            }

            // 랜덤 연산은 반드시 서버 단독으로 수행
            int rolled = UnityEngine.Random.Range(1, 7);
            string actorName = players[idx].PlayerName.ToString();

            LastDiceValue.Value = rolled;
            CurrentTurnIndex.Value = (idx + 1) % players.Count;
            string nextName = players[CurrentTurnIndex.Value].PlayerName.ToString();
            LastActionLog.Value = new FixedString128Bytes($"{actorName} 님이 주사위 [{rolled}]을(를) 굴렸습니다! 다음 턴: {nextName}");
        }
    }
}
