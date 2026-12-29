using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    public sealed class FiveSecondTimerIntroGuidePopup : MonoBehaviour
    {
        [Header("팝업 루트 및 페이드")]
        [SerializeField] private GameObject popupRoot;
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("이미지 및 문구")]
        [SerializeField] private Image controlsImage;
        [SerializeField] private Sprite controlsSprite;
        [SerializeField] private Image rulesImage;
        [SerializeField] private Sprite rulesSprite;
        [SerializeField] private Image progressFillImage;
        [SerializeField] private Text countdownText;

        [Header("표시 시간 설정")]
        [SerializeField] private float displayDuration = 5.0f;
        [SerializeField] private float fadeOutDuration = 0.35f;
        [SerializeField] private bool waitForIntroCamera = true;

        private Coroutine showRoutine;
        private bool isShowing;

        public static FiveSecondTimerIntroGuidePopup Instance { get; private set; }
        public bool IsShowing => isShowing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            ApplySprites();
            HideImmediate();
        }

        private void Start()
        {
            if (showRoutine != null)
                StopCoroutine(showRoutine);
            showRoutine = StartCoroutine(ShowSequenceRoutine());
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private IEnumerator ShowSequenceRoutine()
        {
            // 인트로 카메라 컷씬이 진행 중이면 끝난 뒤에 가이드 팝업을 표시
            if (waitForIntroCamera)
            {
                yield return null;
                while (FiveSecondTimerIntroCamera.Instance != null && FiveSecondTimerIntroCamera.Instance.IsPlaying)
                    yield return null;
            }

            isShowing = true;
            ApplySprites();
            FiveSecondTimerAudio.Instance?.PlayGuideOpen();

            if (popupRoot != null)
                popupRoot.SetActive(true);
            if (canvasGroup != null)
                canvasGroup.alpha = 1f;

            float safeDuration = Mathf.Max(0.5f, displayDuration);
            float elapsed = 0f;
            while (elapsed < safeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float remaining = Mathf.Max(0f, safeDuration - elapsed);
                float ratio = Mathf.Clamp01(remaining / safeDuration);

                if (progressFillImage != null)
                    progressFillImage.fillAmount = ratio;
                if (countdownText != null)
                    countdownText.text = $"{Mathf.Max(1, Mathf.CeilToInt(remaining))}초 후 시작";

                yield return null;
            }

            float safeFade = Mathf.Max(0.05f, fadeOutDuration);
            float fadeElapsed = 0f;
            while (fadeElapsed < safeFade)
            {
                fadeElapsed += Time.unscaledDeltaTime;
                float alpha = 1f - Mathf.Clamp01(fadeElapsed / safeFade);
                if (canvasGroup != null)
                    canvasGroup.alpha = alpha;
                yield return null;
            }

            HideImmediate();
            showRoutine = null;
        }

        private void ApplySprites()
        {
            if (controlsImage != null && controlsSprite != null)
                controlsImage.sprite = controlsSprite;
            if (rulesImage != null && rulesSprite != null)
                rulesImage.sprite = rulesSprite;
        }

        private void HideImmediate()
        {
            isShowing = false;
            if (canvasGroup != null)
                canvasGroup.alpha = 0f;
            if (popupRoot != null)
                popupRoot.SetActive(false);
        }
    }
}
