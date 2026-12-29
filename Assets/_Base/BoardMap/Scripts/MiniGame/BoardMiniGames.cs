using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HaemulBibim.Tyu.MiniGame.Roulette;
using Unity.Netcode;
using UnityEngine;
using Random = UnityEngine.Random;

namespace HaemulBibim.Board
{
    /// <summary>정해진 라운드마다 룰렛으로 미니게임 하나를 골라 모두 함께 하고, 순위를 보상 쪽에 넘긴다.</summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BoardMiniGames : NetworkBehaviour
    {
        [Serializable]
        private struct Entry
        {
            [Tooltip("룰렛에 뜨는 이름과 그림(16:9)")]
            public string name;
            public Sprite picture;
            [Tooltip("IBoardMiniGame을 구현한 컴포넌트")]
            public MonoBehaviour game;
        }

        // 룰렛 화면은 미니게임이 화면을 다 덮은 뒤에 치운다.
        private const float HideDelay = 0.45f;

        [SerializeField] private BoardTurnManager board;
        [SerializeField] private MiniGameRouletteOverlay roulette;
        [Tooltip("몇 라운드가 끝날 때마다 하는지")]
        [SerializeField, Min(1)] private int everyRounds = 4;
        [SerializeField] private Entry[] games;

        /// <summary>
        /// 서버에서 보드로 돌아온 뒤 한 번 부른다. clientId별 등수(1~4)와, 보상이 끝나면 부를 Action을 받는다.
        /// 비어 있으면 바로 다음 라운드로 넘어간다.
        /// </summary>
        public Action<IReadOnlyDictionary<ulong, int>, Action> RewardHandler;

        public override void OnNetworkSpawn()
        {
            if (IsServer) board.RoundHandler = OnRoundFinished;
        }

        public override void OnNetworkDespawn()
        {
            board.RoundHandler = null;
            StopAllCoroutines();
            roulette.HideImmediate();
        }

        private bool OnRoundFinished(int round, Action finish)
        {
            if (round % everyRounds != 0) return false;
            int players = 0;
            foreach (BoardTurnPlayer player in board.Players)
                if (board.IsPlaying(player)) players++;
            int[] choices = Enumerable.Range(0, games.Length).Where(i => games[i].game is IBoardMiniGame game && game.CanPlay(players)).ToArray();
            if (choices.Length == 0) return false;
            StartCoroutine(Run(choices, Random.Range(0, choices.Length), finish));
            return true;
        }

        private IEnumerator Run(int[] choices, int winner, Action finish)
        {
            SpinRpc(choices, winner, Random.Range(1, int.MaxValue));
            yield return new WaitForSecondsRealtime(roulette.TotalEstimatedDuration + 0.05f);

            Dictionary<ulong, int> places = null;
            yield return ((IBoardMiniGame)games[choices[winner]].game).Play((clients, ranks) => places = Place(clients, ranks));

            if (places != null && RewardHandler != null)
            {
                bool rewarded = false;
                RewardHandler(places, () => rewarded = true);
                while (!rewarded) yield return null;
            }
            finish();
        }

        // 탈락한 사람과 테스트용 더미는 뺀다.
        private Dictionary<ulong, int> Place(ulong[] clients, int[] ranks)
        {
            var places = new Dictionary<ulong, int>();
            foreach (BoardTurnPlayer player in board.Players)
            {
                int index = Array.IndexOf(clients, player.ClientId);
                if (index >= 0 && board.IsPlaying(player)) places[player.ClientId] = ranks[index];
            }
            return places;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SpinRpc(int[] choices, int winner, int seed) => StartCoroutine(Spin(choices, winner, seed));

        private IEnumerator Spin(int[] choices, int winner, int seed)
        {
            MiniGameRouletteEntry[] entries = choices.Select(i => new MiniGameRouletteEntry { displayName = games[i].name, thumbnail = games[i].picture }).ToArray();
            yield return roulette.PlayRouletteRoutine(entries, winner, seed);
            yield return new WaitForSecondsRealtime(HideDelay);
            roulette.HideImmediate();
        }
    }
}
