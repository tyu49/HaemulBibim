using UnityEngine;

namespace WSH._01.Scripts
{
    public class PlayerManager : MonoBehaviour
    {
        public int _currentTurn = 0; // 현재 턴
        public int _playerCount = 0; // 플레이어 수
        public int _isLivePlayer = 0; // 살아있는 플레이어 수
    
        private void Awake()
        {
        
        }
    }
}
