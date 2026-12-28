using UnityEngine;

public class BoardTile : MonoBehaviour
{
    [SerializeField] private BoardTileSO tileData;

    public BoardTileSO TileData => tileData;
}