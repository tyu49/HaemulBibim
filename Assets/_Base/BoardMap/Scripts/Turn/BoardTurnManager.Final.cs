using System.Collections.Generic;
using System.Linq;
using BoardGameRelayLobby;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HaemulBibim.Board
{
    // 한 판의 끝. 마지막 맵의 라운드를 다 돌았거나 남은 사람이 없으면 순위를 정하고 결산 씬으로 간다.
    public sealed partial class BoardTurnManager
    {
        // "게임 종료!" 배너가 지나가는 시간
        private const float MatchEndSeconds = 1.9f;

        private bool IsLastRoundDone => !HasNextMap && rules.Round - MapStartRound.Value >= roundsPerMap;

        private void EndMatch()
        {
            if (Phase.Value == BoardTurnPhase.MatchEnd) return;
            sequence++;
            eventRunning = false;
            FinalStandings.Set(RankPlayers(), gameObject.scene.name);
            if (gameManager != null) gameManager.GameEnd();
            Remaining.Value = 0;
            Enter(BoardTurnPhase.MatchEnd, MatchEndSeconds);
        }

        private void OpenFinalResult()
        {
            SceneEventProgressStatus started = NetworkManager.SceneManager.LoadScene(FinalStandings.SceneName, LoadSceneMode.Single);
            if (started != SceneEventProgressStatus.Started)
                Debug.LogWarning($"결산 씬을 열지 못해 다시 시도합니다: {started}", this);
            // 여는 동안 다시 부르지 않고, 실패했으면 잠시 뒤 다시 연다.
            Deadline.Value = NetworkManager.ServerTime.Time + (started == SceneEventProgressStatus.Started ? 60f : 2f);
        }

        /// <summary>탈락하지 않은 사람, 총재산, 스탯 합, 차례가 빠른 순서로 줄을 세운다.</summary>
        private FinalStanding[] RankPlayers()
        {
            var bank = FindAnyObjectByType<BoardBank>();
            var players = new List<BoardTurnPlayer>();
            foreach (BoardTurnPlayer player in Players) players.Add(player);

            return players
                .OrderByDescending(IsPlaying)
                .ThenByDescending(AssetsOf)
                .ThenByDescending(player => StatSum(player.ClientId))
                .ThenBy(player => player.Slot)
                .Select(player => new FinalStanding
                {
                    ClientId = player.ClientId,
                    Name = player.Name,
                    Assets = AssetsOf(player),
                    Look = LookOf(player)
                })
                .ToArray();

            int AssetsOf(BoardTurnPlayer player) =>
                (status != null ? status.GetMoney(player.ClientId) : 0) + (bank != null ? bank.NetOf(player.ClientId) : 0);
        }

        private int StatSum(ulong clientId)
        {
            if (status == null) return 0;
            PlayerStats stats = status.StatsOf(clientId);
            return stats.Health + stats.Strength + stats.Intelligence + stats.Luck;
        }

        private static PlayerLook LookOf(BoardTurnPlayer player)
        {
            LobbyNetworkState lobby = LobbyNetworkState.Instance;
            return lobby != null && lobby.TryGetLook(player.ClientId, out PlayerLook look)
                ? look
                : new PlayerLook { Body = player.Slot };
        }

        [ContextMenu("바로 결산으로 (테스트, Play 중 방장만)")]
        public void SkipToFinalResult()
        {
            if (IsSpawned && IsServer && (Phase.Value == BoardTurnPhase.TurnStart || Phase.Value == BoardTurnPhase.WaitForRoll)) EndMatch();
        }
    }
}
