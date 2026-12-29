using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace _Member.tyu.Scripts.GameFlow
{
    using Player = global::Player;

    public enum GamePhase
    {
        Waiting,
        TurnStart,
        EventRunning,
        TurnEnd,
        RoundEnd,
        GameOver
    }

    public enum PlayerRunState
    {
        Active,
        Finished,
        Bankrupt,
        Dead
    }

    public struct GameEventResult
    {
        public int MoneyDelta;
        public bool IsFinished;
        public bool IsBankrupt;
        public bool IsDead;
    }

    public class GameManager : MonoBehaviour
    {
        [SerializeField] private CinemachineCamera _cinemachineCamera;

        [SerializeField] private GameObject _playerPrefab;

        [SerializeField] private Transform _playerParent;

        [SerializeField] private int _defaultPlayerCount = 4;

        [SerializeField] private int _startingMoney = 100; // 1 = 1만 기준 100만

        public int _currentPlayer = 0; // 현재 플레이어 차례
        public int _playerCount = 0; // 플레이어 수
        public int _isLivePlayer = 0; // 진행 중인(Active) 플레이어 수

        public Player[] _players;
        public Player[] Players => _players;
        public PlayerRunState[] _playerStates;

        public GamePhase CurrentPhase { get; private set; } = GamePhase.Waiting;
        public int CurrentRound { get; private set; } = 1;

        public event Action<GamePhase> OnPhaseChanged;
        public event Action<int> OnRoundChanged;
        public event Action<int, Player> OnTurnChanged;
        public event Action<int, PlayerRunState> OnPlayerStateChanged;
        public event Action<Player, Action<GameEventResult>> OnEventRequested;
        public event Action<Player[], PlayerRunState[]> OnGameEnded;

        public static GameManager Instance;

        private bool _awaitingEventResult;
        private Action<GameEventResult> _externalEventCallback;
        private bool _externalTurnControl;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (!_externalTurnControl)
            {
                Setting(_defaultPlayerCount);
            }
        }

        public void SyncMatchStarted(int playerCount)
        {
            _externalTurnControl = true;
            _playerCount = Mathf.Clamp(playerCount, 1, 4);
            _playerStates = new PlayerRunState[_playerCount];
            _currentPlayer = 0;
            CurrentRound = 1;
            _awaitingEventResult = false;
            _externalEventCallback = null;

            for (int i = 0; i < _playerCount; i++)
            {
                _playerStates[i] = PlayerRunState.Active;
            }

            if (_players == null || _players.Length != _playerCount)
            {
                _players = new Player[_playerCount];
            }

            for (int i = 0; i < _playerCount; i++)
            {
                if (_players[i] != null)
                {
                    _players[i].InitializeMoney(_startingMoney);
                }
            }

            RecountActivePlayers();
            SetPhase(GamePhase.TurnStart);
        }

        public void SyncTurnStarted(int playerIndex, int round)
        {
            _externalTurnControl = true;
            if (AllDiePlayer())
            {
                GameEnd();
                return;
            }

            if (playerIndex >= 0 && playerIndex < _playerCount)
            {
                _currentPlayer = playerIndex;
            }

            if (round > CurrentRound)
            {
                CurrentRound = round;
                SetPhase(GamePhase.RoundEnd);
                OnRoundChanged?.Invoke(CurrentRound);
            }

            ChangeView();
            SetPhase(GamePhase.TurnStart);
            OnTurnChanged?.Invoke(_currentPlayer, GetCurrentPlayer());
        }

        public void BeginBoardEvent(int playerIndex, Action<GameEventResult> onCompleted)
        {
            _externalTurnControl = true;

            if (playerIndex >= 0 && playerIndex < _playerCount)
            {
                _currentPlayer = playerIndex;
            }

            if (CurrentPhase == GamePhase.GameOver || !IsPlayerActive(_currentPlayer))
            {
                onCompleted?.Invoke(default);
                return;
            }

            _awaitingEventResult = true;
            _externalEventCallback = onCompleted;
            SetPhase(GamePhase.EventRunning);

            if (OnEventRequested == null)
            {
                ReceiveEventResult(default);
                return;
            }

            OnEventRequested.Invoke(GetCurrentPlayer(), ReceiveEventResult);
        }

        public bool HasAnyActivePlayer()
        {
            RecountActivePlayers();
            return _isLivePlayer > 0;
        }

        public void Setting(int playerCount)
        {
            _playerCount = Mathf.Clamp(playerCount, 1, 4);
            _players = new Player[_playerCount];
            _playerStates = new PlayerRunState[_playerCount];
            _currentPlayer = 0;
            CurrentRound = 1;
            _awaitingEventResult = false;

            for (int i = 0; i < _playerCount; i++)
            {
                _playerStates[i] = PlayerRunState.Active;
            }

            RecountActivePlayers();

            if (_playerPrefab == null)
            {
                SetPhase(GamePhase.Waiting);
                return;
            }

            for (int i = 0; i < _playerCount; i++)
            {
                GameObject player = Instantiate(_playerPrefab, _playerParent);
                _players[i] = player.GetComponent<Player>();
                if (_players[i] != null)
                {
                    _players[i].InitializeMoney(_startingMoney);
                }
            }

            StartTurn();
        }

        private void Update()
        {
            if (Keyboard.current == null)
                return;

            if (Keyboard.current.tKey.wasPressedThisFrame)
            {
                if (CurrentPhase == GamePhase.TurnStart)
                {
                    RequestEvent();
                }
                else if (CurrentPhase == GamePhase.EventRunning)
                {
                    ReceiveEventResult(default);
                }
            }
        }

        #region 카메라 관련 매서드

        public void ChangeView()
        {
            if (_cinemachineCamera == null || _players == null)
                return;

            if (_currentPlayer < 0 || _currentPlayer >= _players.Length)
                return;

            Player target = _players[_currentPlayer];
            if (target == null)
                return;

            _cinemachineCamera.Follow = target.transform;
        }

        #endregion

        #region 돈 관련 메서드

        public void ChangeMoney(int amount, Player player)
        {
            if (player == null || player.MyWallet == null)
            {
                Debug.LogWarning("Player 또는 Wallet이 초기화되지 않았습니다.");
                return;
            }

            player.MyWallet.Money += amount;
        }

        #endregion

        #region 이벤트 흐름

        public void RequestEvent()
        {
            if (CurrentPhase != GamePhase.TurnStart)
                return;

            Player current = GetCurrentPlayer();
            if (current == null || !IsPlayerActive(_currentPlayer))
            {
                ChangeTurn();
                return;
            }

            _awaitingEventResult = true;
            SetPhase(GamePhase.EventRunning);

            if (OnEventRequested == null)
            {
                Debug.LogWarning("OnEventRequested 구독자가 없습니다. 빈 결과로 턴을 진행합니다.");
                ReceiveEventResult(default);
                return;
            }

            OnEventRequested.Invoke(current, ReceiveEventResult);
        }

        public void ReceiveEventResult(GameEventResult result)
        {
            if (CurrentPhase != GamePhase.EventRunning || !_awaitingEventResult)
                return;

            _awaitingEventResult = false;
            ApplyEventResult(_currentPlayer, result);

            if (_externalTurnControl)
            {
                Action<GameEventResult> callback = _externalEventCallback;
                _externalEventCallback = null;

                SetPhase(GamePhase.TurnEnd);
                if (AllDiePlayer())
                {
                    GameEnd();
                }

                callback?.Invoke(result);
                return;
            }

            CompleteTurn();
        }

        private void ApplyEventResult(int playerIndex, GameEventResult result)
        {
            Player player = GetPlayer(playerIndex);

            if (result.MoneyDelta != 0)
            {
                ChangeMoney(result.MoneyDelta, player);
            }

            if (result.IsDead)
            {
                SetPlayerState(playerIndex, PlayerRunState.Dead);
            }
            else if (result.IsBankrupt)
            {
                SetPlayerState(playerIndex, PlayerRunState.Bankrupt);
            }
            else if (result.IsFinished)
            {
                SetPlayerState(playerIndex, PlayerRunState.Finished);
            }
        }

        #endregion

        #region 턴 / 라운드 / 상태 관리

        private void StartTurn()
        {
            if (AllDiePlayer())
            {
                GameEnd();
                return;
            }

            ChangeView();
            SetPhase(GamePhase.TurnStart);
            OnTurnChanged?.Invoke(_currentPlayer, GetCurrentPlayer());
        }

        private void CompleteTurn()
        {
            SetPhase(GamePhase.TurnEnd);

            if (AllDiePlayer())
            {
                GameEnd();
                return;
            }

            ChangeTurn();
        }

        public void ChangeTurn()
        {
            if (AllDiePlayer())
            {
                GameEnd();
                return;
            }

            bool wrappedRound = MoveToNextActivePlayer();
            if (AllDiePlayer())
            {
                GameEnd();
                return;
            }

            if (wrappedRound)
            {
                CompleteRound();
            }

            StartTurn();
        }

        private bool MoveToNextActivePlayer()
        {
            if (_playerCount <= 0 || _playerStates == null)
                return false;

            bool wrapped = false;
            int checkedCount = 0;

            while (checkedCount < _playerCount)
            {
                _currentPlayer++;
                if (_currentPlayer >= _playerCount)
                {
                    _currentPlayer = 0;
                    wrapped = true;
                }

                checkedCount++;

                if (IsPlayerActive(_currentPlayer))
                    return wrapped;
            }

            return wrapped;
        }

        private void CompleteRound()
        {
            SetPhase(GamePhase.RoundEnd);
            CurrentRound++;
            OnRoundChanged?.Invoke(CurrentRound);
        }

        public void SetPlayerState(int playerIndex, PlayerRunState newState)
        {
            if (_playerStates == null || playerIndex < 0 || playerIndex >= _playerStates.Length)
                return;

            if (_playerStates[playerIndex] == newState)
                return;

            _playerStates[playerIndex] = newState;
            RecountActivePlayers();
            OnPlayerStateChanged?.Invoke(playerIndex, newState);
        }

        public bool IsPlayerActive(int playerIndex)
        {
            if (_players == null || _playerStates == null)
                return false;

            if (playerIndex < 0 || playerIndex >= _playerCount)
                return false;

            if (_players[playerIndex] != null && !_players[playerIndex].gameObject.activeSelf)
                return false;

            return _playerStates[playerIndex] == PlayerRunState.Active;
        }

        public bool IsSpectating(int playerIndex)
        {
            return !IsPlayerActive(playerIndex);
        }

        public Player GetCurrentPlayer()
        {
            return GetPlayer(_currentPlayer);
        }

        private Player GetPlayer(int playerIndex)
        {
            if (_players == null || playerIndex < 0 || playerIndex >= _players.Length)
                return null;

            return _players[playerIndex];
        }

        private void RecountActivePlayers()
        {
            int count = 0;
            if (_playerStates != null)
            {
                for (int i = 0; i < _playerStates.Length; i++)
                {
                    if (_playerStates[i] == PlayerRunState.Active)
                        count++;
                }
            }

            _isLivePlayer = count;
        }

        void DeadPlayer()
        {
            SetPlayerState(_currentPlayer, PlayerRunState.Dead);
        }

        bool AllDiePlayer() // 진행 중인 플레이어가 없을 경우
        {
            RecountActivePlayers();
            return _isLivePlayer <= 0;
        }

        private void SetPhase(GamePhase phase)
        {
            if (CurrentPhase == phase)
                return;

            CurrentPhase = phase;
            OnPhaseChanged?.Invoke(phase);
        }

        public void GameEnd()
        {
            if (CurrentPhase == GamePhase.GameOver)
                return;

            _awaitingEventResult = false;
            SetPhase(GamePhase.GameOver);
            OnGameEnded?.Invoke(_players, _playerStates);
        }

        #endregion
    }
}
