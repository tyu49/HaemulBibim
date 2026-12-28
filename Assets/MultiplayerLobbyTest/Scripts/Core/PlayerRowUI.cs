using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerLobbyTest
{
    public class PlayerRowUI : MonoBehaviour
    {
        public Text playerNameText;
        public Text roleBadgeText;
        public Text readyStatusText;
        public Image backgroundImage;

        private static readonly Color ReadyColor = new Color(0.18f, 0.72f, 0.42f, 1f);
        private static readonly Color NotReadyColor = new Color(0.85f, 0.55f, 0.18f, 1f);
        private static readonly Color LocalRowBg = new Color(0.22f, 0.28f, 0.38f, 0.95f);
        private static readonly Color NormalRowBg = new Color(0.16f, 0.19f, 0.25f, 0.9f);

        public void Setup(LobbyPlayerInfo info, bool isLocalPlayer)
        {
            if (playerNameText != null)
            {
                playerNameText.text = isLocalPlayer ? $"{info.PlayerName} (나)" : info.PlayerName;
            }

            if (roleBadgeText != null)
            {
                roleBadgeText.text = info.IsHost ? "[HOST]" : "[CLIENT]";
                roleBadgeText.color = info.IsHost
                    ? new Color(0.95f, 0.78f, 0.25f, 1f)
                    : new Color(0.65f, 0.75f, 0.88f, 1f);
            }

            if (readyStatusText != null)
            {
                readyStatusText.text = info.IsReady ? "READY" : "WAITING";
                readyStatusText.color = info.IsReady ? ReadyColor : NotReadyColor;
            }

            if (backgroundImage != null)
            {
                backgroundImage.color = isLocalPlayer ? LocalRowBg : NormalRowBg;
            }
        }
    }
}
