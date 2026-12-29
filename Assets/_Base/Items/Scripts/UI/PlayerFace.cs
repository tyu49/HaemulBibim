using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>한 사람의 얼굴 동그라미. 모서리 UI가 찍는 얼굴 화면을 같이 쓴다.</summary>
    public sealed class PlayerFace : MonoBehaviour
    {
        [SerializeField] private RawImage portrait;
        [SerializeField] private Image rim;
        [SerializeField] private TextMeshProUGUI nameLabel;
        [SerializeField] private CanvasGroup group;
        public Button button;

        public ulong ClientId { get; private set; }

        public bool Show(BoardItems items, ulong clientId)
        {
            ClientId = clientId;
            bool found = items.TryGetPlayer(clientId, out BoardTurnPlayer player);
            gameObject.SetActive(found);
            if (!found) return false;
            portrait.texture = items.Corners.PortraitOf(player.Slot);
            rim.color = BoardTurnView.PlayerColors[player.Slot];
            nameLabel.text = player.Name.ToString();
            SetUsable(true);
            return true;
        }

        public void SetUsable(bool usable)
        {
            if (button != null) button.interactable = usable;
            group.alpha = usable ? 1f : 0.35f;
        }
    }
}
