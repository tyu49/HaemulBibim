using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace HaemulBibim.Tyu.FinalResult
{
    public sealed class CyberConcertActionMenuUI : MonoBehaviour
    {
        private static readonly Color ExitBgColor = new Color(0.86f, 0.20f, 0.22f, 0.96f);
        private static readonly Color RematchNormalBgColor = new Color(0.46f, 0.85f, 0.28f, 0.96f);
        private static readonly Color RematchAgreedBgColor = new Color(0.34f, 0.78f, 0.18f, 0.98f);
        private static readonly Color RematchCountTextColor = new Color(0.56f, 0.98f, 0.36f, 1.0f);

        [Header("UI 스타일 참조")]
        [SerializeField] private Sprite roundedSprite;
        [SerializeField] private Font uiFont;
        [SerializeField] private float fadeInDuration = 0.25f;

        private GameObject canvasRoot;
        private CanvasGroup canvasGroup;
        private Image rematchInnerFill;
        private Text rematchCountLabel;
        private Action onExitClicked;
        private Action onRematchClicked;
        private Coroutine fadeRoutine;

        public bool IsShowing => canvasRoot != null;

        public void Show(int agreedCount, int totalCount, bool localAgreed, Action exitCallback, Action rematchCallback)
        {
            Hide();
            onExitClicked = exitCallback;
            onRematchClicked = rematchCallback;

            BuildUi();
            UpdateRematchCount(agreedCount, totalCount, localAgreed);
            fadeRoutine = StartCoroutine(FadeInRoutine());
        }

        public void UpdateRematchCount(int agreedCount, int totalCount, bool localAgreed)
        {
            if (rematchCountLabel != null)
                rematchCountLabel.text = $"{agreedCount} / {Mathf.Max(1, totalCount)}";

            if (rematchInnerFill != null)
                rematchInnerFill.color = localAgreed ? RematchAgreedBgColor : RematchNormalBgColor;
        }

        public void Hide()
        {
            if (fadeRoutine != null)
            {
                StopCoroutine(fadeRoutine);
                fadeRoutine = null;
            }

            if (canvasRoot != null)
            {
                Destroy(canvasRoot);
                canvasRoot = null;
            }

            canvasGroup = null;
            rematchInnerFill = null;
            rematchCountLabel = null;
        }

        private void OnDestroy()
        {
            Hide();
        }

        private void BuildUi()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var esObj = new GameObject("CyberConcertActionEventSystem");
                esObj.transform.SetParent(transform, false);
                esObj.AddComponent<EventSystem>();
                esObj.AddComponent<InputSystemUIInputModule>();
            }

            canvasRoot = new GameObject("ActionMenuCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            canvasRoot.transform.SetParent(transform, false);

            var canvas = canvasRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 125;

            var scaler = canvasRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGroup = canvasRoot.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;

            Font resolvedFont = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 오른쪽 아래 고정 컨테이너 (우측 중앙 EmotePanel 하단 여백에 겹치지 않게 배치)
            var containerObj = new GameObject("BottomRightContainer", typeof(RectTransform));
            containerObj.transform.SetParent(canvasRoot.transform, false);
            var containerRt = containerObj.GetComponent<RectTransform>();
            containerRt.anchorMin = new Vector2(1f, 0f);
            containerRt.anchorMax = new Vector2(1f, 0f);
            containerRt.pivot = new Vector2(1f, 0f);
            containerRt.anchoredPosition = new Vector2(-24f, 24f);
            containerRt.sizeDelta = new Vector2(360f, 146f);

            // 위쪽 버튼: 나가기 (빨간색 바탕 + 흰색 둥근 테두리)
            CreateStyledButton(
                containerObj.transform,
                "ExitButton",
                new Vector2(0f, 78f),
                new Vector2(236f, 62f),
                ExitBgColor,
                "나가기",
                resolvedFont,
                () => onExitClicked?.Invoke(),
                out _);

            // 아래쪽 버튼: 다시하기 (연두색 바탕 + 흰색 둥근 테두리)
            CreateStyledButton(
                containerObj.transform,
                "RematchButton",
                new Vector2(0f, 0f),
                new Vector2(236f, 62f),
                RematchNormalBgColor,
                "다시하기",
                resolvedFont,
                () => onRematchClicked?.Invoke(),
                out rematchInnerFill);

            // 다시하기 버튼 왼쪽 아래: 찬성 인원수 / 전체 인원수 (연두색 글씨 + 검은색 테두리)
            var countObj = new GameObject("RematchCountLabel", typeof(RectTransform), typeof(Text));
            countObj.transform.SetParent(containerObj.transform, false);
            var countRt = countObj.GetComponent<RectTransform>();
            countRt.anchorMin = new Vector2(1f, 0f);
            countRt.anchorMax = new Vector2(1f, 0f);
            countRt.pivot = new Vector2(1f, 0f);
            countRt.anchoredPosition = new Vector2(-248f, 4f);
            countRt.sizeDelta = new Vector2(130f, 38f);

            rematchCountLabel = countObj.GetComponent<Text>();
            rematchCountLabel.font = resolvedFont;
            rematchCountLabel.fontSize = 26;
            rematchCountLabel.fontStyle = FontStyle.Bold;
            rematchCountLabel.alignment = TextAnchor.LowerRight;
            rematchCountLabel.color = RematchCountTextColor;
            rematchCountLabel.raycastTarget = false;
            rematchCountLabel.text = "0 / 4";
            AddBlackTextOutline(countObj);
        }

        private void CreateStyledButton(
            Transform parent,
            string objName,
            Vector2 anchoredPos,
            Vector2 size,
            Color innerColor,
            string labelText,
            Font font,
            Action onClick,
            out Image innerFillImage)
        {
            // 바깥쪽 흰색 둥근 테두리 레이어
            var btnObj = new GameObject(objName, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);

            var rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var borderImg = btnObj.GetComponent<Image>();
            borderImg.color = Color.white;
            if (roundedSprite != null)
            {
                borderImg.sprite = roundedSprite;
                borderImg.type = Image.Type.Sliced;
            }

            // 안쪽 색상 채움 레이어
            var fillObj = new GameObject("InnerFill", typeof(RectTransform), typeof(Image));
            fillObj.transform.SetParent(btnObj.transform, false);
            var fillRt = fillObj.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(4f, 4f);
            fillRt.offsetMax = new Vector2(-4f, -4f);

            innerFillImage = fillObj.GetComponent<Image>();
            innerFillImage.color = innerColor;
            innerFillImage.raycastTarget = false;
            if (roundedSprite != null)
            {
                innerFillImage.sprite = roundedSprite;
                innerFillImage.type = Image.Type.Sliced;
            }

            var btn = btnObj.GetComponent<Button>();
            btn.targetGraphic = innerFillImage;
            var colors = btn.colors;
            colors.highlightedColor = new Color(1.10f, 1.10f, 1.10f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(() =>
            {
                onClick?.Invoke();
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(null);
            });

            // 흰색 글씨 + 검은색 테두리 라벨
            var textObj = new GameObject("Label", typeof(RectTransform), typeof(Text));
            textObj.transform.SetParent(btnObj.transform, false);
            var textRt = textObj.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(8f, 4f);
            textRt.offsetMax = new Vector2(-8f, -4f);

            var txt = textObj.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = 28;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.raycastTarget = false;
            txt.text = labelText;
            AddBlackTextOutline(textObj);
        }

        private static void AddBlackTextOutline(GameObject target)
        {
            var outlineA = target.AddComponent<Outline>();
            outlineA.effectColor = Color.black;
            outlineA.effectDistance = new Vector2(2f, -2f);
            outlineA.useGraphicAlpha = true;

            var outlineB = target.AddComponent<Outline>();
            outlineB.effectColor = Color.black;
            outlineB.effectDistance = new Vector2(-2f, 2f);
            outlineB.useGraphicAlpha = true;
        }

        private IEnumerator FadeInRoutine()
        {
            float dur = Mathf.Max(0.05f, fadeInDuration);
            float elapsed = 0f;
            while (elapsed < dur && canvasGroup != null)
            {
                elapsed += Time.unscaledDeltaTime;
                canvasGroup.alpha = Mathf.Clamp01(elapsed / dur);
                yield return null;
            }
            if (canvasGroup != null)
                canvasGroup.alpha = 1f;
            fadeRoutine = null;
        }
    }
}
