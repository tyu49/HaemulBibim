using UnityEngine;
using UnityEngine.EventSystems;

namespace SoundSystem
{
    [AddComponentMenu("")]
    public sealed class AudioPointerRelay : MonoBehaviour, IPointerClickHandler, IPointerDownHandler,
        IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        void Send(PointerEvent when)
        {
            foreach (var emitter in GetComponents<AudioEmitter>())
                if (emitter.isActiveAndEnabled) emitter.Pointer(when);
        }
        public void OnPointerClick(PointerEventData e) => Send(PointerEvent.Click);
        public void OnPointerDown(PointerEventData e) => Send(PointerEvent.Down);
        public void OnPointerUp(PointerEventData e) => Send(PointerEvent.Up);
        public void OnPointerEnter(PointerEventData e) => Send(PointerEvent.Enter);
        public void OnPointerExit(PointerEventData e) => Send(PointerEvent.Exit);
    }
}
