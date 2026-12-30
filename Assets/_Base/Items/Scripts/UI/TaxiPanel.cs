using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>콜택시로 갈 건물을 고르는 창. 이름을 누르면 카메라가 그 건물을 보여 주고, 출발을 눌러야 아이템을 쓴다.</summary>
    public sealed class TaxiPanel : MonoBehaviour
    {
        private const int Columns = 4, Rows = 3;
        private static readonly Color Navy = new Color(0.13f, 0.16f, 0.24f), Paper = new Color(1f, 0.97f, 0.9f),
            Yellow = new Color(1f, 0.76f, 0.16f), Gray = new Color(0.6f, 0.62f, 0.68f), Ink = new Color(0.11f, 0.12f, 0.22f);
        private static TaxiPanel current;

        private readonly List<Image> buttons = new List<Image>();
        private readonly List<TextMeshProUGUI> labels = new List<TextMeshProUGUI>();
        private readonly List<int> stops = new List<int>();
        private BoardTurnManager board;
        private BoardTurnView view;
        private Func<bool> canUse;
        private Action<int> go;
        private Image goButton;
        private int picked;
        private float age;

        /// <summary>창이 떠 있는 동안에는 Space로 주사위를 굴리지 않는다.</summary>
        public static bool IsOpen => current != null && current.gameObject.activeSelf;

        public static TaxiPanel Create(BoardTurnManager board, Image look, TMP_FontAsset font, Func<bool> canUse, Action<int> go)
        {
            // 주사위 버튼(10)과 차례 띠를 덮고, 설정과 미니게임 창보다는 아래에 뜬다.
            var canvas = new GameObject("TaxiCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 13;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            Image back = Box("TaxiPanel", canvas.transform, look, Navy, new Vector2(860f, 400f), Vector2.zero);
            RectTransform rect = back.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 104f); // 남은 시간 표시 위

            var panel = back.gameObject.AddComponent<TaxiPanel>();
            panel.board = board;
            panel.canUse = canUse;
            panel.go = go;
            Label(rect, font, "어디로 갈까요?", 38f, Yellow, new Vector2(800f, 56f), new Vector2(0f, 160f));
            for (int i = 0; i < Columns * Rows; i++)
            {
                int index = i;
                var place = new Vector2((i % Columns - 1.5f) * 204f, 94f - i / Columns * 76f);
                Image button = Box($"Stop_{i + 1}", rect, look, Paper, new Vector2(194f, 66f), place);
                MakeButton(button, () => panel.Pick(index));
                panel.buttons.Add(button);
                panel.labels.Add(Label(button.rectTransform, font, "", 32f, Ink, new Vector2(178f, 60f), Vector2.zero));
            }

            panel.goButton = Box("Go", rect, look, Yellow, new Vector2(300f, 78f), new Vector2(110f, -146f));
            MakeButton(panel.goButton, panel.Go);
            Label(panel.goButton.rectTransform, font, "출발", 40f, Ink, new Vector2(280f, 70f), Vector2.zero);
            Image cancel = Box("Cancel", rect, look, Gray, new Vector2(200f, 78f), new Vector2(-160f, -146f));
            MakeButton(cancel, panel.Cancel);
            Label(cancel.rectTransform, font, "취소", 36f, Color.white, new Vector2(180f, 70f), Vector2.zero);
            back.gameObject.SetActive(false);
            return panel;
        }

        public void Open(int standingOn)
        {
            stops.Clear();
            BoardGraph graph = board.Maps[board.MapIndex.Value].Graph;
            for (int tile = 0; tile < graph.Count && stops.Count < buttons.Count; tile++)
            {
                if (tile == standingOn || !BoardTurnManager.TryGetTaxiStop(graph[tile], out string building)) continue;
                labels[stops.Count].text = building;
                stops.Add(tile);
            }
            for (int i = 0; i < buttons.Count; i++) buttons[i].gameObject.SetActive(i < stops.Count);

            if (view == null) view = FindAnyObjectByType<BoardTurnView>();
            current = this;
            age = 0f;
            gameObject.SetActive(true);
            Show(-1);
        }

        private void Pick(int index)
        {
            Show(index);
            view.PreviewTile(stops[index]);
        }

        private void Show(int index)
        {
            Unselect();
            picked = index;
            for (int i = 0; i < buttons.Count; i++) buttons[i].color = i == index ? Yellow : Paper;
            goButton.color = index < 0 ? Gray : Yellow;
            goButton.GetComponent<Button>().interactable = index >= 0;
        }

        private void Go()
        {
            Unselect();
            if (picked < 0) return;
            gameObject.SetActive(false);
            go(stops[picked]);
        }

        private void Cancel()
        {
            Unselect();
            gameObject.SetActive(false);
            view.PreviewTile(-1);
        }

        private void Update()
        {
            // 시간이 다 되어 주사위가 굴러갔으면 닫는다. 카메라는 주사위 연출이 이어받는다.
            if (!canUse())
            {
                gameObject.SetActive(false);
                return;
            }

            age += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(age / 0.28f) - 1f;
            transform.localScale = Vector3.one * Mathf.Max(0.001f, 1f + 2.7f * t * t * t + 1.7f * t * t);
        }

        // 버튼이 선택된 채로 남으면 Space가 버튼을 다시 누른다.
        private static void Unselect()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private static void MakeButton(Image image, Action click)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                HaemulAudio.Click();
                click();
            });
        }

        private static Image Box(string name, Transform parent, Image look, Color color, Vector2 size, Vector2 position)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = position;
            image.sprite = look.sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = look.pixelsPerUnitMultiplier;
            image.color = color;
            return image;
        }

        private static TextMeshProUGUI Label(RectTransform parent, TMP_FontAsset font, string message, float size, Color color, Vector2 area, Vector2 position)
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(parent, false);
            label.rectTransform.sizeDelta = area;
            label.rectTransform.anchoredPosition = position;
            label.font = font;
            label.enableAutoSizing = true;
            label.fontSizeMin = 18f;
            label.fontSizeMax = size;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.raycastTarget = false;
            label.text = message;
            return label;
        }
    }
}
