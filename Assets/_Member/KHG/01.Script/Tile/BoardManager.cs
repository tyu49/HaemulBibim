using UnityEngine;
using System;

public class BoardManager : MonoBehaviour
{
    [Header("랜덤 이벤트 목록")]
    [SerializeField] private BoardEventSO[] randomEvents;

    public bool IsResolving { get; private set; }

    public delegate void EventRunner(
        IPlayer player,
        BoardTile tile,
        BoardEventSO eventData,
        Action finish
    );

    public EventRunner RunEvent { get; set; }

    // 플레이어가 칸에 도착했을 때 호출
    public bool TryLand(IPlayer player, BoardTile tile, Action onComplete)
    {
        if (IsResolving) return false;

        if (player == null || tile == null ||
            tile.TileData == null || onComplete == null)
        {
            Debug.LogWarning("플레이어 또는 칸 정보가 없습니다.");
            return false;
        }

        BoardEventSO selectedEvent;

        switch (tile.TileData.TileType)
        {
            // 기본 칸
            case BoardTileType.Basic:
                Debug.Log("기본 칸 도착");

                onComplete();
                return true;

            // 랜덤 이벤트 칸
            case BoardTileType.Event:
                Debug.Log("이벤트 칸 도착");

                selectedEvent = GetRandomEvent();
                break;

            // 고정 칸
            case BoardTileType.Fixed:
                Debug.Log("고정 칸 도착");

                selectedEvent = tile.AssignedEvent;
                break;

            // 특수 칸
            case BoardTileType.Special:
                Debug.Log("특수 칸 도착");

                selectedEvent = tile.AssignedEvent;
                break;

            default:
                return false;
        }

        if (selectedEvent == null || selectedEvent.EventType == null)
        {
            Debug.LogWarning("이벤트 또는 이벤트 종류가 없습니다.");
            return false;
        }

        if (RunEvent == null)
        {
            Debug.LogWarning("BoardEventManager가 연결되지 않았습니다.");
            return false;
        }

        IsResolving = true;

        bool finished = false;

        // 이벤트 종료 처리
        void Finish()
        {
            if (finished) return;

            finished = true;
            IsResolving = false;

            onComplete();
        }

        try
        {
            RunEvent(player, tile, selectedEvent, Finish);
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

    // 랜덤 이벤트 추첨
    private BoardEventSO GetRandomEvent()
    {
        if (randomEvents == null || randomEvents.Length == 0)
        {
            Debug.LogWarning("랜덤 이벤트 목록이 비어 있습니다.");
            return null;
        }

        int index = UnityEngine.Random.Range(0, randomEvents.Length);

        return randomEvents[index];
    }
}