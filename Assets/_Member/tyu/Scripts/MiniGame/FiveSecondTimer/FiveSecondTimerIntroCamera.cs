using System;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    public sealed class FiveSecondTimerIntroCamera : MonoBehaviour
    {
        [Header("참조 (비워두면 자동 탐색)")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Transform stageFocusTransform;

        [Header("세트장 원호(Arc) 인트로 연출")]
        [SerializeField] private bool playOnStart = true;
        [SerializeField] private float arcDuration = 4.0f;
        [SerializeField] private float settleDuration = 1.0f;
        [SerializeField] private float orbitRadius = 11.5f;
        [SerializeField] private float orbitHeightOffset = 4.6f;
        [SerializeField] private float startAngleDegrees = 58f;
        [SerializeField] private float endAngleDegrees = -58f;
        [SerializeField] private Vector3 focusLocalOffset = new Vector3(0f, 1.55f, 0f);

        [Header("최종 정면 카메라 상대값 (stageFocusTransform 기준)")]
        [SerializeField] private Vector3 finalOffsetFromStage = new Vector3(-0.44f, 5.57f, 13.74f);
        [SerializeField] private Vector3 finalEulerAngles = new Vector3(19.03f, 181.86f, 0f);

        private float elapsed;
        private bool isPlaying;

        public static FiveSecondTimerIntroCamera Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        public bool IsPlaying => isPlaying;
        public event Action IntroCompleted;

        private void Awake()
        {
            Instance = this;
            if (targetCamera == null)
                targetCamera = GetComponent<Camera>();
            if (targetCamera == null)
                targetCamera = Camera.main;

            ResolveStageFocus();
        }

        private void Start()
        {
            ResolveStageFocus();
            if (playOnStart)
                BeginIntro();
            else
                ApplyFinalPose();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void BeginIntro()
        {
            if (targetCamera == null)
                return;

            ResolveStageFocus();
            elapsed = 0f;
            isPlaying = true;
            ApplyArcPose(0f);
        }

        public void FinishIntroImmediate()
        {
            if (!isPlaying)
                return;

            isPlaying = false;
            ApplyFinalPose();
            IntroCompleted?.Invoke();
        }

        private void LateUpdate()
        {
            if (!isPlaying || targetCamera == null)
                return;

            ResolveStageFocus();
            elapsed += Time.unscaledDeltaTime;
            float safeArc = Mathf.Max(0.2f, arcDuration);
            float safeSettle = Mathf.Max(0.1f, settleDuration);

            if (elapsed <= safeArc)
            {
                float t = Mathf.Clamp01(elapsed / safeArc);
                float eased = EaseInOutCubic(t);
                ApplyArcPose(eased);
                return;
            }

            float settleElapsed = elapsed - safeArc;
            if (settleElapsed < safeSettle)
            {
                float t = Mathf.Clamp01(settleElapsed / safeSettle);
                float eased = EaseInOutCubic(t);
                ComputeArcWorldPose(1f, out Vector3 arcEndPos, out Quaternion arcEndRot);
                GetFinalWorldPose(out Vector3 finalPos, out Quaternion finalRot);
                targetCamera.transform.SetPositionAndRotation(
                    Vector3.Lerp(arcEndPos, finalPos, eased),
                    Quaternion.Slerp(arcEndRot, finalRot, eased));
                return;
            }

            FinishIntroImmediate();
        }

        private void ResolveStageFocus()
        {
            if (stageFocusTransform != null)
                return;

            FiveSecondTimerStageRig rig = FiveSecondTimerStageRig.Instance ?? FindAnyObjectByType<FiveSecondTimerStageRig>();
            if (rig != null)
                stageFocusTransform = rig.transform;
        }

        private void ApplyArcPose(float t)
        {
            ComputeArcWorldPose(t, out Vector3 pos, out Quaternion rot);
            targetCamera.transform.SetPositionAndRotation(pos, rot);
        }

        private void ApplyFinalPose()
        {
            if (targetCamera == null)
                return;

            GetFinalWorldPose(out Vector3 finalPos, out Quaternion finalRot);
            targetCamera.transform.SetPositionAndRotation(finalPos, finalRot);
        }

        private void ComputeArcWorldPose(float t, out Vector3 worldPos, out Quaternion worldRot)
        {
            Vector3 focusWorld = GetFocusWorldPosition();
            float angleDeg = Mathf.Lerp(startAngleDegrees, endAngleDegrees, t);
            float rad = angleDeg * Mathf.Deg2Rad;

            Vector3 offsetWorld = new Vector3(
                Mathf.Sin(rad) * orbitRadius,
                orbitHeightOffset,
                Mathf.Cos(rad) * orbitRadius);

            worldPos = focusWorld + offsetWorld;
            worldRot = Quaternion.LookRotation((focusWorld - worldPos).normalized, Vector3.up);
        }

        private Vector3 GetFocusWorldPosition()
        {
            if (stageFocusTransform != null)
                return stageFocusTransform.position + focusLocalOffset;

            return transform.position;
        }

        private void GetFinalWorldPose(out Vector3 worldPos, out Quaternion worldRot)
        {
            if (stageFocusTransform != null)
                worldPos = stageFocusTransform.position + finalOffsetFromStage;
            else
                worldPos = finalOffsetFromStage;

            worldRot = Quaternion.Euler(finalEulerAngles);
        }

        private static float EaseInOutCubic(float t)
        {
            return t < 0.5f
                ? 4f * t * t * t
                : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }
    }
}
