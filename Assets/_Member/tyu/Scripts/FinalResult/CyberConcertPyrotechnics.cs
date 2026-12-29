using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.Tyu.FinalResult
{
    public sealed class CyberConcertPyrotechnics : MonoBehaviour
    {
        [Header("원형 배치 설정 (무대 뒤쪽 5개)")]
        [SerializeField, Range(3, 9)] private int pyroCount = 5;
        [SerializeField] private Vector3 arcCenter = new Vector3(0f, 2.34f, 11.7f);
        [SerializeField] private float arcRadiusX = 5.6f;
        [SerializeField] private float arcRadiusZ = 1.65f;
        [SerializeField] private float burstHeightMin = 3.8f;
        [SerializeField] private float burstHeightMax = 5.2f;

        [Header("발사 및 앙코르 타이밍")]
        [SerializeField] private float staggerInterval = 0.085f;
        [SerializeField] private float fountainDuration = 3.6f;
        [SerializeField] private bool enableEncoreFountain = true;
        [SerializeField] private float encoreInterval = 6.5f;

        private readonly List<ParticleSystem> fountainSystems = new List<ParticleSystem>(9);
        private readonly List<ParticleSystem> airBurstSystems = new List<ParticleSystem>(9);
        private readonly List<ParticleSystem> flashSystems = new List<ParticleSystem>(9);
        private readonly List<GameObject> spawnedNozzles = new List<GameObject>(9);

        private Material additiveParticleMat;
        private Material nozzleMetalMat;
        private Material nozzleRimMat;
        private Texture2D softGlowTexture;
        private Coroutine activeSequence;
        private bool nozzlesBuilt;

        public event Action<int> PyroBurstTriggered;
        public event Action PyroFountainStarted;

        private void Awake()
        {
            EnsureNozzlesBuilt();
        }

        private void OnDestroy()
        {
            if (additiveParticleMat != null) Destroy(additiveParticleMat);
            if (nozzleMetalMat != null) Destroy(nozzleMetalMat);
            if (nozzleRimMat != null) Destroy(nozzleRimMat);
            if (softGlowTexture != null) Destroy(softGlowTexture);
        }

        public void TriggerFinalePyro()
        {
            EnsureNozzlesBuilt();
            if (activeSequence != null)
                StopCoroutine(activeSequence);

            activeSequence = StartCoroutine(PlayPyroSequenceRoutine());
        }

        public void StopAndClear()
        {
            if (activeSequence != null)
            {
                StopCoroutine(activeSequence);
                activeSequence = null;
            }

            StopAllParticleList(fountainSystems);
            StopAllParticleList(airBurstSystems);
            StopAllParticleList(flashSystems);
        }

        private static void StopAllParticleList(List<ParticleSystem> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null)
                    list[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private IEnumerator PlayPyroSequenceRoutine()
        {
            // 1) 무대 뒤 5개 불꽃 분수 동시 점화
            for (int i = 0; i < fountainSystems.Count; i++)
            {
                if (fountainSystems[i] != null)
                    fountainSystems[i].Play();
            }
            PyroFountainStarted?.Invoke();

            // 2) 좌→우 아치 원형 고도를 따라 펑-펑-펑-펑-펑! 순차 공중 에어버스트
            // 폭발음은 최초 발사 시 1회만 울려 소리가 5중첩 반복되지 않도록 함
            float stepWait = Mathf.Max(0.02f, staggerInterval);
            for (int i = 0; i < airBurstSystems.Count; i++)
            {
                if (airBurstSystems[i] != null)
                    airBurstSystems[i].Play();
                if (flashSystems[i] != null)
                    flashSystems[i].Play();

                if (i == 0)
                    PyroBurstTriggered?.Invoke(i);

                if (i < airBurstSystems.Count - 1)
                    yield return new WaitForSeconds(stepWait);
            }

            // 3) 피날레 춤 선택 중 주기적 앙코르 불꽃 분수 (비주얼만 반복, 사운드 재발행 없음)
            if (enableEncoreFountain)
            {
                float wait = Mathf.Max(fountainDuration + 0.5f, encoreInterval);
                while (true)
                {
                    yield return new WaitForSeconds(wait);
                    for (int i = 0; i < fountainSystems.Count; i++)
                    {
                        if (fountainSystems[i] != null)
                            fountainSystems[i].Play();
                    }
                }
            }

            activeSequence = null;
        }

        private void EnsureNozzlesBuilt()
        {
            if (nozzlesBuilt)
                return;

            EnsureResources();

            int count = Mathf.Clamp(pyroCount, 3, 9);
            for (int i = 0; i < count; i++)
            {
                float u = count == 1 ? 0.5f : (float)i / (count - 1);
                // -68도 ~ +68도 부채꼴 원호로 승리자 뒤편을 감싸는 배치
                float angleDeg = Mathf.Lerp(-68f, 68f, u);
                float angleRad = angleDeg * Mathf.Deg2Rad;

                Vector3 nozzlePos = new Vector3(
                    arcCenter.x + Mathf.Sin(angleRad) * arcRadiusX,
                    arcCenter.y,
                    arcCenter.z + Mathf.Cos(angleRad) * arcRadiusZ);

                var nozzleRoot = new GameObject($"PyroNozzle_{i + 1}");
                nozzleRoot.transform.SetParent(transform, false);
                nozzleRoot.transform.position = nozzlePos;
                spawnedNozzles.Add(nozzleRoot);

                BuildNozzleVisual(nozzleRoot.transform);

                // 바깥쪽 노즐은 살짝 외곽으로 기울여 부채꼴 화려함 강조
                float tiltZ = -Mathf.Sin(angleRad) * 10f;
                var fountainPs = CreateFountainSystem(nozzleRoot.transform, tiltZ);
                fountainSystems.Add(fountainPs);

                // 공중 펑! 에어버스트는 중앙이 가장 높고 양옆이 낮아지는 원형 아치 곡선
                float archHeight = Mathf.Lerp(burstHeightMin, burstHeightMax, Mathf.Cos(angleRad));
                Vector3 burstLocalPos = new Vector3(0f, archHeight, 0.25f);

                GetNeonPairForIndex(i, out Color colA, out Color colB);
                var burstPs = CreateAirBurstSystem(nozzleRoot.transform, burstLocalPos, colA, colB);
                var flashPs = CreateFlashCoreSystem(nozzleRoot.transform, burstLocalPos, colA);
                airBurstSystems.Add(burstPs);
                flashSystems.Add(flashPs);
            }

            nozzlesBuilt = true;
        }

        private void BuildNozzleVisual(Transform parent)
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "NozzleHousing";
            body.transform.SetParent(parent, false);
            body.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            body.transform.localScale = new Vector3(0.28f, 0.14f, 0.28f);
            DestroyImmediate(body.GetComponent<Collider>());
            var bodyRend = body.GetComponent<Renderer>();
            bodyRend.sharedMaterial = nozzleMetalMat;
            bodyRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "NozzleNeonRim";
            rim.transform.SetParent(parent, false);
            rim.transform.localPosition = new Vector3(0f, 0.285f, 0f);
            rim.transform.localScale = new Vector3(0.30f, 0.025f, 0.30f);
            DestroyImmediate(rim.GetComponent<Collider>());
            var rimRend = rim.GetComponent<Renderer>();
            rimRend.sharedMaterial = nozzleRimMat;
            rimRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private ParticleSystem CreateFountainSystem(Transform parent, float tiltZ)
        {
            var go = new GameObject("SparkFountain");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.32f, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, tiltZ);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = Mathf.Max(0.8f, fountainDuration);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(7.2f, 11.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
            main.gravityModifier = 0.85f;
            main.maxParticles = 120;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 72f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 11f;
            shape.radius = 0.12f;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.0f, 0.98f, 0.80f), 0.0f),
                    new GradientColorKey(new Color(1.0f, 0.55f, 0.10f), 0.45f),
                    new GradientColorKey(new Color(1.0f, 0.18f, 0.02f), 0.85f)
                },
                new[]
                {
                    new GradientAlphaKey(1.0f, 0.0f),
                    new GradientAlphaKey(0.95f, 0.55f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var trails = ps.trails;
            trails.enabled = true;
            trails.ratio = 0.45f;
            trails.lifetime = new ParticleSystem.MinMaxCurve(0.14f);
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(0.45f);

            ApplyAdditiveMaterial(ps);
            return ps;
        }

        private ParticleSystem CreateAirBurstSystem(Transform parent, Vector3 localPos, Color colA, Color colB)
        {
            var go = new GameObject("AirBurst");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1.15f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.4f, 6.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
            main.gravityModifier = 0.45f;
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 52) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.18f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.05f));

            var trails = ps.trails;
            trails.enabled = true;
            trails.ratio = 0.6f;
            trails.lifetime = new ParticleSystem.MinMaxCurve(0.22f);
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(0.35f);

            ApplyAdditiveMaterial(ps);
            return ps;
        }

        private ParticleSystem CreateFlashCoreSystem(Transform parent, Vector3 localPos, Color col)
        {
            var go = new GameObject("AirBurstFlash");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.25f;
            main.startLifetime = 0.18f;
            main.startSpeed = 0f;
            main.startSize = 2.4f;
            main.startColor = new Color(
                Mathf.Lerp(col.r, 1f, 0.65f),
                Mathf.Lerp(col.g, 1f, 0.65f),
                Mathf.Lerp(col.b, 1f, 0.65f),
                0.95f);

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            ApplyAdditiveMaterial(ps);
            return ps;
        }

        private static void GetNeonPairForIndex(int index, out Color colA, out Color colB)
        {
            switch (index % 3)
            {
                case 0:
                    colA = new Color(1.0f, 0.88f, 0.30f, 1f);
                    colB = new Color(1.0f, 1.0f, 0.92f, 1f);
                    break;
                case 1:
                    colA = new Color(0.22f, 0.95f, 1.0f, 1f);
                    colB = new Color(1.0f, 1.0f, 1.0f, 1f);
                    break;
                default:
                    colA = new Color(1.0f, 0.32f, 0.82f, 1f);
                    colB = new Color(1.0f, 0.86f, 0.35f, 1f);
                    break;
            }
        }

        private void ApplyAdditiveMaterial(ParticleSystem ps)
        {
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            if (pr == null || additiveParticleMat == null)
                return;

            pr.sharedMaterial = additiveParticleMat;
            pr.trailMaterial = additiveParticleMat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        private void EnsureResources()
        {
            if (softGlowTexture == null)
            {
                const int size = 64;
                softGlowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                softGlowTexture.wrapMode = TextureWrapMode.Clamp;
                var pixels = new Color[size * size];
                float half = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - half) / half;
                        float dy = (y - half) / half;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - r);
                        a = a * a * (1.25f - 0.25f * a);
                        pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                    }
                }
                softGlowTexture.SetPixels(pixels);
                softGlowTexture.Apply();
            }

            if (additiveParticleMat == null)
            {
                Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                                 ?? Shader.Find("Particles/Standard Unlit")
                                 ?? Shader.Find("Sprites/Default");
                additiveParticleMat = new Material(pShader);
                if (additiveParticleMat.HasProperty("_BaseMap"))
                    additiveParticleMat.SetTexture("_BaseMap", softGlowTexture);
                if (additiveParticleMat.HasProperty("_MainTex"))
                    additiveParticleMat.SetTexture("_MainTex", softGlowTexture);
                if (additiveParticleMat.HasProperty("_Surface"))
                    additiveParticleMat.SetFloat("_Surface", 1f);
                if (additiveParticleMat.HasProperty("_Blend"))
                    additiveParticleMat.SetFloat("_Blend", 2f);
                additiveParticleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                additiveParticleMat.EnableKeyword("_BLENDMODE_ADD");
                additiveParticleMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                additiveParticleMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                additiveParticleMat.SetInt("_ZWrite", 0);
                additiveParticleMat.renderQueue = 3000;
            }

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (nozzleMetalMat == null)
            {
                nozzleMetalMat = new Material(lit);
                nozzleMetalMat.SetColor("_BaseColor", new Color(0.14f, 0.16f, 0.22f, 1f));
                nozzleMetalMat.SetFloat("_Metallic", 0.8f);
                nozzleMetalMat.SetFloat("_Smoothness", 0.6f);
            }

            if (nozzleRimMat == null)
            {
                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                nozzleRimMat = new Material(unlit);
                nozzleRimMat.SetColor("_BaseColor", new Color(1.9f, 1.45f, 0.35f, 1f));
            }
        }
    }
}
