using UnityEngine;

public enum BoardTileType
{
    Basic = 0,  // 기본 칸
    Event = 1,  // 이벤트 칸
    Fixed = 2,  // 고정 칸
    Special = 3  // 특수 칸
}

[CreateAssetMenu(fileName = "Board", menuName = "SO/TileType")]
public class BoardTileSO : ScriptableObject
{
    [SerializeField] private BoardTileType tileType;

    public BoardTileType TileType => tileType;
}