using Unity.Netcode;
using UnityEngine;

namespace BoardGameRelayLobby
{
    /// <summary>
    /// NetworkManager의 Player Prefab에 부착되는 플레이어 네트워크 오브젝트입니다.
    /// 호스트와 참가자 모두 동일한 플레이어 컴포넌트를 사용하며,
    /// 추후 보드게임의 개인 손패(타겟 RPC)나 플레이어 입력 확장의 기준점이 됩니다.
    /// </summary>
    public class BoardGamePlayerController : NetworkBehaviour
    {
        public static BoardGamePlayerController LocalInstance { get; private set; }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsOwner)
            {
                LocalInstance = this;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner && LocalInstance == this)
            {
                LocalInstance = null;
            }
            base.OnNetworkDespawn();
        }
    }
}
