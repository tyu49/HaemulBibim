using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HaemulBibim.Tutorial
{
    /// <summary>스프링처럼 출렁이는 버튼 크기 연출</summary>
    internal sealed class JellyButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        private Button button;
        private Vector2 size = Vector2.one, speed;
        private bool over, down;

        private void Awake() => button = GetComponent<Button>();

        private void OnEnable()
        {
            size = new Vector2(0.7f, 0.5f);
            speed = Vector2.zero;
            over = down = false;
            transform.localScale = size;
        }

        private void Update()
        {
            bool live = button.interactable;
            Vector2 goal = live && down ? new Vector2(1.1f, 0.84f) : live && over ? Vector2.one * 1.08f : Vector2.one;
            float left = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            // 프레임이 느려도 스프링이 튀지 않게 잘게 나눈다.
            while (left > 0f)
            {
                float dt = Mathf.Min(left, 0.008f);
                speed += ((goal - size) * 420f - speed * 17f) * dt;
                size += speed * dt;
                left -= dt;
            }
            transform.localScale = new Vector3(size.x, size.y, 1f);
        }

        public void OnPointerEnter(PointerEventData e) => over = true;
        public void OnPointerExit(PointerEventData e) => over = down = false;
        public void OnPointerDown(PointerEventData e) => down = true;
        public void OnPointerUp(PointerEventData e) => down = false;
    }
}
