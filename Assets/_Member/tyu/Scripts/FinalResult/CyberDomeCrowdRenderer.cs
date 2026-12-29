using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HaemulBibim.Tyu.FinalResult
{
    [ExecuteAlways]
    public sealed class CyberDomeCrowdRenderer : MonoBehaviour
    {
        private const int MaxInstancesPerBatch = 1023;

        [Header("LOD 0: 근거리 경량 3D 플레이어")]
        [SerializeField] private Mesh crowdPlayerMesh;
        [SerializeField] private Mesh glowStickMesh;
        [SerializeField] private Material crowdBodyMaterial;
        [SerializeField] private Material crowdEyeMaterial;
        [SerializeField] private Material glowStickMaterial;
        [SerializeField] private bool renderGlowSticks = true;

        [Header("LOD 1: 원거리 초경량 3D 실루엣")]
        [SerializeField] private Mesh lod1SimplifiedMesh;

        [Header("거리 기반 LOD 전환 임계값 (미터)")]
        [SerializeField] private float lod1StartDistance = 16f;
        [SerializeField] private float maxRenderDistance = 90f;

        [Header("2/5 규모 돔 객석 배치 설정")]
        [SerializeField] private int layoutSeed = 20261229;
        [SerializeField] private Vector3 stageFocusPoint = new Vector3(0f, 1.8f, 9.6f);
        [SerializeField] private float playerScale = 1.0f;

        [Header("중앙 아레나 스탠딩 플로어")]
        [SerializeField] private float arenaSpacingX = 1.35f;
        [SerializeField] private float arenaSpacingZ = 1.45f;
        [SerializeField] private float arenaStartZ = 5.4f;

        [Header("외곽 1층·2층 원형 스탠드")]
        [SerializeField] private int lowerStandTiers = 5;
        [SerializeField] private float lowerStandStartRadius = 14.5f;
        [SerializeField] private float lowerStandRadiusStep = 1.32f;
        [SerializeField] private float lowerStandStartY = 0.75f;
        [SerializeField] private float lowerStandHeightStep = 0.62f;
        [SerializeField] private int upperStandTiers = 4;
        [SerializeField] private float upperStandStartRadius = 21.6f;
        [SerializeField] private float upperStandRadiusStep = 1.28f;
        [SerializeField] private float upperStandStartY = 4.6f;
        [SerializeField] private float upperStandHeightStep = 0.70f;
        [SerializeField] private float standMinAngleDeg = 52f;
        [SerializeField] private float standMaxAngleDeg = 308f;
        [SerializeField] private float standArcSpacing = 1.55f;

        [Header("랜덤 점프 설정")]
        [SerializeField] private float minJumpSpeed = 1.35f;
        [SerializeField] private float maxJumpSpeed = 2.65f;
        [SerializeField] private float minJumpHeight = 0.30f;
        [SerializeField] private float maxJumpHeight = 0.72f;
        [SerializeField, Range(0f, 0.85f)] private float restProbability = 0.32f;

        [Header("카메라 프러스텀 컬링 및 배치 디버그 수치")]
        [SerializeField] private float boundsPadding = 1.2f;
        [SerializeField] private int totalCrowdCount;
        [SerializeField] private int totalSectorCount;
        [SerializeField] private int lastVisibleSectorCount;
        [SerializeField] private int lastVisibleCrowdCount;
        [SerializeField] private int lastLod0Count;
        [SerializeField] private int lastLod1Count;
        [SerializeField] private int lastDrawCallCount;

        private sealed class CrowdSector
        {
            public Bounds LocalBounds;
            public Bounds WorldBounds;
            public Matrix4x4[] LocalBodyMatrices;
            public Matrix4x4[] LocalStickMatrices;
            public Matrix4x4[] WorldBodyMatrices;
            public Matrix4x4[] WorldStickMatrices;
            public Vector4[] BodyColors;
            public Vector4[] StickColors;
            public Vector4[] JumpParams;
            public int Count;
        }

        private static readonly int InstanceColorId = Shader.PropertyToID("_InstanceColor");
        private static readonly int JumpParamsId = Shader.PropertyToID("_JumpParams");
        private static readonly Vector4 DarkEyeColor = new Vector4(0.10f, 0.11f, 0.16f, 1f);

        private static readonly Color[] CrowdPalette =
        {
            new Color(0.95f, 0.32f, 0.38f, 1f),
            new Color(0.26f, 0.78f, 0.98f, 1f),
            new Color(0.32f, 0.92f, 0.56f, 1f),
            new Color(0.98f, 0.82f, 0.24f, 1f),
            new Color(0.84f, 0.44f, 0.98f, 1f),
            new Color(0.98f, 0.54f, 0.22f, 1f),
            new Color(0.96f, 0.45f, 0.76f, 1f),
            new Color(0.42f, 0.96f, 0.86f, 1f),
            new Color(0.94f, 0.95f, 0.98f, 1f),
            new Color(0.45f, 0.58f, 0.98f, 1f)
        };

        private static readonly Color[] GlowStickPalette =
        {
            new Color(0.35f, 3.0f, 0.95f, 1f),
            new Color(0.25f, 2.7f, 1.35f, 1f),
            new Color(0.30f, 2.5f, 3.1f, 1f),
            new Color(2.8f, 0.55f, 2.2f, 1f),
            new Color(2.9f, 2.5f, 0.45f, 1f)
        };

        private readonly List<CrowdSector> sectors = new List<CrowdSector>(48);
        private readonly Plane[] frustumPlanes = new Plane[6];
        private Matrix4x4 cachedLocalToWorld = Matrix4x4.zero;
        private Bounds combinedWorldBounds;
        private bool isBuilt;

        // 프레임당 GC 할당 0바이트를 위한 사전 할당 통합 배칭 버퍼 (최대 1023개/배치)
        private Matrix4x4[] lod0BatchMatrices;
        private Vector4[] lod0BatchColors;
        private Vector4[] lod0BatchEyes;
        private Vector4[] lod0BatchJumps;
        private Matrix4x4[] lod1BatchMatrices;
        private Vector4[] lod1BatchColors;
        private Vector4[] lod1BatchJumps;
        private Matrix4x4[] stickBatchMatrices;
        private Vector4[] stickBatchColors;
        private Vector4[] stickBatchJumps;

        private MaterialPropertyBlock lod0BodyBlock;
        private MaterialPropertyBlock lod0EyeBlock;
        private MaterialPropertyBlock lod1BodyBlock;
        private MaterialPropertyBlock stickBlock;

        public int TotalCrowdCount => totalCrowdCount;
        public int LastVisibleCrowdCount => lastVisibleCrowdCount;
        public int LastVisibleSectorCount => lastVisibleSectorCount;
        public int LastLod0Count => lastLod0Count;
        public int LastLod1Count => lastLod1Count;
        public int LastDrawCallCount => lastDrawCallCount;

        private void OnEnable()
        {
            EnsureBatchBuffers();
            RebuildCrowdSectors();
            RenderPipelineManager.beginCameraRendering -= HandleBeginCameraRendering;
            RenderPipelineManager.beginCameraRendering += HandleBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= HandleBeginCameraRendering;
        }

        private void OnValidate()
        {
            isBuilt = false;
            if (isActiveAndEnabled)
            {
                EnsureBatchBuffers();
                RebuildCrowdSectors();
            }
        }

        private void EnsureBatchBuffers()
        {
            if (lod0BatchMatrices == null)
            {
                lod0BatchMatrices = new Matrix4x4[MaxInstancesPerBatch];
                lod0BatchColors = new Vector4[MaxInstancesPerBatch];
                lod0BatchEyes = new Vector4[MaxInstancesPerBatch];
                lod0BatchJumps = new Vector4[MaxInstancesPerBatch];
                for (int i = 0; i < MaxInstancesPerBatch; i++)
                    lod0BatchEyes[i] = DarkEyeColor;

                lod1BatchMatrices = new Matrix4x4[MaxInstancesPerBatch];
                lod1BatchColors = new Vector4[MaxInstancesPerBatch];
                lod1BatchJumps = new Vector4[MaxInstancesPerBatch];

                stickBatchMatrices = new Matrix4x4[MaxInstancesPerBatch];
                stickBatchColors = new Vector4[MaxInstancesPerBatch];
                stickBatchJumps = new Vector4[MaxInstancesPerBatch];
            }

            if (lod0BodyBlock == null) lod0BodyBlock = new MaterialPropertyBlock();
            if (lod0EyeBlock == null) lod0EyeBlock = new MaterialPropertyBlock();
            if (lod1BodyBlock == null) lod1BodyBlock = new MaterialPropertyBlock();
            if (stickBlock == null) stickBlock = new MaterialPropertyBlock();
        }

        public void RebuildCrowdSectors()
        {
            sectors.Clear();
            totalCrowdCount = 0;

            var rng = new System.Random(layoutSeed);

            // 1) 중앙 아레나 스탠딩 플로어 전체 (3x3 소섹터 분할 -> 정밀 컬링)
            float[] xSplits = { -13.0f, -4.4f, 4.4f, 13.0f };
            float[] zSplits = { arenaStartZ - 0.6f, -1.2f, -7.2f, -13.0f };
            for (int rz = 0; rz < zSplits.Length - 1; rz++)
            {
                for (int cx = 0; cx < xSplits.Length - 1; cx++)
                {
                    BuildArenaBlock(rng, xSplits[cx], xSplits[cx + 1], zSplits[rz], zSplits[rz + 1]);
                }
            }

            // 2) 외곽 1층 원형 스탠드 (12섹터)
            BuildStandSectors(rng, lowerStandTiers, lowerStandStartRadius, lowerStandRadiusStep, lowerStandStartY, lowerStandHeightStep, angleSectors: 12);

            // 3) 외곽 2층 원형 스탠드 (14섹터)
            BuildStandSectors(rng, upperStandTiers, upperStandStartRadius, upperStandRadiusStep, upperStandStartY, upperStandHeightStep, angleSectors: 14);

            totalSectorCount = sectors.Count;
            isBuilt = true;
        }

        private void BuildArenaBlock(System.Random rng, float minX, float maxX, float maxZ, float minZ)
        {
            var raw = new List<(Vector3 pos, Quaternion rot, Color bodyCol, Color stickCol, Vector4 jump)>(128);
            float stepX = Mathf.Max(0.9f, arenaSpacingX);
            float stepZ = Mathf.Max(0.9f, arenaSpacingZ);

            for (float z = maxZ; z >= minZ; z -= stepZ)
            {
                for (float x = minX; x <= maxX; x += stepX)
                {
                    float jx = (float)(rng.NextDouble() * 0.6 - 0.3) * stepX;
                    float jz = (float)(rng.NextDouble() * 0.6 - 0.3) * stepZ;
                    Vector3 p = new Vector3(x + jx, 0f, z + jz);

                    if (p.z > 4.9f)
                        continue;

                    if (p.x * p.x + p.z * p.z > 13.0f * 13.0f)
                        continue;

                    AddCrowdEntry(rng, raw, p);
                }
            }

            CommitSector(raw);
        }

        private void BuildStandSectors(
            System.Random rng,
            int tierCount,
            float startRadius,
            float radiusStep,
            float startY,
            float heightStep,
            int angleSectors)
        {
            float totalAngle = standMaxAngleDeg - standMinAngleDeg;
            float sectorArc = totalAngle / Mathf.Max(1, angleSectors);

            for (int s = 0; s < angleSectors; s++)
            {
                float a0 = standMinAngleDeg + s * sectorArc;
                float a1 = a0 + sectorArc;
                var raw = new List<(Vector3 pos, Quaternion rot, Color bodyCol, Color stickCol, Vector4 jump)>(128);

                for (int t = 0; t < tierCount; t++)
                {
                    float r = startRadius + t * radiusStep;
                    float y = startY + t * heightStep;
                    float arcLen = r * (sectorArc * Mathf.Deg2Rad);
                    int count = Mathf.Max(1, Mathf.FloorToInt(arcLen / Mathf.Max(1.0f, standArcSpacing)));

                    for (int i = 0; i < count; i++)
                    {
                        float u = (i + 0.5f) / count;
                        float deg = Mathf.Lerp(a0 + 0.5f, a1 - 0.5f, u);
                        float jitterDeg = (float)(rng.NextDouble() * 0.8 - 0.4);
                        float rad = (deg + jitterDeg) * Mathf.Deg2Rad;

                        Vector3 p = new Vector3(Mathf.Sin(rad) * r, y, Mathf.Cos(rad) * r);
                        AddCrowdEntry(rng, raw, p);
                    }
                }

                CommitSector(raw);
            }
        }

        private void AddCrowdEntry(
            System.Random rng,
            List<(Vector3 pos, Quaternion rot, Color bodyCol, Color stickCol, Vector4 jump)> list,
            Vector3 localPos)
        {
            Vector3 toStage = stageFocusPoint - localPos;
            toStage.y = 0f;
            if (toStage.sqrMagnitude < 0.001f)
                toStage = Vector3.forward;

            float yawJitter = (float)(rng.NextDouble() * 24.0 - 12.0);
            Quaternion rot = Quaternion.LookRotation(toStage.normalized, Vector3.up) * Quaternion.Euler(0f, yawJitter, 0f);

            Color baseCol = CrowdPalette[rng.Next(CrowdPalette.Length)];
            float shadeMul = (float)(0.84 + rng.NextDouble() * 0.28);
            Color bodyCol = new Color(
                Mathf.Clamp01(baseCol.r * shadeMul),
                Mathf.Clamp01(baseCol.g * shadeMul),
                Mathf.Clamp01(baseCol.b * shadeMul),
                1f);

            int stickIdx = rng.NextDouble() < 0.72 ? rng.Next(0, 2) : rng.Next(GlowStickPalette.Length);
            Color stickCol = GlowStickPalette[stickIdx];

            float phase = (float)(rng.NextDouble() * 100.0);
            float speed = Mathf.Lerp(minJumpSpeed, maxJumpSpeed, (float)rng.NextDouble());
            float height = Mathf.Lerp(minJumpHeight, maxJumpHeight, (float)rng.NextDouble());
            Vector4 jump = new Vector4(phase, speed, height, restProbability);

            list.Add((localPos, rot, bodyCol, stickCol, jump));
        }

        private void CommitSector(List<(Vector3 pos, Quaternion rot, Color bodyCol, Color stickCol, Vector4 jump)> raw)
        {
            if (raw.Count == 0)
                return;

            int count = raw.Count;
            var bodyMatrices = new Matrix4x4[count];
            var stickMatrices = new Matrix4x4[count];
            var bodyColors = new Vector4[count];
            var stickColors = new Vector4[count];
            var jumpParams = new Vector4[count];

            Vector3 minB = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 maxB = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            Vector3 scaleVec = Vector3.one * Mathf.Max(0.2f, playerScale);
            Vector3 stickScale = new Vector3(0.06f, 0.22f, 0.06f) * Mathf.Max(0.2f, playerScale);

            for (int i = 0; i < count; i++)
            {
                var item = raw[i];
                bodyMatrices[i] = Matrix4x4.TRS(item.pos, item.rot, scaleVec);

                Vector3 stickPos = item.pos + item.rot * (new Vector3(0.27f, 1.02f, 0.15f) * playerScale);
                Quaternion stickRot = item.rot * Quaternion.Euler(14f, 0f, -12f);
                stickMatrices[i] = Matrix4x4.TRS(stickPos, stickRot, stickScale);

                bodyColors[i] = item.bodyCol;
                stickColors[i] = item.stickCol;
                jumpParams[i] = item.jump;

                minB = Vector3.Min(minB, item.pos);
                maxB = Vector3.Max(maxB, item.pos + Vector3.up * (1.5f * playerScale + maxJumpHeight));
            }

            Vector3 center = (minB + maxB) * 0.5f;
            Vector3 size = (maxB - minB) + Vector3.one * (boundsPadding * 2f);

            sectors.Add(new CrowdSector
            {
                LocalBounds = new Bounds(center, size),
                WorldBounds = new Bounds(center, size),
                LocalBodyMatrices = bodyMatrices,
                LocalStickMatrices = stickMatrices,
                WorldBodyMatrices = new Matrix4x4[count],
                WorldStickMatrices = new Matrix4x4[count],
                BodyColors = bodyColors,
                StickColors = stickColors,
                JumpParams = jumpParams,
                Count = count
            });

            totalCrowdCount += count;
            cachedLocalToWorld = Matrix4x4.zero;
        }

        private void SyncWorldTransformsIfNeeded(Matrix4x4 localToWorld)
        {
            if (cachedLocalToWorld == localToWorld)
                return;

            cachedLocalToWorld = localToWorld;
            bool isIdentity = localToWorld.isIdentity;
            bool hasBounds = false;

            for (int i = 0; i < sectors.Count; i++)
            {
                CrowdSector s = sectors[i];
                s.WorldBounds = TransformBounds(s.LocalBounds, localToWorld);
                if (!hasBounds)
                {
                    combinedWorldBounds = s.WorldBounds;
                    hasBounds = true;
                }
                else
                {
                    combinedWorldBounds.Encapsulate(s.WorldBounds);
                }

                if (isIdentity)
                {
                    Array.Copy(s.LocalBodyMatrices, s.WorldBodyMatrices, s.Count);
                    Array.Copy(s.LocalStickMatrices, s.WorldStickMatrices, s.Count);
                }
                else
                {
                    for (int k = 0; k < s.Count; k++)
                    {
                        s.WorldBodyMatrices[k] = localToWorld * s.LocalBodyMatrices[k];
                        s.WorldStickMatrices[k] = localToWorld * s.LocalStickMatrices[k];
                    }
                }
            }
        }

        private void HandleBeginCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (cam == null || crowdBodyMaterial == null)
                return;

            if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView)
                return;

            EnsureBatchBuffers();
            if (!isBuilt)
                RebuildCrowdSectors();

            SyncWorldTransformsIfNeeded(transform.localToWorldMatrix);
            GeometryUtility.CalculateFrustumPlanes(cam, frustumPlanes);

            Vector3 camPos = cam.transform.position;
            int visibleSectors = 0;
            int visiblePeople = 0;
            int lod0Count = 0;
            int lod1Count = 0;
            int stickCount = 0;
            int drawCalls = 0;

            bool hasLod0 = crowdPlayerMesh != null;
            bool hasEyeSubmesh = hasLod0 && crowdPlayerMesh.subMeshCount > 1 && crowdEyeMaterial != null;
            bool hasLod1 = lod1SimplifiedMesh != null;
            bool drawSticks = renderGlowSticks && glowStickMesh != null && glowStickMaterial != null;

            for (int i = 0; i < sectors.Count; i++)
            {
                CrowdSector sector = sectors[i];

                // 카메라 절두체 밖 섹터는 즉시 스킵
                if (!GeometryUtility.TestPlanesAABB(frustumPlanes, sector.WorldBounds))
                    continue;

                float dist = Vector3.Distance(camPos, sector.WorldBounds.center);
                if (maxRenderDistance > 0f && dist > maxRenderDistance)
                    continue;

                visibleSectors++;
                visiblePeople += sector.Count;

                bool useLod1 = hasLod1 && dist >= lod1StartDistance;
                int n = sector.Count;

                if (useLod1)
                {
                    if (lod1Count + n > MaxInstancesPerBatch)
                    {
                        FlushLod1Batch(cam, lod1Count, ref drawCalls);
                        lod1Count = 0;
                    }
                    Array.Copy(sector.WorldBodyMatrices, 0, lod1BatchMatrices, lod1Count, n);
                    Array.Copy(sector.BodyColors, 0, lod1BatchColors, lod1Count, n);
                    Array.Copy(sector.JumpParams, 0, lod1BatchJumps, lod1Count, n);
                    lod1Count += n;
                }
                else if (hasLod0)
                {
                    if (lod0Count + n > MaxInstancesPerBatch)
                    {
                        FlushLod0Batch(cam, lod0Count, hasEyeSubmesh, ref drawCalls);
                        lod0Count = 0;
                    }
                    Array.Copy(sector.WorldBodyMatrices, 0, lod0BatchMatrices, lod0Count, n);
                    Array.Copy(sector.BodyColors, 0, lod0BatchColors, lod0Count, n);
                    Array.Copy(sector.JumpParams, 0, lod0BatchJumps, lod0Count, n);
                    lod0Count += n;
                }

                if (drawSticks)
                {
                    if (stickCount + n > MaxInstancesPerBatch)
                    {
                        FlushStickBatch(cam, stickCount, ref drawCalls);
                        stickCount = 0;
                    }
                    Array.Copy(sector.WorldStickMatrices, 0, stickBatchMatrices, stickCount, n);
                    Array.Copy(sector.StickColors, 0, stickBatchColors, stickCount, n);
                    Array.Copy(sector.JumpParams, 0, stickBatchJumps, stickCount, n);
                    stickCount += n;
                }
            }

            // 시야에 들어온 관중들을 최소 드로우콜(통합 3~4회)로 일괄 제출
            if (lod0Count > 0)
                FlushLod0Batch(cam, lod0Count, hasEyeSubmesh, ref drawCalls);
            if (lod1Count > 0)
                FlushLod1Batch(cam, lod1Count, ref drawCalls);
            if (stickCount > 0)
                FlushStickBatch(cam, stickCount, ref drawCalls);

            if (cam.cameraType == CameraType.Game || (cam.cameraType == CameraType.SceneView && !Application.isPlaying))
            {
                lastVisibleSectorCount = visibleSectors;
                lastVisibleCrowdCount = visiblePeople;
                lastLod0Count = lod0Count;
                lastLod1Count = lod1Count;
                lastDrawCallCount = drawCalls;
            }
        }

        private void FlushLod0Batch(Camera cam, int count, bool drawEyes, ref int drawCalls)
        {
            lod0BodyBlock.SetVectorArray(InstanceColorId, lod0BatchColors);
            lod0BodyBlock.SetVectorArray(JumpParamsId, lod0BatchJumps);

            var bodyParams = new RenderParams(crowdBodyMaterial)
            {
                matProps = lod0BodyBlock,
                worldBounds = combinedWorldBounds,
                camera = cam,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                layer = gameObject.layer
            };
            Graphics.RenderMeshInstanced(bodyParams, crowdPlayerMesh, 0, lod0BatchMatrices, count);
            drawCalls++;

            if (drawEyes)
            {
                lod0EyeBlock.SetVectorArray(InstanceColorId, lod0BatchEyes);
                lod0EyeBlock.SetVectorArray(JumpParamsId, lod0BatchJumps);
                var eyeParams = new RenderParams(crowdEyeMaterial)
                {
                    matProps = lod0EyeBlock,
                    worldBounds = combinedWorldBounds,
                    camera = cam,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                    layer = gameObject.layer
                };
                Graphics.RenderMeshInstanced(eyeParams, crowdPlayerMesh, 1, lod0BatchMatrices, count);
                drawCalls++;
            }
        }

        private void FlushLod1Batch(Camera cam, int count, ref int drawCalls)
        {
            lod1BodyBlock.SetVectorArray(InstanceColorId, lod1BatchColors);
            lod1BodyBlock.SetVectorArray(JumpParamsId, lod1BatchJumps);

            var lod1Params = new RenderParams(crowdBodyMaterial)
            {
                matProps = lod1BodyBlock,
                worldBounds = combinedWorldBounds,
                camera = cam,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                layer = gameObject.layer
            };
            Graphics.RenderMeshInstanced(lod1Params, lod1SimplifiedMesh, 0, lod1BatchMatrices, count);
            drawCalls++;
        }

        private void FlushStickBatch(Camera cam, int count, ref int drawCalls)
        {
            stickBlock.SetVectorArray(InstanceColorId, stickBatchColors);
            stickBlock.SetVectorArray(JumpParamsId, stickBatchJumps);

            var stickParams = new RenderParams(glowStickMaterial)
            {
                matProps = stickBlock,
                worldBounds = combinedWorldBounds,
                camera = cam,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                layer = gameObject.layer
            };
            Graphics.RenderMeshInstanced(stickParams, glowStickMesh, 0, stickBatchMatrices, count);
            drawCalls++;
        }

        private static Bounds TransformBounds(Bounds localBounds, Matrix4x4 matrix)
        {
            if (matrix.isIdentity)
                return localBounds;

            Vector3 center = matrix.MultiplyPoint3x4(localBounds.center);
            Vector3 extents = localBounds.extents;
            Vector3 axisX = matrix.GetColumn(0) * extents.x;
            Vector3 axisY = matrix.GetColumn(1) * extents.y;
            Vector3 axisZ = matrix.GetColumn(2) * extents.z;

            Vector3 worldExtents = new Vector3(
                Mathf.Abs(axisX.x) + Mathf.Abs(axisY.x) + Mathf.Abs(axisZ.x),
                Mathf.Abs(axisX.y) + Mathf.Abs(axisY.y) + Mathf.Abs(axisZ.y),
                Mathf.Abs(axisX.z) + Mathf.Abs(axisY.z) + Mathf.Abs(axisZ.z));

            return new Bounds(center, worldExtents * 2f);
        }
    }
}
