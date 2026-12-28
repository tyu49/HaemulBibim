using UnityEngine;
using UnityEngine.UI;

namespace BoardGameRelayLobby
{
    /// <summary>
    /// 에디터 씬 빌더와 런타임 UI에서 공통으로 사용하는 색상 팔레트 및 uGUI 생성 헬퍼입니다.
    /// </summary>
    public static class BoardGameUITheme
    {
        public static readonly Color BgDark = new Color32(19, 24, 36, 255);        // #131824
        public static readonly Color CardSurface = new Color32(30, 38, 56, 255);   // #1E2638
        public static readonly Color SlotSurface = new Color32(39, 49, 71, 255);   // #273147
        public static readonly Color InputSurface = new Color32(15, 23, 42, 255);  // #0F172A
        public static readonly Color PrimaryBlue = new Color32(59, 130, 246, 255); // #3B82F6
        public static readonly Color PrimaryIndigo = new Color32(79, 70, 229, 255);// #4F46E5
        public static readonly Color AccentGreen = new Color32(16, 185, 129, 255); // #10B981
        public static readonly Color AccentAmber = new Color32(245, 158, 11, 255); // #F59E0B
        public static readonly Color DangerRed = new Color32(239, 68, 68, 255);    // #EF4444
        public static readonly Color MutedSlate = new Color32(71, 85, 105, 255);   // #475569
        public static readonly Color TextPrimary = new Color32(248, 250, 252, 255);// #F8FAFC
        public static readonly Color TextMuted = new Color32(148, 163, 184, 255);  // #94A3B8
        public static readonly Color OverlayDim = new Color32(7, 10, 18, 210);

        public static Font GetSerializableBuiltinFont()
        {
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        public static Image CreatePanel(string name, Transform parent, Color color, Sprite roundedSprite = null)
        {
            RectTransform rt = CreateRect(name, parent);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            if (roundedSprite != null)
            {
                img.sprite = roundedSprite;
                img.type = Image.Type.Sliced;
            }
            return img;
        }

        public static Text CreateText(
            string name,
            Transform parent,
            string content,
            int fontSize,
            Color color,
            TextAnchor align = TextAnchor.MiddleLeft,
            FontStyle style = FontStyle.Normal,
            Font font = null)
        {
            RectTransform rt = CreateRect(name, parent);
            Text txt = rt.gameObject.AddComponent<Text>();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = align;
            txt.fontStyle = style;
            txt.font = font != null ? font : GetSerializableBuiltinFont();
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return txt;
        }

        public static Button CreateButton(
            string name,
            Transform parent,
            string label,
            Color bgColor,
            int fontSize,
            Sprite roundedSprite = null,
            Font font = null)
        {
            Image bg = CreatePanel(name, parent, bgColor, roundedSprite);
            Button btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;

            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.92f, 0.94f, 1f, 1f);
            colors.pressedColor = new Color(0.78f, 0.82f, 0.9f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.5f);
            btn.colors = colors;

            Text txt = CreateText("Label", bg.transform, label, fontSize, TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold, font);
            StretchFill(txt.rectTransform, 12f, 4f);
            return btn;
        }

        public static InputField CreateInputField(
            string name,
            Transform parent,
            string placeholderText,
            int fontSize,
            int charLimit,
            Sprite roundedSprite = null,
            Font font = null)
        {
            Image bg = CreatePanel(name, parent, InputSurface, roundedSprite);
            InputField input = bg.gameObject.AddComponent<InputField>();
            input.targetGraphic = bg;
            input.characterLimit = charLimit;

            Text placeholder = CreateText(
                "Placeholder",
                bg.transform,
                placeholderText,
                fontSize,
                new Color(TextMuted.r, TextMuted.g, TextMuted.b, 0.7f),
                TextAnchor.MiddleLeft,
                FontStyle.Italic,
                font);
            StretchFill(placeholder.rectTransform, 16f, 6f);

            Text textComp = CreateText(
                "Text",
                bg.transform,
                string.Empty,
                fontSize,
                TextPrimary,
                TextAnchor.MiddleLeft,
                FontStyle.Normal,
                font);
            textComp.supportRichText = false;
            StretchFill(textComp.rectTransform, 16f, 6f);

            input.textComponent = textComp;
            input.placeholder = placeholder;
            input.caretColor = TextPrimary;
            return input;
        }

        public static Toggle CreateCheckboxToggle(
            string name,
            Transform parent,
            string label,
            int fontSize,
            Sprite roundedSprite = null,
            Font font = null)
        {
            RectTransform root = CreateRect(name, parent);
            Toggle toggle = root.gameObject.AddComponent<Toggle>();

            Image boxBg = CreatePanel("Background", root, InputSurface, roundedSprite);
            boxBg.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            boxBg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            boxBg.rectTransform.pivot = new Vector2(0f, 0.5f);
            boxBg.rectTransform.anchoredPosition = new Vector2(0f, 0f);
            boxBg.rectTransform.sizeDelta = new Vector2(28f, 28f);

            Image checkmark = CreatePanel("Checkmark", boxBg.transform, AccentGreen, roundedSprite);
            StretchFill(checkmark.rectTransform, 5f, 5f);

            Text labelText = CreateText("Label", root, label, fontSize, TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal, font);
            labelText.rectTransform.anchorMin = new Vector2(0f, 0f);
            labelText.rectTransform.anchorMax = new Vector2(1f, 1f);
            labelText.rectTransform.offsetMin = new Vector2(38f, 0f);
            labelText.rectTransform.offsetMax = new Vector2(0f, 0f);

            toggle.targetGraphic = boxBg;
            toggle.graphic = checkmark;
            toggle.isOn = false;
            return toggle;
        }

        public static void StretchFill(RectTransform rt, float padX = 0f, float padY = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }
    }
}
