using System;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(1000)]
[RequireComponent(typeof(BoardManager))]
public sealed class KHGEventPopup : MonoBehaviour
{
    [SerializeField, Min(0.1f)] float displaySeconds = 5f;
    [SerializeField] BoardEventSO specialTest = null;
    [SerializeField] BoardEventSO[] specialCards = Array.Empty<BoardEventSO>();
    int nextSpecial;
    BoardManager board;
    BoardManager.EventRunner previous;
    Action pending;
    GameObject overlay;
    Image artwork;
    Text heading;
    Text notice;
    Font font;
    Texture2D cake;
    RawImage fallback;
    float remaining;

    void OnEnable()
    {
        board = GetComponent<BoardManager>();
        previous = board.RunEvent;
        if (previous == null)
        {
            Debug.LogError("Enable BoardEventManager before KHGEventPopup.", this);
            return;
        }
        if (!overlay) Build();
        board.RunEvent = Present;
    }

    void Present(IPlayer player, BoardTile tile, BoardEventSO data, Action finish)
    {
        // Only the placeholder tile cycles through previews. Assigned cards stay fixed.
        if (data == specialTest && specialCards != null && specialCards.Length > 0)
        {
            var card = specialCards[nextSpecial % specialCards.Length];
            nextSpecial = (nextSpecial + 1) % specialCards.Length;
            if (card) data = card;
        }
        var cardData = data;
        void Show()
        {
            if (!isActiveAndEnabled) { finish(); return; }
            string message = player is Player actor && KHGMoneyAccount.IsMoney(cardData)
                ? KHGMoneyAccount.For(actor).LastMessage : null;
            if (KHGStats.IsStat(cardData)) message = KHGStats.For(player).LastMessage;
            KHGMoneyNotice.Show(notice, cardData, message);
            artwork.sprite = cardData.EventImage;
            artwork.enabled = artwork.sprite != null;
            heading.enabled = !artwork.enabled;
            fallback.enabled = !artwork.enabled && cardData.EventType.EventType == BoardEventType.Fixed;
            heading.text = artwork.enabled ? "" : cardData.EventName;
            remaining = displaySeconds;
            pending = finish;
            overlay.SetActive(true);
        }
        // New artwork-only cards have no configured amount yet.
        if (data.Amount == 0 && data.EventType.EventType != BoardEventType.Special &&
            data.EventType.EventType != BoardEventType.Fixed)
        {
            Debug.Log("Preview: " + data.EventName);
            Show();
        }
        else previous(player, tile, data, Show);
    }

    void Update()
    {
        if (pending == null) return;
        remaining -= Time.unscaledDeltaTime;
        if (remaining <= 0) Close();
    }

    void Close()
    {
        if (overlay) overlay.SetActive(false);
        var finish = pending;
        pending = null;
        finish?.Invoke();
    }

    void OnDisable()
    {
        if (board && board.RunEvent == Present) board.RunEvent = previous;
        Close();
    }

    void OnDestroy()
    {
        if (font) Destroy(font);
        if (cake) Destroy(cake);
        if (overlay) Destroy(overlay);
    }

    static T Layer<T>(Transform parent, string label) where T : Graphic
    {
        var go = new GameObject(label, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var graphic = go.AddComponent<T>();
        graphic.raycastTarget = false;
        var rect = graphic.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return graphic;
    }

    void Build()
    {
        overlay = new GameObject("KHG Event Popup", typeof(RectTransform));
        overlay.SetActive(false);
        overlay.transform.SetParent(transform, false);
        var canvas = overlay.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var background = Layer<Image>(overlay.transform, "Backdrop");
        background.color = new Color32(30, 28, 26, 255);
        artwork = Layer<Image>(background.transform, "Event Image");
        artwork.preserveAspect = true;
        fallback = Layer<RawImage>(background.transform, "Age");
        var rect = fallback.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.sizeDelta = new Vector2(144, 144);
        rect.anchoredPosition = new Vector2(0, 24);
        cake = new Texture2D(12, 12, TextureFormat.RGBA32, false);
        cake.filterMode = FilterMode.Point;
        const string cells = ".....Y......" + "....YYY....." + ".....Y......" + ".....W......" +
            "..WWWWWWWW.." + ".WWWWWWWWWW." + ".AWWAAWWAAW." + ".AAAAAAAAAA." +
            ".YYYYYYYYYY." + ".AAAAAAAAAA." + "WWWWWWWWWWWW" + "............";
        for (int i = 0; i < cells.Length; i++)
        {
            Color c = cells[i] switch
            {
                'W' => Color.white,
                'A' => new Color32(254, 138, 189, 255),
                'Y' => new Color32(255, 225, 107, 255),
                _ => Color.clear
            };
            cake.SetPixel(i % 12, 11 - i / 12, c);
        }
        cake.Apply();
        fallback.texture = cake;
        heading = Layer<Text>(background.transform, "Missing image title");
        font = Font.CreateDynamicFontFromOSFont(
            new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 40);
        heading.rectTransform.anchoredPosition = new Vector2(0, -88);
        heading.font = font;
        notice = KHGMoneyNotice.Create(overlay.transform, font);
        heading.fontSize = 40;
        heading.alignment = TextAnchor.MiddleCenter;
    }
}

