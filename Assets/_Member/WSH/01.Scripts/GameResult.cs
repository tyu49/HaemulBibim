using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace _Member.WSH._01.Scripts
{
    public class GameResult : MonoBehaviour
    {
        [SerializeField] private int bestScore;
        [SerializeField] private Player[] grades;
        [SerializeField] private int[] money;
        
        // public List<Player> saves = new List<Player>();
        public List<int> saves = new List<int>(4) {20, 30, 40, 10};

        private void Start()
        {
            SortGrade();
        }

        void GameEnd()
        {
            
        }

        void SortGrade()
        {
            List<Player> saves = new List<Player>();

            for (int i = 0; i < GameManager.Instance.Players.Length; i++)
            {
                saves.Add(GameManager.Instance.Players[i]);
            }
            
            for (int i = 0; i < saves.Count - 1; i++)
            {
                bestScore = GameManager.Instance.Players[0].MyWallet.Money; 
                
                for (int j = 0; j < saves.Count - 1; j++)
                {
                    if (bestScore < saves[j + 1].MyWallet.Money)
                        bestScore = saves[j + 1].MyWallet.Money;
                    
                    grades[i] = GameManager.Instance.Players[j];
                    money[i] = bestScore;
                }

                for (int j = 0; j < saves.Count; j++)
                {
                    if (saves[j].MyWallet.Money == bestScore)
                    {
                        saves.RemoveAt(j);
                        return;
                    }
                }
            }
        }
    }
}
