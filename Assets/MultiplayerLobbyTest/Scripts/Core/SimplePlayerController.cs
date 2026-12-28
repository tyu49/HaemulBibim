using UnityEngine;

namespace MultiplayerLobbyTest
{
    /// <summary>
    /// Mock 모드(로컬 테스트)용 기본 플레이어 이동 컨트롤러입니다.
    /// </summary>
    public class SimplePlayerController : MonoBehaviour
    {
        public float moveSpeed = 5f;

        private void Update()
        {
            Vector2 input = PlayerInputHelper.GetMoveInput();
            if (input.sqrMagnitude > 0.0001f)
            {
                Vector3 move = new Vector3(input.x, 0f, input.y) * (moveSpeed * Time.deltaTime);
                transform.Translate(move, Space.World);
            }
        }
    }
}
