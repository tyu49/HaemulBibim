using UnityEngine;

namespace HaemulBibim.BoarRace
{
    /// <summary>멧돼지 뒤를 낮게 따라가는 카메라. 빨라지면 화각이 벌어지고, 부딪히면 흔들린다.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class BoarRaceCamera : MonoBehaviour
    {
        [SerializeField] private float back = 4.7f, height = 2.65f, lookAhead = 7.5f;
        [Tooltip("가만히 있을 때와 가장 빠를 때의 화각")]
        [SerializeField] private Vector2 fieldOfView = new(54f, 74f);

        private Camera view;
        private float side, lift, fov = 56f, shake, kick, roll;

        public Camera View => view != null ? view : view = GetComponent<Camera>();

        public void Shake(float power) => shake = Mathf.Max(shake, power);
        public void Kick(float degrees) => kick = Mathf.Max(kick, degrees);

        /// <summary>blend가 1보다 작으면 지금 자리에서 그만큼만 다가간다. 인트로에서 이어받을 때 쓴다.</summary>
        public void Follow(float s, float x, float speed, float sideSpeed, float blend = 1f)
        {
            float amount = 1f - Mathf.Exp(-9f * Time.deltaTime), leap = BoarCourse.LeapAt(s);
            side = Mathf.Lerp(side, x * 0.8f, amount);
            lift = Mathf.Lerp(lift, leap * 0.62f, amount);
            roll = Mathf.Lerp(roll, -sideSpeed * 0.32f, 1f - Mathf.Exp(-6f * Time.deltaTime));
            kick = Mathf.MoveTowards(kick, 0f, Time.deltaTime * 14f);
            fov = Mathf.Lerp(fov, Mathf.Lerp(fieldOfView.x, fieldOfView.y, Mathf.InverseLerp(6f, 26f, speed)), 1f - Mathf.Exp(-4f * Time.deltaTime));

            // 골짜기 위에서는 조금 물러나 아래가 내려다보이게 한다.
            float air = leap / BoarCourse.LeapHeight;
            Vector3 position = BoarTrack.At(s - back - air * 1.6f, side, height + lift + air * 0.9f).position;
            Vector3 target = BoarTrack.At(s + lookAhead, side * 0.85f, 0.9f + lift * 0.6f - air * 1.2f).position;
            Quaternion rotation = Quaternion.LookRotation(target - position) * Quaternion.Euler(0f, 0f, roll);
            float wide = fov + kick;
            if (blend < 1f)
            {
                position = Vector3.Lerp(transform.position, position, blend);
                rotation = Quaternion.Slerp(transform.rotation, rotation, blend);
                wide = Mathf.Lerp(View.fieldOfView, wide, blend);
            }
            Set(position, rotation, wide);
        }

        /// <summary>정해진 곳에서 바라본다. 흔들림은 여기서 더한다.</summary>
        public void Set(Vector3 position, Quaternion rotation, float degrees)
        {
            shake = Mathf.Max(0f, shake - Time.deltaTime * 2.4f);
            float reach = 0.17f * shake * shake;
            transform.SetPositionAndRotation(
                position + rotation * new Vector3(Mathf.Sin(Time.time * 71f), Mathf.Sin(Time.time * 93f + 1f)) * reach,
                rotation * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 60f) * 1.7f * shake * shake));
            View.fieldOfView = degrees;
        }

        public void LookAt(Vector3 position, Vector3 target, float degrees, float tilt = 0f) =>
            Set(position, Quaternion.LookRotation(target - position) * Quaternion.Euler(0f, 0f, tilt), degrees);
    }
}
