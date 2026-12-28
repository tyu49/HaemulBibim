using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

    namespace _Member.WSH._01.Scripts
    {
        public class GameManager : MonoBehaviour
        {
            [SerializeField] private CinemachineCamera _cinemachineCamera;
        
            [SerializeField] private GameObject _playerPrefab;
        
            [SerializeField] private Transform _playerParent;

            [SerializeField] private int _diceValue = 0;
            [SerializeField] private int _currentPlayer = 0; // 현재 플레이어 차례
            [SerializeField] private int _playerCount = 0; // 플레이어 수
            [SerializeField] private int _isLivePlayer = 0; // 살아있는 플레이어 수

            [SerializeField] private int[] _path = new int[] { };

            public Player[] Players { get; private set; }
        
            public static GameManager Instance;
        
            private void Awake()
            {
                if (Instance == null)
                    Instance = this;
            
                Setting(4);
            }

            public void Setting(int playerCount)
            {
                _playerCount = playerCount;
                _isLivePlayer = _playerCount;
                Players = new Player[_playerCount];
                _currentPlayer = 0;

                if (_playerPrefab == null)
                    return;
            
                for (int i = 0; i < _playerCount; i++)
                {
                    GameObject player = Instantiate(_playerPrefab, _playerParent);
                    Players[i] = player.GetComponent<Player>();
                }
            }

            private void Update()
            {
                if (Keyboard.current.tKey.wasPressedThisFrame)
                {
                    _currentPlayer++;
                    ChangeTurn();
                }
            }

            #region 카메라 관련 매서드

            public void ChangeView()
            { 
                switch (_currentPlayer)
                {
                    case 0:
                        _cinemachineCamera.Follow = Players[0].transform;
                        break;
                    case 1:
                        _cinemachineCamera.Follow = Players[1].transform;
                        break;
                    case 2:
                        _cinemachineCamera.Follow = Players[2].transform;
                        break;
                    case 3:
                        _cinemachineCamera.Follow = Players[3].transform;
                        break;
                    default:
                        break;
                }
            }
        
            #endregion

            #region 돈 관련 메서드

            public void ChangeMoney(int amount, Player player)
            {
                player.MyWallet.Money += amount;
            }
        
            #endregion

            #region 주사위

            void RollDice()
            {
                _diceValue = Random.Range(1, 7);
                _path[_currentPlayer] += _diceValue;
            }

            #endregion

            public void ChangeTurn()
            {
                if (AllDiePlayer()) // 다 죽으면 게임 종료
                    GameEnd();
            
                TurnCheck(); // 현재 턴 사람이 죽었을 경우 => 다음 턴으로 넘기기

                ChangeView();
            }
        
            void DeadPlayer()
            {
                _isLivePlayer--;
            }

            bool AllDiePlayer() // 다 죽었을 경우
            {
                if (_isLivePlayer <= 0)
                    return true;

                return false;
            }
        
            void TurnCheck()
            {
                while (true)
                {
                    if (AllDiePlayer())
                    {
                        GameEnd();
                        return;
                    }
                
                    if (_playerCount <= _currentPlayer) // 현재 할 플레이어 차례가 플레이어 수를 넘길 경우 4 <= 4
                    {
                        _currentPlayer = 0;
                    }
                
                    if (!Players[_currentPlayer].gameObject.activeSelf) // 현재 턴 플레이어가 죽어 있을 때.
                    {
                        _currentPlayer++;
                        continue;
                    }

                    break;
                }
            }

            public void GameEnd()
            {
            
            }
        }
    }
