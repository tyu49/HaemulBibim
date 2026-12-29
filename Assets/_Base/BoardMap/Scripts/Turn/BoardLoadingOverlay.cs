using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 보드 씬에 도착한 뒤의 로딩. 내 준비가 끝났다고 서버에 알리고, 모두 모일 때까지의 상황을 LoadingScreen에 전한다.
    /// 화면 자체는 대기 씬에서 이미 켜진 LoadingScreen이 그린다.
    /// </summary>
    public sealed class BoardLoadingOverlay : MonoBehaviour
    {
        [SerializeField] private BoardTurnManager manager;
        [Tooltip("LoadingScreen으로 바뀌기 전에 쓰던 카드. 항상 꺼 둔다.")]
        [SerializeField] private GameObject overlayRoot;
        [SerializeField] private float minDisplaySeconds = 1.0f;

        private bool _reported;
        private bool _dismissed;
        private float _openTime;

        private void Start()
        {
            _openTime = Time.unscaledTime;
            if (overlayRoot != null)
                overlayRoot.SetActive(false);

            // 로비 없이 이 씬만 켜서 테스트할 때는 로컬 방 버튼을 가리지 않게 바로 숨긴다.
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            {
                HideOverlay();
                return;
            }

            if (manager == null)
                manager = FindFirstObjectByType<BoardTurnManager>();

            StartCoroutine(ReportLoadedRoutine());
        }

        private void Update()
        {
            if (_dismissed || manager == null || !manager.IsSpawned)
                return;

            if (manager.Phase.Value != BoardTurnPhase.Waiting ||
                (_reported && !manager.IsLoading.Value && Time.unscaledTime - _openTime >= minDisplaySeconds))
            {
                HideOverlay();
                return;
            }

            if (LoadingScreen.Current != null)
                LoadingScreen.Current.ShowWaiting(manager.LoadedCount.Value, Mathf.Max(1, manager.ExpectedCount.Value));
        }

        private IEnumerator ReportLoadedRoutine()
        {
            float waitElapsed = 0f;
            while ((manager == null || !manager.IsSpawned) && waitElapsed < 10f)
            {
                waitElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            yield return new WaitForEndOfFrame();

            if (manager == null || !manager.IsSpawned)
            {
                HideOverlay();
                yield break;
            }

            if (!manager.IsLoading.Value && manager.Phase.Value != BoardTurnPhase.Waiting)
            {
                HideOverlay();
                yield break;
            }

            while (Time.unscaledTime - _openTime < minDisplaySeconds)
                yield return null;

            _reported = true;
            manager.ReportSceneLoadedRpc();
        }

        private void HideOverlay()
        {
            _dismissed = true;
            if (LoadingScreen.Current != null)
                LoadingScreen.Current.Finish();
        }
    }
}
