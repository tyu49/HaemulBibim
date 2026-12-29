using System;
using UnityEngine;
using UnityEngine.UI;
using static KHGCareerCatalog;

namespace HaemulBibim.Board
{
    // 직업 후보와 개인 스탯은 서버가 해당 플레이어에게만 보낸다.
    internal sealed class BoardCareerPanel
    {
        private static readonly Color32 Ink = new(46, 29, 44, 255), Paper = new(255, 246, 215, 255),
            Gold = new(255, 206, 59, 255), Mint = new(66, 224, 189, 255);
        private readonly Font font;
        private readonly Sprite round;
        private readonly Sprite[] statIcons;
        private readonly RectTransform root;
        private RectTransform panel;
        private Text timer;
        private double until;
        private int seconds;

        public BoardCareerPanel(Transform parent, Font font, Sprite round, Sprite[] icons)
        {
            this.font = font;
            this.round = round;
            statIcons = icons;
            root = new GameObject("CareerCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 12500;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0.06f, 0.04f, 0.12f, 0.56f);
        }

        private RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        private RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var r = Rect(parent, name, x, y, w, h);
            var image = r.gameObject.AddComponent<Image>();
            image.sprite = round;
            image.type = Image.Type.Sliced;
            image.color = color;
            return r;
        }

        private Text Label(Transform parent, string value, float x, float y, float width, int size, Color color,
            TextAnchor align = TextAnchor.MiddleCenter)
        {
            var t = Rect(parent, "Label", x, y, width, size * 1.65f).gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 16;
            t.resizeTextMaxSize = size;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.raycastTarget = false;
            t.color = color;
            t.text = value;
            return t;
        }

        private void Begin(float width, float height, double end)
        {
            Hide();
            root.gameObject.SetActive(true);
            until = end;
            panel = Box(root, "Career", 0, 0, width, height, Ink);
        }

        public void Notice(string title, string message, double end)
        {
            Begin(920, 228, end);
            Label(panel, title, 0, 44, 850, 48, Gold);
            Label(panel, message, 0, -40, 858, 34, Paper);
        }

        public void Show(string title, int[] options, int amount, PlayerStats stats, bool employed,
            double end, Action<int> submit)
        {
            bool hiring = amount == 0;
            int cols = Mathf.Min(options.Length, 3);
            int rows = (options.Length + cols - 1) / cols;
            float height = 246 + 125 * rows;
            float width = Mathf.Max(850, cols * 366 + 72);
            Begin(width, height, end);
            float top = height / 2;
            Label(panel, title, 0, top - 57, width - 96, 52, Gold, TextAnchor.MiddleLeft);
            timer = Label(panel, "30초", width / 2 - 119, top - 58, 140, 32, Paper, TextAnchor.MiddleRight);
            seconds = -1;
            Label(panel, $"건강  {stats.Health}      근력  {stats.Strength}      지능  {stats.Intelligence}",
                0, top - 121, width - 96, 29, Mint, TextAnchor.MiddleLeft);

            for (int i = 0; i < options.Length; i++)
            {
                int value = options[i];
                int count = Mathf.Min(cols, options.Length - i / cols * cols);
                float x = (i % cols - (count - 1) / 2f) * 366;
                float y = top - 208 - (i / cols) * 125;
                var job = hiring ? FindJob((Career)value) : null;
                StatType type = hiring ? job.Stat : (StatType)value;
                string heading = hiring ? job.Name : $"{StatName(type)}  +{amount}";
                string detail = hiring ? $"월급 {job.Pay}만 원"
                    : $"{stats[type]}  →  {Math.Min(KHGStats.Maximum, stats[type] + amount)}";
                var tile = Box(panel, heading, x, y, 349, 108, Paper);
                var icon = Rect(tile, "Stat", -142, 19, 40, 40).gameObject.AddComponent<Image>();
                icon.sprite = statIcons[(int)type];
                icon.raycastTarget = false;
                Label(tile, heading, 14, 19, 263, 33, Ink);
                Label(tile, detail, 0, -23, 312, 23, new Color32(97, 65, 60, 255));
                Bind(tile, value, submit);
            }
            if (hiring)
            {
                var skip = Box(panel, "Skip", 0, -top + 56, 320, 68, Mint);
                Label(skip, employed ? "현재 직업 유지" : "다음에 선택", 0, 0, 290, 30, Ink);
                Bind(skip, -1, submit);
            }
            else Label(panel, "시간이 지나면 첫 번째 항목을 선택합니다.", 0, -top + 49, 760, 24, Paper);
        }

        private void Bind(RectTransform tile, int value, Action<int> submit)
        {
            var button = tile.gameObject.AddComponent<Button>();
            button.targetGraphic = tile.GetComponent<Image>();
            var colors = button.colors;
            colors.highlightedColor = new Color32(255, 222, 120, 255);
            colors.pressedColor = new Color32(252, 180, 89, 255);
            button.colors = colors;
            button.onClick.AddListener(() => { Hide(); submit(value); });
        }

        public void Tick(double now)
        {
            if (!panel) return;
            if (now >= until) { Hide(); return; }
            float elapsed = (float)(now - (until - (timer ? 30 : 2.4)));
            float t = Mathf.Clamp01(elapsed / 0.24f) - 1;
            panel.localScale = Vector3.one * (1 + 1.45f * t * t * t + 1.05f * t * t);
            int next = Mathf.CeilToInt((float)(until - now));
            if (timer && next != seconds)
            {
                seconds = next;
                timer.color = seconds <= 5 ? new Color32(255, 126, 91, 255) : Paper;
                timer.text = seconds + "초";
            }
        }

        public void Hide()
        {
            if (!root) return;
            root.gameObject.SetActive(false);
            if (panel) UnityEngine.Object.Destroy(panel.gameObject);
            panel = null;
            timer = null;
        }
    }
}
