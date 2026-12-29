using UnityEngine;
using UnityEngine.UI;

public static class KHGMoneyNotice
{
    public static Text Create(Transform parent, Font font)
    {
        var bar = new GameObject("Money notice", typeof(RectTransform));
        bar.transform.SetParent(parent, false);
        var bg = bar.AddComponent<Image>();
        bg.color = new Color32(20, 26, 37, 240);
        bg.raycastTarget = false;
        var rect = bg.rectTransform;
        rect.anchorMin = new Vector2(0.1f, 0.018f);
        rect.anchorMax = new Vector2(0.9f, 0.11f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var go = new GameObject("Event sentence", typeof(RectTransform));
        go.transform.SetParent(rect, false);
        var label = go.AddComponent<Text>();
        label.font = font;
        label.color = Color.white;
        label.alignment = TextAnchor.MiddleCenter;
        label.raycastTarget = false;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 8;
        label.resizeTextMaxSize = 34;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.rectTransform.anchorMin = new Vector2(.02f, .04f);
        label.rectTransform.anchorMax = new Vector2(.98f, .96f);
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        return label;
    }

    public static void Show(Text label, BoardEventSO card, string message)
    {
        bool visible = !string.IsNullOrEmpty(message);
        label.transform.parent.gameObject.SetActive(visible);
        label.text = visible ? message : "";
    }
}

