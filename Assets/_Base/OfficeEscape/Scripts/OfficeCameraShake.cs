using UnityEngine;

namespace HaemulBibim.OfficeEscape
{
    /// <summary>부장님이 덮쳐 바닥을 칠 때 화면을 짧게 흔든다.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class OfficeCameraShake : MonoBehaviour
    {
        [SerializeField] private BossPatrol boss;
        [SerializeField, Min(0f), Tooltip("가장 세게 흔들릴 때의 거리")] private float distance = 0.22f;
        [SerializeField, Min(0.01f), Tooltip("흔들림이 잦아드는 시간(초)")] private float seconds = 0.35f;

        private Vector3 home;
        private float strength;

        private void Awake() => home = transform.localPosition;

        private void OnEnable()
        {
            if (boss) boss.Slammed += Shake;
        }

        private void OnDisable()
        {
            if (boss) boss.Slammed -= Shake;
            transform.localPosition = home;
        }

        private void Shake(float power) => strength = Mathf.Max(strength, power);

        private void LateUpdate()
        {
            if (strength <= 0f) return;
            strength = Mathf.Max(0f, strength - Time.deltaTime / seconds);
            float reach = distance * strength * strength;
            transform.localPosition = home + transform.localRotation * new Vector3(Mathf.Sin(Time.time * 71f), Mathf.Sin(Time.time * 93f + 1f), 0f) * reach;
        }
    }
}
