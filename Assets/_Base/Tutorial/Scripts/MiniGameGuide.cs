using System;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Tutorial
{
    /// <summary>미니게임에 처음 들어갈 때 뜨는 안내 창. 언제 닫을지는 서버(BoardMiniGames)가 정한다.</summary>
    public sealed class MiniGameGuide : MonoBehaviour
    {
        private static MiniGameGuide current;

        private Text ready, timer;
        private Button button;
        private float closesAt;
        private int count, total;
        private bool pressed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => current = null;

        public static bool Has(string key)
        {
            TutorialAssets assets = TutorialAssets.Load();
            return assets != null && assets.FindGuide(key) != null;
        }

        public static void Show(string key, float seconds, Action onReady)
        {
            Hide();
            if (!Has(key)) { onReady(); return; }
            current = new GameObject("MiniGameGuide").AddComponent<MiniGameGuide>();
            current.Build(TutorialAssets.Load(), key, seconds, onReady);
        }

        public static void SetCount(int ready, int total)
        {
            if (current == null) return;
            current.count = ready;
            current.total = total;
            current.Refresh();
        }

        public static void Hide()
        {
            if (current != null) Destroy(current.gameObject);
            current = null;
        }

        private void Build(TutorialAssets assets, string key, float seconds, Action onReady)
        {
            TutorialAssets.Guide guide = assets.FindGuide(key);
            var ui = new TutorialUi(assets);
            closesAt = Time.unscaledTime + seconds;
            // 룰렛(9990)보다 위
            RectTransform canvas = TutorialUi.Canvas(gameObject, 13000);
            CanvasGroup dim = ui.Dim(canvas);
            dim.GetComponent<Image>().color = new Color(0.09f, 0.06f, 0.2f, 0.82f);
            Tween.Alpha(dim, 0f, 1f, 0.18f, useUnscaledTime: true);

            RectTransform steve = TutorialUi.Rect("Steve", dim.transform, new Vector2(-680f, -450f), new Vector2(620f, 800f));
            steve.pivot = new Vector2(0.5f, 0f);
            ui.Picture("Body", steve, assets.steveTalk, Vector2.zero, steve.sizeDelta);
            TutorialUi.Pop(steve, 0.05f, 0.75f);

            RectTransform card = ui.Card("Card", dim.transform, new Vector2(260f, 6f), new Vector2(1150f, 900f), TutorialUi.Paper);
            RectTransform ribbon = ui.Card("Title", card, new Vector2(0f, 446f), new Vector2(Mathf.Max(440f, guide.title.Length * 62f + 130f), 112f), TutorialUi.Gold, 1.3f, 8f, 8f);
            ui.Label("Label", ribbon, guide.title, new Vector2(0f, 2f), ribbon.sizeDelta, 58, TutorialUi.Ink, true);
            ui.Photo(card, guide.picture, new Vector2(0f, 160f), new Vector2(760f, 420f));
            ui.Label("Line", card, guide.line, new Vector2(0f, -118f), new Vector2(1050f, 110f), 38, TutorialUi.Ink);

            float x = 0f, width = 0f;
            foreach (TutorialAssets.Control control in guide.controls) width += KeyWidth(control) + ActionWidth(control) + 50f;
            x = -(width - 50f) / 2f;
            foreach (TutorialAssets.Control control in guide.controls)
            {
                float keyWidth = KeyWidth(control), actionWidth = ActionWidth(control);
                RectTransform cap = ui.Card("Key", card, new Vector2(x + keyWidth / 2f, -236f), new Vector2(keyWidth, 78f), Color.white, 1.8f, 6f, 9f);
                ui.Label("Label", cap, control.key, new Vector2(0f, 1f), cap.sizeDelta, 32, TutorialUi.Ink, true);
                ui.Label("Action", card, control.action, new Vector2(x + keyWidth + 14f + actionWidth / 2f, -236f), new Vector2(actionWidth, 60f), 32, TutorialUi.Ink, false, TextAnchor.MiddleLeft);
                x += keyWidth + actionWidth + 50f;
            }

            ready = ui.Button("Ready", card, "준비!", new Vector2(0f, -368f), new Vector2(430f, 116f), TutorialUi.Mint, 46, () =>
            {
                if (pressed) return;
                pressed = true;
                button.interactable = false;
                Refresh();
                onReady();
            }, out button);
            timer = ui.Label("Timer", card, string.Empty, new Vector2(490f, -372f), new Vector2(110f, 90f), 54, TutorialUi.Coral, true);
            TutorialUi.Pop(card, 0.12f, 0.7f);
            Refresh();
        }

        private static float KeyWidth(TutorialAssets.Control control) => Mathf.Max(84f, control.key.Length * 27f + 46f);
        private static float ActionWidth(TutorialAssets.Control control) => control.action.Length * 31f + 16f;

        private void Refresh()
        {
            string people = total > 1 ? $"  {count}/{total}" : string.Empty;
            ready.text = pressed ? $"준비 완료{people}" : $"준비!{people}";
        }

        private void Update() => timer.text = Mathf.CeilToInt(Mathf.Max(0f, closesAt - Time.unscaledTime)).ToString();
    }
}
