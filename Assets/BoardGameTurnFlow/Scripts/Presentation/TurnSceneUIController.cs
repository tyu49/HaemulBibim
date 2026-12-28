using System.Collections.Generic;
using System.Text;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.TurnFlow
{
    /// <summary>
    /// Layer 3 (UI): TurnNetworkManager의 상태를 구독해 화면을 갱신하고,
    /// 버튼 입력을 ServerRpc 의도(Intent)로 전달합니다.
    /// </summary>
    public sealed class TurnSceneUIController : MonoBehaviour
    {
        [Header("네트워크 매니저")]
        [SerializeField] private TurnNetworkManager _turnManager;

        [Header("상단 HUD")]
        [SerializeField] private Text _roundText;
        [SerializeField] private Text _phaseText;
        [SerializeField] private Text _timerText;
        [SerializeField] private Text _bannerText;

        [Header("좌측 점수판 & 우측 로그")]
        [SerializeField] private Text _scoreboardText;
        [SerializeField] private Text _diceResultText;
        [SerializeField] private Text _actionLogText;

        [Header("하단 조작 버튼")]
        [SerializeField] private Button _startMatchButton;
        [SerializeField] private Button _rollDiceButton;
        [SerializeField] private Button _endTurnButton;
        [SerializeField] private Button _leaveButton;

        [Header("게임 종료 모달")]
        [SerializeField] private GameObject _gameOverPanel;
        [SerializeField] private Text _winnerText;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button _gameOverLeaveButton;

        private readonly List<string> _logs = new List<string>();
        private const int MaxLogLines = 9;

        private void Awake()
        {
            if (_turnManager == null)
            {
                _turnManager = FindFirstObjectByType<TurnNetworkManager>();
            }
        }

        private void OnEnable()
        {
            if (_startMatchButton != null) _startMatchButton.onClick.AddListener(OnClickStartMatch);
            if (_rollDiceButton != null) _rollDiceButton.onClick.AddListener(OnClickRollDice);
            if (_endTurnButton != null) _endTurnButton.onClick.AddListener(OnClickEndTurn);
            if (_leaveButton != null) _leaveButton.onClick.AddListener(OnClickLeave);
            if (_restartButton != null) _restartButton.onClick.AddListener(OnClickRestart);
            if (_gameOverLeaveButton != null) _gameOverLeaveButton.onClick.AddListener(OnClickLeave);

            if (_turnManager != null)
            {
                _turnManager.StateChanged += RefreshUI;
                _turnManager.LogMessageReceived += AppendLog;
            }
        }

        private void OnDisable()
        {
            if (_startMatchButton != null) _startMatchButton.onClick.RemoveListener(OnClickStartMatch);
            if (_rollDiceButton != null) _rollDiceButton.onClick.RemoveListener(OnClickRollDice);
            if (_endTurnButton != null) _endTurnButton.onClick.RemoveListener(OnClickEndTurn);
            if (_leaveButton != null) _leaveButton.onClick.RemoveListener(OnClickLeave);
            if (_restartButton != null) _restartButton.onClick.RemoveListener(OnClickRestart);
            if (_gameOverLeaveButton != null) _gameOverLeaveButton.onClick.RemoveListener(OnClickLeave);

            if (_turnManager != null)
            {
                _turnManager.StateChanged -= RefreshUI;
                _turnManager.LogMessageReceived -= AppendLog;
            }
        }

        private void Start()
        {
            RefreshUI();
        }

        private void Update()
        {
            UpdateTimerText();
        }

        private void OnClickStartMatch()
        {
            if (_turnManager != null && _turnManager.IsSpawned)
            {
                _turnManager.RequestStartMatchRpc();
            }
        }

        private void OnClickRollDice()
        {
            if (_turnManager != null && _turnManager.IsSpawned)
            {
                _turnManager.RequestRollDiceRpc();
            }
        }

        private void OnClickEndTurn()
        {
            if (_turnManager != null && _turnManager.IsSpawned)
            {
                _turnManager.RequestEndTurnRpc();
            }
        }

        private void OnClickRestart()
        {
            if (_turnManager != null && _turnManager.IsSpawned)
            {
                _turnManager.RequestRestartMatchRpc();
            }
        }

        private void OnClickLeave()
        {
            if (_turnManager != null)
            {
                _turnManager.LeaveToMainMenuLocal();
            }
        }

        private void AppendLog(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return;
            }

            _logs.Add("• " + line);
            while (_logs.Count > MaxLogLines)
            {
                _logs.RemoveAt(0);
            }

            if (_actionLogText != null)
            {
                _actionLogText.text = string.Join("\n", _logs);
            }
        }

        private void UpdateTimerText()
        {
            if (_timerText == null)
            {
                return;
            }

            if (_turnManager == null || !_turnManager.IsSpawned)
            {
                _timerText.text = "남은 시간: -";
                return;
            }

            float rem = _turnManager.GetRemainingPhaseSeconds();
            if (rem > 0f)
            {
                _timerText.text = $"남은 시간: {Mathf.CeilToInt(rem)}초";
            }
            else
            {
                _timerText.text = "남은 시간: -";
            }
        }

        private void RefreshUI()
        {
            if (_turnManager == null || !_turnManager.IsSpawned)
            {
                if (_roundText != null) _roundText.text = "라운드: 대기 중";
                if (_phaseText != null) _phaseText.text = "단계: 연결 대기";
                if (_bannerText != null) _bannerText.text = "네트워크 세션 연결을 기다리는 중입니다.";
                if (_scoreboardText != null) _scoreboardText.text = "접속된 플레이어가 없습니다.";
                if (_diceResultText != null) _diceResultText.text = "주사위: -";

                SetButtonState(_startMatchButton, false, false);
                SetButtonState(_rollDiceButton, true, false);
                SetButtonState(_endTurnButton, true, false);
                if (_gameOverPanel != null) _gameOverPanel.SetActive(false);
                return;
            }

            TurnPhase phase = _turnManager.CurrentPhase.Value;
            bool isHost = _turnManager.IsServer;
            bool isMyTurn = _turnManager.IsLocalPlayersTurn();

            if (_roundText != null)
            {
                _roundText.text = $"라운드 {_turnManager.CurrentRound.Value} / {_turnManager.MaxRounds.Value}";
            }

            if (_phaseText != null)
            {
                _phaseText.text = $"단계: {GetPhaseKoreanName(phase)}";
            }

            if (_bannerText != null)
            {
                _bannerText.text = _turnManager.StatusBanner.Value.ToString();
            }

            if (_diceResultText != null)
            {
                int dice = _turnManager.LastDiceValue.Value;
                _diceResultText.text = dice > 0 ? $"최근 주사위: {dice}" : "최근 주사위: -";
            }

            // 점수판 갱신
            if (_scoreboardText != null && _turnManager.Players != null)
            {
                var sb = new StringBuilder();
                ulong localId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : ulong.MaxValue;
                ulong activeId = _turnManager.ActivePlayerClientId.Value;

                for (int i = 0; i < _turnManager.Players.Count; i++)
                {
                    TurnPlayerNetState p = _turnManager.Players[i];
                    string turnMark = (phase != TurnPhase.WaitingToStart && phase != TurnPhase.GameOver && p.ClientId == activeId)
                        ? "▶ "
                        : "   ";
                    string meMark = p.ClientId == localId ? " (나)" : string.Empty;
                    sb.AppendLine($"{turnMark}{p.DisplayName}{meMark}");
                    sb.AppendLine($"     점수: {p.Score}점 | 위치: {p.TileIndex}번 칸 | 완주: {p.LapCount}");
                }

                _scoreboardText.text = sb.Length > 0 ? sb.ToString() : "플레이어 동기화 중...";
            }

            // 버튼 활성화 제어
            bool showStartBtn = phase == TurnPhase.WaitingToStart && isHost;
            SetButtonState(_startMatchButton, showStartBtn, showStartBtn);
            SetButtonState(_rollDiceButton, phase != TurnPhase.WaitingToStart, isMyTurn && phase == TurnPhase.WaitForRoll);
            SetButtonState(_endTurnButton, phase != TurnPhase.WaitingToStart, isMyTurn && phase == TurnPhase.WaitForEndTurn);

            // 게임 종료 모달
            bool isGameOver = phase == TurnPhase.GameOver;
            if (_gameOverPanel != null)
            {
                _gameOverPanel.SetActive(isGameOver);
            }

            if (isGameOver)
            {
                if (_winnerText != null)
                {
                    string winnerName = FindPlayerName(_turnManager.WinnerClientId.Value);
                    _winnerText.text = $"우승: {winnerName}!\n\n{_turnManager.StatusBanner.Value}";
                }

                SetButtonState(_restartButton, isHost, isHost);
            }

            UpdateTimerText();
        }

        private string FindPlayerName(ulong clientId)
        {
            if (_turnManager != null && _turnManager.Players != null)
            {
                for (int i = 0; i < _turnManager.Players.Count; i++)
                {
                    if (_turnManager.Players[i].ClientId == clientId)
                    {
                        return _turnManager.Players[i].DisplayName.ToString();
                    }
                }
            }
            return $"플레이어 {clientId + 1}";
        }

        private static void SetButtonState(Button button, bool visible, bool interactable)
        {
            if (button == null)
            {
                return;
            }
            button.gameObject.SetActive(visible);
            button.interactable = interactable;
        }

        private static string GetPhaseKoreanName(TurnPhase phase)
        {
            switch (phase)
            {
                case TurnPhase.WaitingToStart: return "시작 대기";
                case TurnPhase.TurnStart: return "턴 전환";
                case TurnPhase.WaitForRoll: return "주사위 대기";
                case TurnPhase.ResolvingMove: return "말 이동 연출";
                case TurnPhase.WaitForEndTurn: return "턴 종료 대기";
                case TurnPhase.RoundBonus: return "라운드 결산";
                case TurnPhase.GameOver: return "게임 종료";
                default: return phase.ToString();
            }
        }
    }
}
