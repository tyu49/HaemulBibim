using UnityEngine;

namespace HaemulBibim.HealthWalk
{
    /// <summary>달리는 사람을 뒤에서 따라가는 카메라와 뒤를 비추는 백미러</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class HealthWalkCamera : MonoBehaviour
    {
        [Header("따라가기")]
        [SerializeField] private float back = 4.1f;
        [SerializeField] private float height = 2.55f;
        [SerializeField] private float lookAhead = 5.5f;
        [Tooltip("출발할 때와 가장 빠를 때의 화각")]
        [SerializeField] private Vector2 fieldOfView = new(62f, 74f);

        [Header("백미러")]
        [SerializeField] private Camera mirror;
        [SerializeField] private float mirrorHeight = 2.05f;

        private Camera view;
        private float side, lift, shake, kick;

        public Camera View => view != null ? view : view = GetComponent<Camera>();
        public bool HasMirror { set => mirror.enabled = value; }

        private void Awake() => mirror.enabled = false;

        public void Shake(float power) => shake = Mathf.Max(shake, power);
        /// <summary>물을 마시고 빨라질 때 화각을 잠깐 넓힌다.</summary>
        public void Kick(float degrees) => kick = degrees;

        /// <summary>chase는 뒤쫓는 무리까지의 거리다. blend가 1보다 작으면 지금 자리에서 그만큼만 다가간다. 인트로에서 이어받을 때 쓴다.</summary>
        public void Follow(float s, float x, float jump, float chase, float blend = 1f)
        {
            float amount = 1f - Mathf.Exp(-11f * Time.deltaTime);
            side = Mathf.Lerp(side, x * 0.72f, amount);
            lift = Mathf.Lerp(lift, jump * 0.35f, amount);
            Vector3 position = HealthWalkTrack.At(s - back, side, height + lift).position;
            Vector3 target = HealthWalkTrack.At(s + lookAhead, side * 0.8f, 0.75f + lift * 0.5f).position;
            float speed = Mathf.InverseLerp(HealthWalkCourse.SpeedAt(10f), HealthWalkCourse.SpeedAt(HealthWalkCourse.Length), HealthWalkCourse.SpeedAt(s));
            kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * 9f);
            float fov = Mathf.Lerp(fieldOfView.x, fieldOfView.y, speed) + kick;
            Quaternion rotation = Quaternion.LookRotation(target - position);
            if (blend < 1f)
            {
                position = Vector3.Lerp(transform.position, position, blend);
                rotation = Quaternion.Slerp(transform.rotation, rotation, blend);
                fov = Mathf.Lerp(View.fieldOfView, fov, blend);
            }
            Set(position, rotation, fov);

            Pose eye = HealthWalkTrack.At(s + 0.6f, side * 0.6f, mirrorHeight);
            Vector3 behind = HealthWalkTrack.At(s - Mathf.Clamp(chase + 1f, 4f, 13f), 0f, 0.85f).position;
            mirror.transform.SetPositionAndRotation(eye.position, Quaternion.LookRotation(behind - eye.position));
            mirror.fieldOfView = Mathf.Lerp(48f, 17f, Mathf.InverseLerp(2f, 12f, chase));
        }

        /// <summary>정해진 곳에서 바라본다. 흔들림은 여기서 더한다.</summary>
        public void Set(Vector3 position, Quaternion rotation, float fov)
        {
            shake = Mathf.Max(0f, shake - Time.deltaTime * 2.4f);
            float reach = 0.16f * shake * shake;
            transform.SetPositionAndRotation(
                position + rotation * new Vector3(Mathf.Sin(Time.time * 71f), Mathf.Sin(Time.time * 93f + 1f)) * reach,
                rotation * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 60f) * 1.8f * shake * shake));
            View.fieldOfView = fov;
        }

        public void LookAt(Vector3 position, Vector3 target, float fov, float roll = 0f) =>
            Set(position, Quaternion.LookRotation(target - position) * Quaternion.Euler(0f, 0f, roll), fov);
    }
}
