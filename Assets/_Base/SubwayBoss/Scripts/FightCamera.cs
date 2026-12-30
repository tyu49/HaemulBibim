using UnityEngine;

namespace HaemulBibim.SubwayBoss
{
    /// <summary>플레이어 뒤를 따라가는 카메라. 락온하면 보스와 플레이어를 함께 담는다.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class FightCamera : MonoBehaviour
    {
        [SerializeField] private float distance = 5.6f, height = 1.75f, fieldOfView = 58f;
        [Tooltip("벽을 뚫지 않도록 가운데에서 이만큼까지만 물러난다.")]
        [SerializeField] private float arena = 15.2f;

        private Camera view;
        private Vector3 pivot;
        private float yaw, pitch = 12f, shake, kick, blend = 1f, reach;
        private Pose from;
        private float fromFov;

        public Camera View => view != null ? view : view = GetComponent<Camera>();
        /// <summary>바라보는 방향(라디안). 이동 키의 기준이다.</summary>
        public float Yaw => yaw * Mathf.Deg2Rad;

        public void Shake(float power) => shake = Mathf.Min(1.6f, Mathf.Max(shake, power));
        public void Kick(float degrees) => kick = Mathf.Max(kick, degrees);

        /// <summary>지금 자리에서 target 뒤로 부드럽게 이어진다.</summary>
        public void Begin(Vector3 target, float startYaw)
        {
            pivot = target + Vector3.up * height;
            yaw = startYaw;
            reach = distance;
            blend = 0f;
            from = new Pose(transform.position, transform.rotation);
            fromFov = View.fieldOfView;
        }

        public void Turn(Vector2 look)
        {
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -22f, 62f);
        }

        /// <summary>locked가 있으면 그쪽을 바라본다.</summary>
        public void Follow(Vector3 target, Transform locked)
        {
            float delta = Time.deltaTime;
            Vector3 wanted = target + Vector3.up * height;
            // 옆으로는 빠르게, 위아래로는 느리게 따라간다.
            pivot = Vector3.Lerp(pivot, wanted, 1f - Mathf.Exp(-13f * delta));
            float far = distance;
            if (locked != null)
            {
                Vector3 way = locked.position - pivot;
                float away = new Vector2(way.x, way.z).magnitude;
                // 바짝 붙으면 보스가 머리 위로 벗어나므로 올려다보되 조금 물러난다.
                far += Mathf.InverseLerp(5f, 1.5f, away) * 1.1f;
                float rise = Mathf.Atan2(way.y * 0.55f, Mathf.Max(2.5f, away)) * Mathf.Rad2Deg;
                float k = 1f - Mathf.Exp(-9f * delta);
                if (away > 0.6f) yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, k);
                pitch = Mathf.Lerp(pitch, Mathf.Clamp(11f - rise, -8f, 24f), k);
            }

            Quaternion turn = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = turn * Vector3.back;
            float room = far;
            // 원 밖으로 나가는 만큼 당긴다.
            float b = pivot.x * back.x + pivot.z * back.z, a = back.x * back.x + back.z * back.z, c = pivot.x * pivot.x + pivot.z * pivot.z - arena * arena;
            if (a > 0.001f) room = Mathf.Min(room, (-b + Mathf.Sqrt(Mathf.Max(0f, b * b - a * c))) / a);
            if (back.y < -0.01f) room = Mathf.Min(room, (pivot.y - 0.35f) / -back.y);
            reach = Mathf.Lerp(reach, room, 1f - Mathf.Exp((room < reach ? -30f : -5f) * delta));

            Vector3 position = pivot + back * Mathf.Max(1.2f, reach);
            kick = Mathf.MoveTowards(kick, 0f, delta * 22f);
            float wide = fieldOfView + kick;
            if (blend < 1f)
            {
                blend = Mathf.Min(1f, blend + delta * 1.3f);
                float k = Mathf.SmoothStep(0f, 1f, blend);
                position = Vector3.Lerp(from.position, position, k);
                turn = Quaternion.Slerp(from.rotation, turn, k);
                wide = Mathf.Lerp(fromFov, wide, k);
            }
            Set(position, turn, wide);
        }

        /// <summary>정해진 곳에서 바라본다. 흔들림은 여기서 더한다.</summary>
        public void Set(Vector3 position, Quaternion rotation, float degrees)
        {
            shake = Mathf.Max(0f, shake - Time.deltaTime * 2.6f);
            float power = 0.15f * shake * shake;
            transform.SetPositionAndRotation(
                position + rotation * new Vector3(Mathf.Sin(Time.time * 71f), Mathf.Sin(Time.time * 93f + 1f)) * power,
                rotation * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 60f) * 1.4f * shake * shake));
            View.fieldOfView = degrees;
        }

        public void LookAt(Vector3 position, Vector3 target, float degrees, float tilt = 0f) =>
            Set(position, Quaternion.LookRotation(target - position) * Quaternion.Euler(0f, 0f, tilt), degrees);
    }
}
