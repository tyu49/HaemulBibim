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
        [SerializeField] private float cameraTransitionDuration = 0.625f;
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

        [Header("5. 2인 분할 화면 줌인 (SplitScreenDuel)")]
        [SerializeField] private Transform defaultSplitPasserTarget;
        [SerializeField] private float splitZoomTransitionDuration = 0.70f;
        [SerializeField] private float splitHoldDuration = 2.6f;
        [SerializeField] private float splitSideCameraDistance = 2.4f;
        [SerializeField] private float splitSideOrthoSize = 0.65f;
        [SerializeField] private float splitSideFaceHeight = 0.92f;
        [SerializeField] private float splitSidePitchDegrees = 5f;
        [SerializeField] private Color splitDividerColor = new Color(1f, 0.95f, 0.85f, 0.95f);
        [SerializeField] private float splitDividerWidth = 8f;

        [Header("5-1. 피해자 땀방울 연출 (왼쪽 화면)")]
        [SerializeField] private Color sweatDropColor = new Color(0.32f, 0.78f, 1f, 0.95f);
        [SerializeField] private float sweatSlideDuration = 4.8f;
        [SerializeField] private float sweatFallDuration = 0.55f;
        [SerializeField] private float sweatZoomOrthoSize = 0.42f;
        [SerializeField] private float sweatZoomDistance = 1.85f;

        [Header("5-2. 전달자 팔 들기 연출 (오른쪽 화면)")]
        [SerializeField] private string passerArmBoneName = "Arm.L";
        [SerializeField] private string passerForearmBoneName = "Forearm.L";
        [SerializeField] private string passerHandBoneName = "Hand.L";
        [SerializeField] private float passerArmRaiseDuration = 1.8f;
        [SerializeField] private float passerArmRaiseAngle = 95f;
        [SerializeField] private float passerForearmBendAngle = 90f;
        [SerializeField] private float killerQueenZoomDuration = 0.35f;
        [SerializeField] private float killerQueenOrthoSize = 0.42f;
        [SerializeField] private float killerQueenDistance = 1.65f;
        [SerializeField] private float passerHandZoomDuration = 0.28f;
        [SerializeField] private float passerHandZoomOrthoSize = 0.22f;
        [SerializeField] private float passerThumbPressDuration = 0.14f;
        [SerializeField] private float passerThumbPressAngle = -95f;

        [Header("5-3. 카툰 폭발 연출")]
        [SerializeField] private Shader toonExplosionShader;
        [SerializeField] private int cartoonCloudCount = 15;
        [SerializeField] private float cartoonCloudDuration = 1.15f;
        [SerializeField] private float cartoonExplosionScale = 1.0f;
        [SerializeField] private float cartoonCameraShakeDuration = 0.28f;
        [SerializeField] private float cartoonCameraShakeIntensity = 0.16f;

        private Coroutine activeRoutine;
        private GameObject tempFxRoot;
        private Camera splitSecondaryCamera;
        private GameObject splitDividerCanvas;
        private GameObject passerFistObject;
        private Transform passerThumbTransform;
        private bool sweatHitFloor;
        private bool splitTriggerFired;
        private Transform activeSplitPasserTarget;
        private Transform savedPasserArmBone;
        private Quaternion savedPasserArmLocalRot;
        private Transform savedPasserForearmBone;
        private Quaternion savedPasserForearmLocalRot;
        private Animator savedPasserAnimator;
        private bool savedPasserAnimatorEnabled;
        private Rect savedCameraRect = new Rect(0f, 0f, 1f, 1f);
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
        private static readonly int ToonHeatPropertyId = Shader.PropertyToID("_Heat");
        private static readonly int ToonDissolvePropertyId = Shader.PropertyToID("_Dissolve");
        private static readonly int ToonNoiseScalePropertyId = Shader.PropertyToID("_NoiseScale");

        private struct DetachedPart
        {
            public Transform Transform;
            public Vector3 Velocity;
            public Vector3 Spin;
            public float Radius;
        }

        public bool IsPlaying => activeRoutine != null;
        public event Action<BombPassDeathAudioCue> AudioCueTriggered;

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
                case BombPassDeathEffectType.SplitScreenDuel:
                    return intro + splitZoomTransitionDuration + sweatSlideDuration + sweatFallDuration + passerHandZoomDuration + passerThumbPressDuration + 1.4f;
                default:
                    return intro + 2.0f;
            }
        }

        public void Play(BombPassDeathEffectType type, Color bodyColor, Color eyeColor, Action onCompleted = null, Transform lastPasserTransform = null)
        {
            StopAndReset();
            ResolveReferences();
            CacheBaseline();

            activeSplitPasserTarget = lastPasserTransform != null ? lastPasserTransform : defaultSplitPasserTarget;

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
                if (type == BombPassDeathEffectType.SplitScreenDuel)
                    ForceAnimatorToIdle(animator);
                animator.enabled = false;
            }

            if (type == BombPassDeathEffectType.SplitScreenDuel && activeSplitPasserTarget != null)
            {
                Animator passerAnim = activeSplitPasserTarget.GetComponentInChildren<Animator>(true);
                if (passerAnim != null)
                {
                    savedPasserAnimator = passerAnim;
                    savedPasserAnimatorEnabled = passerAnim.enabled;
                    ForceAnimatorToIdle(passerAnim);
                    passerAnim.enabled = false;
                }

                Rigidbody passerBody = activeSplitPasserTarget.GetComponent<Rigidbody>();
                if (passerBody != null && !passerBody.isKinematic)
                {
                    passerBody.linearVelocity = Vector3.zero;
                    passerBody.angularVelocity = Vector3.zero;
                }
            }

            tempFxRoot = new GameObject($"DeathFx_{type}");
            tempFxRoot.transform.position = modelRoot != null ? modelRoot.position : transform.position;
            tempFxRoot.transform.rotation = Quaternion.identity;

            switch (type)
            {
                case BombPassDeathEffectType.HeadPop:
                    activeRoutine = StartCoroutine(PlayWithIntroCamera(PlayFullBodyExplodeRoutine(onCompleted), DeathCameraViewMode.DefaultAngle));
                    break;
                case BombPassDeathEffectType.RocketLaunch:
                    activeRoutine = StartCoroutine(PlayWithIntroCamera(PlayRocketLaunchRoutine(onCompleted), DeathCameraViewMode.DefaultAngle));
                    break;
                case BombPassDeathEffectType.DrillSink:
                    activeRoutine = StartCoroutine(PlayWithIntroCamera(PlayDrillSinkRoutine(onCompleted), DeathCameraViewMode.DefaultAngle));
                    break;
                case BombPassDeathEffectType.BurnGif:
                    activeRoutine = StartCoroutine(PlayWithIntroCamera(PlayBurnGifRoutine(onCompleted), DeathCameraViewMode.Front));
                    break;
                case BombPassDeathEffectType.SplitScreenDuel:
                    activeRoutine = StartCoroutine(PlayWithIntroCamera(PlaySplitScreenDuelRoutine(onCompleted), DeathCameraViewMode.VictimSideProfile));
                    break;
                default:
                    onCompleted?.Invoke();
                    break;
            }
        }

        private enum DeathCameraViewMode
        {
            DefaultAngle,
            Front,
            VictimSideProfile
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

        private IEnumerator PlayWithIntroCamera(IEnumerator effectRoutine, DeathCameraViewMode viewMode = DeathCameraViewMode.DefaultAngle)
        {
            BeginDeathCamera();

            Vector3 origin = modelRoot != null ? modelRoot.position : transform.position;
            Vector3 focusTarget = origin + Vector3.up * (viewMode == DeathCameraViewMode.Front ? 0.62f : cameraLookTargetHeight);

            Vector3 focusPos;
            Quaternion focusRot;
            float targetOrtho;
            if (viewMode == DeathCameraViewMode.Front)
            {
                Vector3 forward = modelRoot != null ? modelRoot.forward : transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
                forward.Normalize();

                focusPos = focusTarget + forward * Mathf.Max(1.8f, burnFrontCameraDistance) + Vector3.up * burnFrontCameraHeightOffset;
                focusRot = Quaternion.LookRotation((focusTarget - focusPos).normalized, Vector3.up);
                targetOrtho = Mathf.Max(0.8f, burnFrontCameraOrthoSize);
            }
            else if (viewMode == DeathCameraViewMode.VictimSideProfile)
            {
                // 사망자 얼굴의 옆면(오른쪽 측면)을 타이트하게 확대
                ComputeSideProfileCamera(modelRoot != null ? modelRoot : transform, sideSign: 1f, out focusPos, out focusRot);
                targetOrtho = Mathf.Max(0.35f, splitSideOrthoSize);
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
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.DeathSequenceEnded);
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
                savedCameraRect = targetCamera.rect;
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
            CleanupSplitScreen();
            if (hasSavedCameraTransform && targetCamera != null)
            {
                targetCamera.transform.SetPositionAndRotation(savedCameraPosition, savedCameraRotation);
                targetCamera.rect = savedCameraRect;
                if (savedCameraOrthographic)
                    targetCamera.orthographicSize = savedCameraOrthoSize;
            }
            hasSavedCameraTransform = false;
        }

        private void CleanupSplitScreen()
        {
            passerThumbTransform = null;
            sweatHitFloor = false;
            splitTriggerFired = false;

            if (passerFistObject != null)
            {
                Destroy(passerFistObject);
                passerFistObject = null;
            }

            if (savedPasserForearmBone != null)
            {
                savedPasserForearmBone.localRotation = savedPasserForearmLocalRot;
                savedPasserForearmBone = null;
            }

            if (savedPasserArmBone != null)
            {
                savedPasserArmBone.localRotation = savedPasserArmLocalRot;
                savedPasserArmBone = null;
            }

            if (savedPasserAnimator != null)
            {
                savedPasserAnimator.enabled = savedPasserAnimatorEnabled;
                savedPasserAnimator = null;
            }

            if (splitSecondaryCamera != null)
            {
                Destroy(splitSecondaryCamera.gameObject);
                splitSecondaryCamera = null;
            }

            if (splitDividerCanvas != null)
            {
                Destroy(splitDividerCanvas);
                splitDividerCanvas = null;
            }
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
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.DeathSequenceEnded);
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
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.HeadPopExplode);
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
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.DeathSequenceEnded);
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
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.RocketChargeStart);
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
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.RocketLaunch);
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
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.RocketFireworkExplode);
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
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.DeathSequenceEnded);
            onCompleted?.Invoke();
        }

        private IEnumerator PlayDrillSinkRoutine(Action onCompleted)
        {
            Vector3 origin = modelRoot != null ? modelRoot.position : transform.position;
            float totalAngle = 0f;

            // 1단계: 2초 동안 점점 빨라지며 3배 빠른 속도(5400°/s)까지 가속 회전 (이때는 흙 이펙트 없음)
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.DrillSpinStart);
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
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.DrillHop);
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
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.DrillSink);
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
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.DeathSequenceEnded);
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
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.BurnGifAppear);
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
                    AudioCueTriggered?.Invoke(BombPassDeathAudioCue.BurnDissolveStart);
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
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.DeathSequenceEnded);
            onCompleted?.Invoke();
        }

        private IEnumerator PlaySplitScreenDuelRoutine(Action onCompleted)
        {
            // 1단계: 이미 PlayWithIntroCamera에서 탈락자 줌인 + 0.5초 대기가 끝난 상태
            // 2단계: 화면을 좌(탈락자) / 우(폭탄을 넘긴 사람) 반으로 분할
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.SplitZoomIn);
            if (targetCamera != null)
            {
                targetCamera.rect = new Rect(0f, 0f, 0.5f, 1f);

                // 오른쪽 반 화면용 보조 카메라 생성
                GameObject secObj = new GameObject("SplitPasserCamera");
                secObj.transform.SetParent(tempFxRoot.transform, true);
                splitSecondaryCamera = secObj.AddComponent<Camera>();
                splitSecondaryCamera.CopyFrom(targetCamera);
                splitSecondaryCamera.depth = targetCamera.depth + 1f;
                splitSecondaryCamera.rect = new Rect(0.5f, 0f, 0.5f, 1f);

                // AudioListener가 중복되지 않도록 확인 (CopyFrom은 컴포넌트 복사를 안 하므로 안전)
                // 중앙 분할선 UI 생성
                splitDividerCanvas = CreateSplitDividerCanvas();

                // 탈락자에게 마지막으로 폭탄을 넘긴 사람의 얼굴 옆면(반대쪽 측면)을 타이트하게 확대해 마주보는 구도 연출
                Transform passer = activeSplitPasserTarget != null ? activeSplitPasserTarget : transform;
                ComputeSideProfileCamera(passer, sideSign: -1f, out Vector3 passerCamEnd, out Quaternion passerRot);
                Vector3 passerCamStart = passerCamEnd - (passerRot * Vector3.forward) * 1.4f;
                float startOrtho = Mathf.Max(0.5f, splitSideOrthoSize * 1.6f);
                float endOrtho = Mathf.Max(0.35f, splitSideOrthoSize);

                splitSecondaryCamera.transform.SetPositionAndRotation(passerCamStart, passerRot);
                if (splitSecondaryCamera.orthographic)
                    splitSecondaryCamera.orthographicSize = startOrtho;

                float moveDur = Mathf.Max(0.05f, splitZoomTransitionDuration);
                float elapsed = 0f;
                while (elapsed < moveDur)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / moveDur);
                    float eased = t * t * (3f - 2f * t);

                    if (splitSecondaryCamera != null)
                    {
                        splitSecondaryCamera.transform.SetPositionAndRotation(
                            Vector3.Lerp(passerCamStart, passerCamEnd, eased),
                            passerRot);
                        if (splitSecondaryCamera.orthographic)
                            splitSecondaryCamera.orthographicSize = Mathf.Lerp(startOrtho, endOrtho, eased);
                    }
                    yield return null;
                }

                if (splitSecondaryCamera != null)
                {
                    splitSecondaryCamera.transform.SetPositionAndRotation(passerCamEnd, passerRot);
                    if (splitSecondaryCamera.orthographic)
                        splitSecondaryCamera.orthographicSize = endOrtho;
                }
            }

            // 3단계: 왼쪽(피해자 땀방울 줌인 낙하) + 오른쪽(팔 들기 → 정면 킬러 퀸 줌인 → 손 줌인 대기)
            sweatHitFloor = false;
            splitTriggerFired = false;
            Transform armTarget = activeSplitPasserTarget != null ? activeSplitPasserTarget : null;
            if (armTarget != null)
                StartCoroutine(PlayPasserRaiseArmRoutine(armTarget));

            // 땀방울이 바닥에 닿은 뒤, 오른쪽 엄지가 완전히 접힐 때까지 대기
            yield return PlayVictimSweatDropRoutine();

            float waitTrigger = 0f;
            while (!splitTriggerFired && waitTrigger < 2.0f)
            {
                waitTrigger += Time.deltaTime;
                yield return null;
            }

            // 엄지가 다 접히고 난 후: 몸에 금이 가며 연기/불꽃이 솟고 폭발 분해!
            yield return PlayVictimDetonateRoutine();

            CleanupSplitScreen();
            activeRoutine = null;
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.DeathSequenceEnded);
            onCompleted?.Invoke();
        }

        private IEnumerator PlayVictimDetonateRoutine()
        {
            Vector3 origin = modelRoot != null ? modelRoot.position : transform.position;
            Vector3 center = origin + Vector3.up * 0.58f;

            // 왼쪽 카메라를 피해자 전신(균열 + 폭발)이 잘 보이도록 줌아웃
            Vector3 explodeCamPos = desiredCameraPosition;
            Quaternion explodeCamRot = desiredCameraRotation;
            float explodeStartOrtho = desiredCameraOrthoSize;
            float explodeEndOrtho = Mathf.Max(explodeStartOrtho, 2.2f);
            ComputeFocusCameraTransform(center, out Vector3 targetPos, out Quaternion targetRot);

            // 1단계: 몸에 발광하는 금(균열)이 번개처럼 갈라지며 진동 + 작은 연기/불티 새어나옴
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.SplitBodyCrack);
            GameObject crackRoot = CreateBodyCrackLines(center);
            ParticleSystem leakSmoke = SpawnSmokeParticles(center, 18f, 0.25f, 0.55f);

            const float crackDuration = 0.55f;
            float crackElapsed = 0f;
            Vector3 baseModelLocalPos = modelRoot != null ? modelRoot.localPosition : Vector3.zero;
            while (crackElapsed < crackDuration)
            {
                float dt = Time.deltaTime;
                crackElapsed += dt;
                float t = Mathf.Clamp01(crackElapsed / crackDuration);

                if (cameraOverrideActive)
                {
                    desiredCameraPosition = Vector3.Lerp(explodeCamPos, targetPos, Mathf.Clamp01(t * 1.6f));
                    desiredCameraRotation = Quaternion.Slerp(explodeCamRot, targetRot, Mathf.Clamp01(t * 1.6f));
                    if (savedCameraOrthographic)
                        desiredCameraOrthoSize = Mathf.Lerp(explodeStartOrtho, explodeEndOrtho, Mathf.Clamp01(t * 1.6f));
                }

                if (modelRoot != null)
                {
                    float shake = 0.045f * t;
                    modelRoot.localPosition = baseModelLocalPos + new Vector3(
                        Mathf.Sin(crackElapsed * 75f) * shake,
                        0f,
                        Mathf.Cos(crackElapsed * 82f) * shake);
                }

                if (crackRoot != null)
                {
                    float scale = Mathf.Lerp(0.4f, 1.18f, Mathf.Sqrt(t));
                    crackRoot.transform.localScale = Vector3.one * scale;
                }

                yield return null;
            }

            if (modelRoot != null)
                modelRoot.localPosition = baseModelLocalPos;
            if (crackRoot != null)
                Destroy(crackRoot);
            if (leakSmoke != null)
                leakSmoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);

            // 2단계: 카툰 셀 셰이딩 뭉게구름 + 구불구불 불꽃 줄기 + 각진 흰색 파편/노란 불티 + 파츠 분해
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.SplitCartoonExplode);
            StartCoroutine(SpawnCartoonCloudClusterRoutine(center));
            SpawnCartoonFlameTendrils(center);
            StartCoroutine(SpawnCartoonDebrisShardsRoutine(center, origin.y));
            SpawnCartoonSparkDots(center);
            SpawnExplosionFlash(center, 2.3f * Mathf.Max(0.5f, cartoonExplosionScale));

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

            Vector3 shakeBaseCamPos = desiredCameraPosition;
            float elapsed = 0f;
            const float explodeDur = 1.4f;
            while (elapsed < explodeDur)
            {
                float dt = Time.deltaTime;
                elapsed += dt;

                // 폭발 직후 짧은 임팩트 카메라 셰이크
                if (cameraOverrideActive && cartoonCameraShakeDuration > 0f)
                {
                    if (elapsed < cartoonCameraShakeDuration)
                    {
                        float damper = 1f - (elapsed / cartoonCameraShakeDuration);
                        float amp = cartoonCameraShakeIntensity * damper * damper;
                        desiredCameraPosition = shakeBaseCamPos + new Vector3(
                            UnityEngine.Random.Range(-amp, amp),
                            UnityEngine.Random.Range(-amp, amp),
                            UnityEngine.Random.Range(-amp, amp));
                    }
                    else
                    {
                        desiredCameraPosition = shakeBaseCamPos;
                    }
                }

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

            if (cameraOverrideActive)
                desiredCameraPosition = shakeBaseCamPos;
        }

        private IEnumerator SpawnCartoonCloudClusterRoutine(Vector3 center)
        {
            if (tempFxRoot == null)
                yield break;

            Shader shader = toonExplosionShader != null
                ? toonExplosionShader
                : (Shader.Find("HaemulBibim/Tyu/ToonExplosionCloud")
                   ?? Shader.Find("Universal Render Pipeline/Unlit")
                   ?? Shader.Find("Sprites/Default"));

            float scaleMul = Mathf.Max(0.4f, cartoonExplosionScale);
            int count = Mathf.Clamp(cartoonCloudCount, 6, 24);
            float totalDur = Mathf.Max(0.45f, cartoonCloudDuration);

            GameObject clusterRoot = new GameObject("CartoonExplosionClouds");
            clusterRoot.transform.SetParent(tempFxRoot.transform, true);
            clusterRoot.transform.position = center;

            var puffs = new List<(Transform Tr, Material Mat, Vector3 Dir, float TargetDist, float MaxScale, float Delay, float InitHeat)>(count);

            for (int i = 0; i < count; i++)
            {
                bool isCore = i < 3;
                GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                puff.name = isCore ? $"ToonCore_{i}" : $"ToonCloud_{i}";
                puff.transform.SetParent(clusterRoot.transform, false);
                Destroy(puff.GetComponent<Collider>());

                Vector3 dir = UnityEngine.Random.onUnitSphere;
                if (dir.y < -0.25f) dir.y = Mathf.Abs(dir.y) * 0.6f;
                dir.Normalize();

                float dist = isCore
                    ? UnityEngine.Random.Range(0.05f, 0.28f) * scaleMul
                    : UnityEngine.Random.Range(0.48f, 1.38f) * scaleMul;
                float maxScale = isCore
                    ? UnityEngine.Random.Range(1.05f, 1.45f) * scaleMul
                    : UnityEngine.Random.Range(0.55f, 1.15f) * scaleMul;
                float delay = isCore ? 0f : UnityEngine.Random.Range(0.02f, 0.14f);
                float initHeat = isCore ? 1.0f : UnityEngine.Random.Range(0.68f, 0.92f);

                puff.transform.localPosition = dir * (dist * 0.15f);
                puff.transform.localRotation = UnityEngine.Random.rotation;
                puff.transform.localScale = Vector3.zero;

                Material mat = new Material(shader);
                if (mat.HasProperty(ToonHeatPropertyId))
                    mat.SetFloat(ToonHeatPropertyId, initHeat);
                if (mat.HasProperty(ToonDissolvePropertyId))
                    mat.SetFloat(ToonDissolvePropertyId, 0f);
                if (mat.HasProperty(ToonNoiseScalePropertyId))
                    mat.SetFloat(ToonNoiseScalePropertyId, UnityEngine.Random.Range(2.8f, 4.4f));

                puff.GetComponent<Renderer>().material = mat;
                puffs.Add((puff.transform, mat, dir, dist, maxScale, delay, initHeat));
            }

            float elapsed = 0f;
            while (elapsed < totalDur && clusterRoot != null)
            {
                elapsed += Time.deltaTime;
                for (int i = 0; i < puffs.Count; i++)
                {
                    var p = puffs[i];
                    if (p.Tr == null)
                        continue;

                    float localTime = elapsed - p.Delay;
                    if (localTime <= 0f)
                        continue;

                    float life = Mathf.Max(0.25f, totalDur - p.Delay);
                    float t = Mathf.Clamp01(localTime / life);

                    // 팡! 튀어나오는 카툰 탄성 팽창(EaseOutBack)
                    float popT = Mathf.Clamp01(t / 0.24f);
                    float c1 = 1.70158f;
                    float c3 = c1 + 1f;
                    float popScale = 1f + c3 * Mathf.Pow(popT - 1f, 3f) + c1 * Mathf.Pow(popT - 1f, 2f);
                    float driftScale = Mathf.Lerp(1f, 1.18f, t);
                    p.Tr.localScale = Vector3.one * (p.MaxScale * popScale * driftScale);

                    float moveEase = 1f - Mathf.Pow(1f - t, 3f);
                    p.Tr.localPosition = p.Dir * Mathf.Lerp(p.TargetDist * 0.15f, p.TargetDist, moveEase)
                                         + Vector3.up * (0.35f * scaleMul * t);
                    p.Tr.Rotate(Vector3.up * (28f * Time.deltaTime), Space.World);

                    if (p.Mat != null)
                    {
                        // 초반 밝은 불꽃 → 중반 숯검정 구름+주황 초승달 림 → 후반 구멍 뚫림 소멸
                        float heat = Mathf.Lerp(p.InitHeat, 0.10f, Mathf.Clamp01(t * 1.45f));
                        float dissolve = Mathf.Clamp01(Mathf.InverseLerp(0.45f, 1.0f, t));
                        if (p.Mat.HasProperty(ToonHeatPropertyId))
                            p.Mat.SetFloat(ToonHeatPropertyId, heat);
                        if (p.Mat.HasProperty(ToonDissolvePropertyId))
                            p.Mat.SetFloat(ToonDissolvePropertyId, dissolve);
                    }
                }

                yield return null;
            }

            if (clusterRoot != null)
                Destroy(clusterRoot);
        }

        private void SpawnCartoonFlameTendrils(Vector3 center)
        {
            if (tempFxRoot == null)
                return;

            float scaleMul = Mathf.Max(0.4f, cartoonExplosionScale);
            GameObject obj = new GameObject("CartoonFlameTendrils");
            obj.transform.SetParent(tempFxRoot.transform, true);
            obj.transform.position = center;

            ParticleSystem ps = obj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.56f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5.2f * scaleMul, 9.6f * scaleMul);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f * scaleMul, 0.16f * scaleMul);
            main.gravityModifier = -0.15f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.95f, 0.35f, 1f),
                new Color(1f, 0.45f, 0.05f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.18f * scaleMul;

            // 사방으로 구불구불 뻗어 나가는 불꽃 줄기 궤적
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(3.4f * scaleMul);
            noise.frequency = 1.85f;
            noise.scrollSpeed = 2.2f;
            noise.damping = false;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var trails = ps.trails;
            trails.enabled = true;
            trails.ratio = 1.0f;
            trails.lifetime = new ParticleSystem.MinMaxCurve(0.28f);
            trails.minVertexDistance = 0.06f;
            trails.worldSpace = true;
            trails.dieWithParticles = false;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1.35f),
                new Keyframe(0.55f, 0.72f),
                new Keyframe(1f, 0.04f)));

            var trailGrad = new Gradient();
            trailGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.96f, 0.52f), 0.0f),
                    new GradientColorKey(new Color(1f, 0.52f, 0.06f), 0.45f),
                    new GradientColorKey(new Color(0.95f, 0.16f, 0.02f), 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0.0f),
                    new GradientAlphaKey(0.95f, 0.65f),
                    new GradientAlphaKey(0f, 1.0f)
                });
            trails.colorOverTrail = new ParticleSystem.MinMaxGradient(trailGrad);

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));

            ApplyDefaultParticleMaterial(ps);
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                if (pr.trailMaterial == null)
                    pr.trailMaterial = pr.material;
            }
            ps.Play();
        }

        private IEnumerator SpawnCartoonDebrisShardsRoutine(Vector3 center, float floorY)
        {
            if (tempFxRoot == null)
                yield break;

            float scaleMul = Mathf.Max(0.4f, cartoonExplosionScale);
            GameObject root = new GameObject("CartoonDebrisShards");
            root.transform.SetParent(tempFxRoot.transform, true);
            root.transform.position = center;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            Material whiteMat = new Material(shader);
            Color shardWhite = new Color(0.96f, 0.96f, 0.98f, 1f);
            if (whiteMat.HasProperty(BaseColorPropertyId)) whiteMat.SetColor(BaseColorPropertyId, shardWhite);
            if (whiteMat.HasProperty(ColorPropertyId)) whiteMat.SetColor(ColorPropertyId, shardWhite);

            Material yellowMat = new Material(shader);
            Color shardYellow = new Color(1f, 0.88f, 0.25f, 1f);
            if (yellowMat.HasProperty(BaseColorPropertyId)) yellowMat.SetColor(BaseColorPropertyId, shardYellow);
            if (yellowMat.HasProperty(ColorPropertyId)) yellowMat.SetColor(ColorPropertyId, shardYellow);

            const int shardCount = 22;
            var shards = new List<(Transform Tr, Vector3 Vel, Vector3 Spin, Vector3 BaseScale)>(shardCount);
            for (int i = 0; i < shardCount; i++)
            {
                GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shard.name = $"Shard_{i}";
                shard.transform.SetParent(root.transform, false);
                Destroy(shard.GetComponent<Collider>());

                Vector3 dir = UnityEngine.Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.85f + 0.18f;
                dir.Normalize();

                shard.transform.position = center + dir * (0.25f * scaleMul);
                shard.transform.rotation = UnityEngine.Random.rotation;

                // 각진 카툰 조각(납작하고 불규칙한 직육면체)
                Vector3 baseScale = new Vector3(
                    UnityEngine.Random.Range(0.06f, 0.16f),
                    UnityEngine.Random.Range(0.03f, 0.08f),
                    UnityEngine.Random.Range(0.08f, 0.22f)) * scaleMul;
                shard.transform.localScale = baseScale;

                shard.GetComponent<Renderer>().material = (i % 5 == 0) ? yellowMat : whiteMat;

                Vector3 vel = dir * (UnityEngine.Random.Range(3.6f, 7.8f) * scaleMul);
                Vector3 spin = new Vector3(
                    UnityEngine.Random.Range(-720f, 720f),
                    UnityEngine.Random.Range(-720f, 720f),
                    UnityEngine.Random.Range(-720f, 720f));
                shards.Add((shard.transform, vel, spin, baseScale));
            }

            float elapsed = 0f;
            const float dur = 0.95f;
            while (elapsed < dur && root != null)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / dur);
                float shrink = t < 0.65f ? 1f : Mathf.Lerp(1f, 0f, Mathf.InverseLerp(0.65f, 1.0f, t));

                for (int i = 0; i < shards.Count; i++)
                {
                    var s = shards[i];
                    if (s.Tr == null)
                        continue;

                    s.Vel.y -= 13.5f * dt;
                    Vector3 pos = s.Tr.position + s.Vel * dt;
                    if (pos.y < floorY + 0.03f)
                    {
                        pos.y = floorY + 0.03f;
                        s.Vel.y = Mathf.Abs(s.Vel.y) * 0.35f;
                        s.Vel.x *= 0.8f;
                        s.Vel.z *= 0.8f;
                    }
                    s.Tr.position = pos;
                    s.Tr.Rotate(s.Spin * dt, Space.World);
                    s.Tr.localScale = s.BaseScale * shrink;
                    shards[i] = s;
                }

                yield return null;
            }

            if (root != null)
                Destroy(root);
        }

        private void SpawnCartoonSparkDots(Vector3 center)
        {
            if (tempFxRoot == null)
                return;

            float scaleMul = Mathf.Max(0.4f, cartoonExplosionScale);
            GameObject obj = new GameObject("CartoonSparkDots");
            obj.transform.SetParent(tempFxRoot.transform, true);
            obj.transform.position = center;

            ParticleSystem ps = obj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f * scaleMul, 6.2f * scaleMul);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f * scaleMul, 0.13f * scaleMul);
            main.gravityModifier = 0.35f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.96f, 0.42f, 1f),
                new Color(1f, 0.62f, 0.08f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 36) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f * scaleMul;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            ApplyDefaultParticleMaterial(ps);
            ps.Play();
        }

        private GameObject CreateBodyCrackLines(Vector3 center)
        {
            GameObject root = new GameObject("BodyCrackLines");
            root.transform.SetParent(tempFxRoot.transform, true);
            root.transform.position = center;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            Material crackMat = new Material(shader);
            Color glow = new Color(1f, 0.86f, 0.28f, 1f);
            if (crackMat.HasProperty(BaseColorPropertyId)) crackMat.SetColor(BaseColorPropertyId, glow);
            if (crackMat.HasProperty(ColorPropertyId)) crackMat.SetColor(ColorPropertyId, glow);

            // 몸통/얼굴을 감싸며 번쩍이는 발광 균열 선 10개
            for (int i = 0; i < 10; i++)
            {
                GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                line.name = $"Crack_{i}";
                line.transform.SetParent(root.transform, false);
                float angleY = i * 36f + UnityEngine.Random.Range(-10f, 10f);
                float tiltZ = UnityEngine.Random.Range(-55f, 55f);
                Vector3 dir = Quaternion.Euler(0f, angleY, 0f) * Vector3.forward;
                line.transform.localPosition = dir * 0.28f + Vector3.up * UnityEngine.Random.Range(-0.22f, 0.28f);
                line.transform.localRotation = Quaternion.Euler(UnityEngine.Random.Range(-25f, 25f), angleY, tiltZ);
                line.transform.localScale = new Vector3(0.024f, UnityEngine.Random.Range(0.28f, 0.56f), 0.024f);
                Destroy(line.GetComponent<Collider>());
                line.GetComponent<Renderer>().material = crackMat;
            }

            return root;
        }

        private ParticleSystem SpawnSmokeParticles(Vector3 position, float rate, float minSize, float maxSize)
        {
            GameObject obj = new GameObject("CrackSmokeParticles");
            obj.transform.SetParent(tempFxRoot.transform, true);
            obj.transform.position = position;

            ParticleSystem ps = obj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.gravityModifier = -0.15f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.22f, 0.20f, 0.20f, 0.9f), new Color(1f, 0.55f, 0.12f, 0.9f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.28f;

            ApplyDefaultParticleMaterial(ps);
            ps.Play();
            return ps;
        }

        private IEnumerator PlayPasserRaiseArmRoutine(Transform passer)
        {
            if (passer == null)
                yield break;

            Animator passerAnim = passer.GetComponentInChildren<Animator>(true);
            Transform armRoot = passerAnim != null ? passerAnim.transform : passer;
            Transform armBone = FindDeepChild(armRoot, passerArmBoneName);
            if (armBone == null)
                yield break;

            // 오른쪽 카메라는 -right 측면에서 보므로 Arm.L이 카메라에 가장 가까움
            if (passerAnim != null && savedPasserAnimator != passerAnim)
            {
                savedPasserAnimator = passerAnim;
                savedPasserAnimatorEnabled = passerAnim.enabled;
                ForceAnimatorToIdle(passerAnim);
                passerAnim.enabled = false;
            }

            savedPasserArmBone = armBone;
            savedPasserArmLocalRot = armBone.localRotation;

            Transform forearmBone = FindDeepChild(armRoot, passerForearmBoneName);
            savedPasserForearmBone = forearmBone;
            if (forearmBone != null)
                savedPasserForearmLocalRot = forearmBone.localRotation;

            // 캐릭터 로컬 기준 앞으로 올리고(95°), 후반부에는 전완을 몸 안쪽(위쪽/중앙 방향)으로 90° 꺾어 ㄷ자 형태를 만듦
            Quaternion startWorldRot = armBone.rotation;
            Vector3 raiseAxis = armRoot.right;
            Quaternion targetWorldRot = Quaternion.AngleAxis(-passerArmRaiseAngle, raiseAxis) * startWorldRot;

            Quaternion forearmRestLocalRot = forearmBone != null ? forearmBone.localRotation : Quaternion.identity;

            // 오른쪽 카메라는 -right 측면(0°)에서 시작해 손이 올라가는 흐름을 따라 원호를 그리며 몸 앞쪽(+forward, 90°)으로 이동
            Vector3 sideStartDir = -armRoot.right;
            sideStartDir.y = 0f;
            if (sideStartDir.sqrMagnitude < 0.001f) sideStartDir = Vector3.left;
            sideStartDir.Normalize();

            Vector3 frontEndDir = armRoot.forward;
            frontEndDir.y = 0f;
            if (frontEndDir.sqrMagnitude < 0.001f) frontEndDir = Vector3.forward;
            frontEndDir.Normalize();

            float pitchRad = splitSidePitchDegrees * Mathf.Deg2Rad;
            float orbitDist = Mathf.Max(0.9f, splitSideCameraDistance);
            Vector3 orbitCenter = passer.position + Vector3.up * splitSideFaceHeight;

            float dur = Mathf.Max(0.2f, passerArmRaiseDuration);
            float elapsed = 0f;
            while (elapsed < dur && armBone != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float eased = t * t * (3f - 2f * t);
                armBone.rotation = Quaternion.Slerp(startWorldRot, targetWorldRot, eased);

                if (forearmBone != null)
                {
                    float bendT = Mathf.Clamp01(Mathf.InverseLerp(0.35f, 1.0f, t));
                    float bendEased = bendT * bendT * (3f - 2f * bendT);
                    forearmBone.localRotation = forearmRestLocalRot;
                    Quaternion worldBend = Quaternion.AngleAxis(passerForearmBendAngle * bendEased, armRoot.up);
                    forearmBone.rotation = worldBend * forearmBone.rotation;
                }

                if (splitSecondaryCamera != null)
                {
                    // 애니메이션 1/3 지점부터 -right → +forward 원호 이동 시작
                    float orbitT = Mathf.Clamp01(Mathf.InverseLerp(1f / 3f, 1.0f, t));
                    float orbitEased = orbitT * orbitT * (3f - 2f * orbitT);
                    Vector3 horizDir = Vector3.Slerp(sideStartDir, frontEndDir, orbitEased).normalized;
                    Vector3 camDir = (horizDir * Mathf.Cos(pitchRad) + Vector3.up * Mathf.Sin(pitchRad)).normalized;
                    Vector3 camPos = orbitCenter + camDir * orbitDist;
                    Vector3 lookTarget = forearmBone != null
                        ? Vector3.Lerp(orbitCenter, forearmBone.position, 0.35f)
                        : orbitCenter;
                    splitSecondaryCamera.transform.SetPositionAndRotation(
                        camPos,
                        Quaternion.LookRotation((lookTarget - camPos).normalized, Vector3.up));
                }

                yield return null;
            }

            if (armBone != null)
                armBone.rotation = targetWorldRot;
            if (forearmBone != null)
            {
                forearmBone.localRotation = forearmRestLocalRot;
                forearmBone.rotation = Quaternion.AngleAxis(passerForearmBendAngle, armRoot.up) * forearmBone.rotation;
            }

            // 캡슐로 손가락(주먹 + 위로 올린 엄지) 생성해 Hand.L 끝에 부착
            Transform handBone = FindDeepChild(armRoot, passerHandBoneName) ?? forearmBone ?? armBone;
            passerFistObject = CreateThumbsUpFist(handBone, passer, armRoot);

            // 카메라가 정면으로 다 돈 뒤, 킬러 퀸 명장면 구도(얼굴 + 엄지 든 손)로 타이트 줌인
            if (splitSecondaryCamera != null)
            {
                Vector3 camStartPos = splitSecondaryCamera.transform.position;
                Quaternion camStartRot = splitSecondaryCamera.transform.rotation;
                float camStartOrtho = splitSecondaryCamera.orthographic ? splitSecondaryCamera.orthographicSize : killerQueenOrthoSize;

                Vector3 facePos = passer.position + Vector3.up * (splitSideFaceHeight + 0.02f);
                Vector3 kqForward = armRoot.forward;
                kqForward.y = 0f;
                if (kqForward.sqrMagnitude < 0.001f) kqForward = Vector3.forward;
                kqForward.Normalize();

                Vector3 kqRight = armRoot.right;
                kqRight.y = 0f;
                kqRight.Normalize();

                // 정면에서 살짝 왼팔(엄지) 쪽으로 치우쳐 한쪽 눈과 엄지가 대각선으로 겹쳐 보이게 배치
                Vector3 kqFocus = facePos - kqRight * 0.05f;
                Vector3 kqCamPos = facePos + kqForward * Mathf.Max(0.9f, killerQueenDistance) - kqRight * 0.16f + Vector3.up * 0.02f;
                Quaternion kqCamRot = Quaternion.LookRotation((kqFocus - kqCamPos).normalized, Vector3.up);
                float kqEndOrtho = Mathf.Max(0.28f, killerQueenOrthoSize);

                float zoomDur = Mathf.Max(0.1f, killerQueenZoomDuration);
                float zElapsed = 0f;
                while (zElapsed < zoomDur && splitSecondaryCamera != null)
                {
                    zElapsed += Time.deltaTime;
                    float zt = Mathf.Clamp01(zElapsed / zoomDur);
                    float zeased = zt * zt * (3f - 2f * zt);
                    splitSecondaryCamera.transform.SetPositionAndRotation(
                        Vector3.Lerp(camStartPos, kqCamPos, zeased),
                        Quaternion.Slerp(camStartRot, kqCamRot, zeased));
                    if (splitSecondaryCamera.orthographic)
                        splitSecondaryCamera.orthographicSize = Mathf.Lerp(camStartOrtho, kqEndOrtho, zeased);
                    yield return null;
                }

                if (splitSecondaryCamera != null)
                {
                    splitSecondaryCamera.transform.SetPositionAndRotation(kqCamPos, kqCamRot);
                    if (splitSecondaryCamera.orthographic)
                        splitSecondaryCamera.orthographicSize = kqEndOrtho;
                }

                // 땀방울 착지 직전에 손으로 미리 줌인 완료한 뒤 착지 순간까지 대기
                float preWait = Mathf.Max(0f, sweatSlideDuration + sweatFallDuration - passerArmRaiseDuration - killerQueenZoomDuration - passerHandZoomDuration - 0.15f);
                if (preWait > 0f)
                    yield return new WaitForSeconds(preWait);

                if (passerThumbTransform != null && splitSecondaryCamera != null)
                {
                    Vector3 handStartCamPos = splitSecondaryCamera.transform.position;
                    Quaternion handStartCamRot = splitSecondaryCamera.transform.rotation;
                    float handStartOrtho = splitSecondaryCamera.orthographic ? splitSecondaryCamera.orthographicSize : passerHandZoomOrthoSize;

                    Vector3 handFocus = handBone.position + Vector3.up * 0.05f;
                    Vector3 handCamPos = handFocus + kqForward * 1.0f - kqRight * 0.08f + Vector3.up * 0.03f;
                    Quaternion handCamRot = Quaternion.LookRotation((handFocus - handCamPos).normalized, Vector3.up);
                    float handEndOrtho = Mathf.Max(0.14f, passerHandZoomOrthoSize);

                    float hzDur = Mathf.Max(0.08f, passerHandZoomDuration);
                    float hzElapsed = 0f;
                    while (hzElapsed < hzDur && splitSecondaryCamera != null)
                    {
                        hzElapsed += Time.deltaTime;
                        float ht = Mathf.Clamp01(hzElapsed / hzDur);
                        float he = ht * ht * (3f - 2f * ht);
                        splitSecondaryCamera.transform.SetPositionAndRotation(
                            Vector3.Lerp(handStartCamPos, handCamPos, he),
                            Quaternion.Slerp(handStartCamRot, handCamRot, he));
                        if (splitSecondaryCamera.orthographic)
                            splitSecondaryCamera.orthographicSize = Mathf.Lerp(handStartOrtho, handEndOrtho, he);
                        yield return null;
                    }

                    // 땀방울이 바닥에 닿는 정확한 프레임까지 대기
                    while (!sweatHitFloor && splitSecondaryCamera != null)
                        yield return null;

                    // 사진(카메라 화면) 기준 무조건 왼쪽 아래로 접히도록 카메라 forward 축 기준 월드 회전
                    Quaternion thumbStartWorldRot = passerThumbTransform.rotation;
                    Vector3 screenLeftAxis = splitSecondaryCamera != null
                        ? splitSecondaryCamera.transform.forward
                        : -armRoot.forward;
                    // 엄지 아랫마디는 고정하고, 윗마디(ThumbPivot 관절)만 왼쪽으로 접히도록 회전
                    Vector3 thumbStartLocalPos = passerThumbTransform.localPosition;
                    Vector3 thumbEndLocalPos = new Vector3(0f, 0.073f, 0.018f);
                    float pressAngle = Mathf.Min(100f, Mathf.Abs(passerThumbPressAngle));
                    Quaternion thumbEndWorldRot = Quaternion.AngleAxis(pressAngle, screenLeftAxis) * thumbStartWorldRot;
                    float pressDur = Mathf.Max(0.05f, passerThumbPressDuration);
                    float pressElapsed = 0f;
                    while (pressElapsed < pressDur && passerThumbTransform != null)
                    {
                        pressElapsed += Time.deltaTime;
                        float pt = Mathf.Clamp01(pressElapsed / pressDur);
                        float pe = pt * pt;
                        passerThumbTransform.localPosition = Vector3.Lerp(thumbStartLocalPos, thumbEndLocalPos, pe);
                        passerThumbTransform.rotation = Quaternion.Slerp(thumbStartWorldRot, thumbEndWorldRot, pe);
                        yield return null;
                    }

                    if (passerThumbTransform != null)
                    {
                        passerThumbTransform.localPosition = thumbEndLocalPos;
                        passerThumbTransform.rotation = thumbEndWorldRot;
                    }
                }
            }

            splitTriggerFired = true;
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.SplitThumbTrigger);
        }

        private GameObject CreateThumbsUpFist(Transform handAnchor, Transform passer, Transform armRoot)
        {
            if (handAnchor == null)
                return null;

            GameObject fist = new GameObject("PasserThumbsUpFist");
            fist.transform.SetParent(handAnchor, false);
            fist.transform.localPosition = Vector3.zero;
            fist.transform.rotation = Quaternion.LookRotation(armRoot.forward, Vector3.up);

            // 전달자의 실제 커스터마이징 몸 색상/머티리얼 읽기
            Material bodyMat = null;
            Color bodyColor = Color.white;
            Renderer passerRenderer = passer.GetComponentInChildren<SkinnedMeshRenderer>(true) ?? passer.GetComponentInChildren<Renderer>(true);
            if (passerRenderer != null)
            {
                if (passerRenderer.sharedMaterials != null && passerRenderer.sharedMaterials.Length > 0)
                    bodyMat = passerRenderer.sharedMaterials[0];

                var readBlock = new MaterialPropertyBlock();
                passerRenderer.GetPropertyBlock(readBlock, 0);
                Color blockCol = readBlock.GetColor(BaseColorPropertyId);
                if (blockCol.a > 0f)
                {
                    bodyColor = blockCol;
                }
                else
                {
                    passerRenderer.GetPropertyBlock(readBlock);
                    Color sharedBlockCol = readBlock.GetColor(BaseColorPropertyId);
                    if (sharedBlockCol.a > 0f)
                        bodyColor = sharedBlockCol;
                    else if (bodyMat != null && bodyMat.HasProperty(BaseColorPropertyId))
                        bodyColor = bodyMat.GetColor(BaseColorPropertyId);
                    else if (bodyMat != null && bodyMat.HasProperty(ColorPropertyId))
                        bodyColor = bodyMat.GetColor(ColorPropertyId);
                }
            }

            // 2마디 엄지 구조: 아랫마디(고정) + 관절 구체(이음새 가림) + 윗마디(왼쪽으로 접힘)
            GameObject thumbBase = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            thumbBase.name = "Thumb_Base";
            thumbBase.transform.SetParent(fist.transform, false);
            thumbBase.transform.localPosition = new Vector3(0f, 0.054f, 0.018f);
            thumbBase.transform.localRotation = Quaternion.identity;
            thumbBase.transform.localScale = new Vector3(0.048f, 0.038f, 0.048f);
            Destroy(thumbBase.GetComponent<Collider>());
            Renderer baseRenderer = thumbBase.GetComponent<Renderer>();
            if (bodyMat != null)
                baseRenderer.sharedMaterial = bodyMat;
            ApplyColorToRenderer(baseRenderer, bodyColor);

            GameObject thumbPivot = new GameObject("ThumbPivot");
            thumbPivot.transform.SetParent(fist.transform, false);
            thumbPivot.transform.localPosition = new Vector3(0f, 0.076f, 0.018f);
            thumbPivot.transform.localRotation = Quaternion.identity;

            // 접힐 때도 관절 틈이 보이지 않도록 중심을 채우는 관절 구체
            GameObject thumbJoint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            thumbJoint.name = "Thumb_Joint";
            thumbJoint.transform.SetParent(thumbPivot.transform, false);
            thumbJoint.transform.localPosition = Vector3.zero;
            thumbJoint.transform.localRotation = Quaternion.identity;
            thumbJoint.transform.localScale = new Vector3(0.047f, 0.047f, 0.047f);
            Destroy(thumbJoint.GetComponent<Collider>());
            Renderer jointRenderer = thumbJoint.GetComponent<Renderer>();
            if (bodyMat != null)
                jointRenderer.sharedMaterial = bodyMat;
            ApplyColorToRenderer(jointRenderer, bodyColor);

            GameObject thumbTip = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            thumbTip.name = "Thumb_Tip";
            thumbTip.transform.SetParent(thumbPivot.transform, false);
            thumbTip.transform.localPosition = new Vector3(0f, 0.022f, 0f);
            thumbTip.transform.localRotation = Quaternion.identity;
            thumbTip.transform.localScale = new Vector3(0.046f, 0.036f, 0.046f);
            Destroy(thumbTip.GetComponent<Collider>());

            Renderer tipRenderer = thumbTip.GetComponent<Renderer>();
            if (bodyMat != null)
                tipRenderer.sharedMaterial = bodyMat;
            ApplyColorToRenderer(tipRenderer, bodyColor);
            passerThumbTransform = thumbPivot.transform;

            return fist;
        }

        private IEnumerator PlayVictimSweatDropRoutine()
        {
            Transform victim = modelRoot != null ? modelRoot : transform;
            Vector3 origin = victim.position;
            Vector3 sideDir = victim.right;
            sideDir.y = 0f;
            if (sideDir.sqrMagnitude < 0.001f) sideDir = Vector3.right;
            sideDir.Normalize();

            Vector3 fwdDir = victim.forward;
            fwdDir.y = 0f;
            if (fwdDir.sqrMagnitude < 0.001f) fwdDir = Vector3.forward;
            fwdDir.Normalize();

            // 피해자 머리 옆(관자놀이 부근, 왼쪽 카메라가 바라보는 측면)
            Vector3 sweatStartPos = origin + Vector3.up * (splitSideFaceHeight + 0.14f) + sideDir * 0.25f + fwdDir * 0.08f;
            Vector3 sweatChinPos = origin + Vector3.up * (splitSideFaceHeight - 0.16f) + sideDir * 0.27f + fwdDir * 0.08f;
            Vector3 sweatFloorPos = new Vector3(sweatChinPos.x, origin.y + 0.03f, sweatChinPos.z);

            GameObject sweatDrop = CreateSweatDropObject(sweatStartPos);

            // 왼쪽 카메라가 땀방울을 더 줌인해서 천천히 따라 내려가도록 초기값 캡처
            Vector3 camStartPos = desiredCameraPosition;
            Quaternion camStartRot = desiredCameraRotation;
            float camStartOrtho = desiredCameraOrthoSize;
            float pitchRad = splitSidePitchDegrees * Mathf.Deg2Rad;
            Vector3 camOffsetDir = (sideDir * Mathf.Cos(pitchRad) + Vector3.up * Mathf.Sin(pitchRad)).normalized;

            // 1) 얼굴 옆을 타고 천천히 흘러내리는 구간
            float slideDur = Mathf.Max(0.2f, sweatSlideDuration);
            float slideElapsed = 0f;
            while (slideElapsed < slideDur)
            {
                slideElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(slideElapsed / slideDur);
                float eased = t * t * (3f - 2f * t);

                Vector3 dropPos = Vector3.Lerp(sweatStartPos, sweatChinPos, eased);
                sweatDrop.transform.position = dropPos;

                // 땀방울이 중력 때문에 아래로 길어지는 느낌 (기본 크기 1/3)
                float stretchY = Mathf.Lerp(1.0f, 1.35f, eased);
                sweatDrop.transform.localScale = new Vector3(0.028f, 0.038f * stretchY, 0.028f);

                if (cameraOverrideActive)
                {
                    Vector3 targetCamPos = dropPos + camOffsetDir * Mathf.Max(0.9f, sweatZoomDistance);
                    Quaternion targetCamRot = Quaternion.LookRotation((dropPos - targetCamPos).normalized, Vector3.up);
                    desiredCameraPosition = Vector3.Lerp(camStartPos, targetCamPos, Mathf.Clamp01(t * 2.2f));
                    desiredCameraRotation = Quaternion.Slerp(camStartRot, targetCamRot, Mathf.Clamp01(t * 2.2f));
                    if (savedCameraOrthographic)
                        desiredCameraOrthoSize = Mathf.Lerp(camStartOrtho, Mathf.Max(0.25f, sweatZoomOrthoSize), Mathf.Clamp01(t * 2.2f));
                }

                yield return null;
            }

            // 2) 턱 아래에서 바닥으로 가속 낙하
            float fallDur = Mathf.Max(0.15f, sweatFallDuration);
            float fallElapsed = 0f;
            while (fallElapsed < fallDur)
            {
                fallElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(fallElapsed / fallDur);
                float fallT = t * t;

                Vector3 dropPos = Vector3.Lerp(sweatChinPos, sweatFloorPos, fallT);
                sweatDrop.transform.position = dropPos;
                sweatDrop.transform.localScale = new Vector3(0.027f, Mathf.Lerp(0.052f, 0.063f, t), 0.027f);

                if (cameraOverrideActive)
                {
                    Vector3 targetCamPos = dropPos + camOffsetDir * Mathf.Max(0.9f, sweatZoomDistance);
                    Quaternion targetCamRot = Quaternion.LookRotation((dropPos - targetCamPos).normalized, Vector3.up);
                    desiredCameraPosition = Vector3.Lerp(desiredCameraPosition, targetCamPos, 1f - Mathf.Exp(-10f * Time.deltaTime));
                    desiredCameraRotation = Quaternion.Slerp(desiredCameraRotation, targetCamRot, 1f - Mathf.Exp(-10f * Time.deltaTime));
                }

                yield return null;
            }

            // 바닥 착지 순간! 엄지 접기와 왼쪽 폭발을 동시에 트리거
            sweatDrop.transform.position = sweatFloorPos;
            sweatHitFloor = true;
            AudioCueTriggered?.Invoke(BombPassDeathAudioCue.SplitSweatSplash);
            SpawnBurstParticles(sweatFloorPos, sweatDropColor, Color.white, 7, 0.55f, 0.24f, minSize: 0.015f, maxSize: 0.038f);

            // 착지 후 소멸은 병렬로 진행해서 다음 라인의 폭발이 지연 없이 즉시 터지도록 처리
            StartCoroutine(FadeSweatSplashRoutine(sweatDrop));
        }

        private IEnumerator FadeSweatSplashRoutine(GameObject sweatDrop)
        {
            float splashElapsed = 0f;
            const float splashDur = 0.22f;
            while (splashElapsed < splashDur && sweatDrop != null)
            {
                splashElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(splashElapsed / splashDur);
                float spread = Mathf.Lerp(0.03f, 0.093f, t);
                sweatDrop.transform.localScale = new Vector3(spread, Mathf.Lerp(0.01f, 0.002f, t), spread);
                yield return null;
            }

            if (sweatDrop != null)
                Destroy(sweatDrop);
        }

        private GameObject CreateSweatDropObject(Vector3 position)
        {
            GameObject drop = new GameObject("VictimSweatDrop");
            drop.transform.SetParent(tempFxRoot.transform, true);
            drop.transform.position = position;
            drop.transform.localScale = new Vector3(0.028f, 0.038f, 0.028f);

            // 물방울 본체 (아래쪽 둥근 부분)
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            body.name = "DropBody";
            body.transform.SetParent(drop.transform, false);
            body.transform.localPosition = Vector3.zero;
            body.transform.localScale = Vector3.one;
            Destroy(body.GetComponent<Collider>());

            // 물방울 위쪽 꼬리 (뾰족한 느낌)
            GameObject tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            tip.name = "DropTip";
            tip.transform.SetParent(drop.transform, false);
            tip.transform.localPosition = new Vector3(0f, 0.48f, 0f);
            tip.transform.localScale = new Vector3(0.55f, 0.85f, 0.55f);
            Destroy(tip.GetComponent<Collider>());

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            Material mat = new Material(shader);
            if (mat.HasProperty(BaseColorPropertyId)) mat.SetColor(BaseColorPropertyId, sweatDropColor);
            if (mat.HasProperty(ColorPropertyId)) mat.SetColor(ColorPropertyId, sweatDropColor);

            body.GetComponent<Renderer>().material = mat;
            tip.GetComponent<Renderer>().material = mat;
            return drop;
        }

        private void ComputeSideProfileCamera(Transform target, float sideSign, out Vector3 camPos, out Quaternion camRot)
        {
            Transform faceRef = target;
            Animator targetAnim = target.GetComponentInChildren<Animator>(true);
            if (targetAnim != null)
                faceRef = targetAnim.transform;

            Vector3 facePos = target.position + Vector3.up * splitSideFaceHeight;
            Vector3 sideDir = faceRef.right * Mathf.Sign(sideSign);
            sideDir.y = 0f;
            if (sideDir.sqrMagnitude < 0.001f)
                sideDir = Vector3.right * Mathf.Sign(sideSign);
            sideDir.Normalize();

            float pitchRad = splitSidePitchDegrees * Mathf.Deg2Rad;
            Vector3 offsetDir = (sideDir * Mathf.Cos(pitchRad) + Vector3.up * Mathf.Sin(pitchRad)).normalized;
            camPos = facePos + offsetDir * Mathf.Max(0.9f, splitSideCameraDistance);
            camRot = Quaternion.LookRotation((facePos - camPos).normalized, Vector3.up);
        }

        private GameObject CreateSplitDividerCanvas()
        {
            GameObject canvasObj = new GameObject("SplitScreenDividerCanvas", typeof(RectTransform), typeof(Canvas));
            canvasObj.transform.SetParent(tempFxRoot.transform, false);
            Canvas canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;

            GameObject lineObj = new GameObject("DividerLine", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            lineObj.transform.SetParent(canvasObj.transform, false);
            RectTransform rt = lineObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(Mathf.Max(2f, splitDividerWidth), 0f);

            UnityEngine.UI.Image img = lineObj.GetComponent<UnityEngine.UI.Image>();
            img.color = splitDividerColor;
            img.raycastTarget = false;
            return canvasObj;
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

        private void SpawnBurstParticles(Vector3 position, Color colorA, Color colorB, int count, float speed, float lifetime, float minSize = 0.12f, float maxSize = 0.32f)
        {
            GameObject obj = new GameObject("BurstParticles");
            obj.transform.SetParent(tempFxRoot.transform, true);
            obj.transform.position = position;

            ParticleSystem ps = obj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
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

        private static void ForceAnimatorToIdle(Animator anim)
        {
            if (anim == null || anim.runtimeAnimatorController == null)
                return;

            anim.enabled = true;
            foreach (AnimatorControllerParameter param in anim.parameters)
            {
                if (param.type == AnimatorControllerParameterType.Bool && param.name == "Running")
                    anim.SetBool(param.nameHash, false);
                else if (param.type == AnimatorControllerParameterType.Trigger && param.name == "Slap")
                    anim.ResetTrigger(param.nameHash);
            }

            int idleHash = Animator.StringToHash("Idle");
            if (anim.HasState(0, idleHash))
                anim.Play(idleHash, 0, 0f);

            anim.Update(0f);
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
