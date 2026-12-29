using UnityEngine;

[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class KHGPopupSkin
{
    static Texture2D rounded;
    static Sprite roundedSprite;

    public static Sprite RoundedSprite
    {
        get
        {
            if (!roundedSprite)
                roundedSprite = Sprite.Create(Texture, new Rect(0, 0, 64, 64), new Vector2(.5f, .5f),
                    100, 0, SpriteMeshType.FullRect, new Vector4(16, 16, 16, 16));
            return roundedSprite;
        }
    }

    static Texture2D Texture
    {
        get
        {
            if (rounded) return rounded;
            rounded = new Texture2D(64, 64, TextureFormat.RGBA32, false)
            {
                name = "KHG popup rounded corners",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float dx = x + .5f - Mathf.Clamp(x + .5f, 16, 48);
                    float dy = y + .5f - Mathf.Clamp(y + .5f, 16, 48);
                    pixels[y * 64 + x] = new Color(1, 1, 1, Mathf.Clamp01(16.5f - Mathf.Sqrt(dx * dx + dy * dy)));
                }
            rounded.SetPixels(pixels);
            rounded.Apply(false, true);
            return rounded;
        }
    }

    public static void RoundBox(Rect rect, Color color, float radius)
    {
        if (Event.current.type != EventType.Repaint || rect.width <= 0 || rect.height <= 0) return;
        float edge = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) / 2);
        float[] x = { rect.x, rect.x + edge, rect.xMax - edge, rect.xMax };
        float[] y = { rect.y, rect.y + edge, rect.yMax - edge, rect.yMax };
        float[] uv = { 0, .25f, .75f, 1 };
        Color old = GUI.color;
        GUI.color = color;
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 3; col++)
                GUI.DrawTextureWithTexCoords(new Rect(x[col], y[row], x[col + 1] - x[col], y[row + 1] - y[row]),
                    Texture, new Rect(uv[col], 1 - uv[row + 1], uv[col + 1] - uv[col], uv[row + 1] - uv[row]));
        GUI.color = old;
    }

    public static Rect Inset(Rect rect, float padding) =>
        new Rect(rect.x + padding, rect.y + padding, rect.width - 2 * padding, rect.height - 2 * padding);

    public static void Panel(Rect rect, float scale)
    {
        var shadow = rect;
        shadow.y += 8 * scale;
        RoundBox(shadow, new Color(0.16f, .10f, .05f, .23f), 18 * scale);
        RoundBox(rect, new Color32(151, 104, 64, 255), 18 * scale);
        RoundBox(Inset(rect, 2 * scale), new Color32(255, 249, 231, 255), 16 * scale);
        RoundBox(Inset(rect, 8 * scale), new Color32(255, 245, 220, 255), 12 * scale);
    }

    public static void Illustration(Rect rect, Texture2D artwork, float scale)
    {
        RoundBox(rect, new Color32(216, 188, 143, 255), 12 * scale);
        RoundBox(Inset(rect, 1 * scale), new Color32(255, 248, 226, 255), 11 * scale);
        GUI.DrawTexture(Inset(rect, 9 * scale), artwork, ScaleMode.ScaleToFit);
    }

    public static bool Button(Rect rect, string text, GUIStyle source, bool primary, bool enabled)
    {
        bool hovered = enabled && rect.Contains(Event.current.mousePosition);
        bool selected = enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        bool pressed = hovered && GUIUtility.hotControl != 0;
        float scale = Mathf.Max(.5f, rect.height / 46f);
        var face = rect;
        face.height -= 4 * scale;
        face.y += pressed ? 3 * scale : hovered ? -1 * scale : 0;
        var shadow = face;
        shadow.y += pressed ? 1 * scale : 4 * scale;
        RoundBox(shadow, primary ? new Color32(115, 58, 29, 255) : new Color32(187, 148, 101, 255), 9 * scale);
        RoundBox(face, primary ? new Color32(116, 61, 35, 255) : new Color32(202, 167, 117, 255), 9 * scale);
        Color fill = !enabled ? new Color32(230, 220, 198, 255) :
            primary ? hovered ? new Color32(193, 111, 58, 255) : new Color32(169, 88, 42, 255) :
            hovered ? new Color32(255, 239, 198, 255) : new Color32(247, 225, 182, 255);
        RoundBox(Inset(face, 1.5f * scale), fill, 7 * scale);
        var label = new GUIStyle(source)
        {
            fontStyle = primary ? FontStyle.Bold : FontStyle.Normal,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true
        };
        label.normal.textColor = !enabled ? new Color32(147, 131, 105, 255) :
            primary ? new Color32(255, 250, 233, 255) : new Color32(90, 57, 33, 255);
        GUI.Label(Inset(face, 7 * scale), text, label);
        return selected;
    }

    public static Rect PopIn(Rect rect, float openedAt, float scale)
    {
        float progress = Mathf.Clamp01((Time.unscaledTime - openedAt) / .18f);
        rect.y += Mathf.Pow(1 - progress, 3) * 16 * scale;
        return rect;
    }
}

