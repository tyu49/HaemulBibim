using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.TurnFlow
{
    /// <summary>
    /// MainMenu/Lobby를 거치지 않고 TurnFlowScene을 단독으로 실행(Play/MPPM)했을 때만 동작하는
    /// 로컬 네트워크 테스트 폴백(127.0.0.1:7777).
    /// 이미 Relay로 연결된 NetworkManager.Singleton이 있으면 자동으로 비활성화되어 충돌을 방지합니다.
    /// </summary>
    public sealed class StandaloneNetworkFallback : MonoBehaviour
    {
        [Header("UI 연결")]
        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private Text _statusText;
        [SerializeField] private Button _hostButton;
        [SerializeField] private Button _clientButton;

        [Header("로컬 테스트 설정")]
        [SerializeField] private string _localAddress = "127.0.0.1";
        [SerializeField] private ushort _localPort = 7777;

        private bool _usingFallback;

        private void Start()
        {
            if (NetworkManager.Singleton != null &&
                (NetworkManager.Singleton.IsListening || NetworkManager.Singleton.IsClient || NetworkManager.Singleton.IsServer))
            {
                // MainMenu -> Lobby를 통해 이미 Relay 세션이 연결된 상태
                if (_panelRoot != null)
                {
                    _panelRoot.SetActive(false);
                }
                enabled = false;
                return;
            }

            _usingFallback = true;
            EnsureLocalNetworkManager();

            if (_panelRoot != null)
            {
                _panelRoot.SetActive(true);
            }

            if (_hostButton != null)
            {
                _hostButton.onClick.AddListener(StartLocalHost);
            }

            if (_clientButton != null)
            {
                _clientButton.onClick.AddListener(StartLocalClient);
            }

            SetStatus("단독 테스트 모드 (로비 없이 바로 턴 진행 테스트 가능)");
        }

        private void Update()
        {
            if (!_usingFallback || NetworkManager.Singleton == null)
            {
                return;
            }

            if (NetworkManager.Singleton.IsServer || NetworkManager.Singleton.IsConnectedClient)
            {
                if (_panelRoot != null && _panelRoot.activeSelf)
                {
                    _panelRoot.SetActive(false);
                }
            }
        }

        private void OnDestroy()
        {
            if (_hostButton != null)
            {
                _hostButton.onClick.RemoveListener(StartLocalHost);
            }

            if (_clientButton != null)
            {
                _clientButton.onClick.RemoveListener(StartLocalClient);
            }
        }

        private void EnsureLocalNetworkManager()
        {
            if (NetworkManager.Singleton != null)
            {
                return;
            }

            var nmObj = new GameObject("StandaloneLocalNetworkManager");
            var transport = nmObj.AddComponent<UnityTransport>();
            transport.SetConnectionData(_localAddress, _localPort);

            var nm = nmObj.AddComponent<NetworkManager>();
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                EnableSceneManagement = true
            };
        }

        private void StartLocalHost()
        {
            EnsureLocalNetworkManager();
            if (NetworkManager.Singleton == null)
            {
                return;
            }

            var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
            if (transport != null)
            {
                transport.SetConnectionData(_localAddress, _localPort);
            }

            if (NetworkManager.Singleton.StartHost())
            {
                SetStatus("로컬 Host 시작 완료!");
                if (_panelRoot != null)
                {
                    _panelRoot.SetActive(false);
                }
            }
            else
            {
                SetStatus("로컬 Host 시작 실패 (포트 사용 중 여부를 확인하세요)");
            }
        }

        private void StartLocalClient()
        {
            EnsureLocalNetworkManager();
            if (NetworkManager.Singleton == null)
            {
                return;
            }

            var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
            if (transport != null)
            {
                transport.SetConnectionData(_localAddress, _localPort);
            }

            if (NetworkManager.Singleton.StartClient())
            {
                SetStatus($"로컬 Host({_localAddress}:{_localPort}) 연결 중...");
            }
            else
            {
                SetStatus("로컬 Client 시작 실패");
            }
        }

        private void SetStatus(string msg)
        {
            if (_statusText != null)
            {
                _statusText.text = msg;
            }
        }
    }
}
