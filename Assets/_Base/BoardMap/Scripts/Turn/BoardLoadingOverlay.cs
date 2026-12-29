using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    public sealed class BoardLoadingOverlay : MonoBehaviour
    {
        [SerializeField] private BoardTurnManager manager;
        [SerializeField] private GameObject overlayRoot;
        [SerializeField] private Text titleText;
        [SerializeField] private Text statusText;
        [SerializeField] private Image progressFill;
        [SerializeField] private float minDisplaySeconds = 1.0f;

        private bool _reported;
        private bool _dismissed;
        private float _dotTimer;
        private int _dotCount;
        private float _openTime;

        private void Start()
        {
            _openTime = Time.unscaledTime;

            // 로비 없이 이 씬만 켜서 테스트할 때는 로컬 방 버튼을 가리지 않게 바로 숨긴다.
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            {
                HideOverlay();
                return;
            }

            if (manager == null)
                manager = FindFirstObjectByType<BoardTurnManager>();

            if (overlayRoot != null)
                overlayRoot.SetActive(true);

            StartCoroutine(ReportLoadedRoutine());
        }

        private void Update()
        {
            if (_dismissed || overlayRoot == null || !overlayRoot.activeSelf)
                return;

            _dotTimer += Time.unscaledDeltaTime;
            if (_dotTimer >= 0.35f)
            {
                _dotTimer = 0f;
                _dotCount = (_dotCount + 1) % 4;
            }

            string dots = new string('.', _dotCount);

            if (manager == null || !manager.IsSpawned)
            {
                if (titleText != null)
                    titleText.text = $"맵을 불러오는 중{dots}";
                if (statusText != null)
                    statusText.text = "네트워크 상태를 동기화하고 있습니다...";
                if (progressFill != null)
                    progressFill.fillAmount = 0.25f;
                return;
            }

            if (manager.Phase.Value != BoardTurnPhase.Waiting ||
                (_reported && !manager.IsLoading.Value && Time.unscaledTime - _openTime >= minDisplaySeconds))
            {
                HideOverlay();
                return;
            }

            int loaded = manager.LoadedCount.Value;
            int expected = Mathf.Max(1, manager.ExpectedCount.Value);
            float ratio = Mathf.Clamp01(loaded / (float)expected);

            if (titleText != null)
                titleText.text = $"다른 플레이어 대기 중{dots}";
            if (statusText != null)
                statusText.text = $"맵 / UI / 캐릭터 로딩 완료: {loaded} / {expected}";
            if (progressFill != null)
                progressFill.fillAmount = Mathf.Lerp(progressFill.fillAmount, Mathf.Max(0.2f, ratio), Time.unscaledDeltaTime * 8f);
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
            if (overlayRoot != null)
                overlayRoot.SetActive(false);
        }
    }
}
