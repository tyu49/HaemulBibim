using UnityEngine;

public class BoardTile : MonoBehaviour
{
    [Header("칸 종류")]
    [SerializeField] private BoardTileSO tileData;

    [Header("지정 이벤트 (고정, 특수 칸)")]
    [SerializeField] private BoardEventSO assignedEvent;

    public BoardTileSO TileData => tileData;
    public BoardEventSO AssignedEvent => assignedEvent;
}