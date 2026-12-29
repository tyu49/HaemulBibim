using System;
using System.Collections.Generic;
using HaemulBibim.Board;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace HaemulBibim.Tyu.FinalResult
{
    public sealed class CyberConcertEmoteSelectorUI : MonoBehaviour
    {
        private static readonly Color PanelBgColor = new Color(0.10f, 0.13f, 0.22f, 0.92f);
        private static readonly Color CardNormalColor = new Color(0.24f, 0.31f, 0.48f, 1.0f);
        private static readonly Color CardSelectedColor = new Color(0.18f, 0.78f, 0.92f, 1.0f);

        [SerializeField] private float slideDistance = 620f;
        [SerializeField] private float slideDuration = 0.24f;

        private readonly List<Transform> choiceTransforms = new List<Transform>(16);
        private readonly List<Image> choiceBackgrounds = new List<Image>(16);

        private GameObject canvasRoot;
        private RectTransform panelRect;
        private CanvasGroup choicesGroup;
        private Vector2 panelHomePos;
        private float slideProgress;
        private bool isOpen;
        private bool canInteract;
        private int selectedIndex = -1;
        private Action<int, string> onDancePicked;

        public bool IsOpen => isOpen;

        public void Show(EmoteCatalog catalog, Sprite roundedSprite, int initialIndex, Action<int, string> onPicked)
        {
            if (catalog == null || catalog.Count == 0)
                return;

            Hide();
            onDancePicked = onPicked;
            selectedIndex = initialIndex;
            canInteract = true;

            BuildUi(catalog, roundedSprite);
            SetOpen(true);
        }

        public void Hide()
        {
            canInteract = false;
            isOpen = false;
            slideProgress = 0f;
            choiceTransforms.Clear();
            choiceBackgrounds.Clear();

            if (canvasRoot != null)
            {
                Destroy(canvasRoot);
                canvasRoot = null;
            }
            panelRect = null;
            choicesGroup = null;
        }

        public void SetSelectedIndex(int index)
        {
            selectedIndex = index;
            RefreshSelectionVisuals();
        }

        private void Update()
        {
            if (!canInteract || panelRect == null)
                return;

            UpdateSlideAnimation();
        }

        private void OnDestroy()
        {
            Hide();
        }

        private void SetOpen(bool open)
        {
            isOpen = open;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void BuildUi(EmoteCatalog catalog, Sprite roundedSprite)
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var esObj = new GameObject("CyberConcertEventSystem");
                esObj.transform.SetParent(transform, false);
                esObj.AddComponent<EventSystem>();
                esObj.AddComponent<InputSystemUIInputModule>();
            }

            canvasRoot = new GameObject("WinnerEmoteCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasRoot.transform.SetParent(transform, false);

            var canvas = canvasRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;

            var scaler = canvasRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 인게임 EmotePanel과 동일한 우측 중앙 도킹 둥근 패널
            var panelObj = new GameObject("EmotePanel", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            panelObj.transform.SetParent(canvasRoot.transform, false);
            panelRect = panelObj.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(1f, 0.5f);
            panelRect.anchorMax = new Vector2(1f, 0.5f);
            panelRect.pivot = new Vector2(1f, 0.5f);
            panelHomePos = new Vector2(-24f, 0f);
            panelRect.anchoredPosition = panelHomePos + Vector2.right * slideDistance;
            panelRect.sizeDelta = new Vector2(476f, 682f);

            var panelImg = panelObj.GetComponent<Image>();
            panelImg.color = PanelBgColor;
            if (roundedSprite != null)
            {
                panelImg.sprite = roundedSprite;
                panelImg.type = Image.Type.Sliced;
            }

            choicesGroup = panelObj.GetComponent<CanvasGroup>();
            choicesGroup.interactable = true;
            choicesGroup.blocksRaycasts = true;

            // 인게임 EmotePanel과 동일한 3열 정사각 아이콘 그리드 (136x136, 간격 12)
            var gridObj = new GameObject("ChoicesGrid", typeof(RectTransform), typeof(GridLayoutGroup));
            gridObj.transform.SetParent(panelObj.transform, false);
            var gridRt = gridObj.GetComponent<RectTransform>();
            gridRt.anchorMin = Vector2.zero;
            gridRt.anchorMax = Vector2.one;
            gridRt.offsetMin = new Vector2(22f, 22f);
            gridRt.offsetMax = new Vector2(-22f, -22f);

            var grid = gridObj.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(136f, 136f);
            grid.spacing = new Vector2(12f, 12f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.MiddleCenter;

            for (int i = 0; i < catalog.Count; i++)
            {
                EmoteCatalog.Entry entry = catalog[i];
                int capturedIdx = i;
                string capturedState = entry.state;

                var cardObj = new GameObject($"Emote_{entry.state}", typeof(RectTransform), typeof(Image), typeof(Button));
                cardObj.transform.SetParent(gridObj.transform, false);

                var cardImg = cardObj.GetComponent<Image>();
                cardImg.color = CardNormalColor;
                if (roundedSprite != null)
                {
                    cardImg.sprite = roundedSprite;
                    cardImg.type = Image.Type.Sliced;
                }

                var btn = cardObj.GetComponent<Button>();
                btn.targetGraphic = cardImg;
                var colors = btn.colors;
                colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
                colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
                btn.colors = colors;
                btn.onClick.AddListener(() => HandleChoiceClicked(capturedIdx, capturedState));

                var iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(cardObj.transform, false);
                var iconRt = iconObj.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0.5f, 0.5f);
                iconRt.anchorMax = new Vector2(0.5f, 0.5f);
                iconRt.pivot = new Vector2(0.5f, 0.5f);
                iconRt.anchoredPosition = Vector2.zero;
                iconRt.sizeDelta = new Vector2(122f, 122f);

                var iconImg = iconObj.GetComponent<Image>();
                iconImg.sprite = entry.icon;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;

                choiceTransforms.Add(cardObj.transform);
                choiceBackgrounds.Add(cardImg);
            }

            // 인게임 EmotePanel.FitGrid()와 동일하게 셀 높이가 영역을 넘으면 비례 축소
            int rows = Mathf.CeilToInt((float)catalog.Count / grid.constraintCount);
            float availableH = 682f - 44f - (rows - 1) * grid.spacing.y;
            if (availableH > 0f && availableH < rows * grid.cellSize.y)
            {
                float ratio = availableH / (rows * grid.cellSize.y);
                grid.cellSize *= ratio;
            }

            RefreshSelectionVisuals();
        }

        private void HandleChoiceClicked(int index, string stateName)
        {
            if (!isOpen)
                return;

            selectedIndex = index;
            RefreshSelectionVisuals();
            onDancePicked?.Invoke(index, stateName);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void RefreshSelectionVisuals()
        {
            for (int i = 0; i < choiceBackgrounds.Count; i++)
            {
                if (choiceBackgrounds[i] == null)
                    continue;
                choiceBackgrounds[i].color = (i == selectedIndex) ? CardSelectedColor : CardNormalColor;
            }
        }

        private void UpdateSlideAnimation()
        {
            float dur = Mathf.Max(0.05f, slideDuration);
            slideProgress = Mathf.MoveTowards(slideProgress, isOpen ? 1f : 0f, Time.unscaledDeltaTime / dur);

            bool shouldBeActive = slideProgress > 0f;
            if (panelRect.gameObject.activeSelf != shouldBeActive)
                panelRect.gameObject.SetActive(shouldBeActive);
            if (!shouldBeActive)
                return;

            if (choicesGroup != null)
                choicesGroup.blocksRaycasts = isOpen;

            // 인게임 EmotePanel과 동일한 슬라이드 커브 & 버튼 순차 팝인 스케일
            float t = slideProgress - 1f;
            panelRect.anchoredPosition = panelHomePos + new Vector2((2f * -t * t * t - t * t) * slideDistance, 0f);
            for (int i = 0; i < choiceTransforms.Count; i++)
            {
                float pop = Mathf.Clamp01(slideProgress * 2.2f - i * 0.08f) - 1f;
                float scale = Mathf.Max(0f, 1f + 2.7f * pop * pop * pop + 1.7f * pop * pop);
                choiceTransforms[i].localScale = Vector3.one * scale;
            }
        }
    }
}
