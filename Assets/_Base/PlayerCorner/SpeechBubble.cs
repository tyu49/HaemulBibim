using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>모서리 얼굴 옆에 뜨는 말풍선 하나. 통 하고 나왔다가 잠시 뒤 사라진다.</summary>
    public sealed class SpeechBubble : MonoBehaviour
    {
        private const float Life = 3f, Enter = 0.26f, Exit = 0.18f, Border = 6f, Height = 92f;

        private RectTransform rect;
        private Image inner;
        private Text label;
        private float age;

        public static SpeechBubble Create(Transform parent, Sprite sprite, Font font, bool onLeft)
        {
            // 모서리 테두리와 같은 남색
            var color = new Color(0.13f, 0.16f, 0.24f);
            Image outer = AddImage("SpeechBubble", parent, sprite, color);
            var bubble = outer.gameObject.AddComponent<SpeechBubble>();
            bubble.rect = outer.rectTransform;
            bubble.rect.pivot = new Vector2(onLeft ? 0f : 1f, 0.5f);

            bubble.inner = AddImage("Paper", bubble.rect, sprite, Color.white);
            RectTransform paper = bubble.inner.rectTransform;
            paper.anchorMin = Vector2.zero;
            paper.anchorMax = Vector2.one;
            paper.offsetMin = Vector2.one * Border;
            paper.offsetMax = Vector2.one * -Border;

            var tail = new GameObject("Tail", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<SpeechTail>();
            tail.color = color;
            tail.raycastTarget = false;
            RectTransform tip = tail.rectTransform;
            tip.SetParent(bubble.rect, false);
            tip.anchorMin = tip.anchorMax = new Vector2(onLeft ? 0f : 1f, 0.5f);
            tip.sizeDelta = new Vector2(30f, 40f);
            tip.localScale = new Vector3(onLeft ? 1f : -1f, 1f, 1f);

            bubble.label = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<Text>();
            RectTransform text = bubble.label.rectTransform;
            text.SetParent(bubble.rect, false);
            text.anchorMin = Vector2.zero;
            text.anchorMax = Vector2.one;
            text.offsetMin = text.offsetMax = Vector2.zero;
            bubble.label.font = font;
            bubble.label.fontSize = 40;
            bubble.label.alignment = TextAnchor.MiddleCenter;
            bubble.label.horizontalOverflow = HorizontalWrapMode.Overflow;
            bubble.label.color = new Color(0.13f, 0.16f, 0.24f);
            bubble.label.raycastTarget = false;

            bubble.gameObject.SetActive(false);
            return bubble;
        }

        public void Say(string line)
        {
            label.text = line;
            rect.sizeDelta = new Vector2(label.preferredWidth + 64f, Height);
            rect.localScale = Vector3.one * 0.001f;
            age = 0f;
            gameObject.SetActive(true);
        }

        private void Update()
        {
            age += Time.unscaledDeltaTime;
            if (age >= Life)
            {
                gameObject.SetActive(false);
                return;
            }
            float t = Mathf.Clamp01(age / Enter) - 1f;
            float pop = 1f + 3.4f * t * t * t + 2.4f * t * t;
            rect.localScale = Vector3.one * Mathf.Max(0.001f, pop * Mathf.Clamp01((Life - age) / Exit));
        }

        private static Image AddImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
    }
}
