using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using HaemulBibim.Board;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BoardGameRelayLobby
{
    /// <summary>
    /// Unity 6.7.1 LTS + Multiplayer Services(com.unity.services.multiplayer) + NGO 3.x 기반
    /// Unity Relay 6자리 Join Code 연결 및 이탈 시 전원 메인 메뉴 복귀 정책을 총괄하는 매니저입니다.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    [RequireComponent(typeof(UnityTransport))]
    public class RelaySessionManager : MonoBehaviour
    {
        public const string MainMenuSceneName = "MainMenu";
        public const string LobbySceneName = "Lobby";
        public const string GameSceneName = "Test_BoardMap";

        public static RelaySessionManager Instance { get; private set; }

        [Header("Network Prefabs (1클릭 셋업 툴에서 자동 연결)")]
        public GameObject lobbyNetworkStatePrefab;
        public GameObject boardGameSampleControllerPrefab;

        [Header("Relay & Lobby Settings")]
        [Tooltip("WebGL 빌드에서는 자동으로 wss + WebSockets가 활성화됩니다. 에디터에서 WSS를 강제 테스트할 때만 체크하세요.")]
        public bool forceWebSockets = false;

        [Tooltip("로비에서 게임 시작에 필요한 기본 최소 인원 (기본 2명)")]
        [Range(2, 4)]
        public int defaultMinPlayersToStart = 2;

        public bool IsSignedIn =>
            UnityServices.State == ServicesInitializationState.Initialized
            && AuthenticationService.Instance != null
            && AuthenticationService.Instance.IsSignedIn;

        public string SignedInPlayerId => IsSignedIn ? AuthenticationService.Instance.PlayerId : string.Empty;

        public event Action<bool, string> OnAuthStateChanged;

        private NetworkManager _networkManager;
        private UnityTransport _unityTransport;
        private readonly HashSet<ulong> _approvedClients = new HashSet<ulong>();
        private TaskCompletionSource<(bool ok, string message)> _pendingClientConnectTcs;
        private bool _isAbortingOrReturning;
        private bool _callbacksBound;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _networkManager = GetComponent<NetworkManager>();
            _unityTransport = GetComponent<UnityTransport>();
        }

        private void OnDestroy()
        {
            UnbindNetworkCallbacks();
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// Step 1: Unity Gaming Services 초기화 및 익명 로그인.
        /// 에디터 MPPM(Multiplayer Play Mode) 테스트 시 프로세스별 고유 프로파일을 부여해 계정 충돌을 방지합니다.
        /// </summary>
        public async Task<(bool success, string message)> EnsureInitializedAndSignedInAsync()
        {
            try
            {
                if (string.IsNullOrEmpty(Application.cloudProjectId))
                {
                    string warn = "Unity Cloud 프로젝트가 연결되지 않았습니다. Edit > Project Settings > Services에서 프로젝트를 연결하고 Relay / Authentication을 활성화하세요.";
                    OnAuthStateChanged?.Invoke(false, warn);
                    return (false, warn);
                }

                if (UnityServices.State == ServicesInitializationState.Uninitialized)
                {
                    var options = new InitializationOptions();
#if UNITY_EDITOR
                    string profile = $"vp_{System.Diagnostics.Process.GetCurrentProcess().Id % 100000}";
                    options.SetProfile(profile);
#endif
                    await UnityServices.InitializeAsync(options);
                }
                else if (UnityServices.State == ServicesInitializationState.Initializing)
                {
                    while (UnityServices.State == ServicesInitializationState.Initializing)
                        await Task.Yield();
                }

                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }

                string okMsg = $"UGS 연결 완료 (ID: {ShortId(AuthenticationService.Instance.PlayerId)})";
                OnAuthStateChanged?.Invoke(true, okMsg);
                return (true, okMsg);
            }
            catch (Exception ex)
            {
                string errMsg = $"UGS 인증 실패: {ex.Message}";
                Debug.LogError($"[RelaySessionManager] {errMsg}\n{ex}");
                OnAuthStateChanged?.Invoke(false, errMsg);
                return (false, errMsg);
            }
        }

        /// <summary>
        /// Step 2: 방 만들기 (Host 서버 구동 + 6자리 Join Code 발급 + Lobby 씬 전환).
        /// </summary>
        public async Task<(bool success, string message)> CreateRelayRoomAsync(int maxPlayers, string nickname)
        {
            var auth = await EnsureInitializedAndSignedInAsync();
            if (!auth.success)
                return auth;

            if (_networkManager.IsListening)
                return (false, "이미 네트워크 세션이 실행 중입니다.");

            try
            {
                _isAbortingOrReturning = false;
                _approvedClients.Clear();

                int clampedMaxPlayers = Mathf.Clamp(maxPlayers, 2, 4);
                int maxConnections = clampedMaxPlayers - 1; // 방장을 제외한 최대 참가자 수

                SessionNotice.SetNickname(nickname);
                SessionNotice.MaxPlayers = clampedMaxPlayers;
                SessionNotice.PendingAbortReason = string.Empty;
                SessionNotice.GameStarted = false;

                Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxConnections);
                string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

                string connectionType = ConfigureTransportProtocol(_unityTransport);
                _unityTransport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, connectionType));

                SessionNotice.CurrentJoinCode = joinCode;

                _networkManager.NetworkConfig.EnableSceneManagement = true;
                _networkManager.NetworkConfig.ConnectionApproval = true;
                _networkManager.ConnectionApprovalCallback = HandleConnectionApproval;

                BindNetworkCallbacks();

                if (!_networkManager.StartHost())
                {
                    UnbindNetworkCallbacks();
                    SessionNotice.ResetSessionFlags();
                    return (false, "Host 서버 시작에 실패했습니다. NetworkManager 및 Transport 설정을 확인하세요.");
                }

                SessionNotice.IsSessionActive = true;

                // 로비 상태 관리용 NetworkObject를 씬 유지(destroyWithScene: false)로 스폰하여 Lobby -> GameScene까지 유지
                if (lobbyNetworkStatePrefab != null)
                {
                    GameObject stateObj = Instantiate(lobbyNetworkStatePrefab);
                    NetworkObject netObj = stateObj.GetComponent<NetworkObject>();
                    netObj.Spawn(destroyWithScene: false);
                }
                else
                {
                    Debug.LogWarning("[RelaySessionManager] lobbyNetworkStatePrefab이 할당되지 않았습니다. Tools > BoardGame Lobby > Setup Window에서 초기 세팅을 실행하세요.");
                }

                _networkManager.SceneManager.LoadScene(LobbySceneName, LoadSceneMode.Single);
                return (true, $"방 생성 완료! 참여 코드: {joinCode}");
            }
            catch (Exception ex)
            {
                UnbindNetworkCallbacks();
                SessionNotice.ResetSessionFlags();
                Debug.LogError($"[RelaySessionManager] 방 생성 실패: {ex}");
                return (false, $"방 생성 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// Step 3: 방 참가하기 (6자리 Join Code 입력 -> Relay JoinAllocation -> StartClient).
        /// </summary>
        public async Task<(bool success, string message)> JoinRelayRoomAsync(string rawJoinCode, string nickname)
        {
            string joinCode = (rawJoinCode ?? string.Empty).Trim().ToUpperInvariant();
            if (joinCode.Length != 6)
                return (false, "6자리 참여 코드를 정확히 입력해 주세요.");

            var auth = await EnsureInitializedAndSignedInAsync();
            if (!auth.success)
                return auth;

            if (_networkManager.IsListening)
                return (false, "이미 네트워크 세션이 실행 중입니다.");

            try
            {
                _isAbortingOrReturning = false;
                SessionNotice.SetNickname(nickname);
                SessionNotice.CurrentJoinCode = joinCode;
                SessionNotice.PendingAbortReason = string.Empty;
                SessionNotice.GameStarted = false;

                JoinAllocation joinAllocation = await RelayService.Instance.JoinAllocationAsync(joinCode);

                string connectionType = ConfigureTransportProtocol(_unityTransport);
                _unityTransport.SetRelayServerData(AllocationUtils.ToRelayServerData(joinAllocation, connectionType));

                _networkManager.NetworkConfig.EnableSceneManagement = true;
                _pendingClientConnectTcs = new TaskCompletionSource<(bool ok, string message)>();

                BindNetworkCallbacks();

                if (!_networkManager.StartClient())
                {
                    _pendingClientConnectTcs = null;
                    UnbindNetworkCallbacks();
                    SessionNotice.ResetSessionFlags();
                    return (false, "Client 연결 시작에 실패했습니다.");
                }

                Task<(bool ok, string message)> connectTask = _pendingClientConnectTcs.Task;
                Task timeoutTask = Task.Delay(15000);
                Task completed = await Task.WhenAny(connectTask, timeoutTask);

                if (completed == timeoutTask)
                {
                    _pendingClientConnectTcs = null;
                    UnbindNetworkCallbacks();
                    if (_networkManager.IsListening)
                        _networkManager.Shutdown();
                    SessionNotice.ResetSessionFlags();
                    return (false, "방 연결 시간이 초과되었습니다. 코드를 확인하고 다시 시도해 주세요.");
                }

                var result = await connectTask;
                _pendingClientConnectTcs = null;

                if (!result.ok)
                {
                    UnbindNetworkCallbacks();
                    if (_networkManager.IsListening)
                        _networkManager.Shutdown();
                    SessionNotice.ResetSessionFlags();
                    return (false, result.message);
                }

                SessionNotice.IsSessionActive = true;
                return (true, "방에 참가했습니다!");
            }
            catch (RelayServiceException rEx)
            {
                _pendingClientConnectTcs = null;
                UnbindNetworkCallbacks();
                SessionNotice.ResetSessionFlags();
                Debug.LogWarning($"[RelaySessionManager] Relay 참가 오류: {rEx.Message}");
                return (false, "유효하지 않거나 만료된 6자리 코드입니다.");
            }
            catch (Exception ex)
            {
                _pendingClientConnectTcs = null;
                UnbindNetworkCallbacks();
                SessionNotice.ResetSessionFlags();
                Debug.LogError($"[RelaySessionManager] 방 참가 실패: {ex}");
                return (false, $"방 참가 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// 사용자가 UI의 '방 나가기' 또는 '게임 중단' 버튼을 눌렀을 때 호출됩니다.
        /// </summary>
        public void LeaveRoomLocally(string reason)
        {
            if (_isAbortingOrReturning)
                return;

            if (_networkManager != null && _networkManager.IsServer)
            {
                AbortSessionAsHost(string.IsNullOrEmpty(reason) ? "방장이 방을 종료했습니다." : reason);
            }
            else
            {
                // 클라이언트가 Shutdown()을 호출하면 서버의 OnClientDisconnectCallback이 발동하여
                // 방장과 남은 모든 참가자도 자동으로 메인 메뉴로 복귀합니다.
                ReturnToMainMenuLocal(string.IsNullOrEmpty(reason) ? "방에서 나갔습니다." : reason);
            }
        }

        /// <summary>
        /// Step 4 (서버 측 이탈 처리): 참가자 이탈 또는 방장 종료 시
        /// 남은 클라이언트들에게 종료 알림 RPC를 전송한 뒤 Shutdown 및 메인 메뉴 복귀를 수행합니다.
        /// </summary>
        public void AbortSessionAsHost(string reason)
        {
            if (_isAbortingOrReturning)
                return;

            _isAbortingOrReturning = true;

            if (LobbyNetworkState.Instance != null && LobbyNetworkState.Instance.IsSpawned)
            {
                LobbyNetworkState.Instance.NotifySessionAbortedRpc(new FixedString128Bytes(reason));
            }

            StartCoroutine(HostDelayedShutdownAndReturnRoutine(reason));
        }

        /// <summary>
        /// Step 4 (클라이언트 측 알림 수신): 서버로부터 세션 종료 RPC를 받았을 때 즉시 메인 메뉴로 복귀합니다.
        /// </summary>
        public void HandleRemoteSessionAbort(string reason)
        {
            if (_networkManager != null && _networkManager.IsServer)
                return;

            SessionNotice.PendingAbortReason = reason;
            ReturnToMainMenuLocal(reason);
        }

        private void ReturnToMainMenuLocal(string reason)
        {
            if (_isAbortingOrReturning)
                return;

            _isAbortingOrReturning = true;
            StartCoroutine(ShutdownAndLoadMainMenuRoutine(reason));
        }

        private IEnumerator HostDelayedShutdownAndReturnRoutine(string reason)
        {
            // 종료 알림 RPC 패킷이 Relay를 통해 클라이언트들에게 전달될 짧은 여유 시간 확보
            yield return new WaitForSecondsRealtime(0.2f);
            yield return ShutdownAndLoadMainMenuRoutine(reason);
        }

        private IEnumerator ShutdownAndLoadMainMenuRoutine(string reason)
        {
            UnbindNetworkCallbacks();

            if (!string.IsNullOrEmpty(reason))
                SessionNotice.LastDisconnectReason = reason;

            if (_networkManager != null && (_networkManager.IsListening || _networkManager.ShutdownInProgress))
            {
                _networkManager.Shutdown();
                float elapsed = 0f;
                while (_networkManager != null && _networkManager.ShutdownInProgress && elapsed < 2f)
                {
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            SessionNotice.ResetSessionFlags();
            _approvedClients.Clear();

            // 메뉴 씬은 로딩 화면 뒤에서 미리 읽기만 하고, 이 오브젝트를 정리한 다음에 켠다.
            AsyncOperation load = SceneManager.LoadSceneAsync(MainMenuSceneName, LoadSceneMode.Single);
            load.allowSceneActivation = false;
            LoadingScreen.Show(MainMenuSceneName, load, "메인 메뉴로 가는 중");
            while (load.progress < 0.9f)
                yield return null;

            // 중요: 반드시 NetworkManager.Shutdown() 완료 후 일반 SceneManager로 이동하고
            // 이전 DontDestroyOnLoad NetworkManager 오브젝트를 정리해 다음 판의 상태 꼬임을 방지합니다.
            Instance = null;
            Destroy(gameObject);
            load.allowSceneActivation = true;
        }

        private void HandleConnectionApproval(
            NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            if (request.ClientNetworkId == NetworkManager.ServerClientId)
            {
                _approvedClients.Add(request.ClientNetworkId);
                response.Approved = true;
                response.CreatePlayerObject = _networkManager.NetworkConfig.PlayerPrefab != null;
                return;
            }

            if (SessionNotice.GameStarted)
            {
                response.Approved = false;
                response.Reason = "이미 게임이 시작된 방입니다.";
                return;
            }

            if (_approvedClients.Count >= SessionNotice.MaxPlayers)
            {
                response.Approved = false;
                response.Reason = "방 인원이 가득 찼습니다.";
                return;
            }

            _approvedClients.Add(request.ClientNetworkId);
            response.Approved = true;
            response.CreatePlayerObject = _networkManager.NetworkConfig.PlayerPrefab != null;
        }

        private void BindNetworkCallbacks()
        {
            if (_callbacksBound || _networkManager == null)
                return;

            _networkManager.OnClientConnectedCallback += HandleClientConnected;
            _networkManager.OnClientDisconnectCallback += HandleClientDisconnected;
            _networkManager.OnTransportFailure += HandleTransportFailure;
            _networkManager.OnClientStopped += HandleClientStopped;
            _networkManager.OnClientStarted += HandleClientStarted;

            if (_networkManager.SceneManager != null)
                _networkManager.SceneManager.OnLoadEventCompleted += HandleSceneLoadCompleted;

            _callbacksBound = true;
        }

        private void UnbindNetworkCallbacks()
        {
            if (!_callbacksBound || _networkManager == null)
                return;

            _networkManager.OnClientConnectedCallback -= HandleClientConnected;
            _networkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            _networkManager.OnTransportFailure -= HandleTransportFailure;
            _networkManager.OnClientStopped -= HandleClientStopped;
            _networkManager.OnClientStarted -= HandleClientStarted;

            if (_networkManager.SceneManager != null)
                _networkManager.SceneManager.OnLoadEventCompleted -= HandleSceneLoadCompleted;

            _callbacksBound = false;
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (!_networkManager.IsServer && clientId == _networkManager.LocalClientId)
            {
                _pendingClientConnectTcs?.TrySetResult((true, "연결 성공"));
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (_isAbortingOrReturning)
                return;

            // 1) 아직 MainMenu에서 접속 시도 중이던 클라이언트가 거절/실패한 경우
            if (_pendingClientConnectTcs != null && !_networkManager.IsServer)
            {
                string rejectReason = !string.IsNullOrEmpty(_networkManager.DisconnectReason)
                    ? _networkManager.DisconnectReason
                    : "방에 연결할 수 없습니다. 방이 닫혔거나 코드가 올바르지 않습니다.";
                _pendingClientConnectTcs.TrySetResult((false, rejectReason));
                return;
            }

            // 2) 서버(방장) 측: 로비에서는 이탈한 참가자만 제거하고 방 유지, 게임 시작 후에만 전원 종료
            if (_networkManager.IsServer)
            {
                if (clientId == NetworkManager.ServerClientId)
                    return;

                if (!_approvedClients.Remove(clientId))
                    return; // 인원 초과/게임 중 거절된 외부 시도는 무시

                string leaverName = LobbyNetworkState.Instance != null
                    ? LobbyNetworkState.Instance.GetPlayerNameByClientId(clientId)
                    : $"Player_{clientId}";

                if (!SessionNotice.GameStarted)
                {
                    if (LobbyNetworkState.Instance != null)
                    {
                        LobbyNetworkState.Instance.RemovePlayerByClientId(clientId);
                    }

                    Debug.Log($"[RelaySessionManager] 로비에서 {leaverName} 님이 나갔습니다. 세션을 유지합니다.");
                    return;
                }

                AbortSessionAsHost($"{leaverName} 님이 이탈하여 세션이 종료되었습니다.");
                return;
            }

            // 3) 클라이언트 측: 방장 이탈 또는 연결 끊김 감지 시 즉시 메인 메뉴 복귀
            if (clientId == _networkManager.LocalClientId && SessionNotice.IsSessionActive)
            {
                string reason = !string.IsNullOrEmpty(SessionNotice.PendingAbortReason)
                    ? SessionNotice.PendingAbortReason
                    : (!string.IsNullOrEmpty(_networkManager.DisconnectReason)
                        ? _networkManager.DisconnectReason
                        : "방장과의 연결이 끊어져 메인 메뉴로 복귀했습니다.");

                ReturnToMainMenuLocal(reason);
            }
        }

        private void HandleTransportFailure()
        {
            if (_pendingClientConnectTcs != null)
            {
                _pendingClientConnectTcs.TrySetResult((false, "Relay 전송 계층 연결에 실패했습니다."));
                return;
            }

            if (SessionNotice.IsSessionActive)
            {
                ReturnToMainMenuLocal("네트워크 연결이 끊어져 메인 메뉴로 복귀했습니다.");
            }
        }

        private void HandleClientStopped(bool isHost)
        {
            if (_isAbortingOrReturning || isHost)
                return;

            if (_pendingClientConnectTcs != null)
            {
                string rejectReason = !string.IsNullOrEmpty(_networkManager.DisconnectReason)
                    ? _networkManager.DisconnectReason
                    : "서버와의 연결이 종료되었습니다.";
                _pendingClientConnectTcs.TrySetResult((false, rejectReason));
                return;
            }

            if (SessionNotice.IsSessionActive)
            {
                string reason = !string.IsNullOrEmpty(SessionNotice.PendingAbortReason)
                    ? SessionNotice.PendingAbortReason
                    : "호스트 세션이 종료되어 메인 메뉴로 복귀했습니다.";
                ReturnToMainMenuLocal(reason);
            }
        }

        // SceneManager는 Host나 Client를 시작해야 생기므로 시작된 뒤에 연결한다. 방장도 Client로 시작된다.
        private void HandleClientStarted() => _networkManager.SceneManager.OnLoad += HandleSceneLoadStarted;

        /// <summary>대기 화면에 들어갈 때와 방장이 게임을 시작할 때, 각자의 화면을 로딩 화면으로 덮는다.</summary>
        private void HandleSceneLoadStarted(ulong clientId, string sceneName, LoadSceneMode loadSceneMode, AsyncOperation load)
        {
            if (loadSceneMode != LoadSceneMode.Single || clientId != _networkManager.LocalClientId)
                return;

            if (sceneName == LobbySceneName)
                LoadingScreen.Show(sceneName, load, "대기실로 들어가는 중");
            else if (sceneName == GameSceneName)
                LoadingScreen.Show(sceneName, load);
            else if (sceneName == FinalStandings.SceneName)
                LoadingScreen.Show(sceneName, load, "시상식장으로 가는 중");
        }

        private void HandleSceneLoadCompleted(
            string sceneName,
            LoadSceneMode loadSceneMode,
            List<ulong> clientsCompleted,
            List<ulong> clientsTimedOut)
        {
            if (_networkManager == null || !_networkManager.IsServer)
                return;

            // GameScene 로드 완료 시 서버 권한 샘플 턴/주사위 매니저를 스폰
            if (sceneName == GameSceneName
                && boardGameSampleControllerPrefab != null
                && BoardGameSampleController.Instance == null)
            {
                GameObject ctrlObj = Instantiate(boardGameSampleControllerPrefab);
                ctrlObj.GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
            }
        }

        private string ConfigureTransportProtocol(UnityTransport transport)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            transport.UseWebSockets = true;
            return "wss";
#else
            if (forceWebSockets)
            {
                transport.UseWebSockets = true;
                return "wss";
            }

            transport.UseWebSockets = false;
            return "dtls";
#endif
        }

        private static string ShortId(string id)
        {
            if (string.IsNullOrEmpty(id)) return "-";
            return id.Length > 8 ? id.Substring(0, 8) + "..." : id;
        }
    }
}
