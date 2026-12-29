using UnityEngine;
using UnityEngine.Rendering;

namespace HaemulBibim.Board
{
    /// <summary>맵에 붙이는 시간대와 네온 불빛. 이 컴포넌트가 없는 맵은 씬에 설정된 낮 조명을 그대로 쓴다.</summary>
    [DisallowMultipleComponent]
    public sealed class BoardEraMood : MonoBehaviour
    {
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [Header("햇빛 대신 비추는 달빛")]
        [SerializeField] private Color sunColor = new Color(0.72f, 0.74f, 1f);
        [SerializeField] private float sunIntensity = 0.85f;

        [Header("그늘의 색")]
        [SerializeField] private Color skyColor = new Color(0.44f, 0.4f, 0.78f);
        [SerializeField] private Color sideColor = new Color(0.4f, 0.32f, 0.66f);
        [SerializeField] private Color groundColor = new Color(0.24f, 0.18f, 0.42f);

        [Header("바다와 하늘")]
        [SerializeField] private Material seaMaterial;
        [Tooltip("HaemulBibim/MenuSky 셰이더를 쓰는 재질")]
        [SerializeField] private Material skyMaterial;

        [Header("네온")]
        [Tooltip("컷신에서 불이 켜지는 재질. 컷신 동안만 밝기를 바꾸고 원래 값으로 돌려놓는다.")]
        [SerializeField] private Material[] neonMaterials = new Material[0];
        [SerializeField] private Volume glowVolume;

        private Color[] neon;

        public Color SunColor => sunColor;
        public float SunIntensity => sunIntensity;
        public Color SkyColor => skyColor;
        public Color SideColor => sideColor;
        public Color GroundColor => groundColor;
        public Material SeaMaterial => seaMaterial;
        public Material SkyMaterial => skyMaterial;

        /// <summary>도시의 불빛 세기. 0이면 정전, 1이면 평소 밝기.</summary>
        public void SetPower(float power)
        {
            if (neon == null)
            {
                neon = new Color[neonMaterials.Length];
                for (int i = 0; i < neon.Length; i++) neon[i] = neonMaterials[i].GetColor(EmissionColor);
            }

            for (int i = 0; i < neon.Length; i++) neonMaterials[i].SetColor(EmissionColor, neon[i] * power);
            if (glowVolume != null) glowVolume.weight = Mathf.Clamp01(power);
        }

        // 공용 재질을 바꾸므로 컷신 도중에 꺼져도 원래 밝기를 돌려놓는다.
        private void OnDisable()
        {
            if (neon != null) SetPower(1f);
            neon = null;
        }
    }
}
