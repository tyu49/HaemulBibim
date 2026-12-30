using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>특수 주사위가 나온 사람에게만 뜨는, 두 눈을 고르는 창. HUD의 굴리기 버튼 모양을 빌려 만든다.</summary>
    public sealed class SpecialDicePanel : MonoBehaviour
    {
        public static readonly Color Gold = new Color(1f, 0.76f, 0.16f);
        private static readonly Color Dark = new Color(0.13f, 0.16f, 0.24f, 0.96f), Face = new Color(1f, 0.97f, 0.9f);
        /// <summary>창 위쪽 끝의 높이(1920x1080 기준). 다른 UI가 겹치지 않게 피할 때 쓴다.</summary>
        public const float Top = Bottom + Height;
        private const float Bottom = 112f, Height = 262f;
        private const float FaceSize = 82f, Gap = 10f;

        private readonly Image[,] faces = new Image[2, BoardMoveRules.DiceFaces];
        private readonly int[] picked = new int[2];
        private Text sum;
        private float age;

        public int First => picked[0];
        public int Second => picked[1];

        public static SpecialDicePanel Create(Button look, Font font, Action roll)
        {
            Sprite sprite = look.GetComponent<Image>().sprite;
            Image back = Box("SpecialDicePanel", look.transform.parent, sprite, Dark, new Vector2(760f, Height), Vector2.zero);
            RectTransform rect = back.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, Bottom);

            var panel = back.gameObject.AddComponent<SpecialDicePanel>();
            Label(rect, font, "특수 주사위! 원하는 눈을 고르세요", 34, Gold, new Vector2(720f, 50f), new Vector2(0f, 98f));
            for (int die = 0; die < 2; die++)
            for (int value = 1; value <= BoardMoveRules.DiceFaces; value++)
            {
                var place = new Vector2(-319f + (value - 1) * (FaceSize + Gap), 24f - die * (FaceSize + 14f));
                Image face = Box($"Die{die + 1}_{value}", rect, sprite, Face, Vector2.one * FaceSize, place);
                panel.faces[die, value - 1] = face;
                int whichDie = die, whichValue = value;
                MakeButton(face, () => panel.Pick(whichDie, whichValue));

                var pips = new GameObject("Pips", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<DicePips>();
                pips.transform.SetParent(face.transform, false);
                pips.rectTransform.sizeDelta = Vector2.one * FaceSize;
                pips.raycastTarget = false;
                pips.Show(value);
            }

            panel.sum = Label(rect, font, "", 44, Color.white, new Vector2(150f, 70f), new Vector2(276f, 26f));
            Image go = Box("Roll", rect, sprite, new Color(1f, 0.45f, 0.12f), new Vector2(150f, 88f), new Vector2(276f, -69f));
            MakeButton(go, roll);
            Label(go.rectTransform, font, "굴리기", 38, Color.white, go.rectTransform.sizeDelta, Vector2.zero);
            back.gameObject.SetActive(false);
            return panel;
        }

        public void Show(bool visible)
        {
            if (gameObject.activeSelf == visible) return;
            gameObject.SetActive(visible);
            if (!visible) return;
            age = 0f;
            Pick(0, BoardMoveRules.DiceFaces);
            Pick(1, BoardMoveRules.DiceFaces);
        }

        private void Pick(int die, int value)
        {
            // 버튼이 선택된 채로 남으면 Space가 굴리기와 버튼을 같이 누른다.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            picked[die] = value;
            for (int i = 0; i < BoardMoveRules.DiceFaces; i++)
            {
                bool on = i + 1 == value;
                faces[die, i].color = on ? Gold : Face;
                faces[die, i].transform.localScale = Vector3.one * (on ? 1.08f : 0.92f);
            }
            sum.text = $"{First + Second}칸";
        }

        private void Update()
        {
            age += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(age / 0.28f) - 1f;
            transform.localScale = Vector3.one * Mathf.Max(0.001f, 1f + 2.7f * t * t * t + 1.7f * t * t);
        }

        private static void MakeButton(Image image, Action click)
        {
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => click());
        }

        private static Image Box(string name, Transform parent, Sprite sprite, Color color, Vector2 size, Vector2 position)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = position;
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = color;
            return image;
        }

        private static Text Label(RectTransform parent, Font font, string message, int fontSize, Color color, Vector2 size, Vector2 position)
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<Text>();
            label.rectTransform.SetParent(parent, false);
            label.rectTransform.sizeDelta = size;
            label.rectTransform.anchoredPosition = position;
            label.font = font;
            label.fontSize = fontSize;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.raycastTarget = false;
            label.text = message;
            return label;
        }
    }
}
