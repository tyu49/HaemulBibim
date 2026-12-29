using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    public enum FiveSecondTimerDefeatEffectType : byte
    {
        BlackHole = 1,
        RoadRoller = 2,
        AngelAscension = 3,
        CowerPose = 4,
        TruckHit = 5
    }

    public sealed class FiveSecondTimerDefeatEffectPlayer : MonoBehaviour
    {
        [Header("캐릭터 참조 (전광판/포디움은 제외하고 캐릭터 모델만 지정)")]
        [SerializeField] private Transform modelRoot;
        [SerializeField] private Animator animator;
        [SerializeField] private Renderer[] characterRenderers;

        [Header("연출 카메라 (선택)")]
        [SerializeField] private bool useFocusCamera = true;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private float cameraTransitionDuration = 0.28f;
        [SerializeField] private float cameraPostLockDelay = 0.18f;
        [SerializeField] private float cameraFocusDistance = 5.4f;
        [SerializeField] private float cameraFocusHeightOffset = 1.9f;
        [SerializeField] private float cameraLookHeightOffset = 1.55f;

        [Header("1. 블랙홀 흡수 (BlackHole)")]
        [SerializeField] private Vector3 blackHoleLocalOffset = new Vector3(0f, 2.55f, 0f);
        [SerializeField] private float blackHoleCoreScale = 0.72f;
        [SerializeField] private float blackHoleSpawnDuration = 0.55f;
        [SerializeField] private float blackHolePullDuration = 1.65f;
        [SerializeField] private float blackHoleCollapseDuration = 0.45f;
        [SerializeField] private float maxSpinSpeedDegPerSec = 1080f;
        [SerializeField] private float maxStretchY = 2.05f;
        [SerializeField] private float spiralRadius = 0.26f;
        [SerializeField] private Color coreColor = new Color(0.01f, 0.01f, 0.03f, 1f);
        [SerializeField] private Color rimColor = new Color(0.62f, 0.24f, 1.00f, 1f);
        [SerializeField] private Color diskColor = new Color(0.28f, 0.62f, 1.00f, 0.92f);

        [Header("2. 로드롤러 낙하 (RoadRoller)")]
        [SerializeField] private GameObject roadRollerPrefab;
        [SerializeField] private float roadRollerScale = 1.0f;
        [SerializeField] private float roadRollerIdleDelay = 1.0f;
        [SerializeField] private float roadRollerFallVelocity = 78.0f;
        [SerializeField] private float roadRollerFallDuration = 0.78f;
        [SerializeField] private float roadRollerSinkDepth = 0.95f;
        [SerializeField] private Vector3 roadRollerFallDirection = new Vector3(-0.42f, 1.0f, 0.18f);
        [SerializeField] private Vector3 roadRollerImpactEuler = new Vector3(354.367188f, 177.368317f, 339.542328f);
        [SerializeField] private float roadRollerCameraDistance = 11.2f;
        [SerializeField] private float roadRollerCameraHeightOffset = 3.8f;
        [SerializeField] private float roadRollerCameraLookHeightOffset = 1.6f;
        [SerializeField] private float roadRollerShakeDuration = 0.65f;
        [SerializeField] private float roadRollerShakeMagnitude = 0.42f;
        [SerializeField] private float roadRollerAftermathHold = 1.45f;

        [Header("3. 천사 승천 (AngelAscension)")]
        [SerializeField] private GameObject angelHaloPrefab;
        [SerializeField] private GameObject angelWingsPrefab;
        [SerializeField] private float angelBeamStartDuration = 0.65f;
        [SerializeField] private float angelHaloDropDuration = 0.85f;
        [SerializeField] private float angelHaloDropStartHeight = 3.6f;
        [SerializeField] private Vector3 angelHaloLocalOffset = new Vector3(0f, 1.38f, 0f);
        [SerializeField] private Vector3 angelWingsLocalOffset = new Vector3(0f, 0.82f, 0f);
        [SerializeField] private float angelHaloScale = 1.0f;
        [SerializeField] private float angelWingsScale = 1.0f;
        [SerializeField] private float angelWingsGrowDuration = 0.75f;
        [SerializeField] private float angelAscendDuration = 2.1f;
        [SerializeField] private float angelAscendHeight = 4.2f;
        [SerializeField] private float angelFlashInDuration = 0.55f;
        [SerializeField] private float angelFlashHoldDuration = 0.22f;
        [SerializeField] private float angelFlashOutDuration = 0.65f;
        [SerializeField] private float angelCameraDistance = 6.2f;
        [SerializeField] private float angelCameraHeightOffset = 2.0f;
        [SerializeField] private float angelCameraLookHeightOffset = 1.45f;
        [SerializeField] private float angelCameraOrbitDegrees = 140f;
        [SerializeField] private float angelCameraRiseRatio = 0.42f;
        [SerializeField] private float angelHeadLookUpDegrees = 20f;
        [SerializeField] private float angelArmSpreadDegrees = 40f;

        [Header("4. 공포 웅크리기 포즈 (CowerPose)")]
        [SerializeField] private AnimationClip cowerPoseClip;
        [SerializeField] private float cowerHoldDuration = 3.0f;

        [Header("5. 트럭 충돌 (TruckHit)")]
        [SerializeField] private GameObject truckPrefab;
        [SerializeField] private float truckScale = 1.0f;
        [SerializeField] private float truckYawOffsetDegrees = 0f;
        [SerializeField] private float truckZoomDuration = 0.45f;
        [SerializeField] private float truckPoseHoldDuration = 1.05f;
        [SerializeField] private float truckZoomDistance = 2.65f;
        [SerializeField] private float truckZoomHeight = 1.1f;
        [SerializeField] private float truckRevealCamDuration = 0.75f;
        [SerializeField] private Vector3 truckRevealCamOffset = new Vector3(2.2f, 2.2f, 5.0f);
        [SerializeField] private float truckSpawnDistance = 34f;
        [SerializeField] private float truckApproachDuration = 1.45f;
        [SerializeField] private float truckFollowThroughDistance = 18f;
        [SerializeField] private float truckLaunchSpeed = 28f;
        [SerializeField] private float truckLaunchDuration = 1.25f;
        [SerializeField] private float truckShakeDuration = 0.35f;
        [SerializeField] private float truckShakeMagnitude = 0.28f;

        private Coroutine activeRoutine;
        private GameObject tempFxRoot;
        private readonly List<Material> tempMaterials = new List<Material>();
        private readonly List<Mesh> tempMeshes = new List<Mesh>();
        private readonly List<Texture2D> tempTextures = new List<Texture2D>();

        private Vector3 cachedModelLocalPos;
        private Quaternion cachedModelLocalRot;
        private Vector3 cachedModelLocalScale;
        private bool[] cachedRendererStates;
        private bool wasAnimatorEnabled;
        private bool cachedState;

        private Transform headBone;
        private Transform leftArmBone;
        private Transform rightArmBone;
        private Quaternion cachedHeadLocalRot;
        private Quaternion cachedLeftArmLocalRot;
        private Quaternion cachedRightArmLocalRot;

        private bool hasSavedCameraTransform;
        private Vector3 savedCameraPosition;
        private Quaternion savedCameraRotation;

        public bool IsPlaying => activeRoutine != null;

        public float GetDuration(FiveSecondTimerDefeatEffectType type)
        {
            float camIntro = useFocusCamera ? Mathf.Max(0.01f, cameraTransitionDuration) : 0f;
            switch (type)
            {
                case FiveSecondTimerDefeatEffectType.BlackHole:
                    return camIntro + Mathf.Max(0f, cameraPostLockDelay) + blackHoleSpawnDuration + blackHolePullDuration + blackHoleCollapseDuration;
                case FiveSecondTimerDefeatEffectType.RoadRoller:
                    return camIntro + roadRollerIdleDelay + roadRollerFallDuration + roadRollerShakeDuration + roadRollerAftermathHold;
                case FiveSecondTimerDefeatEffectType.AngelAscension:
                    return camIntro + angelBeamStartDuration + angelHaloDropDuration + angelWingsGrowDuration
                        + angelAscendDuration + angelFlashInDuration + angelFlashHoldDuration + angelFlashOutDuration;
                case FiveSecondTimerDefeatEffectType.CowerPose:
                    return Mathf.Max(0.5f, cowerHoldDuration);
                case FiveSecondTimerDefeatEffectType.TruckHit:
                    return (useFocusCamera ? truckZoomDuration + truckRevealCamDuration : 0f)
                        + truckPoseHoldDuration + truckApproachDuration + truckLaunchDuration + 0.45f;
                default:
                    return 3.0f;
            }
        }

        public void SetCharacterOnlyVisible(bool visible)
        {
            ResolveReferences();
            CacheInitialState();
            SetCharacterRenderersVisible(visible);
        }

        private void Awake()
        {
            ResolveReferences();
            CacheInitialState();
        }

        private void OnDisable()
        {
            StopAndReset();
        }

        public void Play(FiveSecondTimerDefeatEffectType type, Action onComplete = null)
        {
            StopAndReset();
            ResolveReferences();
            CacheInitialState();

            switch (type)
            {
                case FiveSecondTimerDefeatEffectType.BlackHole:
                    activeRoutine = StartCoroutine(PlayBlackHoleRoutine(onComplete));
                    break;
                case FiveSecondTimerDefeatEffectType.RoadRoller:
                    activeRoutine = StartCoroutine(PlayRoadRollerRoutine(onComplete));
                    break;
                case FiveSecondTimerDefeatEffectType.AngelAscension:
                    activeRoutine = StartCoroutine(PlayAngelAscensionRoutine(onComplete));
                    break;
                case FiveSecondTimerDefeatEffectType.CowerPose:
                    activeRoutine = StartCoroutine(PlayCowerPoseRoutine(onComplete));
                    break;
                case FiveSecondTimerDefeatEffectType.TruckHit:
                    activeRoutine = StartCoroutine(PlayTruckHitRoutine(onComplete));
                    break;
                default:
                    onComplete?.Invoke();
                    break;
            }
        }

        public void StopAndReset()
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }

            FiveSecondTimerAudio.Instance?.StopDefeatAudio(0.15f);
            CleanupTempFx();
            RestoreInitialState();
            RestoreCameraImmediate();
        }

        private IEnumerator PlayBlackHoleRoutine(Action onComplete)
        {
            if (modelRoot == null)
            {
                activeRoutine = null;
                onComplete?.Invoke();
                yield break;
            }

            // 1. 카메라 포커스 이동 (활성화된 경우)
            if (useFocusCamera && targetCamera != null)
            {
                SaveCameraTransform();
                Vector3 baseWorld = modelRoot.position;
                Vector3 lookTarget = baseWorld + Vector3.up * cameraLookHeightOffset;
                Vector3 forwardDir = modelRoot.forward;
                if (forwardDir.sqrMagnitude < 0.001f)
                    forwardDir = Vector3.forward;

                Vector3 desiredPos = baseWorld + forwardDir.normalized * cameraFocusDistance + Vector3.up * cameraFocusHeightOffset;
                Quaternion desiredRot = Quaternion.LookRotation((lookTarget - desiredPos).normalized, Vector3.up);

                float camElapsed = 0f;
                float safeCamDur = Mathf.Max(0.01f, cameraTransitionDuration);
                while (camElapsed < safeCamDur)
                {
                    camElapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(camElapsed / safeCamDur);
                    float eased = EaseInOutCubic(t);
                    targetCamera.transform.SetPositionAndRotation(
                        Vector3.Lerp(savedCameraPosition, desiredPos, eased),
                        Quaternion.Slerp(savedCameraRotation, desiredRot, eased));
                    yield return null;
                }

                targetCamera.transform.SetPositionAndRotation(desiredPos, desiredRot);
                if (cameraPostLockDelay > 0f)
                    yield return new WaitForSeconds(cameraPostLockDelay);
            }

            // 2. 블랙홀 생성 (캐릭터 머리 위 월드 기준)
            FiveSecondTimerAudio.Instance?.PlayBlackHole();
            Vector3 holeWorldPos = modelRoot.TransformPoint(blackHoleLocalOffset);
            GameObject holeRoot = BuildBlackHoleVisual(holeWorldPos, out Transform ringA, out Transform ringB, out Transform halo);
            holeRoot.transform.localScale = Vector3.zero;

            float spawnElapsed = 0f;
            float safeSpawn = Mathf.Max(0.05f, blackHoleSpawnDuration);
            while (spawnElapsed < safeSpawn)
            {
                spawnElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(spawnElapsed / safeSpawn);
                float eased = EaseOutBack(t);
                holeRoot.transform.localScale = Vector3.one * (blackHoleCoreScale * eased);
                RotateRings(ringA, ringB, halo, Time.deltaTime, 120f);
                yield return null;
            }
            holeRoot.transform.localScale = Vector3.one * blackHoleCoreScale;

            // 3. 캐릭터만 비틀리며 머리 위 블랙홀로 빨려 들어감
            if (animator != null)
                animator.enabled = false;

            Transform parentTf = modelRoot.parent;
            Vector3 startWorldPos = modelRoot.position;
            Quaternion startWorldRot = modelRoot.rotation;
            Vector3 startLocalScale = cachedModelLocalScale;
            float cumulativeSpin = 0f;

            float pullElapsed = 0f;
            float safePull = Mathf.Max(0.1f, blackHolePullDuration);
            while (pullElapsed < safePull)
            {
                pullElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(pullElapsed / safePull);
                float pullEase = t * t * (0.4f + 0.6f * t);

                // 회전 속도가 점점 빨라지며 몸이 비틀림
                float spinSpeed = Mathf.Lerp(90f, maxSpinSpeedDegPerSec, t * t);
                cumulativeSpin += spinSpeed * Time.deltaTime;

                float wobble = Mathf.Sin(t * Mathf.PI * 10f) * Mathf.Lerp(8f, 34f, t);
                float spiralAmp = spiralRadius * (1f - pullEase) * Mathf.Sin(t * Mathf.PI);
                Vector3 spiralOffset = new Vector3(
                    Mathf.Cos(cumulativeSpin * Mathf.Deg2Rad) * spiralAmp,
                    0f,
                    Mathf.Sin(cumulativeSpin * Mathf.Deg2Rad) * spiralAmp);

                Vector3 targetWorldPos = Vector3.Lerp(startWorldPos, holeWorldPos, pullEase) + spiralOffset;
                Quaternion twistRot = startWorldRot * Quaternion.Euler(wobble, cumulativeSpin, -wobble * 0.65f);

                modelRoot.position = targetWorldPos;
                modelRoot.rotation = twistRot;

                // 스파게티화: 중간까지 세로로 길어지다가 블랙홀 안으로 급격히 축소
                float stretchFactor = t < 0.58f
                    ? Mathf.Lerp(1f, maxStretchY, EaseOutCubic(t / 0.58f))
                    : Mathf.Lerp(maxStretchY, 0.02f, EaseInCubic((t - 0.58f) / 0.42f));
                float thinFactor = t < 0.58f
                    ? Mathf.Lerp(1f, 0.42f, t / 0.58f)
                    : Mathf.Lerp(0.42f, 0.02f, EaseInCubic((t - 0.58f) / 0.42f));

                modelRoot.localScale = new Vector3(
                    startLocalScale.x * thinFactor,
                    startLocalScale.y * stretchFactor,
                    startLocalScale.z * thinFactor);

                // 흡수되는 동안 블랙홀 링도 가속 회전
                RotateRings(ringA, ringB, halo, Time.deltaTime, Mathf.Lerp(160f, 640f, t));
                float pulse = 1f + Mathf.Sin(t * Mathf.PI * 8f) * 0.08f;
                holeRoot.transform.localScale = Vector3.one * (blackHoleCoreScale * pulse);

                yield return null;
            }

            // 캐릭터만 숨김 (전광판/포디움/버튼은 그대로 유지)
            SetCharacterRenderersVisible(false);
            if (parentTf != null)
                modelRoot.position = holeWorldPos;

            // 4. 블랙홀 수축 소멸
            float collapseElapsed = 0f;
            float safeCollapse = Mathf.Max(0.05f, blackHoleCollapseDuration);
            Vector3 collapseStartScale = holeRoot.transform.localScale;
            while (collapseElapsed < safeCollapse)
            {
                collapseElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(collapseElapsed / safeCollapse);
                float eased = t * t * t;
                holeRoot.transform.localScale = Vector3.Lerp(collapseStartScale, Vector3.zero, eased);
                RotateRings(ringA, ringB, halo, Time.deltaTime, Mathf.Lerp(640f, 920f, t));
                yield return null;
            }

            FiveSecondTimerAudio.Instance?.StopDefeatAudio(0.25f);
            CleanupTempFx();
            RestoreCameraImmediate();
            activeRoutine = null;
            onComplete?.Invoke();
        }

        private IEnumerator PlayRoadRollerRoutine(Action onComplete)
        {
            if (modelRoot == null)
            {
                activeRoutine = null;
                onComplete?.Invoke();
                yield break;
            }

            Vector3 baseWorld = modelRoot.position;
            Vector3 cameraBasePos = Vector3.zero;
            Quaternion cameraBaseRot = Quaternion.identity;

            // 1. 로드롤러와 바닥 먼지가 잘 보이도록 카메라 포커스 이동
            if (useFocusCamera && targetCamera != null)
            {
                SaveCameraTransform();
                Vector3 lookTarget = baseWorld + Vector3.up * roadRollerCameraLookHeightOffset;
                Vector3 forwardDir = modelRoot.forward;
                if (forwardDir.sqrMagnitude < 0.001f)
                    forwardDir = Vector3.forward;

                cameraBasePos = baseWorld + forwardDir.normalized * roadRollerCameraDistance + Vector3.up * roadRollerCameraHeightOffset;
                cameraBaseRot = Quaternion.LookRotation((lookTarget - cameraBasePos).normalized, Vector3.up);

                float camElapsed = 0f;
                float safeCamDur = Mathf.Max(0.01f, cameraTransitionDuration);
                while (camElapsed < safeCamDur)
                {
                    camElapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(camElapsed / safeCamDur);
                    float eased = EaseInOutCubic(t);
                    targetCamera.transform.SetPositionAndRotation(
                        Vector3.Lerp(savedCameraPosition, cameraBasePos, eased),
                        Quaternion.Slerp(savedCameraRotation, cameraBaseRot, eased));
                    yield return null;
                }

                targetCamera.transform.SetPositionAndRotation(cameraBasePos, cameraBaseRot);
            }
            else if (targetCamera != null)
            {
                cameraBasePos = targetCamera.transform.position;
                cameraBaseRot = targetCamera.transform.rotation;
            }

            // 2. 충돌 전 3초 대기 (아무 일 없음)
            if (roadRollerIdleDelay > 0f)
                yield return new WaitForSeconds(roadRollerIdleDelay);

            // 3. 대각선 방향에서 빠른 속도로 범퍼(앞쪽 드럼)가 아래를 향해 낙하
            FiveSecondTimerAudio.Instance?.PlayRoadRollerFall();
            CleanupTempFx();
            tempFxRoot = new GameObject("RoadRollerDefeatFX");

            float safeFallDur = Mathf.Max(0.1f, roadRollerFallDuration);
            float safeVelocity = Mathf.Max(1f, roadRollerFallVelocity);
            float dropDistance = safeVelocity * safeFallDur;

            Vector3 fallDir = roadRollerFallDirection.sqrMagnitude > 0.001f
                ? roadRollerFallDirection.normalized
                : new Vector3(-0.42f, 1.0f, 0.18f).normalized;
            if (fallDir.y < 0.2f)
                fallDir = new Vector3(fallDir.x, 1.0f, fallDir.z).normalized;

            Vector3 impactWorldPos = baseWorld + Vector3.down * Mathf.Max(0f, roadRollerSinkDepth);
            Vector3 startWorldPos = impactWorldPos + fallDir * dropDistance;
            Quaternion rollerRot = modelRoot.rotation * Quaternion.Euler(roadRollerImpactEuler);

            GameObject rollerObj = SpawnRoadRollerObject(tempFxRoot.transform, startWorldPos, rollerRot);
            if (animator != null)
                animator.enabled = false;

            Vector3 startLocalScale = cachedModelLocalScale;
            float fallElapsed = 0f;
            while (fallElapsed < safeFallDur)
            {
                fallElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(fallElapsed / safeFallDur);
                // 떨어질수록 묵직하게 가속되는 대각선 낙하
                float accelT = Mathf.Lerp(t, t * t, 0.45f);
                Vector3 currentPos = Vector3.Lerp(startWorldPos, impactWorldPos, accelT);
                if (rollerObj != null)
                    rollerObj.transform.position = currentPos;

                // 충돌 직전 구간에서 캐릭터가 납작하게 눌리는 연출
                if (t > 0.86f)
                {
                    float squashT = Mathf.InverseLerp(0.86f, 1.0f, t);
                    float sy = Mathf.Lerp(1f, 0.08f, squashT);
                    float sxz = Mathf.Lerp(1f, 1.45f, squashT);
                    modelRoot.localScale = new Vector3(
                        startLocalScale.x * sxz,
                        startLocalScale.y * sy,
                        startLocalScale.z * sxz);
                }

                yield return null;
            }

            if (rollerObj != null)
                rollerObj.transform.position = impactWorldPos;

            // 캐릭터만 숨김 (전광판/포디움/버튼은 유지)
            SetCharacterRenderersVisible(false);

            // 4. 바닥 충돌 먼지 바람 생성 및 화면 진동
            FiveSecondTimerAudio.Instance?.PlayRoadRollerImpact();
            SpawnRoadRollerDustBurst(tempFxRoot.transform, baseWorld);

            float shakeElapsed = 0f;
            float safeShakeDur = Mathf.Max(0.05f, roadRollerShakeDuration);
            while (shakeElapsed < safeShakeDur)
            {
                shakeElapsed += Time.deltaTime;
                float norm = Mathf.Clamp01(shakeElapsed / safeShakeDur);
                float damper = (1f - norm) * (1f - norm);

                if (targetCamera != null)
                {
                    Vector3 offset = UnityEngine.Random.insideUnitSphere * (roadRollerShakeMagnitude * damper);
                    targetCamera.transform.SetPositionAndRotation(cameraBasePos + offset, cameraBaseRot);
                }

                yield return null;
            }

            if (targetCamera != null)
                targetCamera.transform.SetPositionAndRotation(cameraBasePos, cameraBaseRot);

            // 5. 바닥에 박힌 여운 유지 후 정리
            float remainingHold = Mathf.Max(0.2f, roadRollerAftermathHold);
            yield return new WaitForSeconds(remainingHold);

            FiveSecondTimerAudio.Instance?.StopDefeatAudio(0.25f);
            CleanupTempFx();
            RestoreCameraImmediate();
            activeRoutine = null;
            onComplete?.Invoke();
        }

        private IEnumerator PlayAngelAscensionRoutine(Action onComplete)
        {
            if (modelRoot == null)
            {
                activeRoutine = null;
                onComplete?.Invoke();
                yield break;
            }

            Vector3 baseWorld = modelRoot.position;

            // 1. 카메라 포커스 이동
            if (useFocusCamera && targetCamera != null)
            {
                SaveCameraTransform();
                Vector3 lookTarget = baseWorld + Vector3.up * angelCameraLookHeightOffset;
                Vector3 forwardDir = modelRoot.forward;
                if (forwardDir.sqrMagnitude < 0.001f)
                    forwardDir = Vector3.forward;

                Vector3 desiredPos = baseWorld + forwardDir.normalized * angelCameraDistance + Vector3.up * angelCameraHeightOffset;
                Quaternion desiredRot = Quaternion.LookRotation((lookTarget - desiredPos).normalized, Vector3.up);

                float camElapsed = 0f;
                float safeCamDur = Mathf.Max(0.01f, cameraTransitionDuration);
                while (camElapsed < safeCamDur)
                {
                    camElapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(camElapsed / safeCamDur);
                    float eased = EaseInOutCubic(t);
                    targetCamera.transform.SetPositionAndRotation(
                        Vector3.Lerp(savedCameraPosition, desiredPos, eased),
                        Quaternion.Slerp(savedCameraRotation, desiredRot, eased));
                    yield return null;
                }

                targetCamera.transform.SetPositionAndRotation(desiredPos, desiredRot);
            }

            CleanupTempFx();
            tempFxRoot = new GameObject("AngelAscensionFX");

            // 2. 위에서 쏟아지는 빛기둥(반투명 메쉬 + 스포트라이트) 생성
            FiveSecondTimerAudio.Instance?.PlayAngelAscend();
            GameObject beamObj = CreateLightBeamObject(tempFxRoot.transform, baseWorld + Vector3.up * 4.5f, out Material beamMat);
            var spotGo = new GameObject("AngelSpotLight");
            spotGo.transform.SetParent(tempFxRoot.transform, false);
            spotGo.transform.position = baseWorld + Vector3.up * 7.5f;
            spotGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Light spotLight = spotGo.AddComponent<Light>();
            spotLight.type = LightType.Spot;
            spotLight.color = new Color(1f, 0.98f, 0.90f, 1f);
            spotLight.range = 18f;
            spotLight.spotAngle = 42f;
            spotLight.intensity = 0f;

            float beamElapsed = 0f;
            float safeBeamDur = Mathf.Max(0.1f, angelBeamStartDuration);
            while (beamElapsed < safeBeamDur)
            {
                beamElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(beamElapsed / safeBeamDur);
                float eased = EaseOutCubic(t);
                spotLight.intensity = Mathf.Lerp(0f, 22f, eased);
                SetMaterialAlpha(beamMat, new Color(1f, 0.97f, 0.86f, Mathf.Lerp(0f, 0.34f, eased)));
                yield return null;
            }

            // 3. 천사링이 위에서 머리 위로 내려옴
            GameObject haloObj = SpawnAngelPart(angelHaloPrefab, "AngelHalo", tempFxRoot.transform, new Color(1f, 0.90f, 0.42f, 1f));
            Vector3 haloTargetWorld = modelRoot.TransformPoint(angelHaloLocalOffset);
            Vector3 haloStartWorld = haloTargetWorld + Vector3.up * Mathf.Max(0.5f, angelHaloDropStartHeight);
            haloObj.transform.position = haloStartWorld;
            haloObj.transform.rotation = modelRoot.rotation;
            haloObj.transform.localScale = Vector3.one * Mathf.Max(0.1f, angelHaloScale);

            float haloElapsed = 0f;
            float safeHaloDur = Mathf.Max(0.1f, angelHaloDropDuration);
            while (haloElapsed < safeHaloDur)
            {
                haloElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(haloElapsed / safeHaloDur);
                float eased = EaseOutCubic(t);
                haloObj.transform.position = Vector3.Lerp(haloStartWorld, haloTargetWorld, eased);
                haloObj.transform.Rotate(Vector3.up, 120f * Time.deltaTime, Space.Self);
                yield return null;
            }
            haloObj.transform.position = haloTargetWorld;

            // 4. 등 뒤에 천사 날개가 돋아남 + 고개 20도 위로 & 양팔 40도 펼침
            if (animator != null)
                animator.enabled = false;

            GameObject wingsObj = SpawnAngelPart(angelWingsPrefab, "AngelWings", tempFxRoot.transform, new Color(0.98f, 0.98f, 1.0f, 1f));
            Vector3 wingsBaseOffsetWorld = modelRoot.TransformPoint(angelWingsLocalOffset) - modelRoot.position;
            Vector3 haloBaseOffsetWorld = haloTargetWorld - modelRoot.position;
            wingsObj.transform.position = modelRoot.position + wingsBaseOffsetWorld;
            wingsObj.transform.rotation = modelRoot.rotation;
            wingsObj.transform.localScale = Vector3.zero;

            // 월드 기준 회전 목표 계산 (본 로컬 축과 무관하게 정확히 위/양옆으로 회전)
            Quaternion headStartLocal = headBone != null ? headBone.localRotation : Quaternion.identity;
            Quaternion leftArmStartLocal = leftArmBone != null ? leftArmBone.localRotation : Quaternion.identity;
            Quaternion rightArmStartLocal = rightArmBone != null ? rightArmBone.localRotation : Quaternion.identity;

            Quaternion headTargetLocal = ComputeHeadLookUpLocalRotation(headBone, angelHeadLookUpDegrees);
            Quaternion leftArmTargetLocal = ComputeArmSpreadLocalRotation(leftArmBone, -modelRoot.right, angelArmSpreadDegrees);
            Quaternion rightArmTargetLocal = ComputeArmSpreadLocalRotation(rightArmBone, modelRoot.right, angelArmSpreadDegrees);

            float growElapsed = 0f;
            float safeGrowDur = Mathf.Max(0.1f, angelWingsGrowDuration);
            Vector3 wingsFullScale = Vector3.one * Mathf.Max(0.1f, angelWingsScale);
            while (growElapsed < safeGrowDur)
            {
                growElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(growElapsed / safeGrowDur);
                float eased = EaseOutBack(t);
                float poseT = EaseOutCubic(t);
                wingsObj.transform.localScale = wingsFullScale * eased;
                haloObj.transform.Rotate(Vector3.up, 90f * Time.deltaTime, Space.Self);

                if (headBone != null)
                    headBone.localRotation = Quaternion.Slerp(headStartLocal, headTargetLocal, poseT);
                if (leftArmBone != null)
                    leftArmBone.localRotation = Quaternion.Slerp(leftArmStartLocal, leftArmTargetLocal, poseT);
                if (rightArmBone != null)
                    rightArmBone.localRotation = Quaternion.Slerp(rightArmStartLocal, rightArmTargetLocal, poseT);

                yield return null;
            }
            wingsObj.transform.localScale = wingsFullScale;
            if (headBone != null) headBone.localRotation = headTargetLocal;
            if (leftArmBone != null) leftArmBone.localRotation = leftArmTargetLocal;
            if (rightArmBone != null) rightArmBone.localRotation = rightArmTargetLocal;

            // 5. 날개를 달고 계속 위로 승천 + 카메라는 위쪽으로 회전하며 따라감
            if (animator != null)
                animator.enabled = false;

            Vector3 startModelWorld = modelRoot.position;
            Vector3 baseForwardDir = modelRoot.forward.sqrMagnitude > 0.001f ? modelRoot.forward.normalized : Vector3.forward;
            float baseYaw = Mathf.Atan2(baseForwardDir.x, baseForwardDir.z) * Mathf.Rad2Deg;

            float safeAscendDur = Mathf.Max(0.2f, angelAscendDuration);
            float safeFlashIn = Mathf.Max(0.1f, angelFlashInDuration);
            float totalRiseDuration = safeAscendDur + safeFlashIn;
            float riseSpeed = Mathf.Max(0.5f, angelAscendHeight) / safeAscendDur;

            float ascendElapsed = 0f;
            float cumulativeRise = 0f;
            while (ascendElapsed < safeAscendDur)
            {
                ascendElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(ascendElapsed / safeAscendDur);
                float totalT = Mathf.Clamp01(ascendElapsed / totalRiseDuration);
                float easedSpeedFactor = Mathf.Lerp(0.45f, 1.35f, EaseInOutCubic(t));
                cumulativeRise += riseSpeed * easedSpeedFactor * Time.deltaTime;

                Vector3 currentModelPos = startModelWorld + Vector3.up * cumulativeRise;
                modelRoot.position = currentModelPos;

                // 날개와 링이 캐릭터를 따라 올라가며 미세하게 퍼덕임/회전
                float flap = 1f + Mathf.Sin(ascendElapsed * 8.5f) * 0.12f;
                wingsObj.transform.position = currentModelPos + wingsBaseOffsetWorld;
                wingsObj.transform.localScale = new Vector3(wingsFullScale.x * flap, wingsFullScale.y, wingsFullScale.z);

                haloObj.transform.position = currentModelPos + haloBaseOffsetWorld;
                haloObj.transform.Rotate(Vector3.up, 95f * Time.deltaTime, Space.Self);

                // 카메라는 캐릭터보다 천천히 올라가며 주변을 회전해 위쪽을 올려다봄
                UpdateAngelOrbitCamera(startModelWorld, currentModelPos, baseYaw, totalT);

                // 올라가는 후반부로 갈수록 빛 세기를 서서히 올림
                spotLight.intensity = Mathf.Lerp(22f, 55f, t * t);
                SetMaterialAlpha(beamMat, new Color(1f, 0.98f, 0.92f, Mathf.Lerp(0.34f, 0.62f, t)));
                yield return null;
            }

            // 6. 계속 상승·회전하면서 빛의 세기를 키워 전체 화면을 흰색으로 가림
            GameObject flashCanvasObj = CreateWhiteFlashOverlay(tempFxRoot.transform, out UnityEngine.UI.Image flashImage);
            float flashInElapsed = 0f;
            while (flashInElapsed < safeFlashIn)
            {
                flashInElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(flashInElapsed / safeFlashIn);
                float totalT = Mathf.Clamp01((safeAscendDur + flashInElapsed) / totalRiseDuration);
                float eased = EaseInCubic(t);

                cumulativeRise += riseSpeed * 1.45f * Time.deltaTime;
                Vector3 currentModelPos = startModelWorld + Vector3.up * cumulativeRise;
                modelRoot.position = currentModelPos;

                float flap = 1f + Mathf.Sin((safeAscendDur + flashInElapsed) * 9.5f) * 0.14f;
                wingsObj.transform.position = currentModelPos + wingsBaseOffsetWorld;
                wingsObj.transform.localScale = new Vector3(wingsFullScale.x * flap, wingsFullScale.y, wingsFullScale.z);
                haloObj.transform.position = currentModelPos + haloBaseOffsetWorld;
                haloObj.transform.Rotate(Vector3.up, 110f * Time.deltaTime, Space.Self);

                UpdateAngelOrbitCamera(startModelWorld, currentModelPos, baseYaw, totalT);

                spotLight.intensity = Mathf.Lerp(55f, 120f, eased);
                flashImage.color = new Color(1f, 1f, 1f, eased);
                yield return null;
            }
            flashImage.color = Color.white;

            // 완전히 가린 상태에서 캐릭터·천사링·날개·빛기둥 숨김 (전광판/포디움/버튼은 유지)
            SetCharacterRenderersVisible(false);
            haloObj.SetActive(false);
            wingsObj.SetActive(false);
            beamObj.SetActive(false);
            spotLight.enabled = false;

            if (angelFlashHoldDuration > 0f)
                yield return new WaitForSeconds(angelFlashHoldDuration);

            // 7. 흰색 빛이 서서히 걷힘
            float flashOutElapsed = 0f;
            float safeFlashOut = Mathf.Max(0.1f, angelFlashOutDuration);
            while (flashOutElapsed < safeFlashOut)
            {
                flashOutElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(flashOutElapsed / safeFlashOut);
                float alpha = 1f - EaseOutCubic(t);
                flashImage.color = new Color(1f, 1f, 1f, alpha);
                yield return null;
            }

            if (flashCanvasObj != null)
                Destroy(flashCanvasObj);

            FiveSecondTimerAudio.Instance?.StopDefeatAudio(0.25f);
            CleanupTempFx();
            RestoreCameraImmediate();
            activeRoutine = null;
            onComplete?.Invoke();
        }

        private IEnumerator PlayCowerPoseRoutine(Action onComplete)
        {
            if (modelRoot == null || cowerPoseClip == null)
            {
                activeRoutine = null;
                onComplete?.Invoke();
                yield break;
            }

            if (animator != null)
                animator.enabled = false;

            float clipLength = Mathf.Max(0.05f, cowerPoseClip.length);
            float duration = Mathf.Max(clipLength, cowerHoldDuration);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float sampleTime = cowerPoseClip.isLooping
                    ? Mathf.Repeat(elapsed, clipLength)
                    : Mathf.Min(elapsed, clipLength);
                cowerPoseClip.SampleAnimation(modelRoot.gameObject, sampleTime);
                yield return null;
            }

            activeRoutine = null;
            onComplete?.Invoke();
        }

        private IEnumerator PlayTruckHitRoutine(Action onComplete)
        {
            if (modelRoot == null)
            {
                activeRoutine = null;
                onComplete?.Invoke();
                yield break;
            }

            if (animator != null)
                animator.enabled = false;

            Vector3 baseWorld = modelRoot.position;
            Vector3 fwd = modelRoot.forward.sqrMagnitude > 0.001f ? modelRoot.forward.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            if (right.sqrMagnitude < 0.001f)
                right = Vector3.right;

            float clipLength = cowerPoseClip != null ? Mathf.Max(0.05f, cowerPoseClip.length) : 1f;
            float animElapsed = 0f;

            void SampleCower(float dt)
            {
                if (cowerPoseClip == null) return;
                animElapsed += dt;
                float t = cowerPoseClip.isLooping
                    ? Mathf.Repeat(animElapsed, clipLength)
                    : Mathf.Min(animElapsed, clipLength);
                cowerPoseClip.SampleAnimation(modelRoot.gameObject, t);
            }

            // 1. 탈락자 공포 포즈를 카메라로 줌 인하여 강조
            Vector3 zoomCamPos = baseWorld + fwd * truckZoomDistance + Vector3.up * truckZoomHeight;
            Vector3 zoomLook = baseWorld + Vector3.up * 0.55f;
            Quaternion zoomCamRot = Quaternion.LookRotation((zoomLook - zoomCamPos).normalized, Vector3.up);

            if (useFocusCamera && targetCamera != null)
            {
                SaveCameraTransform();
                float zElapsed = 0f;
                float safeZoom = Mathf.Max(0.1f, truckZoomDuration);
                while (zElapsed < safeZoom)
                {
                    float dt = Time.deltaTime;
                    zElapsed += dt;
                    SampleCower(dt);
                    float eased = EaseInOutCubic(Mathf.Clamp01(zElapsed / safeZoom));
                    targetCamera.transform.SetPositionAndRotation(
                        Vector3.Lerp(savedCameraPosition, zoomCamPos, eased),
                        Quaternion.Slerp(savedCameraRotation, zoomCamRot, eased));
                    yield return null;
                }
                targetCamera.transform.SetPositionAndRotation(zoomCamPos, zoomCamRot);
            }

            float holdElapsed = 0f;
            float safeHold = Mathf.Max(0f, truckPoseHoldDuration);
            while (holdElapsed < safeHold)
            {
                float dt = Time.deltaTime;
                holdElapsed += dt;
                SampleCower(dt);
                yield return null;
            }

            // 2. 트럭을 플레이어 앞(+fwd)에 소환하고, 카메라가 원을 그리며 플레이어 뒤쪽(-fwd)으로 이동
            CleanupTempFx();
            tempFxRoot = new GameObject("TruckHitDefeatFX");

            // 모델 길이가 약 6.92m이므로 앞범퍼가 캐릭터에 닿는 지점을 기준으로 정렬
            float halfTruckLength = 3.46f * Mathf.Max(0.1f, truckScale);
            Vector3 truckMoveDir = -fwd; // 앞에서 플레이어를 향해 돌진
            Vector3 truckStartPos = baseWorld + fwd * (truckSpawnDistance + halfTruckLength);
            Vector3 truckHitPos = baseWorld + fwd * halfTruckLength;
            Vector3 truckEndPos = baseWorld + truckMoveDir * (truckFollowThroughDistance - halfTruckLength);

            Quaternion truckRot = Quaternion.LookRotation(truckMoveDir, Vector3.up) * Quaternion.Euler(0f, truckYawOffsetDegrees, 0f);
            GameObject truckObj = SpawnTruckObject(tempFxRoot.transform, truckStartPos, truckRot);

            float backDist = Mathf.Max(3.5f, truckRevealCamOffset.z);
            float sideOffset = truckRevealCamOffset.x;
            float targetHeight = truckRevealCamOffset.y;
            float startYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            float targetBackYaw = startYaw + (sideOffset >= 0f ? 156f : -156f);

            Vector3 revealCamPos = baseWorld - fwd * backDist + right * sideOffset + Vector3.up * targetHeight;
            Vector3 orbitStartPos = zoomCamPos;
            Vector3 orbitLookTarget = baseWorld + Vector3.up * 0.72f;

            if (useFocusCamera && targetCamera != null)
            {
                float rElapsed = 0f;
                float safeReveal = Mathf.Max(0.2f, truckRevealCamDuration);
                while (rElapsed < safeReveal)
                {
                    float dt = Time.deltaTime;
                    rElapsed += dt;
                    SampleCower(dt);

                    float t = Mathf.Clamp01(rElapsed / safeReveal);
                    float eased = EaseInOutCubic(t);
                    float yawRad = Mathf.Lerp(startYaw, targetBackYaw, eased) * Mathf.Deg2Rad;
                    float dist = Mathf.Lerp(truckZoomDistance, Mathf.Sqrt(backDist * backDist + sideOffset * sideOffset), eased);
                    float h = Mathf.Lerp(truckZoomHeight, targetHeight, eased);

                    Vector3 orbitPos = baseWorld + new Vector3(Mathf.Sin(yawRad) * dist, h, Mathf.Cos(yawRad) * dist);
                    Quaternion orbitRot = Quaternion.LookRotation((orbitLookTarget - orbitPos).normalized, Vector3.up);
                    targetCamera.transform.SetPositionAndRotation(orbitPos, orbitRot);
                    yield return null;
                }

                revealCamPos = targetCamera.transform.position;
            }

            // 3. 트럭이 플레이어 앞에서 가속하며 돌진
            FiveSecondTimerAudio.Instance?.PlayTruckWarning();
            float appElapsed = 0f;
            float safeApp = Mathf.Max(0.2f, truckApproachDuration);
            while (appElapsed < safeApp)
            {
                float dt = Time.deltaTime;
                appElapsed += dt;
                SampleCower(dt);

                float t = Mathf.Clamp01(appElapsed / safeApp);
                float accel = Mathf.Pow(t, 1.55f);
                if (truckObj != null)
                    truckObj.transform.position = Vector3.Lerp(truckStartPos, truckHitPos, accel);

                // 플레이어 뒤쪽에서 앞쪽 트럭과 플레이어 등 뒤를 함께 담도록 부드럽게 패닝
                if (useFocusCamera && targetCamera != null && truckObj != null)
                {
                    Vector3 truckMid = Vector3.Lerp(truckObj.transform.position, baseWorld, 0.58f) + Vector3.up * 0.95f;
                    Quaternion desiredLook = Quaternion.LookRotation((truckMid - revealCamPos).normalized, Vector3.up);
                    targetCamera.transform.rotation = Quaternion.Slerp(targetCamera.transform.rotation, desiredLook, dt * 6f);
                }

                yield return null;
            }

            if (truckObj != null)
                truckObj.transform.position = truckHitPos;

            // 4. 충돌 순간: 임팩트 먼지 + 화면 진동 + 플레이어 멀리 날려버림 + 트럭 계속 주행
            FiveSecondTimerAudio.Instance?.PlayTruckImpact();
            FiveSecondTimerAudio.Instance?.PlayTruckScream();
            SpawnTruckImpactBurst(tempFxRoot.transform, baseWorld + Vector3.up * 0.65f);

            Vector3 launchDir = (truckMoveDir * 0.92f + Vector3.up * 0.52f - right * 0.14f).normalized;
            Vector3 launchVel = launchDir * Mathf.Max(5f, truckLaunchSpeed);
            Vector3 spinAxis = (right + Vector3.up * 0.35f).normalized;
            Vector3 gravity = new Vector3(0f, -15.5f, 0f);
            Vector3 charPos = baseWorld;
            float truckPostSpeed = Mathf.Max(16f, (truckSpawnDistance / safeApp) * 0.92f);

            float flyElapsed = 0f;
            float safeFly = Mathf.Max(0.4f, truckLaunchDuration);
            float safeShake = Mathf.Max(0.05f, truckShakeDuration);
            while (flyElapsed < safeFly)
            {
                float dt = Time.deltaTime;
                flyElapsed += dt;

                // 플레이어 포물선 비행 및 공중 회전
                launchVel += gravity * dt;
                charPos += launchVel * dt;
                modelRoot.position = charPos;
                modelRoot.Rotate(spinAxis, 1080f * dt, Space.World);

                // 트럭은 관성으로 계속 전진
                if (truckObj != null)
                    truckObj.transform.position += truckMoveDir * (truckPostSpeed * dt);

                // 카메라 흔들림 + 날아가는 플레이어 방향 추적 회전
                if (useFocusCamera && targetCamera != null)
                {
                    Vector3 camPos = revealCamPos;
                    if (flyElapsed < safeShake)
                    {
                        float norm = flyElapsed / safeShake;
                        float damper = (1f - norm) * (1f - norm);
                        camPos += UnityEngine.Random.insideUnitSphere * (truckShakeMagnitude * damper);
                    }

                    Vector3 trackTarget = Vector3.Lerp(baseWorld + Vector3.up * 1.0f, charPos, 0.85f);
                    Quaternion desiredRot = Quaternion.LookRotation((trackTarget - camPos).normalized, Vector3.up);
                    targetCamera.transform.SetPositionAndRotation(
                        camPos,
                        Quaternion.Slerp(targetCamera.transform.rotation, desiredRot, dt * 8.5f));
                }

                yield return null;
            }

            // 캐릭터만 숨김 (전광판/포디움/버튼은 그대로 유지)
            SetCharacterRenderersVisible(false);
            if (truckObj != null)
                truckObj.transform.position = truckEndPos;

            yield return new WaitForSeconds(0.45f);

            FiveSecondTimerAudio.Instance?.StopDefeatAudio(0.25f);
            CleanupTempFx();
            RestoreCameraImmediate();
            activeRoutine = null;
            onComplete?.Invoke();
        }

        private GameObject SpawnTruckObject(Transform parent, Vector3 worldPos, Quaternion worldRot)
        {
            GameObject truck;
            if (truckPrefab != null)
            {
                truck = Instantiate(truckPrefab, worldPos, worldRot, parent);
                truck.name = "TruckInstance";
            }
            else
            {
                truck = GameObject.CreatePrimitive(PrimitiveType.Cube);
                truck.name = "TruckFallback";
                truck.transform.SetParent(parent, false);
                truck.transform.SetPositionAndRotation(worldPos, worldRot);
                truck.transform.localScale = new Vector3(2.5f, 3.2f, 6.8f);
                AssignMaterial(truck, CreateUnlitMaterial(new Color(0.90f, 0.90f, 0.94f, 1f)));
            }

            truck.transform.localScale = truck.transform.localScale * Mathf.Max(0.1f, truckScale);
            foreach (var col in truck.GetComponentsInChildren<Collider>(true))
                Destroy(col);

            // 앞쪽 헤드라이트 2개 추가
            for (int side = -1; side <= 1; side += 2)
            {
                var lightGo = new GameObject(side < 0 ? "HeadLight_L" : "HeadLight_R");
                lightGo.transform.SetParent(truck.transform, false);
                lightGo.transform.localPosition = new Vector3(side * 0.85f, 1.05f, 3.45f);
                lightGo.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
                var spot = lightGo.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.color = new Color(1f, 0.96f, 0.82f, 1f);
                spot.range = 24f;
                spot.spotAngle = 48f;
                spot.intensity = 18f;
            }

            return truck;
        }

        private void SpawnTruckImpactBurst(Transform parent, Vector3 worldPos)
        {
            Texture2D tex = CreateSoftDustTexture(64);
            tempTextures.Add(tex);
            Material mat = CreateParticleDustMaterial(tex, new Color(0.96f, 0.90f, 0.82f, 0.88f));
            tempMaterials.Add(mat);

            var go = new GameObject("TruckImpactDust");
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.2f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.95f);
            main.maxParticles = 45;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 36) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.65f;

            var r = go.GetComponent<ParticleSystemRenderer>();
            if (r != null)
                r.sharedMaterial = mat;

            ps.Play();
        }

        private GameObject SpawnAngelPart(GameObject prefab, string fallbackName, Transform parent, Color tintColor)
        {
            GameObject part;
            if (prefab != null)
            {
                part = Instantiate(prefab, parent);
                part.name = fallbackName;
            }
            else
            {
                part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name = fallbackName + "_Fallback";
                part.transform.SetParent(parent, false);
                part.transform.localScale = Vector3.one * 0.5f;
                AssignMaterial(part, CreateUnlitMaterial(tintColor));
            }

            foreach (var col in part.GetComponentsInChildren<Collider>(true))
                Destroy(col);

            foreach (var r in part.GetComponentsInChildren<Renderer>(true))
            {
                if (r.sharedMaterial == null)
                    r.sharedMaterial = CreateUnlitMaterial(tintColor);
            }

            return part;
        }

        private GameObject CreateLightBeamObject(Transform parent, Vector3 worldPos, out Material beamMat)
        {
            GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "AngelLightBeam";
            beam.transform.SetParent(parent, false);
            beam.transform.position = worldPos;
            beam.transform.localScale = new Vector3(2.8f, 4.6f, 2.8f);
            RemoveCollider(beam);

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            beamMat = new Material(shader);
            if (beamMat.HasProperty("_Surface"))
                beamMat.SetFloat("_Surface", 1f);
            beamMat.renderQueue = 3000;
            beamMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            beamMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            beamMat.SetInt("_ZWrite", 0);
            beamMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            SetMaterialAlpha(beamMat, new Color(1f, 0.97f, 0.86f, 0f));

            tempMaterials.Add(beamMat);
            AssignMaterial(beam, beamMat);
            return beam;
        }

        private static GameObject CreateWhiteFlashOverlay(Transform parent, out UnityEngine.UI.Image image)
        {
            var canvasGo = new GameObject("AngelWhiteFlashCanvas", typeof(RectTransform), typeof(Canvas));
            canvasGo.transform.SetParent(parent, false);

            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9998;

            var panelGo = new GameObject("FlashPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            panelGo.transform.SetParent(canvasGo.transform, false);

            var rect = panelGo.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            image = panelGo.GetComponent<UnityEngine.UI.Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = false;
            return canvasGo;
        }

        private static void SetMaterialAlpha(Material mat, Color color)
        {
            if (mat == null)
                return;
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", color);
        }

        private void UpdateAngelOrbitCamera(Vector3 startModelWorld, Vector3 currentModelPos, float baseYawDeg, float totalT)
        {
            if (!useFocusCamera || targetCamera == null)
                return;

            float yaw = baseYawDeg + angelCameraOrbitDegrees * totalT;
            float rad = yaw * Mathf.Deg2Rad;
            float rise = (currentModelPos.y - startModelWorld.y) * Mathf.Clamp01(angelCameraRiseRatio);
            float dist = Mathf.Lerp(angelCameraDistance, angelCameraDistance * 0.92f, totalT);

            Vector3 camPos = new Vector3(
                startModelWorld.x + Mathf.Sin(rad) * dist,
                startModelWorld.y + angelCameraHeightOffset + rise,
                startModelWorld.z + Mathf.Cos(rad) * dist);
            Vector3 lookTarget = currentModelPos + Vector3.up * angelCameraLookHeightOffset;
            Quaternion camRot = Quaternion.LookRotation((lookTarget - camPos).normalized, Vector3.up);
            targetCamera.transform.SetPositionAndRotation(camPos, camRot);
        }

        private GameObject SpawnRoadRollerObject(Transform parent, Vector3 worldPos, Quaternion worldRot)
        {
            GameObject roller;
            if (roadRollerPrefab != null)
            {
                roller = Instantiate(roadRollerPrefab, worldPos, worldRot, parent);
                roller.name = "RoadRollerInstance";
            }
            else
            {
                // 프리팹 미할당 시 임시 박스 폴백
                roller = GameObject.CreatePrimitive(PrimitiveType.Cube);
                roller.name = "RoadRollerFallback";
                roller.transform.SetParent(parent, false);
                roller.transform.SetPositionAndRotation(worldPos, worldRot);
                roller.transform.localScale = new Vector3(2.8f, 2.4f, 4.4f);
                AssignMaterial(roller, CreateUnlitMaterial(new Color(0.95f, 0.75f, 0.12f, 1f)));
            }

            roller.transform.localScale = roller.transform.localScale * Mathf.Max(0.1f, roadRollerScale);
            foreach (var col in roller.GetComponentsInChildren<Collider>(true))
                Destroy(col);

            return roller;
        }

        private void SpawnRoadRollerDustBurst(Transform parent, Vector3 groundWorldPos)
        {
            Texture2D softDustTex = CreateSoftDustTexture(128);
            tempTextures.Add(softDustTex);

            Material dustMat = CreateParticleDustMaterial(softDustTex, new Color(0.95f, 0.85f, 0.74f, 0.92f));
            tempMaterials.Add(dustMat);

            // 1. 좌우 바닥으로 풍성하게 터지는 베이지/크림 구름 롤 (단발 Burst)
            var billowGo = new GameObject("RoadRollerDustBillow");
            billowGo.transform.SetParent(parent, false);
            billowGo.transform.position = groundWorldPos + Vector3.up * 0.28f;

            ParticleSystem billowPs = billowGo.AddComponent<ParticleSystem>();
            billowPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var bMain = billowPs.main;
            bMain.playOnAwake = false;
            bMain.duration = 0.25f;
            bMain.loop = false;
            bMain.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.45f);
            bMain.startSpeed = new ParticleSystem.MinMaxCurve(6.5f, 13.5f);
            bMain.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3.3f);
            bMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            bMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.96f, 0.88f, 0.79f, 0.92f),
                new Color(0.82f, 0.65f, 0.50f, 0.85f));
            bMain.gravityModifier = -0.04f;
            bMain.maxParticles = 96;
            bMain.simulationSpace = ParticleSystemSimulationSpace.World;

            var bEmission = billowPs.emission;
            bEmission.rateOverTime = 0f;
            bEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, 75) });

            var bShape = billowPs.shape;
            bShape.shapeType = ParticleSystemShapeType.Circle;
            bShape.radius = 1.65f;
            bShape.rotation = new Vector3(-90f, 0f, 0f);

            var bLimit = billowPs.limitVelocityOverLifetime;
            bLimit.enabled = true;
            bLimit.dampen = 0.34f;
            bLimit.limit = 3.2f;

            var bSize = billowPs.sizeOverLifetime;
            bSize.enabled = true;
            bSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.22f, 1.2f),
                new Keyframe(1f, 0.6f)));

            var bColor = billowPs.colorOverLifetime;
            bColor.enabled = true;
            var bGrad = new Gradient();
            bGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.98f, 0.91f, 0.83f), 0f),
                    new GradientColorKey(new Color(0.86f, 0.70f, 0.56f), 0.45f),
                    new GradientColorKey(new Color(0.76f, 0.68f, 0.60f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.92f, 0f),
                    new GradientAlphaKey(0.72f, 0.45f),
                    new GradientAlphaKey(0f, 1f)
                });
            bColor.color = new ParticleSystem.MinMaxGradient(bGrad);

            var bRenderer = billowGo.GetComponent<ParticleSystemRenderer>();
            if (bRenderer != null)
                bRenderer.sharedMaterial = dustMat;
            billowPs.Play();

            // 2. 중앙에서 위로 뾰족하게 치솟는 스파이크 충격파 먼지 (단발 Burst)
            var spikeGo = new GameObject("RoadRollerDustSpikes");
            spikeGo.transform.SetParent(parent, false);
            spikeGo.transform.position = groundWorldPos + Vector3.up * 0.2f;
            spikeGo.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            ParticleSystem spikePs = spikeGo.AddComponent<ParticleSystem>();
            spikePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var sMain = spikePs.main;
            sMain.playOnAwake = false;
            sMain.duration = 0.2f;
            sMain.loop = false;
            sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            sMain.startSpeed = new ParticleSystem.MinMaxCurve(11.0f, 21.0f);
            sMain.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
            sMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.94f, 0.87f, 0.92f),
                new Color(0.90f, 0.77f, 0.64f, 0.80f));
            sMain.gravityModifier = 0.65f;
            sMain.maxParticles = 64;

            var sEmission = spikePs.emission;
            sEmission.rateOverTime = 0f;
            sEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, 48) });

            var sShape = spikePs.shape;
            sShape.shapeType = ParticleSystemShapeType.Cone;
            sShape.angle = 36f;
            sShape.radius = 0.95f;

            var sLimit = spikePs.limitVelocityOverLifetime;
            sLimit.enabled = true;
            sLimit.dampen = 0.22f;
            sLimit.limit = 4.5f;

            var sColor = spikePs.colorOverLifetime;
            sColor.enabled = true;
            var sGrad = new Gradient();
            sGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.95f, 0.89f), 0f),
                    new GradientColorKey(new Color(0.84f, 0.68f, 0.54f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.92f, 0f),
                    new GradientAlphaKey(0.55f, 0.55f),
                    new GradientAlphaKey(0f, 1f)
                });
            sColor.color = new ParticleSystem.MinMaxGradient(sGrad);

            var sRenderer = spikeGo.GetComponent<ParticleSystemRenderer>();
            if (sRenderer != null)
            {
                sRenderer.renderMode = ParticleSystemRenderMode.Stretch;
                sRenderer.lengthScale = 3.2f;
                sRenderer.velocityScale = 0.08f;
                sRenderer.sharedMaterial = dustMat;
            }
            spikePs.Play();

            // 3. 바깥으로 흩날리는 미세 모래 입자 (단발 Burst)
            var sprayGo = new GameObject("RoadRollerDustSpray");
            sprayGo.transform.SetParent(parent, false);
            sprayGo.transform.position = groundWorldPos + Vector3.up * 0.25f;
            sprayGo.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            ParticleSystem sprayPs = sprayGo.AddComponent<ParticleSystem>();
            sprayPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var pMain = sprayPs.main;
            pMain.playOnAwake = false;
            pMain.duration = 0.2f;
            pMain.loop = false;
            pMain.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            pMain.startSpeed = new ParticleSystem.MinMaxCurve(10.0f, 22.0f);
            pMain.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            pMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.94f, 0.80f, 0.66f, 0.90f),
                new Color(0.70f, 0.52f, 0.38f, 0.82f));
            pMain.gravityModifier = 1.4f;
            pMain.maxParticles = 90;

            var pEmission = sprayPs.emission;
            pEmission.rateOverTime = 0f;
            pEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, 80) });

            var pShape = sprayPs.shape;
            pShape.shapeType = ParticleSystemShapeType.Cone;
            pShape.angle = 58f;
            pShape.radius = 1.15f;

            var pRenderer = sprayGo.GetComponent<ParticleSystemRenderer>();
            if (pRenderer != null)
                pRenderer.sharedMaterial = dustMat;
            sprayPs.Play();
        }

        private static Texture2D CreateSoftDustTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "ProceduralSoftDust",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = (size - 1) * 0.5f;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    // 부드러운 방사형 구름 + 약한 노이즈로 뭉게구름 질감 표현
                    float noise = Mathf.PerlinNoise(x * 0.085f + 1.3f, y * 0.085f + 2.7f);
                    float edge = Mathf.Clamp01(1f - dist + (noise - 0.5f) * 0.36f);
                    float alpha = edge * edge * (3f - 2f * edge);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Material CreateParticleDustMaterial(Texture2D texture, Color tint)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
                shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            var mat = new Material(shader);
            if (mat.HasProperty("_BaseMap"))
                mat.SetTexture("_BaseMap", texture);
            if (mat.HasProperty("_MainTex"))
                mat.SetTexture("_MainTex", texture);
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Surface"))
                mat.SetFloat("_Surface", 1f);
            mat.renderQueue = 3000;
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            return mat;
        }

        private GameObject BuildBlackHoleVisual(Vector3 worldPos, out Transform ringA, out Transform ringB, out Transform halo)
        {
            CleanupTempFx();

            tempFxRoot = new GameObject("BlackHoleDefeatFX");
            tempFxRoot.transform.position = worldPos;

            // 중심 사건의 지평선(검은 구체)
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "BlackHoleCore";
            core.transform.SetParent(tempFxRoot.transform, false);
            core.transform.localScale = Vector3.one * 0.92f;
            RemoveCollider(core);
            AssignMaterial(core, CreateUnlitMaterial(coreColor));

            // 바깥 보라빛 글로우 링(토러스 대신 얇은 도넛 메쉬 생성)
            Mesh torusMesh = CreateRingMesh(0.56f, 0.72f, 36);
            tempMeshes.Add(torusMesh);

            GameObject ringAObj = CreateMeshChild("AccretionRing_A", tempFxRoot.transform, torusMesh, CreateUnlitMaterial(rimColor));
            ringAObj.transform.localRotation = Quaternion.Euler(78f, 0f, 0f);
            ringA = ringAObj.transform;

            Mesh outerRingMesh = CreateRingMesh(0.76f, 1.05f, 40);
            tempMeshes.Add(outerRingMesh);

            GameObject ringBObj = CreateMeshChild("AccretionRing_B", tempFxRoot.transform, outerRingMesh, CreateUnlitMaterial(diskColor));
            ringBObj.transform.localRotation = Quaternion.Euler(68f, 22f, -14f);
            ringB = ringBObj.transform;

            Mesh haloMesh = CreateRingMesh(0.46f, 0.56f, 36);
            tempMeshes.Add(haloMesh);

            GameObject haloObj = CreateMeshChild("EventHorizonHalo", tempFxRoot.transform, haloMesh, CreateUnlitMaterial(new Color(0.88f, 0.52f, 1f, 1f)));
            haloObj.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
            halo = haloObj.transform;

            // 중심으로 빨려 들어가는 파티클 추가
            CreateSuctionParticles(tempFxRoot.transform, worldPos);

            return tempFxRoot;
        }

        private void CreateSuctionParticles(Transform parent, Vector3 worldPos)
        {
            var psGo = new GameObject("BlackHoleParticles");
            psGo.transform.SetParent(parent, false);
            psGo.transform.position = worldPos;

            ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 2.5f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(-2.8f, -1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.68f, 0.30f, 1.00f, 0.95f),
                new Color(0.32f, 0.72f, 1.00f, 0.95f));
            main.maxParticles = 64;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = ps.emission;
            emission.rateOverTime = 38f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1.65f;
            shape.radiusThickness = 0.25f;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var psRenderer = psGo.GetComponent<ParticleSystemRenderer>();
            if (psRenderer != null)
            {
                Material pMat = CreateUnlitMaterial(new Color(0.76f, 0.42f, 1f, 1f));
                psRenderer.sharedMaterial = pMat;
            }

            ps.Play();
        }

        private GameObject CreateMeshChild(string objectName, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private static Mesh CreateRingMesh(float innerRadius, float outerRadius, int segments)
        {
            var mesh = new Mesh { name = "ProceduralBlackHoleRing" };
            var verts = new Vector3[segments * 2];
            var tris = new int[segments * 12];

            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);

                verts[i * 2] = new Vector3(cos * innerRadius, 0f, sin * innerRadius);
                verts[i * 2 + 1] = new Vector3(cos * outerRadius, 0f, sin * outerRadius);

                int next = (i + 1) % segments;
                int v0 = i * 2;
                int v1 = i * 2 + 1;
                int v2 = next * 2;
                int v3 = next * 2 + 1;

                int t = i * 12;
                // 윗면
                tris[t] = v0;
                tris[t + 1] = v3;
                tris[t + 2] = v1;
                tris[t + 3] = v0;
                tris[t + 4] = v2;
                tris[t + 5] = v3;
                // 아랫면 (양면 표시)
                tris[t + 6] = v0;
                tris[t + 7] = v1;
                tris[t + 8] = v3;
                tris[t + 9] = v0;
                tris[t + 10] = v3;
                tris[t + 11] = v2;
            }

            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Material CreateUnlitMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                shader = Shader.Find("Unlit/Color");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", color);
            tempMaterials.Add(mat);
            return mat;
        }

        private static void AssignMaterial(GameObject target, Material mat)
        {
            var r = target.GetComponent<Renderer>();
            if (r != null)
                r.sharedMaterial = mat;
        }

        private static void RemoveCollider(GameObject target)
        {
            var col = target.GetComponent<Collider>();
            if (col != null)
                Destroy(col);
        }

        private static void RotateRings(Transform ringA, Transform ringB, Transform halo, float dt, float speedDeg)
        {
            if (ringA != null)
                ringA.Rotate(Vector3.up, speedDeg * dt, Space.Self);
            if (ringB != null)
                ringB.Rotate(Vector3.up, -speedDeg * 0.72f * dt, Space.Self);
            if (halo != null)
                halo.Rotate(Vector3.forward, speedDeg * 0.4f * dt, Space.Self);
        }

        private Quaternion ComputeHeadLookUpLocalRotation(Transform bone, float degrees)
        {
            if (bone == null || bone.parent == null || modelRoot == null)
                return bone != null ? bone.localRotation : Quaternion.identity;

            Vector3 axis = modelRoot.right;
            Quaternion candNeg = Quaternion.AngleAxis(-degrees, axis) * bone.rotation;
            Quaternion candPos = Quaternion.AngleAxis(degrees, axis) * bone.rotation;

            Vector3 fwdNeg = candNeg * Vector3.forward;
            Vector3 fwdPos = candPos * Vector3.forward;
            Quaternion chosenWorld = fwdNeg.y >= fwdPos.y ? candNeg : candPos;
            return Quaternion.Inverse(bone.parent.rotation) * chosenWorld;
        }

        private Quaternion ComputeArmSpreadLocalRotation(Transform bone, Vector3 outwardDir, float degrees)
        {
            if (bone == null || bone.parent == null || modelRoot == null)
                return bone != null ? bone.localRotation : Quaternion.identity;

            Vector3 armDir = bone.childCount > 0
                ? (bone.GetChild(0).position - bone.position).normalized
                : Vector3.down;
            if (armDir.sqrMagnitude < 0.001f)
                armDir = Vector3.down;

            Vector3 axis = modelRoot.forward;
            Quaternion rotPos = Quaternion.AngleAxis(degrees, axis);
            Quaternion rotNeg = Quaternion.AngleAxis(-degrees, axis);

            float dotPos = Vector3.Dot(rotPos * armDir, outwardDir);
            float dotNeg = Vector3.Dot(rotNeg * armDir, outwardDir);
            Quaternion chosenDelta = dotPos >= dotNeg ? rotPos : rotNeg;
            Quaternion chosenWorld = chosenDelta * bone.rotation;
            return Quaternion.Inverse(bone.parent.rotation) * chosenWorld;
        }

        private void ResolveReferences()
        {
            if (modelRoot == null)
                modelRoot = transform;
            if (animator == null && modelRoot != null)
                animator = modelRoot.GetComponentInChildren<Animator>(true);
            if ((characterRenderers == null || characterRenderers.Length == 0) && modelRoot != null)
                characterRenderers = modelRoot.GetComponentsInChildren<Renderer>(true);
            if (targetCamera == null)
                targetCamera = Camera.main;

            if (modelRoot != null)
            {
                if (headBone == null) headBone = FindBoneByName(modelRoot, "Head");
                if (leftArmBone == null) leftArmBone = FindBoneByName(modelRoot, "Arm.L");
                if (rightArmBone == null) rightArmBone = FindBoneByName(modelRoot, "Arm.R");
            }
        }

        private static Transform FindBoneByName(Transform root, string exactName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == exactName)
                    return t;
            }
            return null;
        }

        private void CacheInitialState()
        {
            if (cachedState || modelRoot == null)
                return;

            cachedModelLocalPos = modelRoot.localPosition;
            cachedModelLocalRot = modelRoot.localRotation;
            cachedModelLocalScale = modelRoot.localScale;
            wasAnimatorEnabled = animator != null && animator.enabled;

            if (headBone != null) cachedHeadLocalRot = headBone.localRotation;
            if (leftArmBone != null) cachedLeftArmLocalRot = leftArmBone.localRotation;
            if (rightArmBone != null) cachedRightArmLocalRot = rightArmBone.localRotation;

            if (characterRenderers != null)
            {
                cachedRendererStates = new bool[characterRenderers.Length];
                for (int i = 0; i < characterRenderers.Length; i++)
                    cachedRendererStates[i] = characterRenderers[i] != null && characterRenderers[i].enabled;
            }

            cachedState = true;
        }

        private void RestoreInitialState()
        {
            if (!cachedState || modelRoot == null)
                return;

            modelRoot.localPosition = cachedModelLocalPos;
            modelRoot.localRotation = cachedModelLocalRot;
            modelRoot.localScale = cachedModelLocalScale;

            if (headBone != null) headBone.localRotation = cachedHeadLocalRot;
            if (leftArmBone != null) leftArmBone.localRotation = cachedLeftArmLocalRot;
            if (rightArmBone != null) rightArmBone.localRotation = cachedRightArmLocalRot;

            if (animator != null)
                animator.enabled = wasAnimatorEnabled;

            if (characterRenderers != null && cachedRendererStates != null)
            {
                for (int i = 0; i < characterRenderers.Length && i < cachedRendererStates.Length; i++)
                {
                    if (characterRenderers[i] != null)
                        characterRenderers[i].enabled = cachedRendererStates[i];
                }
            }
        }

        private void SetCharacterRenderersVisible(bool visible)
        {
            if (characterRenderers == null)
                return;

            for (int i = 0; i < characterRenderers.Length; i++)
            {
                if (characterRenderers[i] != null)
                    characterRenderers[i].enabled = visible;
            }
        }

        private void SaveCameraTransform()
        {
            if (targetCamera == null || hasSavedCameraTransform)
                return;

            savedCameraPosition = targetCamera.transform.position;
            savedCameraRotation = targetCamera.transform.rotation;
            hasSavedCameraTransform = true;
        }

        private void RestoreCameraImmediate()
        {
            if (!hasSavedCameraTransform || targetCamera == null)
                return;

            targetCamera.transform.SetPositionAndRotation(savedCameraPosition, savedCameraRotation);
            hasSavedCameraTransform = false;
        }

        private void CleanupTempFx()
        {
            if (tempFxRoot != null)
            {
                Destroy(tempFxRoot);
                tempFxRoot = null;
            }

            for (int i = 0; i < tempMaterials.Count; i++)
            {
                if (tempMaterials[i] != null)
                    Destroy(tempMaterials[i]);
            }
            tempMaterials.Clear();

            for (int i = 0; i < tempMeshes.Count; i++)
            {
                if (tempMeshes[i] != null)
                    Destroy(tempMeshes[i]);
            }
            tempMeshes.Clear();

            for (int i = 0; i < tempTextures.Count; i++)
            {
                if (tempTextures[i] != null)
                    Destroy(tempTextures[i]);
            }
            tempTextures.Clear();
        }

        private static float EaseInOutCubic(float t)
        {
            return t < 0.5f
                ? 4f * t * t * t
                : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        private static float EaseInCubic(float t)
        {
            return t * t * t;
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
