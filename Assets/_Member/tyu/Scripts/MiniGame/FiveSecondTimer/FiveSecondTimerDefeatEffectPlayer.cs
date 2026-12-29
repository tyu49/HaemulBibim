using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    public enum FiveSecondTimerDefeatEffectType : byte
    {
        BlackHole = 1,
        RoadRoller = 2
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
        [SerializeField] private float roadRollerIdleDelay = 3.0f;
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

        private bool hasSavedCameraTransform;
        private Vector3 savedCameraPosition;
        private Quaternion savedCameraRotation;

        public bool IsPlaying => activeRoutine != null;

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

            CleanupTempFx();
            RestoreCameraImmediate();
            activeRoutine = null;
            onComplete?.Invoke();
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
        }

        private void CacheInitialState()
        {
            if (cachedState || modelRoot == null)
                return;

            cachedModelLocalPos = modelRoot.localPosition;
            cachedModelLocalRot = modelRoot.localRotation;
            cachedModelLocalScale = modelRoot.localScale;
            wasAnimatorEnabled = animator != null && animator.enabled;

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
