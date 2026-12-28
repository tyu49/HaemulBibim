using UnityEngine;
using UnityEngine.InputSystem;

public class BoardTest : MonoBehaviour
{
    [Header("매니저")]
    [SerializeField] private BoardManager boardManager;

    [Header("플레이어")]
    [SerializeField] private Player player;

    [Header("테스트용 칸")]
    [SerializeField] private BoardTile basicTile;
    [SerializeField] private BoardTile eventTile;
    [SerializeField] private BoardTile fixedTile;
    [SerializeField] private BoardTile specialTile;

    private void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.digit1Key.wasPressedThisFrame)
            TestTile(basicTile);

        if (Keyboard.current.digit2Key.wasPressedThisFrame)
            TestTile(eventTile);

        if (Keyboard.current.digit3Key.wasPressedThisFrame)
            TestTile(fixedTile);

        if (Keyboard.current.digit4Key.wasPressedThisFrame)
            TestTile(specialTile);
    }

    private void TestTile(BoardTile tile)
    {
        Debug.Log("===== 칸 테스트 시작 =====");

        if (!boardManager.TryLand(player, tile, EndTurn))
        {
            Debug.LogWarning("칸 처리 실패");
        }
    }

    private void EndTurn()
    {
        Debug.Log("===== 턴 종료 =====");
    }
}