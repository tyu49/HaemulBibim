using System;
using HaemulBibim.Board;
using UnityEngine;
using UnityEngine.UI;

// Local balances for KHG_BoardTest. No network state is written for money.
[RequireComponent(typeof(BoardTurnManager)), DisallowMultipleComponent]
public sealed class KHGLandingPreview : MonoBehaviour
{
    [SerializeField] BoardEventSO[] randomEvents = Array.Empty<BoardEventSO>();
    [SerializeField, Min(0.1f)] float displaySeconds = 5f;
    [SerializeField, Range(0.2f, 1f)] float imageScale = 0.75f;
    [SerializeField] int startingCash = 100;
    readonly System.Collections.Generic.Dictionary<ulong, Player> localPlayers = new();
    Text notice;
    Font noticeFont;
    int lastEffectSequence = -1;
    BoardTurnManager turns;

    public Player LocalPlayer(ulong clientId)
    {
        if (localPlayers.TryGetValue(clientId, out var player) && player) return player;
        var go = new GameObject($"KHG Player {clientId}");
        go.transform.SetParent(transform, false);
        player = go.AddComponent<Player>();
        player.InitializeMoney(startingCash);
        KHGMoneyAccount.For(player);
        localPlayers[clientId] = player;
        return player;
    }

    void ClearPlayers()
    {
        foreach (var player in localPlayers.Values)
            if (player) Destroy(player.gameObject);
        localPlayers.Clear();
        lastEffectSequence = -1;
    }
    Image image;
    int destination = -1;
    int sequence;
    ulong mover;
    double hideAt;

    void OnEnable()
    {
        turns = GetComponent<BoardTurnManager>();
        turns.MoveStarted += RecordPath;
        turns.Phase.OnValueChanged += OnPhase;
    }

    void OnDisable()
    {
        if (turns)
        {
            turns.MoveStarted -= RecordPath;
            turns.Phase.OnValueChanged -= OnPhase;
        }
        ResetPreview();
    }

    void RecordPath(ulong actor, int[] path, int total, int left, int id)
    {
        destination = path != null && path.Length > 0 ? path[path.Length - 1] : -1;
        mover = actor;
        sequence = id;
    }

    void OnPhase(BoardTurnPhase oldPhase, BoardTurnPhase phase)
    {
        if (phase == BoardTurnPhase.Waiting) ClearPlayers();
        if (phase == BoardTurnPhase.Waiting || phase == BoardTurnPhase.TurnStart)
        {
            ResetPreview();
            return;
        }
        // Intermediate path segments go to ChooseBranch, never TurnEnd.
        if (phase != BoardTurnPhase.TurnEnd || destination < 0) return;
        int index = destination;
        destination = -1;
        if (!turns.IsSpawned || mover != turns.ActiveClientId.Value ||
            turns.Maps == null) return;
        int mapIndex = turns.MapIndex.Value;
        if ((uint)mapIndex >= (uint)turns.Maps.Count) return;
        var map = turns.Maps[mapIndex];
        if (!map || !map.Graph || index >= map.Graph.Count) return;
        var node = map.Graph[index];
        if (!node || !node.TryGetComponent<BoardTile>(out var tile) || !tile.TileData) return;
        var card = SelectCard(tile, index);
        if (!card) return;
        string message = null;
        if (KHGMoneyAccount.IsMoney(card))
        {
            if (lastEffectSequence == sequence) return;
            lastEffectSequence = sequence;
            Player actor = LocalPlayer(mover);
            var account = KHGMoneyAccount.For(actor);
            account.Resolve(actor, card);
            message = account.LastMessage;
        }
        else if (KHGStats.IsStat(card))
        {
            if (lastEffectSequence == sequence) return;
            lastEffectSequence = sequence;
            var stats = KHGStats.For(LocalPlayer(mover));
            int statSeed = unchecked(sequence * 7919 + index * 101 + (int)mover);
            message = stats.Resolve(card, statSeed);
            Debug.Log($"[KHG] {mover} / {message}");
        }
        if (!card.EventImage) return;

        if (!image) BuildOverlay();
        KHGMoneyNotice.Show(notice, card, message);
        image.sprite = card.EventImage;
        overlay.SetActive(true);
        hideAt = Time.unscaledTimeAsDouble + displaySeconds;
        if (turns.IsServer)
        {
            double until = turns.NetworkManager.ServerTime.Time + displaySeconds;
            turns.Deadline.Value = Math.Max(turns.Deadline.Value, until);
        }
        Debug.Log($"[KHG] {mover} -> {node.name} ({index}) : {card.EventName}", node);
    }

    BoardEventSO SelectCard(BoardTile tile, int index)
    {
        // The same movement RPC produces the same preview on all clients.
        int seed = unchecked(sequence * 397 ^ index * 31 ^ (int)mover);
        // Only yellow question tiles draw artwork. Red landmarks have separate rules.
        if (tile.TileData.TileType != BoardTileType.Event) return null;
        return Pick(randomEvents, seed);
    }

    static BoardEventSO Pick(BoardEventSO[] cards, int seed) =>
        cards == null || cards.Length == 0 ? null : cards[new System.Random(seed).Next(cards.Length)];

    void Update()
    {
        if (image && image.sprite && (!turns.IsSpawned || Time.unscaledTimeAsDouble >= hideAt))
            ResetPreview();
    }

    void ResetPreview()
    {
        destination = -1;
        if (!image) return;
        image.sprite = null;
        overlay.SetActive(false);
    }

    GameObject overlay;
    void BuildOverlay()
    {
        overlay = new GameObject("KHG Landing Preview", typeof(RectTransform));
        overlay.transform.SetParent(transform, false);
        var canvas = overlay.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var go = new GameObject("Card", typeof(RectTransform));
        go.transform.SetParent(overlay.transform, false);
        image = go.AddComponent<Image>();
        image.raycastTarget = false;
        image.preserveAspect = true;
        var rect = image.rectTransform;
        float inset = (1f - imageScale) * 0.5f;
        rect.anchorMin = Vector2.one * inset;
        rect.anchorMax = Vector2.one * (1f - inset);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        noticeFont = Font.CreateDynamicFontFromOSFont(
            new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 32);
        notice = KHGMoneyNotice.Create(overlay.transform, noticeFont);
    }

    void OnDestroy()
    {
        ClearPlayers();
        if (noticeFont) Destroy(noticeFont);
        if (overlay) Destroy(overlay);
    }
}
