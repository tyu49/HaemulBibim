using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>아이템 한 칸. 그림과 아래 숫자(값)만 보여 준다.</summary>
    public sealed class ItemSlotView : MonoBehaviour
    {
        private static readonly Color Lit = new Color(1f, 0.76f, 0.16f), Plain = new Color(0.17f, 0.22f, 0.36f), Chosen = Color.white;

        public Button button;
        public HoverArea hover;
        [SerializeField] private Image frame;
        [SerializeField] private Image icon;
        [SerializeField] private GameObject priceRoot;
        [SerializeField] private TextMeshProUGUI price;
        [SerializeField] private CanvasGroup group;

        private bool filled, lit;

        public Image Icon => icon;

        /// <summary>sprite가 없으면 빈칸이다.</summary>
        public void Show(Sprite sprite, int? cost = null)
        {
            bool fresh = sprite != null && (!filled || icon.sprite != sprite);
            filled = sprite != null;
            icon.enabled = filled;
            icon.sprite = sprite;
            if (priceRoot != null) priceRoot.SetActive(filled && cost.HasValue);
            if (cost.HasValue && price != null) price.text = MoneyFormatter.Format(cost.Value);
            if (fresh && isActiveAndEnabled) Tween.Scale(icon.transform, 0.2f, 1f, 0.35f, Ease.OutBack);
        }

        public void SetState(bool chosen, bool isLit, bool faded = false)
        {
            lit = isLit;
            frame.color = chosen ? Chosen : isLit ? Lit : Plain;
            group.alpha = faded ? 0.4f : 1f;
        }

        private void Update()
        {
            // 지금 쓸 수 있는 것은 살짝 들썩인다.
            float up = lit ? 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;
            frame.transform.localScale = Vector3.one * (hover.IsHovered && button.interactable ? 1.08f : up);
        }
    }
}
