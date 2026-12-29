using BoardGameRelayLobby;
using HaemulBibim.Tyu.Board;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 로비에서 정해진 모습을 보드의 말과 플레이어 카드 색에 입힌다.
    /// 카드가 색을 읽기 전에 바꿔 두려고 TyuBoardTurnHud보다 먼저 실행한다.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class BoardPlayerLooks : MonoBehaviour
    {
        [SerializeField] private TyuBoardTurnManager manager;
        [Tooltip("TyuBoardTurnView의 Pawns와 같은 순서")]
        [SerializeField] private BoardPlayerMotion[] pawns = new BoardPlayerMotion[4];

        private readonly PlayerLook?[] wanted = new PlayerLook?[4];
        private readonly PlayerLook?[] worn = new PlayerLook?[4];
        private Color[] originalColors;

        private void OnEnable()
        {
            originalColors = (Color[])TyuBoardTurnView.PlayerColors.Clone();
            manager.StateChanged += ReadLooks;
            ReadLooks();
        }

        private void OnDisable()
        {
            manager.StateChanged -= ReadLooks;
            // static 배열이라 되돌리지 않으면 다음 판에 남는다.
            originalColors.CopyTo(TyuBoardTurnView.PlayerColors, 0);
        }

        private void ReadLooks()
        {
            LobbyNetworkState lobby = LobbyNetworkState.Instance;
            if (lobby == null || !manager.IsSpawned) return;

            foreach (TyuBoardTurnPlayer player in manager.Players)
            {
                if (player.Slot >= pawns.Length || !lobby.TryGetLook(player.ClientId, out PlayerLook look)) continue;
                wanted[player.Slot] = look;
                TyuBoardTurnView.PlayerColors[player.Slot] = CardColor(PlayerLookCatalog.Instance.Bodies[look.Body]);
            }
        }

        // TyuBoardTurnView가 말을 켜고 기본색을 칠한 뒤에 입힌다.
        private void LateUpdate()
        {
            for (int slot = 0; slot < pawns.Length; slot++)
            {
                if (!wanted[slot].HasValue || wanted[slot].Equals(worn[slot]) || !pawns[slot].isActiveAndEnabled) continue;
                PlayerLookView.Apply(pawns[slot], wanted[slot].Value);
                worn[slot] = wanted[slot];
            }
        }

        /// <summary>카드 글씨가 흰색이라 아주 밝은 몸 색은 어둡게 쓴다.</summary>
        private static Color CardColor(Color body) =>
            body.grayscale > 0.85f ? new Color(body.r * 0.62f, body.g * 0.64f, body.b * 0.7f) : body;
    }
}
