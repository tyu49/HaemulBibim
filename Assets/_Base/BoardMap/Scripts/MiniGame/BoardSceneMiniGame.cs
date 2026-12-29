using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HaemulBibim.HealthWalk;
using PrimeTween;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HaemulBibim.Board
{
    /// <summary>진행을 스스로 하는 미니게임 씬(ISceneMiniGame)을 보드 위에 열었다가, 순위가 나오면 닫고 돌아온다.</summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BoardSceneMiniGame : NetworkBehaviour, IBoardMiniGame
    {
        private const float CoverSeconds = 0.35f;

        [SerializeField] private BoardTurnManager board;
        [Tooltip("드나들 때 화면을 가리는 검은 판")]
        [SerializeField] private CanvasGroup cover;
        [SerializeField] private string sceneName;
        [SerializeField, Range(1, 4)] private int minPlayers = 2;
        [Tooltip("미니게임을 하는 동안 멈춰 둘 보드 쪽 스크립트")]
        [SerializeField] private Behaviour[] pausedOnBoard;
        [Tooltip("순위가 나온 뒤 보드로 돌아가기까지의 시간(초)")]
        [SerializeField] private float resultSeconds = 6f;
        [Tooltip("이 시간(초)이 지나도 끝나지 않으면 모두 공동 꼴찌로 끝낸다. 자리를 비운 사람 때문에 보드가 멈추지 않게 한다.")]
        [SerializeField] private float playTimeout = 300f;

        private readonly BoardCurtain curtain = new();
        private bool isSceneReady, isSceneClosed;

        public bool CanPlay(int playerCount) => playerCount >= minPlayers;

        private void Awake()
        {
            cover.alpha = 0f;
            cover.gameObject.SetActive(false);
        }

        public override void OnNetworkSpawn()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            if (!IsServer) return;
            NetworkManager.SceneManager.OnLoadEventCompleted += OnLoadCompleted;
            NetworkManager.SceneManager.OnUnloadEventCompleted += OnUnloadCompleted;
        }

        public override void OnNetworkDespawn()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (NetworkManager.SceneManager != null)
            {
                NetworkManager.SceneManager.OnLoadEventCompleted -= OnLoadCompleted;
                NetworkManager.SceneManager.OnUnloadEventCompleted -= OnUnloadCompleted;
            }
            StopAllCoroutines();
            if (!curtain.IsClosed) return;

            // 도중에 접속이 끊겨도 보드 씬이 남아 있으면 되돌려 놓는다.
            Scene game = SceneManager.GetSceneByName(sceneName);
            if (game.isLoaded) SceneManager.UnloadSceneAsync(game);
            ShowBoard();
            cover.gameObject.SetActive(false);
        }

        public IEnumerator Play(Action<ulong[], int[]> finished)
        {
            isSceneReady = isSceneClosed = false;
            CoverRpc();
            yield return new WaitForSecondsRealtime(CoverSeconds + 0.15f);
            SceneEventProgressStatus started = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
            if (started != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"{sceneName} 씬을 열지 못했습니다: {started}. Build Settings에 들어 있는지 확인하세요.", this);
                ReturnRpc();
                yield break;
            }
            yield return WaitUntil(() => isSceneReady, NetworkManager.NetworkConfig.LoadSceneTimeOut + 5f);
            Scene scene = SceneManager.GetSceneByName(sceneName);
            ISceneMiniGame game = scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<ISceneMiniGame>()).First(found => found != null);
            UncoverRpc();

            ulong[] clients = null;
            int[] ranks = null;
            yield return WaitUntil(() => game.TryGetRanks(out clients, out ranks), playTimeout);
            if (clients == null)
            {
                clients = Players().ToArray();
                ranks = Enumerable.Repeat(clients.Length, clients.Length).ToArray();
            }
            else yield return new WaitForSecondsRealtime(resultSeconds);

            CoverRpc();
            yield return new WaitForSecondsRealtime(CoverSeconds + 0.15f);
            if (scene.isLoaded && NetworkManager.SceneManager.UnloadScene(scene) == SceneEventProgressStatus.Started)
                yield return WaitUntil(() => isSceneClosed, 30f);
            ReturnRpc();
            yield return new WaitForSecondsRealtime(0.7f);
            finished(clients, ranks);
        }

        private static IEnumerator WaitUntil(Func<bool> done, float seconds)
        {
            double limit = Time.realtimeSinceStartupAsDouble + seconds;
            while (!done() && Time.realtimeSinceStartupAsDouble < limit) yield return null;
        }

        private IEnumerable<ulong> Players()
        {
            foreach (BoardTurnPlayer player in board.Players)
                if (board.IsPlaying(player)) yield return player.ClientId;
        }

        private void OnLoadCompleted(string loaded, LoadSceneMode _, List<ulong> __, List<ulong> ___) => isSceneReady |= loaded == sceneName;
        private void OnUnloadCompleted(string unloaded, LoadSceneMode _, List<ulong> __, List<ulong> ___) => isSceneClosed |= unloaded == sceneName;

        [Rpc(SendTo.ClientsAndHost)]
        private void CoverRpc()
        {
            cover.gameObject.SetActive(true);
            Tween.StopAll(cover);
            Tween.Alpha(cover, 1f, CoverSeconds, useUnscaledTime: true);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void UncoverRpc() => Uncover();

        [Rpc(SendTo.ClientsAndHost)]
        private void ReturnRpc()
        {
            ShowBoard();
            Uncover();
        }

        private void Uncover()
        {
            Tween.StopAll(cover);
            Tween.Alpha(cover, 0f, CoverSeconds, useUnscaledTime: true).OnComplete(cover.gameObject, target => target.SetActive(false));
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != sceneName || mode != LoadSceneMode.Additive) return;
            curtain.Close(gameObject.scene, gameObject, pausedOnBoard);
            SceneManager.SetActiveScene(scene);
        }

        private void ShowBoard()
        {
            if (!curtain.IsClosed) return;
            SceneManager.SetActiveScene(gameObject.scene);
            curtain.Open();
        }
    }
}
