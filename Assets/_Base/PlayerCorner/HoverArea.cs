using UnityEngine;
using UnityEngine.EventSystems;

namespace HaemulBibim.Board
{
    /// <summary>마우스가 위에 올라와 있는지만 알려 준다.</summary>
    public sealed class HoverArea : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public bool IsHovered { get; private set; }

        public void OnPointerEnter(PointerEventData eventData) => IsHovered = true;
        public void OnPointerExit(PointerEventData eventData) => IsHovered = false;
        private void OnDisable() => IsHovered = false;
    }
}
