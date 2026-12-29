using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

public static class KHGMoneyNotice
{
    public static Text Create(Transform parent, Font font)
    {
        var bar = new GameObject("Event result", typeof(RectTransform));
        bar.transform.SetParent(parent, false);
        var bg = bar.AddComponent<Image>();
        bg.sprite = KHGPopupSkin.RoundedSprite;
        bg.type = Image.Type.Sliced;
        bg.color = new Color32(255, 245, 220, 255);
        bg.raycastTarget = false;
        var shadow = bar.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.18f, .11f, .05f, .35f);
        shadow.effectDistance = new Vector2(0, -5);
        var border = bar.AddComponent<Outline>();
        border.effectColor = new Color32(158, 111, 64, 255);
        border.effectDistance = new Vector2(1.5f, -1.5f);
        var rect = bg.rectTransform;
        rect.anchorMin = new Vector2(.13f, .025f);
        rect.anchorMax = new Vector2(.87f, .115f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        var go = new GameObject("Event sentence", typeof(RectTransform));
        go.transform.SetParent(rect, false);
        var label = go.AddComponent<Text>();
        label.font = font;
        label.color = new Color32(80, 51, 31, 255);
        label.alignment = TextAnchor.MiddleCenter;
        label.raycastTarget = false;
        label.supportRichText = true;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 12;
        label.resizeTextMaxSize = 32;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.rectTransform.anchorMin = new Vector2(.035f, .1f);
        label.rectTransform.anchorMax = new Vector2(.965f, .9f);
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        return label;
    }

    public static void Show(Text label, BoardEventSO card, string message)
    {
        bool visible = !string.IsNullOrEmpty(message);
        label.transform.parent.gameObject.SetActive(visible);
        if (!visible) { label.text = ""; return; }
        string formatted = Regex.Replace(message, @"(건강|근력|지력|지능)\s([+-]\d+)",
            match => match.Groups[1].Value + " <b><color=" +
                (match.Groups[2].Value.StartsWith("+") ? "#357246" : "#A04A3A") + ">" +
                match.Groups[2].Value + "</color></b>");
        if (card && card.EventType &&
            (card.EventType.EventType == BoardEventType.EarnMoney || card.EventType.EventType == BoardEventType.SpendMoney))
        {
            string color = card.EventType.EventType == BoardEventType.EarnMoney ? "#357246" : "#A04A3A";
            formatted = Regex.Replace(formatted, @"\d[\d,.]*(?:만|억|조)\s?원",
                match => "<b><color=" + color + ">" + match.Value + "</color></b>");
        }
        label.text = formatted;
    }
}

