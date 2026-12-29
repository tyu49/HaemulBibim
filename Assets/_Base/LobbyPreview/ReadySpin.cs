using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 대기실에서 준비를 바꿀 때의 연출. 납작하게 웅크렸다가 뽀잉 튀어 올라 한 바퀴 돌고, 젤리처럼 출렁이며 멈춘다.
    /// 준비는 시계 방향, 취소는 반대 방향으로 돈다. 자세 애니메이션 위에 덧입히므로 춤과 표정은 그대로 이어진다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ReadySpin : MonoBehaviour
    {
        private const float CrouchTime = 0.17f, AirTime = 0.48f, SettleTime = 0.95f;
        private const float CrouchStretch = 0.6f, LaunchStretch = 0.4f, FallStretch = 0.24f;
        private const float JumpHeight = 0.5f;
        private const float WindUp = 34f, Overshoot = 24f; // 도
        private const float MaxLag = 40f;                  // 허리와 머리가 늦게 따라오는 각도

        private Transform chest, head;
        private Vector3 homePosition, homeScale;
        private Quaternion homeRotation;
        private bool playing;
        private float age, direction;
        private float startYaw, startStretch, startHeight;
        private float yaw, stretch = 1f, height;
        private float lag, lagSpeed;

        private void Awake()
        {
            homePosition = transform.localPosition;
            homeRotation = transform.localRotation;
            homeScale = transform.localScale;
            foreach (Transform bone in GetComponentsInChildren<Transform>(true))
            {
                if (bone.name == "Chest") chest = bone;
                else if (bone.name == "Head") head = bone;
            }
        }

        /// <summary>도는 중에 다시 부르면 지금 모습에서 이어서 새 방향으로 돈다.</summary>
        public void Play(bool ready)
        {
            startYaw = Mathf.DeltaAngle(0f, yaw);
            startStretch = stretch;
            startHeight = height;
            direction = ready ? 1f : -1f;
            age = 0f;
            playing = true;
        }

        private void LateUpdate()
        {
            if (!playing) return;

            float step = Time.deltaTime;
            age += step;
            float before = yaw;
            Evaluate();
            if (age >= CrouchTime + AirTime + SettleTime)
            {
                ResetPose();
                return;
            }

            // 부피가 유지되는 것처럼 늘어나면 가늘어지고 눌리면 퍼진다.
            float width = 1f / Mathf.Sqrt(stretch);
            transform.localPosition = homePosition + Vector3.up * height;
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * homeRotation;
            transform.localScale = Vector3.Scale(homeScale, new Vector3(width, stretch, width));
            if (step > 0f) TwistBody((yaw - before) / step, Mathf.Min(step, 1f / 30f));
        }

        private void Evaluate()
        {
            float target = direction * 360f;
            float crouchYaw = startYaw - direction * WindUp;

            if (age < CrouchTime)
            {
                float t = 1f - Mathf.Pow(1f - age / CrouchTime, 3f);
                yaw = Mathf.Lerp(startYaw, crouchYaw, t);
                stretch = Mathf.Lerp(startStretch, CrouchStretch, t);
                height = Mathf.Lerp(startHeight, 0f, t);
                return;
            }

            if (age < CrouchTime + AirTime)
            {
                float t = (age - CrouchTime) / AirTime;
                yaw = Mathf.Lerp(crouchYaw, target + direction * Overshoot, 1f - Mathf.Pow(1f - t, 2.1f));
                height = JumpHeight * 4f * t * (1f - t);
                float speed = Mathf.Cos(Mathf.PI * t);
                float airborne = 1f + (speed > 0f ? LaunchStretch : FallStretch) * speed * speed;
                stretch = Mathf.Lerp(CrouchStretch, airborne, Mathf.Clamp01(t / 0.14f));
                return;
            }

            float settle = age - CrouchTime - AirTime;
            float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SettleTime * 0.6f, SettleTime, settle));
            height = 0f;
            yaw = target + direction * Overshoot * Mathf.Exp(-5f * settle) * Mathf.Cos(Mathf.PI * 2f * 2.4f * settle) * fade;
            stretch = 1f + FallStretch * Mathf.Exp(-24f * settle)
                - 0.46f * Mathf.Exp(-5f * settle) * Mathf.Sin(Mathf.PI * 2f * 3.3f * settle) * fade;
        }

        /// <summary>몸이 먼저 돌고 허리와 머리가 고무처럼 뒤따라온다. 애니메이션이 매 프레임 뼈를 다시 쓰므로 더하기만 한다.</summary>
        private void TwistBody(float yawSpeed, float step)
        {
            float wanted = Mathf.Clamp(-yawSpeed * 0.05f, -MaxLag, MaxLag);
            lagSpeed += ((wanted - lag) * 420f - lagSpeed * 17f) * step;
            lag += lagSpeed * step;

            Quaternion half = Quaternion.AngleAxis(lag * 0.5f, transform.up);
            if (chest != null) chest.rotation = half * chest.rotation;
            if (head != null) head.rotation = half * head.rotation;
        }

        private void ResetPose()
        {
            playing = false;
            yaw = height = lag = lagSpeed = 0f;
            stretch = 1f;
            transform.localPosition = homePosition;
            transform.localRotation = homeRotation;
            transform.localScale = homeScale;
        }

        private void OnDisable()
        {
            if (playing) ResetPose();
        }
    }
}
