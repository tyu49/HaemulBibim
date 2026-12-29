using System.Collections;
using System.Collections.Generic;
using HaemulBibim.Tyu.MiniGame.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Tyu.MiniGame.Roulette
{
    public sealed class MiniGameRouletteOverlay : MonoBehaviour
    {
        [Header("팝업 스타일")]
        [SerializeField] private TMP_FontAsset labelFont;
        [SerializeField] private string headerText = "미니게임 추첨";
        [SerializeField] private Color backdropColor = new Color(0.04f, 0.05f, 0.09f, 0.76f);
        [SerializeField] private Color frameBackgroundColor = new Color(0.11f, 0.13f, 0.19f, 0.98f);
        [SerializeField] private Color frameBorderColor = new Color(0.98f, 0.78f, 0.28f, 1f);
        [SerializeField] private Color highlightBorderColor = new Color(1f, 0.86f, 0.34f, 1f);
        [SerializeField] private Vector2 popupSize = new Vector2(920f, 670f);
        [SerializeField] private Vector2 cardSize = new Vector2(760f, 428f);
        [SerializeField] private float slotGap = 24f;
        [SerializeField] private int canvasSortingOrder = 9990;

        [Header("룰렛 연출 타이밍")]
        [SerializeField] private float popupIntroDuration = 0.22f;
        [SerializeField] private float spinDuration = 2.4f;
        [SerializeField] private int minSpinSteps = 16;
        [SerializeField] private int maxSpinSteps = 22;
        [SerializeField] private float bounceDuration = 0.75f;
        [SerializeField] private float bounceHoldDuration = 0.45f;
        [SerializeField] private float bouncePeakScale = 1.14f;
        [SerializeField] private float bounceDipScale = 0.93f;
        [SerializeField] private float bounceSecondPeakScale = 1.06f;

        [Header("사운드")]
        [SerializeField, Range(0f, 1.5f)] private float masterVolume = 0.85f;
        [SerializeField] private AudioClip popupOpenClip;
        [SerializeField] private AudioClip spinTickClip;
        [SerializeField] private AudioClip winnerBounceClip;

        private Canvas overlayCanvas;
        private MiniGameAudioChannel audioChannel;
        private CanvasGroup rootCanvasGroup;
        private RectTransform popupFrameRect;
        private RectTransform viewportRect;
        private RectTransform reelStripRect;
        private RectTransform highlightCardRect;
        private UnityEngine.UI.Image highlightImage;
        private UnityEngine.UI.Image highlightBorderImage;
        private TMP_Text headerLabel;
        private TMP_Text footerLabel;

        private readonly List<RectTransform> spawnedSlots = new List<RectTransform>();
        private Coroutine activeRoutine;
        private bool isPlaying;

        public bool IsPlaying => isPlaying;
        public MiniGameTarget LastSelectedTarget { get; private set; } = MiniGameTarget.None;
        public float TotalEstimatedDuration =>
            Mathf.Max(0.05f, popupIntroDuration)
            + Mathf.Max(0.2f, spinDuration)
            + Mathf.Max(0.15f, bounceDuration)
            + Mathf.Max(0f, bounceHoldDuration);

        private void Awake()
        {
            EnsureOverlay();
            EnsureAudioChannel();
            HideImmediate();
        }

        public void HideImmediate()
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }

            isPlaying = false;
            audioChannel?.StopTickAudio();
            ClearReelSlots();

            if (highlightCardRect != null)
                highlightCardRect.gameObject.SetActive(false);

            if (overlayCanvas != null)
            {
                overlayCanvas.enabled = false;
                overlayCanvas.gameObject.SetActive(false);
            }
        }

        public IEnumerator PlayRouletteRoutine(
            IReadOnlyList<MiniGameRouletteEntry> entries,
            MiniGameTarget selectedTarget,
            int seed)
        {
            if (entries == null || entries.Count == 0)
                yield break;

            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }

            yield return RunRouletteSequence(entries, selectedTarget, seed);
        }

        public Coroutine StartRoulette(
            IReadOnlyList<MiniGameRouletteEntry> entries,
            MiniGameTarget selectedTarget,
            int seed)
        {
            HideImmediate();
            activeRoutine = StartCoroutine(RunRouletteSequence(entries, selectedTarget, seed));
            return activeRoutine;
        }

        private IEnumerator RunRouletteSequence(
            IReadOnlyList<MiniGameRouletteEntry> entries,
            MiniGameTarget selectedTarget,
            int seed)
        {
            isPlaying = true;
            EnsureOverlay();
            EnsureAudioChannel();

            int selectedIndex = FindEntryIndex(entries, selectedTarget);
            if (selectedIndex < 0)
                selectedIndex = 0;

            MiniGameRouletteEntry winner = entries[selectedIndex];
            LastSelectedTarget = winner.target;
            System.Random rng = new System.Random(seed);
            int stepCount = rng.Next(Mathf.Max(4, minSpinSteps), Mathf.Max(minSpinSteps + 1, maxSpinSteps + 1));
            int startIndex = rng.Next(0, entries.Count);

            float slotPitch = cardSize.y + slotGap;
            List<MiniGameRouletteEntry> sequence = BuildReelSequence(entries, startIndex, selectedIndex, stepCount);
            PopulateReelSlots(sequence, slotPitch);

            overlayCanvas.gameObject.SetActive(true);
            overlayCanvas.enabled = true;
            rootCanvasGroup.alpha = 0f;
            popupFrameRect.localScale = Vector3.one * 0.86f;
            reelStripRect.anchoredPosition = Vector2.zero;
            highlightCardRect.gameObject.SetActive(false);

            if (headerLabel != null)
                headerLabel.text = headerText;

            if (footerLabel != null)
                footerLabel.text = sequence[0].displayName;

            if (popupOpenClip != null)
                audioChannel?.PlaySfx(popupOpenClip, Mathf.Clamp01(0.8f * masterVolume), 1f, maxDuration: 0.9f);

            // 1. 팝업 등장 연출
            float introElapsed = 0f;
            float safeIntro = Mathf.Max(0.05f, popupIntroDuration);
            while (introElapsed < safeIntro)
            {
                introElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(introElapsed / safeIntro);
                rootCanvasGroup.alpha = t;
                float scale = Mathf.LerpUnclamped(0.86f, 1f, EaseOutBack(t));
                popupFrameRect.localScale = new Vector3(scale, scale, 1f);
                yield return null;
            }

            rootCanvasGroup.alpha = 1f;
            popupFrameRect.localScale = Vector3.one;

            // 2. 위에서 아래로 스크롤 회전 후 감속 정지
            float totalDistance = stepCount * slotPitch;
            float spinElapsed = 0f;
            float safeSpin = Mathf.Max(0.2f, spinDuration);
            int lastShownSlot = -1;

            while (spinElapsed < safeSpin)
            {
                spinElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(spinElapsed / safeSpin);
                float eased = EaseOutQuart(t);
                float offset = eased * totalDistance;

                // 양수 Y에 쌓아둔 슬롯을 음수 방향으로 내려 위→아래 스크롤을 만든다.
                reelStripRect.anchoredPosition = new Vector2(0f, -offset);

                int currentSlot = Mathf.Clamp(Mathf.RoundToInt(offset / slotPitch), 0, sequence.Count - 1);
                if (currentSlot != lastShownSlot)
                {
                    lastShownSlot = currentSlot;
                    if (footerLabel != null)
                        footerLabel.text = sequence[currentSlot].displayName;

                    if (spinTickClip != null)
                        audioChannel?.PlayTick(spinTickClip, Mathf.Clamp01(0.65f * masterVolume), Mathf.Lerp(1.18f, 0.92f, eased), maxDuration: 0.12f);
                }

                yield return null;
            }

            reelStripRect.anchoredPosition = new Vector2(0f, -totalDistance);
            if (footerLabel != null)
                footerLabel.text = winner.displayName;

            if (winnerBounceClip != null)
                audioChannel?.PlaySfx(winnerBounceClip, Mathf.Clamp01(0.95f * masterVolume), 1f, maxDuration: 1.0f);

            // 3. 마스크 바깥 강조 카드를 활성화해 확대/축소 바운스 강조 연출
            highlightImage.sprite = winner.thumbnail;
            highlightImage.color = winner.thumbnail != null ? Color.white : new Color(0.22f, 0.25f, 0.34f, 1f);
            highlightImage.preserveAspect = false;
            highlightCardRect.localScale = Vector3.one;
            highlightCardRect.gameObject.SetActive(true);

            float bounceElapsed = 0f;
            float safeBounce = Mathf.Max(0.15f, bounceDuration);
            while (bounceElapsed < safeBounce)
            {
                bounceElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(bounceElapsed / safeBounce);
                float scale = EvaluateBounceScale(t);
                highlightCardRect.localScale = new Vector3(scale, scale, 1f);

                if (highlightBorderImage != null)
                {
                    float glow = 0.65f + 0.35f * Mathf.Sin(t * Mathf.PI * 3f);
                    Color c = highlightBorderColor;
                    c.a = Mathf.Clamp01(glow);
                    highlightBorderImage.color = c;
                }

                yield return null;
            }

            highlightCardRect.localScale = Vector3.one;
            if (highlightBorderImage != null)
                highlightBorderImage.color = highlightBorderColor;

            if (bounceHoldDuration > 0f)
                yield return new WaitForSecondsRealtime(bounceHoldDuration);

            isPlaying = false;
            activeRoutine = null;
        }

        private List<MiniGameRouletteEntry> BuildReelSequence(
            IReadOnlyList<MiniGameRouletteEntry> entries,
            int startIndex,
            int winnerIndex,
            int stepCount)
        {
            List<MiniGameRouletteEntry> result = new List<MiniGameRouletteEntry>(stepCount + 1);
            int count = entries.Count;

            for (int i = 0; i < stepCount; i++)
            {
                int idx = (startIndex + i) % count;
                result.Add(entries[idx]);
            }

            // 마지막 칸은 반드시 당첨 미니게임으로 배치한다.
            if (count > 1 && result.Count > 0 && result[result.Count - 1].target == entries[winnerIndex].target)
            {
                int altIdx = (winnerIndex + 1) % count;
                result[result.Count - 1] = entries[altIdx];
            }

            result.Add(entries[winnerIndex]);
            return result;
        }

        private void PopulateReelSlots(IReadOnlyList<MiniGameRouletteEntry> sequence, float slotPitch)
        {
            ClearReelSlots();

            for (int i = 0; i < sequence.Count; i++)
            {
                MiniGameRouletteEntry entry = sequence[i];
                GameObject slotObj = new GameObject($"Slot_{i}_{entry.target}", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
                slotObj.transform.SetParent(reelStripRect, false);

                RectTransform slotRect = slotObj.GetComponent<RectTransform>();
                slotRect.anchorMin = new Vector2(0.5f, 0.5f);
                slotRect.anchorMax = new Vector2(0.5f, 0.5f);
                slotRect.pivot = new Vector2(0.5f, 0.5f);
                slotRect.sizeDelta = cardSize;
                slotRect.anchoredPosition = new Vector2(0f, i * slotPitch);

                UnityEngine.UI.Image slotImage = slotObj.GetComponent<UnityEngine.UI.Image>();
                slotImage.sprite = entry.thumbnail;
                slotImage.color = entry.thumbnail != null ? Color.white : new Color(0.22f, 0.25f, 0.34f, 1f);
                slotImage.preserveAspect = false;
                slotImage.raycastTarget = false;

                spawnedSlots.Add(slotRect);
            }
        }

        private void ClearReelSlots()
        {
            for (int i = 0; i < spawnedSlots.Count; i++)
            {
                if (spawnedSlots[i] != null)
                    Destroy(spawnedSlots[i].gameObject);
            }

            spawnedSlots.Clear();
        }

        private void EnsureAudioChannel()
        {
            if (audioChannel == null)
                audioChannel = GetComponent<MiniGameAudioChannel>();

            if (audioChannel == null)
                audioChannel = gameObject.AddComponent<MiniGameAudioChannel>();

            audioChannel.Initialize(sfxPoolSize: 4, deathPoolSize: 2);
        }

        private void EnsureOverlay()
        {
            if (overlayCanvas != null)
                return;

            GameObject canvasObj = new GameObject(
                "MiniGameRouletteCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(CanvasGroup));
            canvasObj.transform.SetParent(transform, false);

            overlayCanvas = canvasObj.GetComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = canvasSortingOrder;

            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            rootCanvasGroup = canvasObj.GetComponent<CanvasGroup>();
            rootCanvasGroup.blocksRaycasts = true;
            rootCanvasGroup.interactable = false;

            // 반투명 딤드 배경
            GameObject backdropObj = new GameObject("DimBackdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            backdropObj.transform.SetParent(canvasObj.transform, false);
            RectTransform backdropRect = backdropObj.GetComponent<RectTransform>();
            StretchFull(backdropRect);
            UnityEngine.UI.Image backdropImage = backdropObj.GetComponent<UnityEngine.UI.Image>();
            backdropImage.color = backdropColor;
            backdropImage.raycastTarget = true;

            // 중앙 팝업 카드 프레임 (외곽 테두리)
            GameObject popupObj = new GameObject("PopupFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            popupObj.transform.SetParent(canvasObj.transform, false);
            popupFrameRect = popupObj.GetComponent<RectTransform>();
            popupFrameRect.anchorMin = new Vector2(0.5f, 0.5f);
            popupFrameRect.anchorMax = new Vector2(0.5f, 0.5f);
            popupFrameRect.pivot = new Vector2(0.5f, 0.5f);
            popupFrameRect.sizeDelta = popupSize;
            popupFrameRect.anchoredPosition = Vector2.zero;

            UnityEngine.UI.Image borderImage = popupObj.GetComponent<UnityEngine.UI.Image>();
            borderImage.color = frameBorderColor;
            borderImage.raycastTarget = false;

            // 내부 본체 배경
            GameObject innerBgObj = new GameObject("InnerBackground", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            innerBgObj.transform.SetParent(popupObj.transform, false);
            RectTransform innerBgRect = innerBgObj.GetComponent<RectTransform>();
            StretchFull(innerBgRect, 6f);
            UnityEngine.UI.Image innerBgImage = innerBgObj.GetComponent<UnityEngine.UI.Image>();
            innerBgImage.color = frameBackgroundColor;
            innerBgImage.raycastTarget = false;

            // 상단 타이틀
            headerLabel = CreateLabel(
                "HeaderLabel",
                popupObj.transform,
                headerText,
                34f,
                FontStyles.Bold,
                new Color(1f, 0.92f, 0.62f, 1f));
            RectTransform headerRect = headerLabel.rectTransform;
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.sizeDelta = new Vector2(-48f, 64f);
            headerRect.anchoredPosition = new Vector2(0f, -20f);

            // 룰렛 뷰포트 (RectMask2D로 위/아래 클리핑)
            GameObject viewportObj = new GameObject(
                "RouletteViewport",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image),
                typeof(UnityEngine.UI.RectMask2D));
            viewportObj.transform.SetParent(popupObj.transform, false);
            viewportRect = viewportObj.GetComponent<RectTransform>();
            viewportRect.anchorMin = new Vector2(0.5f, 0.5f);
            viewportRect.anchorMax = new Vector2(0.5f, 0.5f);
            viewportRect.pivot = new Vector2(0.5f, 0.5f);
            viewportRect.sizeDelta = cardSize;
            viewportRect.anchoredPosition = new Vector2(0f, -2f);

            UnityEngine.UI.Image viewportBg = viewportObj.GetComponent<UnityEngine.UI.Image>();
            viewportBg.color = new Color(0.05f, 0.06f, 0.09f, 1f);
            viewportBg.raycastTarget = false;

            // 세로 스크롤 스트립
            GameObject stripObj = new GameObject("ReelStrip", typeof(RectTransform));
            stripObj.transform.SetParent(viewportObj.transform, false);
            reelStripRect = stripObj.GetComponent<RectTransform>();
            reelStripRect.anchorMin = new Vector2(0.5f, 0.5f);
            reelStripRect.anchorMax = new Vector2(0.5f, 0.5f);
            reelStripRect.pivot = new Vector2(0.5f, 0.5f);
            reelStripRect.sizeDelta = cardSize;
            reelStripRect.anchoredPosition = Vector2.zero;

            // 바운스 강조용 카드 (마스크 바깥에 배치해 확대 시 잘리지 않도록 처리)
            GameObject highlightObj = new GameObject("WinnerHighlightCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            highlightObj.transform.SetParent(popupObj.transform, false);
            highlightCardRect = highlightObj.GetComponent<RectTransform>();
            highlightCardRect.anchorMin = new Vector2(0.5f, 0.5f);
            highlightCardRect.anchorMax = new Vector2(0.5f, 0.5f);
            highlightCardRect.pivot = new Vector2(0.5f, 0.5f);
            highlightCardRect.sizeDelta = cardSize + new Vector2(14f, 14f);
            highlightCardRect.anchoredPosition = viewportRect.anchoredPosition;

            highlightBorderImage = highlightObj.GetComponent<UnityEngine.UI.Image>();
            highlightBorderImage.color = highlightBorderColor;
            highlightBorderImage.raycastTarget = false;

            GameObject highlightImgObj = new GameObject("WinnerImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            highlightImgObj.transform.SetParent(highlightObj.transform, false);
            RectTransform highlightImgRect = highlightImgObj.GetComponent<RectTransform>();
            StretchFull(highlightImgRect, 7f);
            highlightImage = highlightImgObj.GetComponent<UnityEngine.UI.Image>();
            highlightImage.raycastTarget = false;

            highlightObj.SetActive(false);

            // 하단 미니게임 이름 라벨
            footerLabel = CreateLabel(
                "FooterLabel",
                popupObj.transform,
                string.Empty,
                30f,
                FontStyles.Bold,
                Color.white);
            RectTransform footerRect = footerLabel.rectTransform;
            footerRect.anchorMin = new Vector2(0f, 0f);
            footerRect.anchorMax = new Vector2(1f, 0f);
            footerRect.pivot = new Vector2(0.5f, 0f);
            footerRect.sizeDelta = new Vector2(-48f, 60f);
            footerRect.anchoredPosition = new Vector2(0f, 20f);

            overlayCanvas.enabled = false;
            overlayCanvas.gameObject.SetActive(false);
        }

        private TMP_Text CreateLabel(
            string objectName,
            Transform parent,
            string text,
            float fontSize,
            FontStyles style,
            Color color)
        {
            GameObject labelObj = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            labelObj.transform.SetParent(parent, false);

            TextMeshProUGUI tmp = labelObj.GetComponent<TextMeshProUGUI>();
            if (labelFont != null)
                tmp.font = labelFont;
            else if (TMP_Settings.defaultFontAsset != null)
                tmp.font = TMP_Settings.defaultFontAsset;

            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }

        private float EvaluateBounceScale(float t)
        {
            if (t < 0.30f)
            {
                float p = t / 0.30f;
                return Mathf.Lerp(1f, bouncePeakScale, EaseOutQuad(p));
            }

            if (t < 0.58f)
            {
                float p = (t - 0.30f) / 0.28f;
                return Mathf.Lerp(bouncePeakScale, bounceDipScale, EaseInOutSine(p));
            }

            if (t < 0.80f)
            {
                float p = (t - 0.58f) / 0.22f;
                return Mathf.Lerp(bounceDipScale, bounceSecondPeakScale, EaseInOutSine(p));
            }

            float finalP = (t - 0.80f) / 0.20f;
            return Mathf.Lerp(bounceSecondPeakScale, 1f, EaseOutQuad(finalP));
        }

        private static int FindEntryIndex(IReadOnlyList<MiniGameRouletteEntry> entries, MiniGameTarget target)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].target == target)
                    return i;
            }

            return -1;
        }

        private static void StretchFull(RectTransform rect, float padding = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(padding, padding);
            rect.offsetMax = new Vector2(-padding, -padding);
        }

        private static float EaseOutQuart(float t)
        {
            float inv = 1f - t;
            return 1f - inv * inv * inv * inv;
        }

        private static float EaseOutQuad(float t)
        {
            float inv = 1f - t;
            return 1f - inv * inv;
        }

        private static float EaseInOutSine(float t)
        {
            return -(Mathf.Cos(Mathf.PI * t) - 1f) * 0.5f;
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float x = t - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }
    }
}
