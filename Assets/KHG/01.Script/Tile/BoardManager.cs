using UnityEngine;
using System;

// 이동 호출: boardManager.TryLand(gameObject, currentTile, EndTurn);

public class BoardManager : MonoBehaviour
{
    [Header("랜덤 이벤트 종류")]
    [SerializeField] private BoardEventTypeSO[] randomTypes;

    [Header("고정 이벤트")]
    [SerializeField] private BoardEventTypeSO fixedType;

    [Header("특수 이벤트")]
    [SerializeField] private BoardEventTypeSO specialType;

    public bool IsResolving { get; private set; }

    public delegate void EventRunner(
        GameObject player,
        BoardTile tile,
        BoardEventTypeSO type,
        Action finish
    );

    public EventRunner RunEvent { get; set; }

    // 플레이어가 칸에 도착했을 때 호출
    public bool TryLand(GameObject player, BoardTile tile, Action onComplete)
    {
        if (IsResolving) return false;

        if (player == null || tile == null ||
            tile.TileData == null || onComplete == null)
            return false;

        BoardEventTypeSO selected;

        switch (tile.TileData.TileType)
        {
            case BoardTileType.Basic:
                onComplete();
                return true;

            case BoardTileType.Event:
                selected = GetRandomEvent();
                break;

            case BoardTileType.Fixed:
                selected = fixedType;
                break;

            case BoardTileType.Special:
                selected = specialType;
                break;

            default:
                return false;
        }

        if (selected == null) return false;

        if (RunEvent == null)
        {
            Debug.Log($"이벤트 발생 : {selected.EventType}");
            onComplete();
            return true;
        }

        IsResolving = true;
        bool finished = false;

        void Finish()
        {
            if (finished) return;

            finished = true;
            IsResolving = false;
            onComplete();
        }

        try
        {
            RunEvent(player, tile, selected, Finish);
        }
        catch
        {
            if (!finished)
            {
                finished = true;
                IsResolving = false;
            }

            throw;
        }

        return true;
    }

    // 랜덤 이벤트 종류 추첨
    private BoardEventTypeSO GetRandomEvent()
    {
        if (randomTypes == null || randomTypes.Length == 0)
            return null;

        int index = UnityEngine.Random.Range(0, randomTypes.Length);

        return randomTypes[index];
    }
}