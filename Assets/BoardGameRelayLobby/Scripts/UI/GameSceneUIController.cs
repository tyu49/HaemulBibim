using System.Text;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace BoardGameRelayLobby
{
    /// <summary>
    /// GameScene의 UI 컨트롤러입니다.
    /// 로비에서 게임 시작 후 진입하는 보드게임 기본 씬으로,
    /// 서버 권한 턴/주사위 테스트 및 이탈 시 전원 메인 메뉴 복귀 정책을 바로 확인할 수 있습니다.
    /// </summary>
    public class GameSceneUIController : MonoBehaviour
    {
        public Text turnBannerText;
        public Text diceValueText;
        public Text actionLogText;
        public Text rosterText;
        public Button rollDiceButton;
        public Button abortToMenuButton;

        private bool _bound;

        private void Start()
        {
            if (rollDiceButton != null)
                rollDiceButton.onClick.AddListener(OnClickRollDice);

            if (abortToMenuButton != null)
                abortToMenuButton.onClick.AddListener(OnClickAbortToMenu);

            TryBindController();
            RefreshUI();
        }

        private void Update()
        {
            if (!_bound)
                TryBindController();
        }

        private void OnDestroy()
        {
            if (_bound && BoardGameSampleController.Instance != null)
                BoardGameSampleController.Instance.OnGameStateChanged -= RefreshUI;
        }

        private void TryBindController()
        {
            if (_bound || BoardGameSampleController.Instance == null || !BoardGameSampleController.Instance.IsSpawned)
                return;

            BoardGameSampleController.Instance.OnGameStateChanged += RefreshUI;
            _bound = true;
            RefreshUI();
        }

        private void RefreshUI()
        {
            var game = BoardGameSampleController.Instance;
            var lobby = LobbyNetworkState.Instance;

            if (game == null || !game.IsSpawned)
            {
                if (turnBannerText != null) turnBannerText.text = "보드게임 상태 동기화 중...";
                if (rollDiceButton != null) rollDiceButton.interactable = false;
                return;
            }

            bool isMyTurn = game.IsLocalPlayersTurn();
            string currentPlayer = game.GetCurrentTurnPlayerName();

            if (turnBannerText != null)
            {
                turnBannerText.text = isMyTurn
                    ? $"현재 턴: {currentPlayer} (내 차례!)"
                    : $"현재 턴: {currentPlayer} 님의 차례입니다";
                turnBannerText.color = isMyTurn ? BoardGameUITheme.AccentGreen : BoardGameUITheme.AccentAmber;
            }

            if (diceValueText != null)
            {
                int val = game.LastDiceValue.Value;
                diceValueText.text = val > 0 ? $"주사위 결과: {val}" : "주사위 대기 중";
            }

            if (actionLogText != null)
                actionLogText.text = game.LastActionLog.Value.ToString();

            if (rollDiceButton != null)
                rollDiceButton.interactable = isMyTurn;

            if (rosterText != null && lobby != null && lobby.Players != null)
            {
                var sb = new StringBuilder();
                int turnIdx = lobby.Players.Count > 0 ? game.CurrentTurnIndex.Value % lobby.Players.Count : 0;
                ulong localId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : ulong.MaxValue;

                for (int i = 0; i < lobby.Players.Count; i++)
                {
                    var p = lobby.Players[i];
                    string turnMark = i == turnIdx ? "▶ " : "   ";
                    string hostTag = p.IsHost ? " [방장]" : "";
                    string meTag = p.ClientId == localId ? " (나)" : "";
                    sb.AppendLine($"{turnMark}{i + 1}. {p.PlayerName}{hostTag}{meTag}");
                }
                rosterText.text = sb.ToString();
            }
        }

        private void OnClickRollDice()
        {
            if (BoardGameSampleController.Instance == null || !BoardGameSampleController.Instance.IsSpawned)
                return;

            BoardGameSampleController.Instance.RequestRollDiceRpc();
        }

        private void OnClickAbortToMenu()
        {
            if (RelaySessionManager.Instance != null)
            {
                RelaySessionManager.Instance.LeaveRoomLocally("게임 중 나가기를 선택해 메인 메뉴로 복귀했습니다.");
            }
        }
    }
}
