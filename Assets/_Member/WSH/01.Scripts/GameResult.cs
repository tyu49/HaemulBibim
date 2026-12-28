using System.Collections.Generic;
using UnityEngine;

namespace _Member.WSH._01.Scripts
{
    public class GameResult : MonoBehaviour
    {
        [SerializeField] private int bestScore;
        
        private int count = 0;
        [SerializeField] private Player[] grades; // 플레이어 순위
        [SerializeField] private int[] money; // 돈 순위
        
        public List<Player> saves = new List<Player>();
        

        private void Start()
        {
            count = saves.Count;
        }

        void GameEnd()
        {
            
        }

        void SortGrade()
        {

            for (int i = 0; i < GameManager.Instance.Players.Length; i++)
            {
                saves.Add(GameManager.Instance.Players[i]);
            }
            
            for (int i = 0; i < count; i++) // saves 초기 개수 만큼 돌리기
            {
                bestScore = saves[0].MyWallet.Money;

                for (int j = 0; j < saves.Count; j++)
                {
                    if (bestScore < saves[j].MyWallet.Money)
                    {
                        bestScore = saves[j].MyWallet.Money;
                    }
                }

                money[i] = bestScore;
                grades[i] = saves[i];

                for (int j = 0; j < saves.Count; j++)
                {
                    if (saves[j].MyWallet.Money == bestScore)
                    {
                        saves.RemoveAt(j);
                        break;
                    }
                }
            }
        }
    }
}
