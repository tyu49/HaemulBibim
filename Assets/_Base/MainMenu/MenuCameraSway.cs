using UnityEngine;

namespace HaemulBibim.Menu
{
    /// <summary>메뉴 카메라를 아주 느리게 흔들어 배경에 원근감을 준다.</summary>
    public sealed class MenuCameraSway : MonoBehaviour
    {
        [SerializeField] private Vector3 distance = new(0.12f, 0.05f, 0f);
        [SerializeField] private float period = 11f;

        private Vector3 home;
        private Quaternion homeRotation;
        private float turn, turnSpeed;

        /// <summary>처음 방향에서 옆으로 더 돌아볼 각도. 부드럽게 따라간다.</summary>
        public float Turn { get; set; }

        private void Awake()
        {
            home = transform.localPosition;
            homeRotation = transform.localRotation;
        }

        private void Update()
        {
            turn = Mathf.SmoothDamp(turn, Turn, ref turnSpeed, 0.16f);
            transform.localRotation = Quaternion.Euler(0f, turn, 0f) * homeRotation;

            float phase = Time.time * Mathf.PI * 2f / period;
            transform.localPosition = home + transform.localRotation
                * new Vector3(Mathf.Sin(phase) * distance.x, Mathf.Sin(phase * 0.7f) * distance.y, 0f);
        }
    }
}
