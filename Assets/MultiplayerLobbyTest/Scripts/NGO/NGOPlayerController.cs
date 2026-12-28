using Unity.Netcode;
using UnityEngine;

namespace MultiplayerLobbyTest.NGO
{
    /// <summary>
    /// Unity 6.7 LTS + NGO 2.x용 테스트 플레이어 컨트롤러입니다.
    /// URP(_BaseColor)와 Built-in(_Color) 셰이더 색상 및 New Input System을 모두 지원합니다.
    /// </summary>
    public class NGOPlayerController : NetworkBehaviour
    {
        public float moveSpeed = 5f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public override void OnNetworkSpawn()
        {
            var meshRenderer = GetComponentInChildren<Renderer>();
            if (meshRenderer != null)
            {
                Color playerColor = Color.HSVToRGB((OwnerClientId * 0.23f) % 1f, 0.72f, 0.92f);
                var mpb = new MaterialPropertyBlock();
                meshRenderer.GetPropertyBlock(mpb);
                mpb.SetColor(BaseColorId, playerColor);
                mpb.SetColor(ColorId, playerColor);
                meshRenderer.SetPropertyBlock(mpb);
            }

            if (IsServer)
            {
                float angle = OwnerClientId * 1.2f;
                transform.position = new Vector3(Mathf.Cos(angle) * 2.5f, 1f, Mathf.Sin(angle) * 2.5f);
            }
        }

        private void Update()
        {
            if (!IsOwner) return;

            Vector2 input = PlayerInputHelper.GetMoveInput();
            if (input.sqrMagnitude > 0.0001f)
            {
                Vector3 delta = new Vector3(input.x, 0f, input.y) * (moveSpeed * Time.deltaTime);
                MoveRpc(delta);
            }
        }

        [Rpc(SendTo.Server)]
        private void MoveRpc(Vector3 delta, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            transform.position += delta;
        }
    }
}
