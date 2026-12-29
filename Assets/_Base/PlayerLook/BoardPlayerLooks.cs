using BoardGameRelayLobby;
using HaemulBibim.Tyu.Board;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 로비에서 정해진 모습을 보드의 말과 플레이어 카드 색에 입힌다.
    /// 카드가 색을 읽기 전에 바꿔 두려고 화면 UI들보다 먼저 실행한다.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class BoardPlayerLooks : MonoBehaviour
    {
        [Header("턴 진행 (씬에 있는 쪽 하나만 연결한다)")]
        [Tooltip("맵 하나로 진행하는 Test_BoardMap_Edited")]
        [SerializeField] private TyuBoardTurnManager manager;
        [Tooltip("맵이 바뀌는 Test_BoardMap")]
        [SerializeField] private BoardTurnManager mapManager;
        [Tooltip("턴 진행 화면의 Pawns와 같은 순서")]
        [SerializeField] private BoardPlayerMotion[] pawns = new BoardPlayerMotion[4];

        private readonly PlayerLook?[] wanted = new PlayerLook?[4];
        private readonly PlayerLook?[] worn = new PlayerLook?[4];
        private Color[] originalColors;

        private Color[] CardColors => mapManager != null ? BoardTurnView.PlayerColors : TyuBoardTurnView.PlayerColors;

        private void OnEnable()
        {
            originalColors = (Color[])CardColors.Clone();
            if (mapManager != null) mapManager.StateChanged += ReadLooks;
            else manager.StateChanged += ReadLooks;
            ReadLooks();
        }

        private void OnDisable()
        {
            if (mapManager != null) mapManager.StateChanged -= ReadLooks;
            else manager.StateChanged -= ReadLooks;
            // static 배열이라 되돌리지 않으면 다음 판에 남는다.
            originalColors.CopyTo(CardColors, 0);
        }

        private void ReadLooks()
        {
            if (mapManager != null)
            {
                if (!mapManager.IsSpawned) return;
                foreach (BoardTurnPlayer player in mapManager.Players) ReadLook(player.Slot, player.ClientId);
            }
            else if (manager.IsSpawned)
            {
                foreach (TyuBoardTurnPlayer player in manager.Players) ReadLook(player.Slot, player.ClientId);
            }
        }

        private void ReadLook(int slot, ulong clientId)
        {
            LobbyNetworkState lobby = LobbyNetworkState.Instance;
            if (lobby == null || slot >= pawns.Length || !lobby.TryGetLook(clientId, out PlayerLook look)) return;
            wanted[slot] = look;
            CardColors[slot] = CardColor(PlayerLookCatalog.Instance.Bodies[look.Body]);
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
