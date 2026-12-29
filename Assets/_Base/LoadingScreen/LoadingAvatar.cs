using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>로딩 바의 핸들. 진짜 캐릭터 모델을 화면 밖에서 따로 찍어 보여준다.
    /// 몸 한가운데가 핸들 중앙에 고정된 채 바퀴처럼(z축) 돈다.</summary>
    public sealed class LoadingAvatar : MonoBehaviour
    {
        private const string PortraitLayer = "PlayerPortrait";

        [SerializeField] private BoardPlayerMotion avatar;
        [SerializeField] private Camera view;
        [SerializeField] private Light keyLight;
        [SerializeField] private RawImage screen;
        [SerializeField] private Vector2Int pixels = new Vector2Int(640, 640);

        [Header("회전 (1초에 도는 각도)")]
        [SerializeField] private float turnSpeed = 240f;
        [Tooltip("바가 빨리 찰수록 더 빨리 돈다. 1초에 100%가 찰 때 더해지는 값")]
        [SerializeField] private float fillTurnSpeed = 500f;
        [Tooltip("회전의 중심이 되는 몸 한가운데의 높이")]
        [SerializeField] private float centerHeight = 0.575f;
        [Tooltip("다 됐을 때 커지는 정도")]
        [SerializeField] private float popSize = 0.35f;
        [SerializeField] private Color ambient = new Color(0.55f, 0.57f, 0.62f);

        private readonly List<Light> hiddenLights = new List<Light>();
        private RenderTexture texture;
        private Vector3 home;
        private float roll, speed;
        private float popAge, popTime;

        private void Awake()
        {
            home = avatar.transform.localPosition;
            texture = new RenderTexture(pixels.x, pixels.y, 24, RenderTextureFormat.ARGB32) { name = "LoadingAvatar", antiAliasing = 4 };
            screen.texture = texture;
            view.enabled = false; // 필요할 때 직접 찍는다.
            view.targetTexture = texture;
            view.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            keyLight.enabled = false;
            speed = turnSpeed;
        }

        private void OnDestroy()
        {
            view.targetTexture = null;
            texture.Release();
            Destroy(texture);
        }

        public void Wear(PlayerLook look)
        {
            PlayerLookView.Apply(avatar, look);
            int layer = LayerMask.NameToLayer(PortraitLayer);
            foreach (Transform part in avatar.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = layer;
        }

        /// <summary>제자리에서 한 번 커졌다 돌아온다.</summary>
        public void Pop(float seconds)
        {
            popTime = seconds;
            popAge = 0f;
        }

        public void Tick(float step, float fillSpeed)
        {
            speed = Mathf.Lerp(speed, turnSpeed + fillTurnSpeed * fillSpeed, 1f - Mathf.Exp(-8f * step));
            // 바가 차는 오른쪽으로 굴러가는 방향(시계 방향)
            roll = Mathf.Repeat(roll + speed * step, 360f);

            float size = 1f;
            if (popTime > 0f)
            {
                popAge += step;
                size += popSize * Mathf.Sin(Mathf.PI * Mathf.Clamp01(popAge / popTime));
            }

            Vector3 center = Vector3.up * centerHeight;
            Quaternion turn = Quaternion.Euler(0f, 0f, -roll);
            Transform body = avatar.transform;
            body.localPosition = home + center - turn * center * size;
            body.localRotation = turn * Quaternion.Euler(0f, 180f, 0f);
            body.localScale = Vector3.one * size;
        }

        // 애니메이션이 이번 프레임 자세를 정한 뒤에 찍는다.
        private void LateUpdate()
        {
            // 두 씬의 조명이 서로 달라서, 찍는 순간에만 전용 조명으로 바꾼다.
            hiddenLights.Clear();
            foreach (Light other in FindObjectsByType<Light>())
            {
                if (other.type != LightType.Directional || !other.enabled) continue;
                other.enabled = false;
                hiddenLights.Add(other);
            }
            bool fog = RenderSettings.fog;
            SphericalHarmonicsL2 probe = RenderSettings.ambientProbe, flat = default;
            flat.AddAmbientLight(ambient.linear);
            RenderSettings.fog = false;
            RenderSettings.ambientProbe = flat;
            keyLight.enabled = true;

            view.Render();

            keyLight.enabled = false;
            RenderSettings.ambientProbe = probe;
            RenderSettings.fog = fog;
            foreach (Light other in hiddenLights) other.enabled = true;
        }
    }
}
