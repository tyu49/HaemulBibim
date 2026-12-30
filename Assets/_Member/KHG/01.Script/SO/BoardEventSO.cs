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

    [SerializeField] private KHGStatTarget statTarget;
    public KHGStatTarget StatTarget => statTarget;

    [Tooltip("기획표 E01~E32. 0은 금액 효과 없음. 돈 단위는 만 원")]
    [SerializeField, Range(0, 32)] private int moneyEventId;
    public int MoneyEventId => moneyEventId;

    [Header("특수 이벤트 (Amount는 기본 효과량)")]
    [SerializeField] private KHGLifeEffect lifeEffect;
    [SerializeField, Min(0)] private int durationTurns;
    [SerializeField, Min(0)] private int secondaryAmount;
    [SerializeField, Min(0)] private int threshold;
    [SerializeField, Min(0)] private int repeatAmount;
    public int RepeatAmount => repeatAmount;
    public KHGLifeEffect LifeEffect => lifeEffect;
    public int DurationTurns => durationTurns;
    public int SecondaryAmount => secondaryAmount;
    public int Threshold => threshold;

    public string EventName => eventName;
    public string Description => description;
    public Sprite EventImage => eventImage;
    public BoardEventTypeSO EventType => eventType;
    public int Amount => amount;
    public StatType StatType => statType;
}

// Explicit IDs match the event sheet and stay stable when adding cards.
public enum KHGLifeEffect
{
    None = 0, Promotion = 66, Fired = 67, JobChange = 68, Retirement = 69,
    Marriage = 70, EarlyGraduation = 71, Recession = 72, Boom = 73, Rival = 74,
    Club = 75, Talent = 76, Counseling = 77, Lawsuit = 78, Prime = 79, Bereavement = 80
}
