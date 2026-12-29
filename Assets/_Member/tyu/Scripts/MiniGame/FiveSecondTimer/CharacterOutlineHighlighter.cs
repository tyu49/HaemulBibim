using System.Collections.Generic;
using HaemulBibim.Board;
using UnityEngine;
using UnityEngine.Rendering;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    public sealed class CharacterOutlineHighlighter : MonoBehaviour
    {
        [SerializeField] private BoardPlayerMotion targetAvatar;
        [SerializeField] private Material outlineMaterial;
        [SerializeField] private int bodySubMeshIndex = 0;

        private static readonly Dictionary<Mesh, Mesh> SmoothOutlineMeshCache = new Dictionary<Mesh, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            SmoothOutlineMeshCache.Clear();
        }

        private SkinnedMeshRenderer bodyOutlineRenderer;
        private SkinnedMeshRenderer outfitOutlineRenderer;
        private SkinnedMeshRenderer trackedOutfitSource;
        private bool isVisible;

        private void Awake()
        {
            if (targetAvatar == null)
                targetAvatar = GetComponentInChildren<BoardPlayerMotion>(true);
        }

        private void LateUpdate()
        {
            if (!isVisible)
                return;

            SyncOutfitOutlineIfNeeded();
        }

        public void SetOutlineVisible(bool visible)
        {
            isVisible = visible;

            if (visible)
            {
                EnsureBodyOutlineRenderer();
                SyncOutfitOutlineIfNeeded();
            }

            if (bodyOutlineRenderer != null)
                bodyOutlineRenderer.enabled = visible;

            if (outfitOutlineRenderer != null)
                outfitOutlineRenderer.enabled = visible && trackedOutfitSource != null && trackedOutfitSource.gameObject.activeInHierarchy;
        }

        public void RefreshOutfit()
        {
            if (!isVisible)
                return;

            SyncOutfitOutlineIfNeeded();
        }

        private void EnsureBodyOutlineRenderer()
        {
            if (bodyOutlineRenderer != null || outlineMaterial == null || targetAvatar == null)
                return;

            SkinnedMeshRenderer sourceBody = FindBodyRenderer(targetAvatar);
            if (sourceBody == null || sourceBody.sharedMesh == null)
                return;

            Mesh outlineMesh = GetOrBuildSmoothOutlineMesh(sourceBody.sharedMesh, bodySubMeshIndex);
            bodyOutlineRenderer = CreateOutlineOverlay(sourceBody, outlineMesh, "BodyOutlineOverlay");
        }

        private void SyncOutfitOutlineIfNeeded()
        {
            if (outlineMaterial == null || targetAvatar == null)
                return;

            PlayerLookView lookView = targetAvatar.GetComponent<PlayerLookView>();
            SkinnedMeshRenderer currentOutfit = lookView != null ? lookView.Outfit : null;

            if (currentOutfit == trackedOutfitSource)
            {
                if (outfitOutlineRenderer != null)
                    outfitOutlineRenderer.enabled = isVisible && currentOutfit != null && currentOutfit.gameObject.activeInHierarchy;
                return;
            }

            if (outfitOutlineRenderer != null)
            {
                Destroy(outfitOutlineRenderer.gameObject);
                outfitOutlineRenderer = null;
            }

            trackedOutfitSource = currentOutfit;
            if (currentOutfit == null || currentOutfit.sharedMesh == null)
                return;

            Mesh outfitOutlineMesh = GetOrBuildSmoothOutlineMesh(currentOutfit.sharedMesh, -1);
            outfitOutlineRenderer = CreateOutlineOverlay(currentOutfit, outfitOutlineMesh, "OutfitOutlineOverlay");
            outfitOutlineRenderer.enabled = isVisible;
        }

        private SkinnedMeshRenderer CreateOutlineOverlay(SkinnedMeshRenderer source, Mesh outlineMesh, string objectName)
        {
            var overlayGo = new GameObject(objectName)
            {
                layer = source.gameObject.layer
            };
            overlayGo.transform.SetParent(source.transform.parent, false);
            overlayGo.transform.SetLocalPositionAndRotation(source.transform.localPosition, source.transform.localRotation);
            overlayGo.transform.localScale = source.transform.localScale;

            SkinnedMeshRenderer overlay = overlayGo.AddComponent<SkinnedMeshRenderer>();
            overlay.sharedMesh = outlineMesh;
            overlay.bones = source.bones;
            overlay.rootBone = source.rootBone;
            overlay.localBounds = source.localBounds;
            overlay.updateWhenOffscreen = source.updateWhenOffscreen;
            overlay.shadowCastingMode = ShadowCastingMode.Off;
            overlay.receiveShadows = false;

            int matCount = Mathf.Max(1, outlineMesh.subMeshCount);
            var mats = new Material[matCount];
            for (int i = 0; i < matCount; i++)
                mats[i] = outlineMaterial;
            overlay.sharedMaterials = mats;

            return overlay;
        }

        private static SkinnedMeshRenderer FindBodyRenderer(BoardPlayerMotion avatar)
        {
            Transform playerTf = avatar.transform.Find("Player");
            if (playerTf != null && playerTf.TryGetComponent(out SkinnedMeshRenderer bodySmr))
                return bodySmr;

            return avatar.GetComponentInChildren<SkinnedMeshRenderer>(true);
        }

        private static Mesh GetOrBuildSmoothOutlineMesh(Mesh sourceMesh, int onlySubMeshIndex)
        {
            if (SmoothOutlineMeshCache.TryGetValue(sourceMesh, out Mesh cached) && cached != null)
                return cached;

            // Read/Write가 꺼져 있는 메쉬에서는 vertices/normals/triangles 접근 시 예외가 발생하므로 원본 메쉬 사용
            if (!sourceMesh.isReadable)
            {
                SmoothOutlineMeshCache[sourceMesh] = sourceMesh;
                return sourceMesh;
            }

            Mesh copy = Instantiate(sourceMesh);
            if (!copy.isReadable)
            {
                Destroy(copy);
                SmoothOutlineMeshCache[sourceMesh] = sourceMesh;
                return sourceMesh;
            }
            copy.name = $"{sourceMesh.name}_OutlineSmooth";

            Vector3[] vertices = copy.vertices;
            Vector3[] normals = copy.normals;
            if (normals == null || normals.Length != vertices.Length)
            {
                copy.RecalculateNormals();
                normals = copy.normals;
            }

            // 동일 위치의 정점 노멀을 평균내어 하드 엣지에서도 아웃라인 틈이 벌어지지 않게 보정
            var summedNormals = new Dictionary<Vector3Int, Vector3>(vertices.Length);
            var keys = new Vector3Int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 v = vertices[i];
                var key = new Vector3Int(
                    Mathf.RoundToInt(v.x * 10000f),
                    Mathf.RoundToInt(v.y * 10000f),
                    Mathf.RoundToInt(v.z * 10000f));
                keys[i] = key;

                if (summedNormals.TryGetValue(key, out Vector3 acc))
                    summedNormals[key] = acc + normals[i];
                else
                    summedNormals[key] = normals[i];
            }

            var smoothNormals = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 avg = summedNormals[keys[i]];
                smoothNormals[i] = avg.sqrMagnitude > 0.000001f ? avg.normalized : normals[i];
            }
            copy.normals = smoothNormals;

            if (onlySubMeshIndex >= 0 && onlySubMeshIndex < copy.subMeshCount && copy.subMeshCount > 1)
            {
                int[] tris = copy.GetTriangles(onlySubMeshIndex);
                copy.subMeshCount = 1;
                copy.SetTriangles(tris, 0);
            }

            SmoothOutlineMeshCache[sourceMesh] = copy;
            return copy;
        }
    }
}
