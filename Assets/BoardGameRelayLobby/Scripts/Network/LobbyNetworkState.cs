using System;
using HaemulBibim.Board;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BoardGameRelayLobby
{
    /// <summary>
    /// Host-Client(Listen Server) 구조의 핵심 로비 상태 동기화 매니저입니다.
    ///
    /// [설계 원칙]
    /// 1. 호스트와 참가자 모두 동일한 RPC(RegisterPlayerNicknameRpc, ToggleReadyRpc)로 서버에 요청을 보냅니다.
    /// 2. 모든 상태 변경(Players, JoinCode, MaxPlayers)은 서버(if (IsServer))에서만 수행합니다.
    /// 3. 방 관리 기능(게임 시작, 최소 인원 설정)만 호스트 권한으로 제한됩니다.
    /// </summary>
    public class LobbyNetworkState : NetworkBehaviour
    {
        public static LobbyNetworkState Instance { get; private set; }

        public NetworkList<LobbyPlayerState> Players { get; private set; }

        public NetworkVariable<FixedString32Bytes> JoinCode = new NetworkVariable<FixedString32Bytes>(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<int> MaxPlayers = new NetworkVariable<int>(
            4,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<int> MinPlayersToStart = new NetworkVariable<int>(
            2,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public event Action OnLobbyStateChanged;

        private void Awake()
        {
            // NGO 2.x/3.x에서는 NetworkList를 반드시 Awake 또는 필드 초기화 시점에 생성해야 합니다.
            Players = new NetworkList<LobbyPlayerState>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            Instance = this;

            Players.OnListChanged += HandlePlayersListChanged;
            JoinCode.OnValueChanged += HandleJoinCodeChanged;
            MaxPlayers.OnValueChanged += HandleIntVarChanged;
            MinPlayersToStart.OnValueChanged += HandleIntVarChanged;

            if (IsServer)
            {
                JoinCode.Value = new FixedString32Bytes(SessionNotice.CurrentJoinCode ?? string.Empty);
                MaxPlayers.Value = Mathf.Clamp(SessionNotice.MaxPlayers, 2, 4);

                int defaultMin = RelaySessionManager.Instance != null
                    ? RelaySessionManager.Instance.defaultMinPlayersToStart
                    : 2;
                MinPlayersToStart.Value = Mathf.Clamp(defaultMin, 1, MaxPlayers.Value);
            }

            // 핵심 원칙: 호스트 본인도 참가자와 완전히 동일하게 Server RPC로 닉네임을 등록합니다.
            string myName = SessionNotice.GetOrCreateNickname();
            RegisterPlayerNicknameRpc(new FixedString32Bytes(myName), PlayerLook.LoadMine());

            NotifyStateChanged();
        }

        public override void OnNetworkDespawn()
        {
            if (Players != null)
                Players.OnListChanged -= HandlePlayersListChanged;

            JoinCode.OnValueChanged -= HandleJoinCodeChanged;
            MaxPlayers.OnValueChanged -= HandleIntVarChanged;
            MinPlayersToStart.OnValueChanged -= HandleIntVarChanged;

            if (Instance == this)
                Instance = null;

            base.OnNetworkDespawn();
        }

        private void HandlePlayersListChanged(NetworkListEvent<LobbyPlayerState> _)
        {
            NotifyStateChanged();
        }

        private void HandleJoinCodeChanged(FixedString32Bytes _, FixedString32Bytes __)
        {
            NotifyStateChanged();
        }

        private void HandleIntVarChanged(int _, int __)
        {
            NotifyStateChanged();
        }

        private void NotifyStateChanged()
        {
            OnLobbyStateChanged?.Invoke();
        }

        /// <summary>
        /// 호스트와 참가자 모두가 공통으로 호출하는 닉네임과 모습 등록 요청 RPC입니다.
        /// 몸 색으로 서로를 구분하므로, 먼저 온 사람이 쓰는 색이면 비어 있는 다른 색을 줍니다.
        /// </summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RegisterPlayerNicknameRpc(FixedString32Bytes nickname, PlayerLook look, RpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            string cleanName = SessionNotice.SanitizeNickname(nickname.ToString());
            if (string.IsNullOrWhiteSpace(cleanName))
                cleanName = $"Player_{senderId}";

            FixedString32Bytes finalName = new FixedString32Bytes(cleanName);
            bool isHostPlayer = senderId == NetworkManager.ServerClientId;
            look = PlayerLookCatalog.Instance.Validate(look);
            look.Body = FindFreeBody(look.Body, senderId);

            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ClientId == senderId)
                {
                    var existing = Players[i];
                    existing.PlayerName = finalName;
                    existing.IsHost = isHostPlayer;
                    existing.Look = look;
                    Players[i] = existing;
                    return;
                }
            }

            Players.Add(new LobbyPlayerState
            {
                ClientId = senderId,
                PlayerName = finalName,
                IsHost = isHostPlayer,
                IsReady = false,
                Look = look
            });
        }

        private byte FindFreeBody(byte wanted, ulong clientId)
        {
            if (!IsBodyTaken(wanted, clientId))
                return wanted;

            for (byte body = 0; body < PlayerLookCatalog.Instance.Bodies.Length; body++)
            {
                if (!IsBodyTaken(body, clientId))
                    return body;
            }

            return wanted;
        }

        private bool IsBodyTaken(byte body, ulong exceptClientId)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ClientId != exceptClientId && Players[i].Look.Body == body)
                    return true;
            }

            return false;
        }

        public bool TryGetLook(ulong clientId, out PlayerLook look)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ClientId == clientId)
                {
                    look = Players[i].Look;
                    return true;
                }
            }

            look = default;
            return false;
        }

        /// <summary>
        /// 호스트와 참가자 모두가 공통으로 호출하는 준비 완료/취소 토글 요청 RPC입니다.
        /// </summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ToggleReadyRpc(RpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].ClientId == senderId)
                {
                    var updated = Players[i];
                    updated.IsReady = !updated.IsReady;
                    Players[i] = updated;
                    return;
                }
            }
        }

        /// <summary>
        /// 방장 전용: 로컬 단독 테스트를 위해 최소 시작 인원을 1명 또는 2명으로 변경합니다.
        /// </summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SetMinPlayersForTestRpc(int minPlayers, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId)
                return;

            MinPlayersToStart.Value = Mathf.Clamp(minPlayers, 1, MaxPlayers.Value);
        }

        /// <summary>
        /// 이탈 정책(전원 메인 메뉴 복귀): 서버가 세션 종료를 확정했을 때
        /// Shutdown 직전에 남은 클라이언트들에게 종료 사유를 전파합니다.
        /// </summary>
        [Rpc(SendTo.Everyone)]
        public void NotifySessionAbortedRpc(FixedString128Bytes reason)
        {
            if (RelaySessionManager.Instance != null)
            {
                RelaySessionManager.Instance.HandleRemoteSessionAbort(reason.ToString());
            }
        }

        public bool CanStartGame(out string statusMessage)
        {
            if (Players == null || Players.Count == 0)
            {
                statusMessage = "참가자 정보를 동기화 중입니다...";
                return false;
            }

            if (Players.Count < MinPlayersToStart.Value)
            {
                statusMessage = $"최소 {MinPlayersToStart.Value}명 이상 입장해야 시작할 수 있습니다. (현재 {Players.Count}명)";
                return false;
            }

            int readyCount = 0;
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].IsReady)
                    readyCount++;
            }

            if (readyCount < Players.Count)
            {
                statusMessage = $"모든 플레이어가 준비 완료 상태여야 합니다. ({readyCount}/{Players.Count} 준비)";
                return false;
            }

            statusMessage = "모든 플레이어가 준비되었습니다! 게임을 시작할 수 있습니다.";
            return true;
        }

        /// <summary>
        /// 방장 전용 게임 시작 실행.
        /// </summary>
        public bool StartGameAsHost(out string failureReason)
        {
            if (!IsServer)
            {
                failureReason = "방장만 게임을 시작할 수 있습니다.";
                return false;
            }

            if (!CanStartGame(out failureReason))
                return false;

            SessionNotice.GameStarted = true;
            NetworkManager.Singleton.SceneManager.LoadScene(
                RelaySessionManager.GameSceneName,
                LoadSceneMode.Single);
            return true;
        }

        public bool TryGetLocalPlayer(out LobbyPlayerState localState)
        {
            if (Players != null && NetworkManager.Singleton != null)
            {
                ulong localId = NetworkManager.Singleton.LocalClientId;
                for (int i = 0; i < Players.Count; i++)
                {
                    if (Players[i].ClientId == localId)
                    {
                        localState = Players[i];
                        return true;
                    }
                }
            }

            localState = default;
            return false;
        }

        public string GetPlayerNameByClientId(ulong clientId)
        {
            if (Players != null)
            {
                for (int i = 0; i < Players.Count; i++)
                {
                    if (Players[i].ClientId == clientId)
                        return Players[i].PlayerName.ToString();
                }
            }
            return $"Player_{clientId}";
        }

        public bool RemovePlayerByClientId(ulong clientId)
        {
            if (!IsServer || Players == null)
                return false;

            for (int i = Players.Count - 1; i >= 0; i--)
            {
                if (Players[i].ClientId == clientId)
                {
                    Players.RemoveAt(i);
                    return true;
                }
            }

            return false;
        }
    }
}
