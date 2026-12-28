using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerLobbyTest
{
    public class GameSceneUIController : MonoBehaviour
    {
        public Text infoText;
        public Button returnToLobbyButton;

        private void Start()
        {
            if (returnToLobbyButton != null)
            {
                returnToLobbyButton.onClick.AddListener(() =>
                {
                    if (LobbyManager.Instance != null)
                    {
                        LobbyManager.Instance.ReturnToLobby();
                    }
                });
            }

            if (infoText != null && LobbyManager.Instance != null && LobbyManager.Instance.Backend != null)
            {
                var backend = LobbyManager.Instance.Backend;
                string role = backend.IsHost ? "HOST" : "CLIENT";
                infoText.text = $"Game Scene 테스트 중 | {role} | 접속 인원: {backend.Players.Count}명 | 이동: WASD / 방향키";
            }
        }
    }
}
