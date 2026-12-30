using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.NightSlap
{
    public sealed class NightSlapImpactCamera : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;

        [Header("슬로우 및 타임라인 (실시간 초)")]
        [SerializeField] private float slowTimeScale = 0.16f;
        [SerializeField] private float zoomInDuration = 0.14f;
        [SerializeField] private float slowHoldDuration = 0.38f;
        [SerializeField] private float postExplodeHoldDuration = 0.38f;
        [SerializeField] private float returnDuration = 0.36f;
        [SerializeField] private float maxTrackDuration = 2.6f;

        [Header("액션 줌인 구도")]
        [SerializeField] private float zoomFov = 28f;
        [SerializeField] private float zoomSideDistance = 3.2f;
        [SerializeField] private float zoomBackDistance = 2.0f;
        [SerializeField] private float zoomHeight = 2.9f;
        [SerializeField] private float shakeStrength = 0.16f;

        private Vector3 basePosition;
        private Quaternion baseRotation;
        private float baseFov;
        private bool baseCached;

        private bool isPlaying;
        private float elapsed;
        private float trackElapsed;
        private float postExplodeElapsed;
        private float returnElapsed;
        private float currentShake;
        private bool returning;
        private Transform attackerTransform;
        private NightSlapParticipant targetParticipant;
        private Vector3 impactCenter;
        private Vector3 actionCamPos;
        private Quaternion actionCamRot;
        private Vector3 returnStartPos;
        private Quaternion returnStartRot;
        private float returnStartFov;

        public bool IsPlaying => isPlaying;

        private void Awake()
        {
            if (targetCamera == null)
                targetCamera = Camera.main;

            CacheBaseCamera();
        }

        private void OnDestroy()
        {
            StopImmediate();
        }

        private void OnDisable()
        {
            if (isPlaying)
                StopImmediate();
        }

        private void CacheBaseCamera()
        {
            if (targetCamera == null || baseCached)
                return;

            basePosition = targetCamera.transform.position;
            baseRotation = targetCamera.transform.rotation;
            baseFov = targetCamera.fieldOfView;
            baseCached = true;
        }

        public void PlayImpact(Transform attacker, NightSlapParticipant target, Vector3 launchDirection)
        {
            if (targetCamera == null)
                targetCamera = Camera.main;
            if (targetCamera == null || target == null)
                return;

            UnsubscribeTarget();
            CacheBaseCamera();

            attackerTransform = attacker;
            targetParticipant = target;
            targetParticipant.WallBounced += HandleWallBounced;
            targetParticipant.Exploded += HandleExploded;

            Vector3 aPos = attacker != null ? attacker.position : target.transform.position;
            Vector3 tPos = target.transform.position;
            impactCenter = (aPos + tPos) * 0.5f + Vector3.up * 0.65f;

            Vector3 dir = launchDirection;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f)
                dir = Vector3.right;
            dir.Normalize();

            Vector3 sideA = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 sideB = -sideA;
            Vector3 toBase = basePosition - impactCenter;
            toBase.y = 0f;
            Vector3 side = Vector3.Dot(sideA, toBase) >= Vector3.Dot(sideB, toBase) ? sideA : sideB;

            actionCamPos = impactCenter + side * zoomSideDistance - dir * zoomBackDistance + Vector3.up * zoomHeight;
            actionCamRot = Quaternion.LookRotation((impactCenter - actionCamPos).normalized, Vector3.up);

            elapsed = 0f;
            trackElapsed = 0f;
            postExplodeElapsed = 0f;
            returnElapsed = 0f;
            currentShake = shakeStrength;
            returning = false;
            isPlaying = true;
            Time.timeScale = slowTimeScale;
        }

        public void StopImmediate()
        {
            UnsubscribeTarget();
            isPlaying = false;
            returning = false;
            Time.timeScale = 1f;
            if (targetCamera != null && baseCached)
            {
                targetCamera.transform.SetPositionAndRotation(basePosition, baseRotation);
                targetCamera.fieldOfView = baseFov;
            }
        }

        private void UnsubscribeTarget()
        {
            if (targetParticipant == null)
                return;

            targetParticipant.WallBounced -= HandleWallBounced;
            targetParticipant.Exploded -= HandleExploded;
            targetParticipant = null;
        }

        private void HandleWallBounced()
        {
            currentShake = Mathf.Max(currentShake, shakeStrength * 0.85f);
        }

        private void HandleExploded()
        {
            currentShake = Mathf.Max(currentShake, shakeStrength * 1.8f);
        }

        private void LateUpdate()
        {
            if (!isPlaying || targetCamera == null)
                return;

            float udt = Time.unscaledDeltaTime;
            elapsed += udt;
            currentShake = Mathf.MoveTowards(currentShake, 0f, udt * 0.9f);
            Vector3 shakeOffset = currentShake > 0.001f ? Random.insideUnitSphere * currentShake : Vector3.zero;

            float tZoomEnd = zoomInDuration;
            float tSlowEnd = tZoomEnd + slowHoldDuration;

            if (!returning && elapsed < tZoomEnd)
            {
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, zoomInDuration));
                float ease = 1f - Mathf.Pow(1f - t, 3f);

                targetCamera.transform.position = Vector3.Lerp(basePosition, actionCamPos, ease) + shakeOffset;
                targetCamera.transform.rotation = Quaternion.Slerp(baseRotation, actionCamRot, ease);
                targetCamera.fieldOfView = Mathf.Lerp(baseFov, zoomFov, ease);
                Time.timeScale = slowTimeScale;
            }
            else if (!returning && elapsed < tSlowEnd)
            {
                float t = Mathf.Clamp01((elapsed - tZoomEnd) / Mathf.Max(0.01f, slowHoldDuration));
                Vector3 focus = ComputeLiveFocus(Mathf.Lerp(0.45f, 0.75f, t));
                Quaternion lookRot = Quaternion.LookRotation((focus - actionCamPos).normalized, Vector3.up);

                targetCamera.transform.position = actionCamPos + shakeOffset;
                targetCamera.transform.rotation = Quaternion.Slerp(targetCamera.transform.rotation, lookRot, 1f - Mathf.Exp(-14f * udt));
                targetCamera.fieldOfView = zoomFov;
                Time.timeScale = slowTimeScale;
            }
            else if (!returning)
            {
                // 슬로우 해제 후 방 안에서 3번 튕기고 폭발하는 장면을 넓게 추적
                trackElapsed += udt;
                Time.timeScale = Mathf.Lerp(slowTimeScale, 1f, Mathf.Clamp01(trackElapsed * 5f));

                float pullT = Mathf.Clamp01(trackElapsed / 0.35f);
                Vector3 watchPos = Vector3.Lerp(actionCamPos, basePosition, pullT * 0.78f);
                Vector3 focus = ComputeLiveFocus(0.85f);
                Quaternion trackRot = Quaternion.LookRotation((focus - watchPos).normalized, Vector3.up);

                targetCamera.transform.position = watchPos + shakeOffset;
                targetCamera.transform.rotation = Quaternion.Slerp(targetCamera.transform.rotation, trackRot, 1f - Mathf.Exp(-10f * udt));
                targetCamera.fieldOfView = Mathf.Lerp(zoomFov, baseFov, pullT * 0.8f);

                bool exploded = targetParticipant == null || targetParticipant.IsExploded || !targetParticipant.IsRocketFlying;
                if (exploded)
                    postExplodeElapsed += udt;

                if (postExplodeElapsed >= postExplodeHoldDuration || trackElapsed >= maxTrackDuration)
                {
                    returning = true;
                    returnElapsed = 0f;
                    returnStartPos = targetCamera.transform.position;
                    returnStartRot = targetCamera.transform.rotation;
                    returnStartFov = targetCamera.fieldOfView;
                }
            }
            else
            {
                returnElapsed += udt;
                float t = Mathf.Clamp01(returnElapsed / Mathf.Max(0.01f, returnDuration));
                float ease = 1f - Mathf.Pow(1f - t, 3f);

                Time.timeScale = 1f;
                targetCamera.transform.position = Vector3.Lerp(returnStartPos, basePosition, ease);
                targetCamera.transform.rotation = Quaternion.Slerp(returnStartRot, baseRotation, ease);
                targetCamera.fieldOfView = Mathf.Lerp(returnStartFov, baseFov, ease);

                if (t >= 1f)
                    StopImmediate();
            }
        }

        private Vector3 ComputeLiveFocus(float targetWeight)
        {
            Vector3 aPos = attackerTransform != null ? attackerTransform.position : impactCenter;
            Vector3 tPos = targetParticipant != null ? targetParticipant.transform.position : impactCenter;
            return Vector3.Lerp(aPos, tPos, targetWeight) + Vector3.up * 0.65f;
        }
    }
}
