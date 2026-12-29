using UnityEngine;
using UnityEngine.EventSystems;

namespace HaemulBibim.Menu
{
    /// <summary>
    /// 캐릭터를 돌리는 입력. 방향이 0이면 드래그 영역, 1이나 -1이면 화살표 버튼이다.
    /// 화살표는 한 번 누르면 조금, 누르고 있으면 계속 돈다.
    /// </summary>
    public sealed class CustomizeTurnInput : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IDragHandler
    {
        [SerializeField] private CustomizeScreen screen;
        [SerializeField, Range(-1, 1)] private int arrowDirection;
        [SerializeField] private float tapDegrees = 45f;
        [SerializeField] private float holdDelay = 0.3f;
        [SerializeField] private float holdDegreesPerSecond = 200f;
        [Tooltip("화면 높이만큼 끌었을 때 도는 각도")]
        [SerializeField] private float dragDegrees = 400f;

        private bool held;
        private float heldTime;

        private void OnDisable() => held = false;

        public void OnPointerDown(PointerEventData eventData)
        {
            held = true;
            heldTime = 0f;
            screen.Turn(arrowDirection * tapDegrees);
        }

        public void OnPointerUp(PointerEventData eventData) => held = false;

        public void OnDrag(PointerEventData eventData)
        {
            // 앞쪽 면이 손가락을 따라오도록 반대로 돌린다.
            if (arrowDirection == 0) screen.Turn(-eventData.delta.x / Screen.height * dragDegrees);
        }

        private void Update()
        {
            if (!held) return;
            heldTime += Time.unscaledDeltaTime;
            // 누르고만 있어도 만지는 중으로 본다.
            bool turning = arrowDirection != 0 && heldTime > holdDelay;
            screen.Turn(turning ? arrowDirection * holdDegreesPerSecond * Time.unscaledDeltaTime : 0f);
        }
    }
}
