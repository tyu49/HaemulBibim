using System;
using UnityEngine;

namespace WSH._01.Scripts
{
    public class GameManager : MonoBehaviour
    {
        [SerializeField] private Transform _cameraTarget;
        
        public int _currentPlayer = 0; // 현재 플레이어
        public int _playerCount = 0; // 플레이어 수
        public int _isLivePlayer = 0; // 살아있는 플레이어 수

        private PTPlayer[] _players;
        
        public static GameManager Instance;
        
        private void Awake()
        {
            if (Instance == null)
                Instance = this;
        }

        private void Start()
        {
            //_isLivePlayer = 0;
        }

        private void Update()
        {
            
        }

        public void Setting(int playerCount)
        {
            _playerCount = playerCount;
        }
        
        #region 카메라 관련 매서드

        public void ChangeView()
        {
            // if(_players[1] < )
            
            switch (_playerCount)
            {
                case 1:
                    _cameraTarget.position = _players[0].transform.position;
                    break;
                case 2:
                    _cameraTarget.position = _players[1].transform.position;
                    break;
                case 3:
                    _cameraTarget.position = _players[2].transform.position;
                    break;
                case 4:
                    _cameraTarget.position = _players[3].transform.position;
                    break;
                default:
                    break;
            }
        }
        
        #endregion

        #region 돈 관련 메서드

        public void UseMoney(int amount)
        {
            
        }
        
        public void Money(int amount)
        {
            
        }
        
        #endregion
        
        public void DeadPlayer()
        {
            _isLivePlayer--;

            if (_isLivePlayer < 2)
            {
                
            }
        }

        public void GameEnd()
        {
            
        }
    }
}
