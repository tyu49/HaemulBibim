using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HaemulBibim.Menu
{
    /// <summary>메뉴 버튼의 등장, 마우스 올림, 누름 연출. 크기와 위치만 움직인다.</summary>
    [RequireComponent(typeof(Button))]
    public sealed class MenuButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        [Tooltip("버튼 안에서 움직이는 부분")]
        [SerializeField] private RectTransform body;
        [SerializeField] private float hoverSlide = 26f;
        [SerializeField] private float hoverScale = 1.05f;
        [SerializeField] private float enterDelay;
        [SerializeField] private float enterDistance = 700f;
        [SerializeField] private AudioSource sound;
        [SerializeField] private AudioClip hoverClip;
        [SerializeField] private AudioClip clickClip;

        private Button button;
        private Vector2 home;
        private float age, slide, slideSpeed, scale = 1f, scaleSpeed;
        private bool hovered, selected, pressed;

        private void Awake()
        {
            button = GetComponent<Button>();
            home = body.anchoredPosition;
            button.onClick.AddListener(() => PlaySound(clickClip, 0.6f));
        }

        private void OnEnable()
        {
            age = -enterDelay;
            slide = slideSpeed = scaleSpeed = 0f;
            scale = 1f;
            hovered = selected = pressed = false;
            Apply();
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            age += dt;
            bool lit = (hovered || selected) && button.interactable;
            slide = Mathf.SmoothDamp(slide, lit ? hoverSlide : 0f, ref slideSpeed, 0.06f, Mathf.Infinity, dt);
            scale = Mathf.SmoothDamp(scale, pressed ? 0.95f : lit ? hoverScale : 1f, ref scaleSpeed, 0.05f, Mathf.Infinity, dt);
            Apply();
        }

        private void Apply()
        {
            // 살짝 지나쳤다가 돌아오는 ease-out-back
            float t = Mathf.Clamp01(age / 0.45f) - 1f;
            float eased = 1f + 2.2f * t * t * t + 1.2f * t * t;
            body.anchoredPosition = home + new Vector2(slide - enterDistance * (1f - eased), 0f);
            body.localScale = new Vector3(scale, scale, 1f);
        }

        private void PlaySound(AudioClip clip, float volume)
        {
            if (sound != null && clip != null) sound.PlayOneShot(clip, volume);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            hovered = true;
            if (button.interactable) PlaySound(hoverClip, 0.25f);
        }

        public void OnPointerExit(PointerEventData e) => hovered = pressed = false;
        public void OnPointerDown(PointerEventData e) => pressed = button.interactable;
        public void OnPointerUp(PointerEventData e) => pressed = false;
        public void OnSelect(BaseEventData e) => selected = !(e is PointerEventData);
        public void OnDeselect(BaseEventData e) => selected = false;
    }
}
