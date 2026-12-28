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
                SpendMoney(player, eventData);
                break;

            case BoardEventType.EarnMoney:
                EarnMoney(player, eventData);
                break;

            case BoardEventType.StatUp:
                StatUp(player, eventData);
                break;

            case BoardEventType.StatDown:
                StatDown(player, eventData);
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

    // 돈 소비
    private void SpendMoney(IPlayer player, BoardEventSO eventData)
    {
        if (player.MyWallet == null)
        {
            Debug.LogWarning("Wallet이 초기화되지 않았습니다.");
            return;
        }

        player.MyWallet.UseMoney(eventData.Amount);

        Debug.Log($"돈 소비 요청 : {eventData.Amount}원");
    }

    // 돈 획득
    private void EarnMoney(IPlayer player, BoardEventSO eventData)
    {
        if (player.MyWallet == null)
        {
            Debug.LogWarning("Wallet이 초기화되지 않았습니다.");
            return;
        }

        player.MyWallet.IncreaseMoney(eventData.Amount);

        Debug.Log($"돈 획득 요청 : {eventData.Amount}원");
    }

    // 스탯 증가
    private void StatUp(IPlayer player, BoardEventSO eventData)
    {
        IStatOwner statOwner = player.MyStatHolder;

        if (statOwner == null || statOwner.Stats == null)
        {
            Debug.LogWarning("스탯이 초기화되지 않았습니다.");
            return;
        }

        if (!statOwner.Stats.ContainsKey(eventData.StatType))
        {
            Debug.LogWarning("해당 스탯이 존재하지 않습니다.");
            return;
        }

        statOwner.IncreaseStat(
            eventData.StatType,
            eventData.Amount
        );

        Debug.Log($"{eventData.StatType} +{eventData.Amount}");
    }

    // 스탯 감소
    private void StatDown(IPlayer player, BoardEventSO eventData)
    {
        IStatOwner statOwner = player.MyStatHolder;

        if (statOwner == null || statOwner.Stats == null)
        {
            Debug.LogWarning("스탯이 초기화되지 않았습니다.");
            return;
        }

        if (!statOwner.Stats.ContainsKey(eventData.StatType))
        {
            Debug.LogWarning("해당 스탯이 존재하지 않습니다.");
            return;
        }

        statOwner.DecreaseStat(
            eventData.StatType,
            eventData.Amount
        );

        Debug.Log($"{eventData.StatType} -{eventData.Amount}");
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