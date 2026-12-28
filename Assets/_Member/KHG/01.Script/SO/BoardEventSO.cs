using UnityEngine;

[CreateAssetMenu(fileName = "BoardEventSO", menuName = "SO/BoardEventData")]
public class BoardEventSO : ScriptableObject
{
    [Header("이벤트 기본 정보")]
    [SerializeField] private string eventName;

    [TextArea(3, 5)]
    [SerializeField] private string description;

    [SerializeField] private Sprite eventImage;

    [Header("이벤트 종류")]
    [SerializeField] private BoardEventTypeSO eventType;

    [Header("이벤트 적용 수치")]
    [Min(0)]
    [SerializeField] private int amount;

    [Header("스탯 종류 (스탯 이벤트일 경우만 사용)")]
    [SerializeField] private StatType statType;

    public string EventName => eventName;
    public string Description => description;
    public Sprite EventImage => eventImage;
    public BoardEventTypeSO EventType => eventType;
    public int Amount => amount;
    public StatType StatType => statType;
}