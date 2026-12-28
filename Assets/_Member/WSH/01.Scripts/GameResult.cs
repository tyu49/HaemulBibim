using System.Collections.Generic;
using UnityEngine;
using WSH._01.Scripts;

namespace _Member.WSH._01.Scripts
{
    public class GameResult : MonoBehaviour
    {
        [SerializeField] private int bestScore;
        [SerializeField] private Player[] grades;
        [SerializeField] private int[] money;

        public List<int> saves = new List<int>(4) { 20, 30, 40, 10 };

        private void OnEnable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameEnded += HandleGameEnded;
            }
        }

        private void OnDisable()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameEnded -= HandleGameEnded;
            }
        }

        private void Start()
        {
            SortGrade();
        }

        private void HandleGameEnded(Player[] players, PlayerRunState[] states)
        {
            SortGrade(players);
        }

        void GameEnd()
        {
            SortGrade();
        }

        void SortGrade()
        {
            if (GameManager.Instance == null || GameManager.Instance.Players == null)
                return;

            SortGrade(GameManager.Instance.Players);
        }

        void SortGrade(Player[] players)
        {
            if (players == null || players.Length == 0)
            {
                bestScore = 0;
                grades = new Player[0];
                money = new int[0];
                return;
            }

            List<Player> sortedPlayers = new List<Player>(players.Length);
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] != null)
                {
                    sortedPlayers.Add(players[i]);
                }
            }

            sortedPlayers.Sort((a, b) => GetMoney(b).CompareTo(GetMoney(a)));

            int count = sortedPlayers.Count;
            grades = new Player[count];
            money = new int[count];

            for (int i = 0; i < count; i++)
            {
                grades[i] = sortedPlayers[i];
                money[i] = GetMoney(sortedPlayers[i]);
            }

            bestScore = count > 0 ? money[0] : 0;
        }

        private static int GetMoney(Player player)
        {
            if (player == null || player.MyWallet == null)
                return 0;

            return player.MyWallet.Money;
        }
    }
}
