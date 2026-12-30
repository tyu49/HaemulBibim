using System.Collections;
using System.Collections.Generic;
using GGMLib.EventSystem;
using HorseRace.Racing.CoreSystem;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Tyu.MiniGame.NightSlap
{
    public sealed class NightSlapSplitFaceIntro : MonoBehaviour
    {
        [Header("연출 타이밍 (초)")]
        [SerializeField] private float staggerInterval = 0.2f;
        [SerializeField] private float holdDuration = 0.85f;
        [SerializeField] private float zoomStartDistance = 1.45f;
        [SerializeField] private float zoomEndDistance = 1.05f;
        [SerializeField] private float faceHeightOffset = 0.82f;
        [SerializeField] private float faceFov = 28f;
        [SerializeField] private float dividerThickness = 10f;

        [Header("효과음")]
        [SerializeField] private GameEventChannelSO soundChannel;
        [SerializeField] private SoundClipSO hitSound;

        private readonly List<Camera> activeSplitCameras = new List<Camera>();
        private GameObject overlayCanvasGo;

        private void OnDestroy()
        {
            Cleanup();
        }

        private void OnDisable()
        {
            Cleanup();
        }

        public IEnumerator Play(Camera baseCamera, IReadOnlyList<NightSlapParticipant> participants)
        {
            if (baseCamera == null || participants == null || participants.Count < 2)
                yield break;

            Cleanup();

            int count = Mathf.Clamp(participants.Count, 2, 4);
            Rect[] viewports = GetSplitRects(count);

            BuildDividerOverlay(count, viewports, out GameObject[] panelCovers);

            var panelInfos = new List<PanelInfo>(count);
            for (int i = 0; i < count; i++)
            {
                NightSlapParticipant p = participants[i];
                if (p == null) continue;

                Camera cam = CreateSplitCamera(baseCamera, i, viewports[i]);
                cam.enabled = false;
                activeSplitCameras.Add(cam);

                Transform head = FindHeadTransform(p.transform);
                Vector3 facePos = head != null
                    ? head.position + Vector3.up * 0.16f
                    : p.transform.position + Vector3.up * faceHeightOffset;
                Vector3 forward = p.FacingDirection;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.001f)
                    forward = Vector3.forward;
                forward.Normalize();

                float roll = (i % 2 == 0) ? -4f : 4f;
                panelInfos.Add(new PanelInfo
                {
                    Camera = cam,
                    Cover = panelCovers[i],
                    FacePos = facePos,
                    Forward = forward,
                    Roll = roll,
                    RevealAt = i * staggerInterval
                });
            }

            float totalDuration = (count - 1) * staggerInterval + holdDuration;
            float elapsed = 0f;

            while (elapsed < totalDuration)
            {
                elapsed += Time.deltaTime;

                for (int i = 0; i < panelInfos.Count; i++)
                {
                    PanelInfo info = panelInfos[i];
                    if (elapsed < info.RevealAt)
                        continue;

                    if (!info.Camera.enabled)
                    {
                        info.Camera.enabled = true;
                        if (info.Cover != null)
                            info.Cover.SetActive(false);
                        PlaySound(hitSound);
                    }

                    float localElapsed = elapsed - info.RevealAt;
                    float localT = Mathf.Clamp01(localElapsed / Mathf.Max(0.1f, holdDuration));
                    float ease = 1f - Mathf.Pow(1f - localT, 3f);

                    float dist = Mathf.Lerp(zoomStartDistance, zoomEndDistance, ease);
                    Vector3 camPos = info.FacePos + info.Forward * dist + Vector3.up * 0.06f;
                    info.Camera.transform.position = camPos;
                    info.Camera.transform.rotation = Quaternion.LookRotation((info.FacePos - camPos).normalized, Vector3.up)
                        * Quaternion.Euler(0f, 0f, info.Roll);
                }

                yield return null;
            }

            Cleanup();
        }

        private static Rect[] GetSplitRects(int count)
        {
            if (count == 2)
            {
                // 2명: 위 아래 2등분
                return new[]
                {
                    new Rect(0f, 0.5f, 1f, 0.5f),
                    new Rect(0f, 0.0f, 1f, 0.5f)
                };
            }

            if (count == 3)
            {
                // 3명: 옆으로 나란히 3등분
                float w = 1f / 3f;
                return new[]
                {
                    new Rect(0f, 0f, w, 1f),
                    new Rect(w, 0f, w, 1f),
                    new Rect(w * 2f, 0f, w, 1f)
                };
            }

            // 4명: 각 모서리 4등분 (좌상, 우상, 좌하, 우하)
            return new[]
            {
                new Rect(0f, 0.5f, 0.5f, 0.5f),
                new Rect(0.5f, 0.5f, 0.5f, 0.5f),
                new Rect(0f, 0.0f, 0.5f, 0.5f),
                new Rect(0.5f, 0.0f, 0.5f, 0.5f)
            };
        }

        private Camera CreateSplitCamera(Camera baseCamera, int index, Rect viewport)
        {
            GameObject camGo = new GameObject($"SplitFaceCam_{index}");
            camGo.transform.SetParent(transform, false);

            Camera cam = camGo.AddComponent<Camera>();
            cam.rect = viewport;
            cam.depth = baseCamera.depth + 1 + index;
            cam.fieldOfView = faceFov;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = baseCamera.farClipPlane;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f, 1f);
            cam.cullingMask = baseCamera.cullingMask;
            return cam;
        }

        private void BuildDividerOverlay(int count, Rect[] viewports, out GameObject[] panelCovers)
        {
            overlayCanvasGo = new GameObject("SplitFaceDividers", typeof(Canvas), typeof(CanvasScaler));
            overlayCanvasGo.transform.SetParent(transform, false);

            Canvas canvas = overlayCanvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 25;

            CanvasScaler scaler = overlayCanvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            panelCovers = new GameObject[viewports.Length];
            for (int i = 0; i < viewports.Length; i++)
            {
                GameObject cover = new GameObject($"Cover_{i}", typeof(RectTransform), typeof(Image));
                cover.transform.SetParent(overlayCanvasGo.transform, false);
                RectTransform rt = (RectTransform)cover.transform;
                rt.anchorMin = viewports[i].min;
                rt.anchorMax = viewports[i].max;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                Image img = cover.GetComponent<Image>();
                img.color = Color.black;
                img.raycastTarget = false;
                panelCovers[i] = cover;
            }

            if (count == 2)
            {
                AddHorizontalLine(overlayCanvasGo.transform, 0.5f);
            }
            else if (count == 3)
            {
                AddVerticalLine(overlayCanvasGo.transform, 1f / 3f);
                AddVerticalLine(overlayCanvasGo.transform, 2f / 3f);
            }
            else
            {
                AddHorizontalLine(overlayCanvasGo.transform, 0.5f);
                AddVerticalLine(overlayCanvasGo.transform, 0.5f);
            }
        }

        private void AddHorizontalLine(Transform parent, float normalizedY)
        {
            GameObject line = new GameObject("HLine", typeof(RectTransform), typeof(Image));
            line.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)line.transform;
            rt.anchorMin = new Vector2(0f, normalizedY);
            rt.anchorMax = new Vector2(1f, normalizedY);
            rt.sizeDelta = new Vector2(0f, dividerThickness);
            rt.anchoredPosition = Vector2.zero;
            Image img = line.GetComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
        }

        private void AddVerticalLine(Transform parent, float normalizedX)
        {
            GameObject line = new GameObject("VLine", typeof(RectTransform), typeof(Image));
            line.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)line.transform;
            rt.anchorMin = new Vector2(normalizedX, 0f);
            rt.anchorMax = new Vector2(normalizedX, 1f);
            rt.sizeDelta = new Vector2(dividerThickness, 0f);
            rt.anchoredPosition = Vector2.zero;
            Image img = line.GetComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
        }

        private static Transform FindHeadTransform(Transform root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Head" || t.name == "head")
                    return t;
            }
            return null;
        }

        private void PlaySound(SoundClipSO sound)
        {
            if (soundChannel != null && sound != null)
                soundChannel.RaiseEvent(new PlaySoundEvent(sound));
        }

        private void Cleanup()
        {
            for (int i = 0; i < activeSplitCameras.Count; i++)
            {
                if (activeSplitCameras[i] != null)
                    Destroy(activeSplitCameras[i].gameObject);
            }
            activeSplitCameras.Clear();

            if (overlayCanvasGo != null)
            {
                Destroy(overlayCanvasGo);
                overlayCanvasGo = null;
            }
        }

        private struct PanelInfo
        {
            public Camera Camera;
            public GameObject Cover;
            public Vector3 FacePos;
            public Vector3 Forward;
            public float Roll;
            public float RevealAt;
        }
    }
}
