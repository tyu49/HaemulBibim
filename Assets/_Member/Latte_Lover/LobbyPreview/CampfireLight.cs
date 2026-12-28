using UnityEngine;

namespace HaemulBibim.Board
{
    [RequireComponent(typeof(Light))]
    public sealed class CampfireLight : MonoBehaviour
    {
        private Light glow;
        private float baseIntensity;

        private void Awake()
        {
            glow = GetComponent<Light>();
            baseIntensity = glow.intensity;
        }

        private void Update()
        {
            float time = Time.time * 3.2f;
            float flicker = Mathf.PerlinNoise(time, 2.1f) * .70f
                + Mathf.PerlinNoise(time * 2.71f, 8.4f) * .30f;
            glow.intensity = baseIntensity * Mathf.Lerp(.78f, 1.19f, flicker);
        }
    }
}
