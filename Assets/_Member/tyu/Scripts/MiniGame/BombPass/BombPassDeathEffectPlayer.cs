using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    public sealed class BombPassDeathEffectPlayer : MonoBehaviour
    {
        [Header("참조 (비워두면 자동 탐색)")]
        [SerializeField] private Transform modelRoot;
        [SerializeField] private Animator animator;
        [SerializeField] private Renderer bodyRenderer;

        [Header("공통 설정")]
        [SerializeField] private float explosionFlashDuration = 0.14f;

        [Header("사망 연출 카메라")]
        [SerializeField] private bool useDeathCamera = true;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private float cameraTransitionDuration = 0.25f;
        [SerializeField] private float cameraPostLockDelay = 0.5f;
        [SerializeField] private float cameraFocusDistance = 8.2f;
        [SerializeField] private float cameraFocusOrthoSize = 2.6f;
        [SerializeField] private float cameraFocusPitchDegrees = 30f;
        [SerializeField] private float cameraLookTargetHeight = 0.45f;
        [SerializeField] private float rocketFireworkPullbackDistance = 22.0f;
        [SerializeField] private float rocketFireworkPullbackOrthoSize = 10.5f;

        [Header("1. 전신 분해 폭발 (HeadPop)")]
        [SerializeField] private float headPopDuration = 2.0f;
        [SerializeField] private float partMinUpSpeed = 5.5f;
        [SerializeField] private float partMaxUpSpeed = 9.5f;
        [SerializeField] private float partHorizontalSpread = 4.2f;
        [SerializeField] private float partGravity = 16f;

        [Header("2. 로켓 발사 & 폭죽 (RocketLaunch)")]
        [SerializeField] private float rocketChargeShakeDuration = 3.0f;
        [SerializeField] private float rocketLaunchDuration = 1.0f;
        [SerializeField] private float rocketFireworkDelay = 0.0f;
        [SerializeField] private float rocketFireworkTailDuration = 1.8f;
        [SerializeField] private float rocketMaxShakeOffset = 0.16f;
        [SerializeField] private float rocketLaunchAcceleration = 46f;
        [SerializeField] private float rocketMaxTiltDegrees = 28f;

        [Header("3. 고속 회전 후 땅 파고듦 (DrillSink)")]
        [SerializeField] private float drillChargeSpinDuration = 2.0f;
        [SerializeField] private float drillHopDuration = 0.28f;
        [SerializeField] private float drillHopHeight = 0.65f;
        [SerializeField] private float drillSinkDuration = 0.55f;
        [SerializeField] private float drillMaxSpinSpeed = 5400f;
        [SerializeField] private float drillSinkDepth = 2.2f;

        [Header("4. GIF 재생 후 아래→위 불타 소멸 (BurnGif)")]
        [SerializeField] private Shader burnDissolveShader;
        [SerializeField] private Texture2D[] burnGifFrames;
        [SerializeField] private float burnGifFrameDuration = 0.1f;
        [SerializeField] private float burnDissolveDuration = 1.6f;
        [SerializeField] private float burnCardHeight = 1.45f;
        [SerializeField] private float burnCardFrontOffset = 0.55f;
        [SerializeField] private float burnFrontCameraDistance = 3.2f;
        [SerializeField] private float burnFrontCameraHeightOffset = 1.25f;
        [SerializeField] private float burnFrontCameraOrthoSize = 1.45f;

        private Coroutine activeRoutine;
        private GameObject tempFxRoot;
        private Transform headBone;
        private Vector3 cachedModelLocalPos;
        private Quaternion cachedModelLocalRot;
        private Vector3 cachedModelLocalScale;
        private Vector3 cachedHeadLocalScale;
        private bool cachedTransforms;
        private bool wasAnimatorEnabled;
        private bool wasBodyRendererEnabled;
        private MaterialPropertyBlock cachedBodyBlock;
        private Material cachedBodyMaterial;
        private Material cachedEyeMaterial;
        private Color cachedBodyColor = Color.white;
        private Color cachedEyeColor = new Color(0.16f, 0.17f, 0.24f, 1f);

        private bool cameraOverrideActive;
        private bool hasSavedCameraTransform;
        private bool savedCameraOrthographic;
        private float savedCameraOrthoSize;
        private float desiredCameraOrthoSize;
        private Vector3 savedCameraPosition;
        private Quaternion savedCameraRotation;
        private Vector3 desiredCameraPosition;
        private Quaternion desiredCameraRotation;

        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropertyId = Shader.PropertyToID("_Color");

        private struct DetachedPart
        {
            public Transform Transform;
            public Vector3 Velocity;
            public Vector3 Spin;
            public float Radius;
        }

        public bool IsPlaying => activeRoutine != null;

        public float GetDuration(BombPassDeathEffectType type)
        {
            float intro = Mathf.Max(0f, cameraTransitionDuration) + Mathf.Max(0f, cameraPostLockDelay);
            switch (type)
            {
                case BombPassDeathEffectType.HeadPop:
                    return intro + headPopDuration;
                case BombPassDeathEffectType.RocketLaunch:
                    return intro + rocketChargeShakeDuration + rocketLaunchDuration + rocketFireworkDelay + rocketFireworkTailDuration;
                case BombPassDeathEffectType.DrillSink:
                    return intro + drillChargeSpinDuration + drillHopDuration + drillSinkDuration;
                case BombPassDeathEffectType.BurnGif:
                    int frameCount = burnGifFrames != null && burnGifFrames.Length > 0 ? burnGifFrames.Length : 14;
                    return intro + frameCount * Mathf.Max(0.02f, burnGifFrameDuration) + burnDissolveDuration + 0.35f;
                default:
                    return intro + 2.0f;
            }
        }

        public void Play(BombPassDeathEffectType type, Color bodyColor, Color eyeColor, Action onCompleted = null)
        {
            StopAndReset();
            ResolveReferences();
            CacheBaseline();

            cachedBodyColor = bodyColor;
            cachedEyeColor = eyeColor;

            // 원본 렌더러의 머티리얼 및 실제 적용 색상을 그대로 유지
            if (bodyRenderer != null)
            {
                Material[] sharedMats = bodyRenderer.sharedMaterials;
                if (sharedMats != null && sharedMats.Length > 0)
                    cachedBodyMaterial = sharedMats[0];
                if (sharedMats != null && sharedMats.Length > 1)
                    cachedEyeMaterial = sharedMats[1];

                var readBlock = new MaterialPropertyBlock();
                bodyRenderer.GetPropertyBlock(readBlock, 0);
                Color actualBody = readBlock.GetColor(BaseColorPropertyId);
                if (actualBody.a > 0f)
                    cachedBodyColor = actualBody;
                else if (cachedBodyMaterial != null && cachedBodyMaterial.HasProperty(BaseColorPropertyId))
                    cachedBodyColor = cachedBodyMaterial.GetColor(BaseColorPropertyId);

                if (cachedEyeMaterial != null)
                {
                    bodyRenderer.GetPropertyBlock(readBlock, 1);
                    Color actualEye = readBlock.GetColor(BaseColorPropertyId);
                    if (actualEye.a > 0f)
                        cachedEyeColor = actualEye;
                    else if (cachedEyeMaterial.HasProperty(BaseColorPropertyId))
                        cachedEyeColor = cachedEyeMaterial.GetColor(BaseColorPropertyId);
                }
            }

            if (animator != null)
            {
                wasAnimatorEnabled = animator.enabled;
                animator.enabled = false;
            }

            tempFxRoot = new GameObject($"DeathFx_{type}");
            tempFxRoot.transform.position = modelRoot != null ? modelRoot.position : transform.position;
            tempFxRoot.transform.rotation = Quaternion.identity;

            switch (type)
            {
                case BombPassDeathEffectType.HeadPop:
                    activeRoutine = StartCoroutine(PlayWithIntroCamera(PlayFullBodyExplodeRoutine(onCompleted), frontView: false));
                    break;
                case BombPassDeathEffectType.RocketLaunch:
                    activeRoutine = StartCoroutine(PlayWithIntroCamera(PlayRocketLaunchRoutine(onCompleted), frontView: false));
                    break;
                case BombPassDeathEffectType.DrillSink:
                    activeRoutine = StartCoroutine(PlayWithIntroCamera(PlayDrillSinkRoutine(onCompleted), frontView: false));
                    break;
                case BombPassDeathEffectType.BurnGif:
                    activeRoutine = StartCoroutine(PlayWithIntroCamera(PlayBurnGifRoutine(onCompleted), frontView: true));
                    break;
                default:
                    onCompleted?.Invoke();
                    break;
            }
        }

        private void LateUpdate()
        {
            if (cameraOverrideActive && targetCamera != null)
            {
                targetCamera.transform.SetPositionAndRotation(desiredCameraPosition, desiredCameraRotation);
                if (targetCamera.orthographic)
                    targetCamera.orthographicSize = desiredCameraOrthoSize;
            }
        }

        private IEnumerator PlayWithIntroCamera(IEnumerator effectRoutine, bool frontView)
        {
            BeginDeathCamera();

            Vector3 origin = modelRoot != null ? modelRoot.position : transform.position;
            Vector3 focusTarget = origin + Vector3.up * (frontView ? 0.62f : cameraLookTargetHeight);

            Vector3 focusPos;
            Quaternion focusRot;
            float targetOrtho;
            if (frontView)
            {
                Vector3 forward = modelRoot != null ? modelRoot.forward : transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
                forward.Normalize();

                focusPos = focusTarget + forward * Mathf.Max(1.8f, burnFrontCameraDistance) + Vector3.up * burnFrontCameraHeightOffset;
                focusRot = Quaternion.LookRotation((focusTarget - focusPos).normalized, Vector3.up);
                targetOrtho = Mathf.Max(0.8f, burnFrontCameraOrthoSize);
            }
            else
            {
                ComputeFocusCameraTransform(focusTarget, out focusPos, out focusRot);
                targetOrtho = Mathf.Max(0.5f, cameraFocusOrthoSize);
            }

            float startOrtho = savedCameraOrthoSize;

            float moveDur = Mathf.Max(0.05f, cameraTransitionDuration);
            if (cameraOverrideActive && targetCamera != null)
            {
                float elapsed = 0f;
                while (elapsed < moveDur)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / moveDur);
                    float eased = t * t * (3f - 2f * t);
                    desiredCameraPosition = Vector3.Lerp(savedCameraPosition, focusPos, eased);
                    desiredCameraRotation = Quaternion.Slerp(savedCameraRotation, focusRot, eased);
                    if (savedCameraOrthographic)
                        desiredCameraOrthoSize = Mathf.Lerp(startOrtho, targetOrtho, eased);
                    yield return null;
                }
                desiredCameraPosition = focusPos;
                desiredCameraRotation = focusRot;
                if (savedCameraOrthographic)
                    desiredCameraOrthoSize = targetOrtho;
            }

            // 시점이 고정되고 난 후 0.5초 대기 (모든 사망 모션 공통 통일)
            if (cameraPostLockDelay > 0f)
                yield return new WaitForSeconds(cameraPostLockDelay);

            yield return effectRoutine;
            RestoreDeathCamera();
        }

        private void BeginDeathCamera()
        {
            if (!useDeathCamera)
                return;

            if (targetCamera == null || !targetCamera.isActiveAndEnabled)
                targetCamera = Camera.main;

            if (targetCamera == null)
                targetCamera = FindAnyObjectByType<Camera>();

            if (targetCamera == null)
                return;

            if (!hasSavedCameraTransform)
            {
                savedCameraPosition = targetCamera.transform.position;
                savedCameraRotation = targetCamera.transform.rotation;
                savedCameraOrthographic = targetCamera.orthographic;
                savedCameraOrthoSize = targetCamera.orthographicSize;
                hasSavedCameraTransform = true;
            }

            desiredCameraPosition = savedCameraPosition;
            desiredCameraRotation = savedCameraRotation;
            desiredCameraOrthoSize = savedCameraOrthoSize;
            cameraOverrideActive = true;
        }

        private void RestoreDeathCamera()
        {
            cameraOverrideActive = false;
            if (hasSavedCameraTransform && targetCamera != null)
            {
                targetCamera.transform.SetPositionAndRotation(savedCameraPosition, savedCameraRotation);
                if (savedCameraOrthographic)
                    targetCamera.orthographicSize = savedCameraOrthoSize;
            }
            hasSavedCameraTransform = false;
        }

        private void ComputeFocusCameraTransform(Vector3 focusTarget, out Vector3 camPos, out Quaternion camRot)
        {
            // 현재 카메라의 수평 방향을 유지하면서 45도 내려다보는 줌인 뷰 계산
            float yaw = hasSavedCameraTransform ? savedCameraRotation.eulerAngles.y : 0f;
            camRot = Quaternion.Euler(cameraFocusPitchDegrees, yaw, 0f);
            camPos = focusTarget - camRot * Vector3.forward * Mathf.Max(1.5f, cameraFocusDistance);
        }

        public void StopAndReset()
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }

            if (tempFxRoot != null)
            {
                Destroy(tempFxRoot);
                tempFxRoot = null;
            }

            if (cachedTransforms && modelRoot != null)
            {
                modelRoot.gameObject.SetActive(true);
                modelRoot.localPosition = cachedModelLocalPos;
                modelRoot.localRotation = cachedModelLocalRot;
                modelRoot.localScale = cachedModelLocalScale;
            }

            if (cachedTransforms && headBone != null)
            {
                headBone.localScale = cachedHeadLocalScale;
            }

            if (cachedTransforms && bodyRenderer != null)
            {
                bodyRenderer.enabled = wasBodyRendererEnabled;
            }

            if (animator != null && cachedTransforms)
            {
                animator.enabled = wasAnimatorEnabled;
            }

            RestoreDeathCamera();
        }

        private void OnDestroy()
        {
            if (tempFxRoot != null)
                Destroy(tempFxRoot);
        }

        private void ResolveReferences()
        {
            if (animator == null)
                animator = GetComponentInChildren<Animator>(true);

            if (modelRoot == null)
                modelRoot = animator != null ? animator.transform : transform;

            if (bodyRenderer == null)
                bodyRenderer = GetComponentInChildren<SkinnedMeshRenderer>(true);

            if (bodyRenderer == null)
                bodyRenderer = GetComponentInChildren<Renderer>(true);

            if (headBone == null && modelRoot != null)
                headBone = FindDeepChild(modelRoot, "Head");
        }

        private void CacheBaseline()
        {
            if (modelRoot == null)
                return;

            cachedModelLocalPos = modelRoot.localPosition;
            cachedModelLocalRot = modelRoot.localRotation;
            cachedModelLocalScale = modelRoot.localScale;
            cachedHeadLocalScale = headBone != null ? headBone.localScale : Vector3.one;
            wasAnimatorEnabled = animator != null && animator.enabled;
            wasBodyRendererEnabled = bodyRenderer == null || bodyRenderer.enabled;
            cachedTransforms = true;
        }

        private IEnumerator PlayFullBodyExplodeRoutine(Action onCompleted)
        {
            Vector3 origin = modelRoot != null ? modelRoot.position : transform.position;
            Vector3 center = origin + Vector3.up * 0.58f;

            // 폭발 섬광 및 연기/불꽃 버스트
            SpawnBurstParticles(center, new Color(1f, 0.55f, 0.15f, 1f), new Color(0.25f, 0.25f, 0.25f, 0.9f), 34, 4.8f, 0.75f);
            SpawnExplosionFlash(center, 1.55f);

            // 원본 메쉬를 숨기고 모든 부위(머리, 몸통, 양팔, 양다리)를 조각으로 생성해 사방으로 날림
            if (bodyRenderer != null)
                bodyRenderer.enabled = false;

            List<DetachedPart> parts = new List<DetachedPart>(6)
            {
                CreatePart(CreateDetachedHead(origin + Vector3.up * 0.95f, cachedBodyColor, cachedEyeColor), 0.22f),
                CreatePart(CreateLimbOrTorso("Torso", origin + Vector3.up * 0.58f, PrimitiveType.Capsule, new Vector3(0.38f, 0.28f, 0.32f), cachedBodyColor), 0.18f),
                CreatePart(CreateLimbOrTorso("ArmL", origin + new Vector3(-0.28f, 0.65f, 0f), PrimitiveType.Capsule, new Vector3(0.14f, 0.22f, 0.14f), cachedBodyColor), 0.08f),
                CreatePart(CreateLimbOrTorso("ArmR", origin + new Vector3(0.28f, 0.65f, 0f), PrimitiveType.Capsule, new Vector3(0.14f, 0.22f, 0.14f), cachedBodyColor), 0.08f),
                CreatePart(CreateLimbOrTorso("LegL", origin + new Vector3(-0.13f, 0.25f, 0f), PrimitiveType.Capsule, new Vector3(0.15f, 0.20f, 0.15f), cachedBodyColor), 0.08f),
                CreatePart(CreateLimbOrTorso("LegR", origin + new Vector3(0.13f, 0.25f, 0f), PrimitiveType.Capsule, new Vector3(0.15f, 0.20f, 0.15f), cachedBodyColor), 0.08f)
            };

            float elapsed = 0f;
            float duration = Mathf.Max(0.4f, headPopDuration);

            while (elapsed < duration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;

                for (int i = 0; i < parts.Count; i++)
                {
                    DetachedPart part = parts[i];
                    part.Velocity.y -= partGravity * dt;

                    Vector3 nextPos = part.Transform.position + part.Velocity * dt;
                    float floorY = origin.y + part.Radius;
                    if (nextPos.y <= floorY)
                    {
                        nextPos.y = floorY;
                        if (part.Velocity.y < -1.0f)
                            part.Velocity.y = -part.Velocity.y * 0.42f;
                        else
                            part.Velocity.y = 0f;

                        part.Velocity.x *= 0.84f;
                        part.Velocity.z *= 0.84f;
                        part.Spin *= 0.84f;
                    }

                    part.Transform.position = nextPos;
                    part.Transform.Rotate(part.Spin * dt, Space.World);
                    parts[i] = part;
                }

                yield return null;
            }

            activeRoutine = null;
            onCompleted?.Invoke();
        }

        private DetachedPart CreatePart(GameObject obj, float radius)
        {
            Vector2 randomDir2D = UnityEngine.Random.insideUnitCircle;
            if (randomDir2D.sqrMagnitude < 0.04f)
                randomDir2D = Vector2.right;
            randomDir2D.Normalize();

            float horizSpeed = UnityEngine.Random.Range(partHorizontalSpread * 0.55f, partHorizontalSpread);
            float upSpeed = UnityEngine.Random.Range(partMinUpSpeed, partMaxUpSpeed);

            return new DetachedPart
            {
                Transform = obj.transform,
                Velocity = new Vector3(randomDir2D.x * horizSpeed, upSpeed, randomDir2D.y * horizSpeed),
                Spin = new Vector3(
                    UnityEngine.Random.Range(-620f, 620f),
                    UnityEngine.Random.Range(-620f, 620f),
                    UnityEngine.Random.Range(-620f, 620f)),
                Radius = radius
            };
        }

        private IEnumerator PlayRocketLaunchRoutine(Action onCompleted)
        {
            Vector3 origin = modelRoot != null ? modelRoot.position : transform.position;

            ParticleSystem fireParticles = SpawnRocketFire(origin + Vector3.up * 0.08f, tempFxRoot.transform);
            GameObject flameCone = CreateFlameCone(origin + Vector3.up * 0.05f, tempFxRoot.transform);

            float shakeElapsed = 0f;
            float chargeDuration = Mathf.Max(0.1f, rocketChargeShakeDuration);

            // 1단계: 불이 나오면서 1초 동안 점점 강하게 진동
            while (shakeElapsed < chargeDuration)
            {
                float dt = Time.deltaTime;
                shakeElapsed += dt;
                float t = Mathf.Clamp01(shakeElapsed / chargeDuration);
                float strength = Mathf.Lerp(0.25f, 1.0f, t * t);

                if (modelRoot != null)
                {
                    Vector3 offset = new Vector3(
                        Mathf.Sin(shakeElapsed * 68f) * rocketMaxShakeOffset * strength,
                        Mathf.Abs(Mathf.Sin(shakeElapsed * 42f)) * 0.04f * strength,
                        Mathf.Cos(shakeElapsed * 74f) * rocketMaxShakeOffset * strength);
                    modelRoot.localPosition = cachedModelLocalPos + offset;
                }

                float flameScale = Mathf.Lerp(0.45f, 1.35f, t) * (0.92f + 0.16f * Mathf.Sin(shakeElapsed * 55f));
                flameCone.transform.localScale = new Vector3(0.32f * flameScale, 0.55f * flameScale, 0.32f * flameScale);
                flameCone.transform.position = (modelRoot != null ? modelRoot.position : origin) + Vector3.down * (0.15f * flameScale);
                if (fireParticles != null)
                    fireParticles.transform.position = (modelRoot != null ? modelRoot.position : origin) + Vector3.up * 0.05f;

                yield return null;
            }

            // 발사 순간 버스트
            SpawnBurstParticles(origin + Vector3.up * 0.1f, new Color(1f, 0.72f, 0.18f, 1f), new Color(0.85f, 0.85f, 0.85f, 0.8f), 26, 4.5f, 0.8f);

            // 랜덤한 상향 발사 방향 계산
            float randomAzimuth = UnityEngine.Random.Range(0f, 360f);
            float randomTilt = UnityEngine.Random.Range(Mathf.Min(10f, rocketMaxTiltDegrees), Mathf.Max(10f, rocketMaxTiltDegrees));
            Quaternion tiltRot = Quaternion.Euler(0f, randomAzimuth, 0f) * Quaternion.Euler(randomTilt, 0f, 0f);
            Vector3 launchDir = (tiltRot * Vector3.up).normalized;
            Quaternion launchModelRot = Quaternion.FromToRotation(Vector3.up, launchDir) * cachedModelLocalRot;

            // 2단계: 랜덤한 상향 방향으로 가속 발사
            float launchElapsed = 0f;
            float launchDuration = Mathf.Max(0.2f, rocketLaunchDuration);
            float launchSpeed = 4.5f;
            float travelDistance = 0f;

            Vector3 startCamPos = desiredCameraPosition;
            Quaternion fixedCamRot = desiredCameraRotation;

            while (launchElapsed < launchDuration)
            {
                float dt = Time.deltaTime;
                launchElapsed += dt;
                launchSpeed += rocketLaunchAcceleration * dt;
                travelDistance += launchSpeed * dt;

                if (modelRoot != null)
                {
                    modelRoot.localPosition = cachedModelLocalPos + launchDir * travelDistance;
                    modelRoot.localRotation = launchModelRot;
                }

                Vector3 feetPos = modelRoot != null ? modelRoot.position : origin + launchDir * travelDistance;
                float flicker = 1.4f + 0.25f * Mathf.Sin(launchElapsed * 65f);
                flameCone.transform.position = feetPos - launchDir * (0.55f * flicker);
                flameCone.transform.rotation = Quaternion.FromToRotation(Vector3.up, launchDir);
                flameCone.transform.localScale = new Vector3(0.36f, 0.95f * flicker, 0.36f);
                if (fireParticles != null)
                {
                    fireParticles.transform.position = feetPos + launchDir * 0.05f;
                    fireParticles.transform.rotation = Quaternion.LookRotation(-launchDir);
                }

                // 카메라 각도는 유지한 채 로켓과 함께 위로/발사 방향으로 평행 이동
                if (cameraOverrideActive)
                {
                    desiredCameraPosition = startCamPos + (feetPos - origin);
                    desiredCameraRotation = fixedCamRot;
                }

                yield return null;
            }

            // 3단계: 올라간 뒤 추가 대기 후, 실제로 올라간 플레이어 위치에서 폭죽처럼 재폭발하며 완전히 안 보이게 함
            Vector3 fireworkPos = modelRoot != null ? modelRoot.position : origin + launchDir * travelDistance;
            float waitElapsed = 0f;
            float waitDuration = Mathf.Max(0f, rocketFireworkDelay);
            while (waitElapsed < waitDuration)
            {
                float dt = Time.deltaTime;
                waitElapsed += dt;
                fireworkPos = modelRoot != null ? modelRoot.position : origin + launchDir * travelDistance;
                if (cameraOverrideActive)
                {
                    desiredCameraPosition = startCamPos + (fireworkPos - origin);
                    desiredCameraRotation = fixedCamRot;
                }
                yield return null;
            }

            if (fireParticles != null)
                fireParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (flameCone != null)
                flameCone.SetActive(false);
            if (bodyRenderer != null)
                bodyRenderer.enabled = false;
            if (modelRoot != null)
                modelRoot.gameObject.SetActive(false);

            // 레퍼런스 이미지 스타일: 백색 코어 섬광 + 가늘고 긴 방사형 일렉트릭 블루/시안/화이트 스트릭 폭죽
            SpawnAdditiveFlash(fireworkPos, 4.6f, new Color(1f, 0.96f, 0.98f, 1f), 0.24f);
            SpawnChrysanthemumFirework(
                fireworkPos,
                new Color(1f, 1f, 1f, 1f),
                new Color(0.18f, 0.62f, 1f, 1f),
                count: 150,
                minSpeed: 10.5f,
                maxSpeed: 19.5f,
                lifetime: 1.55f,
                trailLifetime: 0.68f,
                trailWidth: 0.085f);
            SpawnChrysanthemumFirework(
                fireworkPos,
                new Color(0.55f, 0.96f, 1f, 1f),
                new Color(0.10f, 0.28f, 1f, 1f),
                count: 110,
                minSpeed: 6.5f,
                maxSpeed: 14.0f,
                lifetime: 1.45f,
                trailLifetime: 0.58f,
                trailWidth: 0.075f);
            SpawnChrysanthemumFirework(
                fireworkPos,
                new Color(0.45f, 1f, 0.78f, 1f),
                new Color(1f, 0.92f, 0.42f, 1f),
                count: 64,
                minSpeed: 4.5f,
                maxSpeed: 9.5f,
                lifetime: 1.25f,
                trailLifetime: 0.48f,
                trailWidth: 0.065f);

            // 주변 서브 폭죽 연쇄 폭발 연출
            StartCoroutine(SpawnSubFireworksRoutine(fireworkPos));

            // 터질 때 카메라를 뒤쪽으로 빼며 축소(줌아웃)
            float tailDuration = Mathf.Max(0.2f, rocketFireworkTailDuration);
            Vector3 burstCamStart = desiredCameraPosition;
            Vector3 burstCamEnd = burstCamStart - (fixedCamRot * Vector3.forward) * Mathf.Max(0f, rocketFireworkPullbackDistance);
            float burstOrthoStart = desiredCameraOrthoSize;
            float burstOrthoEnd = Mathf.Max(burstOrthoStart, rocketFireworkPullbackOrthoSize);
            float tailElapsed = 0f;
            while (tailElapsed < tailDuration)
            {
                tailElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(tailElapsed / tailDuration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                if (cameraOverrideActive)
                {
                    desiredCameraPosition = Vector3.Lerp(burstCamStart, burstCamEnd, eased);
                    desiredCameraRotation = fixedCamRot;
                    if (savedCameraOrthographic)
                        desiredCameraOrthoSize = Mathf.Lerp(burstOrthoStart, burstOrthoEnd, eased);
                }
                yield return null;
            }

            activeRoutine = null;
            onCompleted?.Invoke();
        }

        private IEnumerator PlayDrillSinkRoutine(Action onCompleted)
        {
            Vector3 origin = modelRoot != null ? modelRoot.position : transform.position;
            float totalAngle = 0f;

            // 1단계: 2초 동안 점점 빨라지며 3배 빠른 속도(5400°/s)까지 가속 회전 (이때는 흙 이펙트 없음)
            float chargeElapsed = 0f;
            float chargeDuration = Mathf.Max(0.1f, drillChargeSpinDuration);
            while (chargeElapsed < chargeDuration)
            {
                float dt = Time.deltaTime;
                chargeElapsed += dt;
                float t = Mathf.Clamp01(chargeElapsed / chargeDuration);
                float eased = t * t;
                float spinSpeed = Mathf.Lerp(180f, drillMaxSpinSpeed, eased);
                totalAngle += spinSpeed * dt;

                float wobble = 0.06f * eased;
                Vector3 shake = new Vector3(
                    Mathf.Sin(chargeElapsed * 70f) * wobble,
                    0f,
                    Mathf.Cos(chargeElapsed * 76f) * wobble);

                if (modelRoot != null)
                {
                    modelRoot.localPosition = cachedModelLocalPos + shake;
                    modelRoot.localRotation = cachedModelLocalRot * Quaternion.Euler(0f, totalAngle, 0f);
                }

                yield return null;
            }

            // 2단계: 최고 속도로 회전하며 살짝 튀어오름
            float hopElapsed = 0f;
            float hopDuration = Mathf.Max(0.05f, drillHopDuration);
            while (hopElapsed < hopDuration)
            {
                float dt = Time.deltaTime;
                hopElapsed += dt;
                float t = Mathf.Clamp01(hopElapsed / hopDuration);
                totalAngle += drillMaxSpinSpeed * dt;

                float hopY = Mathf.Sin(t * Mathf.PI) * drillHopHeight;
                if (modelRoot != null)
                {
                    modelRoot.localPosition = cachedModelLocalPos + Vector3.up * hopY;
                    modelRoot.localRotation = cachedModelLocalRot * Quaternion.Euler(0f, totalAngle, 0f);
                }

                yield return null;
            }

            // 3단계: 튀어오른 뒤 땅 밑으로 파고들며 사라질 때 흙 이펙트 재생
            ParticleSystem dustParticles = SpawnDrillDust(origin + Vector3.up * 0.06f, tempFxRoot.transform);
            SpawnBurstParticles(origin + Vector3.up * 0.08f, new Color(0.74f, 0.66f, 0.52f, 0.95f), new Color(0.42f, 0.36f, 0.28f, 0.95f), 28, 3.8f, 0.65f);

            float sinkElapsed = 0f;
            float sinkDuration = Mathf.Max(0.15f, drillSinkDuration);
            while (sinkElapsed < sinkDuration)
            {
                float dt = Time.deltaTime;
                sinkElapsed += dt;
                float t = Mathf.Clamp01(sinkElapsed / sinkDuration);
                totalAngle += drillMaxSpinSpeed * dt;

                float sinkY = -drillSinkDepth * (t * t);
                if (modelRoot != null)
                {
                    modelRoot.localPosition = cachedModelLocalPos + Vector3.up * sinkY;
                    modelRoot.localRotation = cachedModelLocalRot * Quaternion.Euler(0f, totalAngle, 0f);
                }

                yield return null;
            }

            if (dustParticles != null)
                dustParticles.Stop();

            activeRoutine = null;
            onCompleted?.Invoke();
        }

        private IEnumerator PlayBurnGifRoutine(Action onCompleted)
        {
            Vector3 origin = modelRoot != null ? modelRoot.position : transform.position;
            Vector3 forward = modelRoot != null ? modelRoot.forward : transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            forward.Normalize();

            Shader shader = burnDissolveShader != null
                ? burnDissolveShader
                : Shader.Find("HaemulBibim/Tyu/BurnDissolveGif");

            if (shader == null)
                shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            Material cardMat = new Material(shader);
            int mainTexId = Shader.PropertyToID("_MainTex");
            int burnProgressId = Shader.PropertyToID("_BurnProgress");

            if (burnGifFrames != null && burnGifFrames.Length > 0 && burnGifFrames[0] != null)
                cardMat.SetTexture(mainTexId, burnGifFrames[0]);
            if (cardMat.HasProperty(burnProgressId))
                cardMat.SetFloat(burnProgressId, 0f);

            // GIF 비율(490:358)에 맞춘 Quad를 모델 바로 앞에 세워서 모델을 가림
            float aspect = 490f / 358f;
            if (burnGifFrames != null && burnGifFrames.Length > 0 && burnGifFrames[0] != null && burnGifFrames[0].height > 0)
                aspect = (float)burnGifFrames[0].width / burnGifFrames[0].height;

            float cardHeight = Mathf.Max(0.5f, burnCardHeight);
            float cardWidth = cardHeight * aspect;

            GameObject cardObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            cardObj.name = "BurnGifCard";
            cardObj.transform.SetParent(tempFxRoot.transform, true);
            cardObj.transform.position = origin + forward * burnCardFrontOffset + Vector3.up * (cardHeight * 0.5f);
            cardObj.transform.rotation = Quaternion.LookRotation(-forward, Vector3.up);
            cardObj.transform.localScale = new Vector3(cardWidth, cardHeight, 1f);
            Destroy(cardObj.GetComponent<Collider>());

            Renderer cardRenderer = cardObj.GetComponent<Renderer>();
            cardRenderer.material = cardMat;
            cardRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cardRenderer.receiveShadows = false;

            // GIF 프레임 재생 (1회 전체 재생)
            if (burnGifFrames != null && burnGifFrames.Length > 0)
            {
                float frameDelay = Mathf.Max(0.02f, burnGifFrameDuration);
                for (int i = 0; i < burnGifFrames.Length; i++)
                {
                    if (burnGifFrames[i] != null)
                        cardMat.SetTexture(mainTexId, burnGifFrames[i]);
                    yield return new WaitForSeconds(frameDelay);
                }
            }
            else
            {
                yield return new WaitForSeconds(0.8f);
            }

            // 불타기 시작할 때 원본 모델도 같이 숨김
            if (bodyRenderer != null)
                bodyRenderer.enabled = false;
            if (modelRoot != null)
                modelRoot.gameObject.SetActive(false);

            // 셰이더 실제 burn threshold 구간과 파티클 소환 위치·시간을 정확히 동기화
            float noiseStrength = cardMat.HasProperty("_NoiseStrength") ? cardMat.GetFloat("_NoiseStrength") : 0.24f;
            float edgeWidth = cardMat.HasProperty("_EdgeWidth") ? cardMat.GetFloat("_EdgeWidth") : 0.15f;
            float dissolveDur = Mathf.Max(0.3f, burnDissolveDuration);
            float elapsed = 0f;
            float bottomY = cardObj.transform.position.y - cardHeight * 0.5f;
            float topY = cardObj.transform.position.y + cardHeight * 0.5f;

            ParticleSystem burnEdgePs = null;
            bool isBurningStarted = false;

            while (elapsed < dissolveDur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dissolveDur);

                if (cardMat.HasProperty(burnProgressId))
                    cardMat.SetFloat(burnProgressId, t);

                float threshold = Mathf.Lerp(-noiseStrength - edgeWidth, 1f + edgeWidth + noiseStrength, t);
                bool insideCard = threshold >= 0f && threshold <= 1f;

                if (insideCard && !isBurningStarted)
                {
                    isBurningStarted = true;
                    Vector3 startPos = cardObj.transform.position;
                    startPos.y = Mathf.Lerp(bottomY, topY, Mathf.Clamp01(threshold));
                    burnEdgePs = SpawnBurnEdgeParticles(startPos, cardWidth, tempFxRoot.transform);
                }

                if (burnEdgePs != null)
                {
                    if (insideCard)
                    {
                        Vector3 edgePos = cardObj.transform.position;
                        edgePos.y = Mathf.Lerp(bottomY, topY, Mathf.Clamp01(threshold));
                        burnEdgePs.transform.position = edgePos;
                    }
                    else if (isBurningStarted && threshold > 1f)
                    {
                        burnEdgePs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    }
                }

                yield return null;
            }

            if (cardMat.HasProperty(burnProgressId))
                cardMat.SetFloat(burnProgressId, 1f);
            if (burnEdgePs != null)
                burnEdgePs.Stop(true, ParticleSystemStopBehavior.StopEmitting);

            cardObj.SetActive(false);
            yield return new WaitForSeconds(0.3f);

            activeRoutine = null;
            onCompleted?.Invoke();
        }

        private ParticleSystem SpawnBurnEdgeParticles(Vector3 position, float width, Transform parent)
        {
            GameObject obj = new GameObject("BurnEdgeParticles");
            obj.transform.SetParent(parent, true);
            obj.transform.position = position;
            obj.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            ParticleSystem ps = obj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.065f);
            main.gravityModifier = -0.14f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.06f, 0.05f, 0.05f, 0.95f), new Color(1f, 0.50f, 0.08f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.95f, 0.42f, 0.06f), 0.0f),
                    new GradientColorKey(new Color(0.08f, 0.07f, 0.07f), 0.25f),
                    new GradientColorKey(new Color(0.03f, 0.03f, 0.03f), 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0.0f),
                    new GradientAlphaKey(0.85f, 0.55f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(grad);

            var emission = ps.emission;
            emission.rateOverTime = 115f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(width * 0.92f, 0.05f, 0.05f);

            ApplyDefaultParticleMaterial(ps);
            ps.Play();
            return ps;
        }

        private GameObject CreateDetachedHead(Vector3 position, Color bodyColor, Color eyeColor)
        {
            GameObject headRoot = new GameObject("DetachedHead");
            headRoot.transform.SetParent(tempFxRoot.transform, true);
            headRoot.transform.position = position;

            GameObject skull = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            skull.name = "Skull";
            skull.transform.SetParent(headRoot.transform, false);
            skull.transform.localScale = new Vector3(0.46f, 0.44f, 0.46f);
            Destroy(skull.GetComponent<Collider>());
            Renderer skullRenderer = skull.GetComponent<Renderer>();
            if (cachedBodyMaterial != null)
                skullRenderer.sharedMaterial = cachedBodyMaterial;
            ApplyColorToRenderer(skullRenderer, bodyColor);

            for (int side = -1; side <= 1; side += 2)
            {
                GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                eye.name = side < 0 ? "EyeL" : "EyeR";
                eye.transform.SetParent(headRoot.transform, false);
                eye.transform.localPosition = new Vector3(side * 0.095f, 0.03f, 0.19f);
                eye.transform.localScale = new Vector3(0.08f, 0.11f, 0.06f);
                Destroy(eye.GetComponent<Collider>());
                Renderer eyeRenderer = eye.GetComponent<Renderer>();
                if (cachedEyeMaterial != null)
                    eyeRenderer.sharedMaterial = cachedEyeMaterial;
                ApplyColorToRenderer(eyeRenderer, eyeColor);
            }

            return headRoot;
        }

        private GameObject CreateLimbOrTorso(string name, Vector3 position, PrimitiveType primitiveType, Vector3 scale, Color color)
        {
            GameObject part = GameObject.CreatePrimitive(primitiveType);
            part.name = name;
            part.transform.SetParent(tempFxRoot.transform, true);
            part.transform.position = position;
            part.transform.localScale = scale;
            Destroy(part.GetComponent<Collider>());
            Renderer partRenderer = part.GetComponent<Renderer>();
            if (cachedBodyMaterial != null)
                partRenderer.sharedMaterial = cachedBodyMaterial;
            ApplyColorToRenderer(partRenderer, color);
            return part;
        }

        private GameObject CreateFlameCone(Vector3 position, Transform parent)
        {
            GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flame.name = "RocketFlame";
            flame.transform.SetParent(parent, true);
            flame.transform.position = position;
            flame.transform.localScale = new Vector3(0.25f, 0.45f, 0.25f);
            Destroy(flame.GetComponent<Collider>());

            Renderer r = flame.GetComponent<Renderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            Material mat = new Material(shader);
            Color flameColor = new Color(1f, 0.52f, 0.08f, 1f);
            if (mat.HasProperty(BaseColorPropertyId)) mat.SetColor(BaseColorPropertyId, flameColor);
            if (mat.HasProperty(ColorPropertyId)) mat.SetColor(ColorPropertyId, flameColor);
            r.material = mat;
            return flame;
        }

        private void SpawnExplosionFlash(Vector3 position, float maxScale)
        {
            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "ExplosionFlash";
            flash.transform.SetParent(tempFxRoot.transform, true);
            flash.transform.position = position;
            flash.transform.localScale = Vector3.one * 0.3f;
            Destroy(flash.GetComponent<Collider>());

            Renderer r = flash.GetComponent<Renderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            Material mat = new Material(shader);
            Color c = new Color(1f, 0.72f, 0.18f, 1f);
            if (mat.HasProperty(BaseColorPropertyId)) mat.SetColor(BaseColorPropertyId, c);
            if (mat.HasProperty(ColorPropertyId)) mat.SetColor(ColorPropertyId, c);
            r.material = mat;

            StartCoroutine(AnimateFlash(flash.transform, maxScale, explosionFlashDuration));
        }

        private IEnumerator AnimateFlash(Transform flash, float maxScale, float duration)
        {
            float elapsed = 0f;
            float safe = Mathf.Max(0.05f, duration);
            while (elapsed < safe && flash != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / safe);
                flash.localScale = Vector3.one * Mathf.Lerp(0.3f, maxScale, t);
                yield return null;
            }
            if (flash != null)
                Destroy(flash.gameObject);
        }

        private ParticleSystem SpawnRocketFire(Vector3 position, Transform parent)
        {
            GameObject obj = new GameObject("RocketFireParticles");
            obj.transform.SetParent(parent, true);
            obj.transform.position = position;
            obj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            ParticleSystem ps = obj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.2f, 6.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.2f, 1f), new Color(1f, 0.26f, 0.04f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 55f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.16f;

            ApplyDefaultParticleMaterial(ps);
            ps.Play();
            return ps;
        }

        private ParticleSystem SpawnDrillDust(Vector3 position, Transform parent)
        {
            GameObject obj = new GameObject("DrillDustParticles");
            obj.transform.SetParent(parent, true);
            obj.transform.position = position;
            obj.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            ParticleSystem ps = obj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.32f);
            main.gravityModifier = 0.8f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.74f, 0.66f, 0.52f, 0.9f), new Color(0.48f, 0.42f, 0.34f, 0.9f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 52f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.34f;

            ApplyDefaultParticleMaterial(ps);
            ps.Play();
            return ps;
        }

        private IEnumerator SpawnSubFireworksRoutine(Vector3 center)
        {
            Vector3[] offsets =
            {
                new Vector3(-4.8f, 1.8f, 1.2f),
                new Vector3(5.1f, -1.2f, -0.8f),
                new Vector3(-3.2f, -2.6f, 1.6f),
                new Vector3(3.6f, 2.8f, -1.4f)
            };

            Color[] cores =
            {
                new Color(1f, 1f, 1f, 1f),
                new Color(0.75f, 0.96f, 1f, 1f),
                new Color(0.85f, 1f, 0.72f, 1f),
                new Color(0.92f, 0.94f, 1f, 1f)
            };

            Color[] tails =
            {
                new Color(0.18f, 0.42f, 1f, 1f),
                new Color(0.12f, 0.85f, 1f, 1f),
                new Color(0.28f, 0.92f, 0.65f, 1f),
                new Color(0.22f, 0.28f, 1f, 1f)
            };

            for (int i = 0; i < offsets.Length; i++)
            {
                yield return new WaitForSeconds(0.12f);
                if (tempFxRoot == null)
                    yield break;

                Vector3 pos = center + offsets[i];
                SpawnAdditiveFlash(pos, 2.6f, Color.white, 0.18f);
                SpawnChrysanthemumFirework(pos, cores[i], tails[i], 90, 6.2f, 12.2f, 1.25f, 0.55f, 0.065f);
            }
        }

        private void SpawnAdditiveFlash(Vector3 position, float maxScale, Color color, float duration)
        {
            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "FireworkCoreFlash";
            flash.transform.SetParent(tempFxRoot.transform, true);
            flash.transform.position = position;
            flash.transform.localScale = Vector3.one * 0.4f;
            Destroy(flash.GetComponent<Collider>());

            Renderer r = flash.GetComponent<Renderer>();
            r.material = CreateAdditiveParticleMaterial(color);
            StartCoroutine(AnimateFlash(flash.transform, maxScale, duration));
        }

        private void SpawnChrysanthemumFirework(
            Vector3 position,
            Color headColor,
            Color trailColor,
            int count,
            float minSpeed,
            float maxSpeed,
            float lifetime,
            float trailLifetime,
            float trailWidth)
        {
            GameObject obj = new GameObject("ChrysanthemumFirework");
            obj.transform.SetParent(tempFxRoot.transform, true);
            obj.transform.position = position;

            ParticleSystem ps = obj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.72f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.gravityModifier = 0.24f;
            main.startColor = new ParticleSystem.MinMaxGradient(headColor, trailColor);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;

            var limitVel = ps.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.dampen = 0.12f;
            limitVel.limit = maxSpeed;

            var trails = ps.trails;
            trails.enabled = true;
            trails.ratio = 1.0f;
            trails.lifetime = new ParticleSystem.MinMaxCurve(trailLifetime);
            trails.minVertexDistance = 0.08f;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(trailWidth);
            trails.inheritParticleColor = true;
            var trailGrad = new Gradient();
            trailGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(headColor, 0f),
                    new GradientColorKey(trailColor, 0.35f),
                    new GradientColorKey(trailColor * 0.6f, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.85f, 0.45f),
                    new GradientAlphaKey(0f, 1f)
                });
            trails.colorOverLifetime = new ParticleSystem.MinMaxGradient(trailGrad);

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(trailGrad);

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.12f;
                renderer.lengthScale = 2.8f;
                Material addMat = CreateAdditiveParticleMaterial(Color.white);
                renderer.material = addMat;
                renderer.trailMaterial = addMat;
            }

            ps.Play();
        }

        private static Material CreateAdditiveParticleMaterial(Color tint)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                            ?? Shader.Find("Particles/Standard Unlit")
                            ?? Shader.Find("Sprites/Default");
            Material mat = new Material(shader);
            if (mat.HasProperty("_Surface"))
                mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend"))
                mat.SetFloat("_Blend", 2f); // Additive
            if (mat.HasProperty("_SrcBlend"))
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend"))
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_ZWrite"))
                mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty(BaseColorPropertyId))
                mat.SetColor(BaseColorPropertyId, tint);
            if (mat.HasProperty(ColorPropertyId))
                mat.SetColor(ColorPropertyId, tint);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;
            return mat;
        }

        private void SpawnFireworkBurst(Vector3 position, Color colorA, Color colorB, int count, float speed, float lifetime)
        {
            GameObject obj = new GameObject("FireworkBurst");
            obj.transform.SetParent(tempFxRoot.transform, true);
            obj.transform.position = position;

            ParticleSystem ps = obj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.65f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.55f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.72f);
            main.gravityModifier = 0.42f;
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.28f;

            var trails = ps.trails;
            trails.enabled = true;
            trails.ratio = 0.55f;
            trails.lifetime = new ParticleSystem.MinMaxCurve(0.18f);
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(0.45f);

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            ApplyDefaultParticleMaterial(ps);
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            if (pr != null && pr.trailMaterial == null)
                pr.trailMaterial = pr.material;
            ps.Play();
        }

        private void SpawnFireworkRing(Vector3 position, Color colorA, Color colorB, int count, float speed, float lifetime)
        {
            GameObject obj = new GameObject("FireworkRing");
            obj.transform.SetParent(tempFxRoot.transform, true);
            obj.transform.position = position;

            ParticleSystem ps = obj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.75f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.9f, speed * 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.65f);
            main.gravityModifier = 0.28f;
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.22f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            ApplyDefaultParticleMaterial(ps);
            ps.Play();
        }

        private void SpawnBurstParticles(Vector3 position, Color colorA, Color colorB, int count, float speed, float lifetime)
        {
            GameObject obj = new GameObject("BurstParticles");
            obj.transform.SetParent(tempFxRoot.transform, true);
            obj.transform.position = position;

            ParticleSystem ps = obj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.32f);
            main.gravityModifier = 0.45f;
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;

            ApplyDefaultParticleMaterial(ps);
            ps.Play();
        }

        private static void ApplyDefaultParticleMaterial(ParticleSystem ps)
        {
            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer == null)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                            ?? Shader.Find("Particles/Standard Unlit")
                            ?? Shader.Find("Sprites/Default");
            if (shader != null)
                renderer.material = new Material(shader);
        }

        private void ApplyColorToRenderer(Renderer renderer, Color color)
        {
            if (renderer == null)
                return;

            if (cachedBodyBlock == null)
                cachedBodyBlock = new MaterialPropertyBlock();

            renderer.GetPropertyBlock(cachedBodyBlock);
            cachedBodyBlock.SetColor(BaseColorPropertyId, color);
            cachedBodyBlock.SetColor(ColorPropertyId, color);
            renderer.SetPropertyBlock(cachedBodyBlock);
        }

        private static Transform FindDeepChild(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == name)
                    return child;

                Transform nested = FindDeepChild(child, name);
                if (nested != null)
                    return nested;
            }
            return null;
        }
    }
}
