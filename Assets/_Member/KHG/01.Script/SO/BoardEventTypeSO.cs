using UnityEngine;

public enum BoardEventType
{
    SpendMoney = 0, // 돈 쓰기
    EarnMoney = 1,  // 돈 벌기
    StatUp = 2,     // 스탯 증가
    StatDown = 3,   // 스탯 감소
    Special = 4,    // 특수
    Fixed = 5       // 고정
}

[CreateAssetMenu(fileName = "BoardEventTypeSO", menuName = "SO/BoardEvent")]
public class BoardEventTypeSO : ScriptableObject
{
    [SerializeField] private BoardEventType eventType = BoardEventType.SpendMoney;

    public BoardEventType EventType => eventType;
}
