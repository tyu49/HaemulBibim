using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    public sealed class BombPassDangerVignette : MonoBehaviour
    {
        [SerializeField] private BombPassGameController controller;
        [SerializeField] private Volume dangerVolume;
        [SerializeField] private RawImage edgeOverlayImage;

        [Header("발동 조건")]
        [SerializeField] private float warningThresholdSeconds = 5f;
        [SerializeField] private bool onlyWhenLocalPlayerHoldsBomb = true;
        [SerializeField] private int localParticipantId = 0;

        [Header("테두리 그라데이션 필터 설정")]
        [SerializeField] private Color edgeGlowColor = new Color(0.92f, 0.06f, 0.08f, 1f);
        [SerializeField, Range(0f, 1f)] private float minEdgeAlpha = 0.252f;
        [SerializeField, Range(0f, 1f)] private float maxEdgeAlpha = 0f;
        [SerializeField, Range(0.3f, 0.85f)] private float innerClearRatio = 0.59f;
        [SerializeField, Range(1f, 4f)] private float edgeFalloffPower = 2.15f;

        [Header("URP Volume 보조 비네트")]
        [SerializeField] private Color volumeVignetteColor = new Color(0.85f, 0.04f, 0.06f, 1f);
        [SerializeField, Range(0f, 1f)] private float minVolumeIntensity = 0f;
        [SerializeField, Range(0f, 1f)] private float maxVolumeIntensity = 0.239f;
        [SerializeField, Range(0.01f, 1f)] private float volumeSmoothness = 1f;

        [Header("펄스 및 페이드")]
        [SerializeField, Range(0f, 0.15f)] private float pulseAmplitude = 0.014f;
        [SerializeField] private float minPulseFrequency = 2.2f;
        [SerializeField] private float maxPulseFrequency = 5.5f;
        [SerializeField] private float fadeInSpeed = 10f;
        [SerializeField] private float fadeOutSpeed = 8f;

        private Vignette runtimeVignette;
        private Texture2D runtimeEdgeTexture;
        private float cachedClearRatio = -1f;
        private float cachedFalloffPower = -1f;
        private float currentBlend;
        private float pulsePhase;

        public float WarningThresholdSeconds => warningThresholdSeconds;
        public event Action SettingsChanged;

        private void OnValidate()
        {
            SettingsChanged?.Invoke();
        }

        private void Awake()
        {
            if (dangerVolume == null)
                dangerVolume = GetComponent<Volume>();

            EnsureVignette(useSharedProfile: false);
            RefreshEdgeOverlayTextureIfNeeded();
            ApplyVisuals(0f, 0f, useSharedProfile: false);
        }

        private void OnDestroy()
        {
            ReleaseEdgeTexture();
        }

        private void Update()
        {
            if (controller == null)
                return;

            RefreshEdgeOverlayTextureIfNeeded();

            bool active = ShouldShowWarning(out float remaining);
            float targetBlend = active ? 1f : 0f;
            float speed = active ? fadeInSpeed : fadeOutSpeed;
            currentBlend = Mathf.MoveTowards(currentBlend, targetBlend, speed * Time.deltaTime);

            if (currentBlend <= 0.001f)
            {
                pulsePhase = 0f;
                ApplyVisuals(0f, 0f, useSharedProfile: false);
                return;
            }

            float urgency = active
                ? 1f - Mathf.Clamp01(remaining / Mathf.Max(0.01f, warningThresholdSeconds))
                : 0f;

            float frequency = Mathf.Lerp(minPulseFrequency, maxPulseFrequency, urgency);
            pulsePhase += Time.deltaTime * frequency * Mathf.PI * 2f;
            float pulse = Mathf.Sin(pulsePhase) * pulseAmplitude;

            ApplyVisuals(currentBlend, urgency, useSharedProfile: false, pulse: pulse);
        }

        public void ApplyPreview(float simulatedRemainingSeconds, bool usePulse = false, float previewTime = 0f)
        {
            if (dangerVolume == null)
                dangerVolume = GetComponent<Volume>();

            RefreshEdgeOverlayTextureIfNeeded();

            float threshold = Mathf.Max(0.01f, warningThresholdSeconds);
            float clampedRemaining = Mathf.Clamp(simulatedRemainingSeconds, 0f, threshold);
            float urgency = 1f - Mathf.Clamp01(clampedRemaining / threshold);

            float pulse = 0f;
            if (usePulse)
            {
                float frequency = Mathf.Lerp(minPulseFrequency, maxPulseFrequency, urgency);
                pulse = Mathf.Sin(previewTime * frequency * Mathf.PI * 2f) * pulseAmplitude;
            }

            ApplyVisuals(1f, urgency, useSharedProfile: !Application.isPlaying, pulse: pulse);
        }

        public void ClearPreview()
        {
            if (dangerVolume == null)
                dangerVolume = GetComponent<Volume>();

            currentBlend = 0f;
            pulsePhase = 0f;
            ApplyVisuals(0f, 0f, useSharedProfile: !Application.isPlaying);

            if (!Application.isPlaying)
                ReleaseEdgeTexture();
        }

        private bool ShouldShowWarning(out float remainingSeconds)
        {
            remainingSeconds = 0f;
            if (controller.CurrentPhase != BombPassPhase.Playing)
                return false;

            int holderId = controller.BombHolderId;
            if (holderId == BombPassMatchRules.InvalidParticipantId)
                return false;

            if (onlyWhenLocalPlayerHoldsBomb && holderId != controller.LocalParticipantId)
                return false;

            remainingSeconds = controller.BombRemainingTime;
            return remainingSeconds <= warningThresholdSeconds && remainingSeconds > 0f;
        }

        private void ApplyVisuals(float blend, float urgency, bool useSharedProfile, float pulse = 0f)
        {
            if (dangerVolume != null)
            {
                dangerVolume.weight = blend;
                if (blend > 0.001f && EnsureVignette(useSharedProfile))
                {
                    float intensity = Mathf.Lerp(minVolumeIntensity, maxVolumeIntensity, urgency) + pulse * 0.4f;
                    runtimeVignette.color.overrideState = true;
                    runtimeVignette.color.value = volumeVignetteColor;
                    runtimeVignette.smoothness.overrideState = true;
                    runtimeVignette.smoothness.value = volumeSmoothness;
                    runtimeVignette.rounded.overrideState = true;
                    runtimeVignette.rounded.value = false;
                    runtimeVignette.intensity.overrideState = true;
                    runtimeVignette.intensity.value = Mathf.Clamp01(intensity);
                }
            }

            if (edgeOverlayImage != null)
            {
                bool visible = blend > 0.001f;
                if (edgeOverlayImage.enabled != visible)
                    edgeOverlayImage.enabled = visible;

                if (visible)
                {
                    float alpha = Mathf.Clamp01((Mathf.Lerp(minEdgeAlpha, maxEdgeAlpha, urgency) + pulse) * blend);
                    edgeOverlayImage.color = new Color(edgeGlowColor.r, edgeGlowColor.g, edgeGlowColor.b, alpha);
                }

                if (!Application.isPlaying)
                {
                    edgeOverlayImage.SetAllDirty();
                    Canvas.ForceUpdateCanvases();
                }
            }
        }

        private bool EnsureVignette(bool useSharedProfile)
        {
            if (dangerVolume == null)
                return false;

            VolumeProfile profile = useSharedProfile ? dangerVolume.sharedProfile : dangerVolume.profile;
            if (profile == null)
                return false;

            if (!profile.TryGet(out runtimeVignette))
            {
                if (useSharedProfile)
                    return false;

                runtimeVignette = profile.Add<Vignette>(true);
            }

            runtimeVignette.color.overrideState = true;
            runtimeVignette.color.value = volumeVignetteColor;
            runtimeVignette.center.overrideState = true;
            runtimeVignette.center.value = new Vector2(0.5f, 0.5f);
            runtimeVignette.smoothness.overrideState = true;
            runtimeVignette.smoothness.value = volumeSmoothness;
            runtimeVignette.rounded.overrideState = true;
            runtimeVignette.rounded.value = false;
            return true;
        }

        private void RefreshEdgeOverlayTextureIfNeeded()
        {
            if (edgeOverlayImage == null)
                return;

            bool needsRebuild = runtimeEdgeTexture == null
                || !Mathf.Approximately(cachedClearRatio, innerClearRatio)
                || !Mathf.Approximately(cachedFalloffPower, edgeFalloffPower);

            if (needsRebuild)
            {
                ReleaseEdgeTexture();
                runtimeEdgeTexture = CreateEdgeGradientTexture(256, innerClearRatio, edgeFalloffPower);
                cachedClearRatio = innerClearRatio;
                cachedFalloffPower = edgeFalloffPower;
            }

            if (edgeOverlayImage.texture != runtimeEdgeTexture)
                edgeOverlayImage.texture = runtimeEdgeTexture;

            edgeOverlayImage.raycastTarget = false;
        }

        private void ReleaseEdgeTexture()
        {
            if (edgeOverlayImage != null && edgeOverlayImage.texture == runtimeEdgeTexture)
                edgeOverlayImage.texture = null;

            if (runtimeEdgeTexture != null)
            {
                if (Application.isPlaying)
                    Destroy(runtimeEdgeTexture);
                else
                    DestroyImmediate(runtimeEdgeTexture);

                runtimeEdgeTexture = null;
            }

            cachedClearRatio = -1f;
            cachedFalloffPower = -1f;
        }

        private static Texture2D CreateEdgeGradientTexture(int size, float clearRatio, float falloffPower)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "BombPassDangerEdgeGradient",
                hideFlags = HideFlags.DontSave
            };

            var pixels = new Color32[size * size];
            float inv = 1f / (size - 1);

            for (int y = 0; y < size; y++)
            {
                float ny = y * inv * 2f - 1f;
                float absY = Mathf.Abs(ny);

                for (int x = 0; x < size; x++)
                {
                    float nx = x * inv * 2f - 1f;
                    float absX = Mathf.Abs(nx);

                    float rectDist = Mathf.Max(absX, absY);
                    float radialDist = Mathf.Sqrt(nx * nx + ny * ny);
                    float blendedDist = Mathf.Lerp(rectDist, radialDist, 0.35f);

                    float t = Mathf.InverseLerp(clearRatio, 1.0f, blendedDist);
                    float alpha = t <= 0f ? 0f : Mathf.Pow(Mathf.Clamp01(t), falloffPower);

                    float rimBoost = Mathf.InverseLerp(0.88f, 1.0f, rectDist);
                    alpha = Mathf.Clamp01(alpha + rimBoost * 0.25f);

                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
