using System;
using UnityEngine;

namespace HaemulBibim.Board
{
    [DisallowMultipleComponent, RequireComponent(typeof(Light))]
    public sealed class StreetLampFlicker : MonoBehaviour
    {
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private const double FadeOut = .045;
        private const double FadeIn = .075;

        [SerializeField] private Renderer lensRenderer;
        [SerializeField] private Material lensMaterial;

        private readonly System.Random timing = new();
        private Light lamp;
        private float steadyIntensity;
        private Color steadyEmission;
        private MaterialPropertyBlock lensProperties;
        private int lensSlot = -1;
        private double nextDip;
        private double dipDuration;
        private bool dipping;
        private bool wasPowered;

        private void Awake()
        {
            lamp = GetComponent<Light>();
            if (lensRenderer && lensMaterial)
                lensSlot = Array.IndexOf(lensRenderer.sharedMaterials, lensMaterial);

            if (lensSlot >= 0)
                lensProperties = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            steadyIntensity = lamp.intensity;
            if (lensSlot >= 0)
                steadyEmission = lensMaterial.GetColor(EmissionColor);

            wasPowered = lamp.enabled && steadyIntensity > 0f;
            SetLensBrightness(wasPowered ? 1f : 0f);
            ScheduleNextDip(Time.timeAsDouble);
        }

        private void Update() => UpdateLamp(Time.timeAsDouble);

        private void UpdateLamp(double now)
        {
            bool powered = lamp.enabled && steadyIntensity > 0f;
            if (!powered)
            {
                if (wasPowered)
                {
                    lamp.intensity = steadyIntensity;
                    SetLensBrightness(0f);
                    wasPowered = false;
                }
                return;
            }

            if (!wasPowered)
            {
                wasPowered = true;
                ApplyBrightness(1f);
                ScheduleNextDip(now);
                return;
            }

            if (now < nextDip) return;
            double elapsed = now - nextDip;
            if (elapsed >= dipDuration)
            {
                if (dipping) ApplyBrightness(1f);
                ScheduleNextDip(now);
                return;
            }

            float brightness = 0f;
            if (elapsed < FadeOut)
                brightness = Mathf.SmoothStep(1f, 0f, (float)(elapsed / FadeOut));
            else if (elapsed > dipDuration - FadeIn)
                brightness = Mathf.SmoothStep(0f, 1f, (float)((elapsed - dipDuration + FadeIn) / FadeIn));

            dipping = true;
            ApplyBrightness(brightness);
        }

        private void ScheduleNextDip(double now)
        {
            nextDip = now + 2.2 + timing.NextDouble() * 4.0;
            dipDuration = .22 + timing.NextDouble() * .11;
            dipping = false;
        }

        private void OnDisable()
        {
            if (lamp == null) return;
            lamp.intensity = steadyIntensity;
            SetLensBrightness(lamp.enabled && steadyIntensity > 0f ? 1f : 0f);
        }

        private void ApplyBrightness(float brightness)
        {
            lamp.intensity = steadyIntensity * brightness;
            SetLensBrightness(brightness);
        }

        private void SetLensBrightness(float brightness)
        {
            // 씬을 떠날 때는 전등 모델이 먼저 사라질 수 있다.
            if (lensSlot < 0 || lensRenderer == null) return;

            lensRenderer.GetPropertyBlock(lensProperties, lensSlot);
            lensProperties.SetColor(EmissionColor, steadyEmission * brightness);
            lensRenderer.SetPropertyBlock(lensProperties, lensSlot);
        }
    }
}
