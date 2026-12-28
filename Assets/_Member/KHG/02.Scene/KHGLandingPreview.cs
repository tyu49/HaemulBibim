using System;
using HaemulBibim.Board;
using UnityEngine;
using UnityEngine.UI;

// Visual-only integration for KHG_BoardTest. The turn manager owns movement and turn advancement.
[RequireComponent(typeof(BoardTurnManager)), DisallowMultipleComponent]
public sealed class KHGLandingPreview : MonoBehaviour
{
    [SerializeField] BoardEventSO[] randomEvents = Array.Empty<BoardEventSO>();
    [SerializeField] BoardEventSO specialTest = null;
    [SerializeField] BoardEventSO[] specialCards = Array.Empty<BoardEventSO>();
    [SerializeField, Min(0.1f)] float displaySeconds = 5f;
    [SerializeField, Range(0.2f, 1f)] float imageScale = 0.75f;
    BoardTurnManager turns;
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
        if (!card || !card.EventImage) return;

        if (!image) BuildOverlay();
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
        switch (tile.TileData.TileType)
        {
            case BoardTileType.Event:
                return Pick(randomEvents, seed);
            case BoardTileType.Special:
                return tile.AssignedEvent == specialTest
                    ? Pick(specialCards, seed) : tile.AssignedEvent;
            case BoardTileType.Fixed:
                return tile.AssignedEvent;
            default:
                return null;
        }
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
    }

    void OnDestroy()
    {
        if (overlay) Destroy(overlay);
    }
}
