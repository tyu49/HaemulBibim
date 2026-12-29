using UnityEngine;
using System;

public class BoardEventManager : MonoBehaviour
{
    [Header("보드 매니저")]
    [SerializeField] private BoardManager boardManager;

    private void OnEnable()
    {
        if (boardManager == null)
        {
            Debug.LogError("BoardManager가 할당되지 않았습니다.");
            return;
        }

        boardManager.RunEvent = ExecuteEvent;
    }

    private void OnDisable()
    {
        if (boardManager != null &&
            boardManager.RunEvent == ExecuteEvent)
        {
            boardManager.RunEvent = null;
        }
    }

    // 이벤트 실행
    private void ExecuteEvent(
        IPlayer player,
        BoardTile tile,
        BoardEventSO eventData,
        Action finish)
    {
        Debug.Log($"이벤트 발생 : {eventData.EventName}");
        Debug.Log(eventData.Description);

        switch (eventData.EventType.EventType)
        {
            case BoardEventType.SpendMoney:
            case BoardEventType.EarnMoney:
                if (player is Player actor && KHGMoneyAccount.IsMoney(eventData))
                    KHGMoneyAccount.For(actor).Resolve(actor, eventData);
                break;

            case BoardEventType.StatUp:
            case BoardEventType.StatDown:
                Debug.Log(KHGStats.For(player).Resolve(eventData, UnityEngine.Random.Range(0, int.MaxValue)));
                break;

            case BoardEventType.Special:
                SpecialEvent(player, eventData);
                break;

            case BoardEventType.Fixed:
                FixedEvent(player, eventData);
                break;
        }

        // 추후 이벤트 UI의 확인 버튼에서 호출
        finish();
    }

    // 특수 이벤트
    private void SpecialEvent(IPlayer player, BoardEventSO eventData)
    {
        Debug.Log($"특수 이벤트 : {eventData.EventName}");

        // 추후 직업 변경, 루트 변경 구현
    }

    // 고정 이벤트
    private void FixedEvent(IPlayer player, BoardEventSO eventData)
    {
        Debug.Log($"고정 이벤트 : {eventData.EventName}");

        // 추후 나이 증가 등 구현
    }
}