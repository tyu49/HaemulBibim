using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    public sealed class BombPassDeathPreviewController : MonoBehaviour
    {
        [SerializeField] private BombPassDeathEffectPlayer targetPlayer;
        [SerializeField] private Color previewBodyColor = new Color(0.95f, 0.35f, 0.30f, 1f);
        [SerializeField] private Color previewEyeColor = new Color(0.16f, 0.17f, 0.24f, 1f);
        [SerializeField] private Text statusText;
        [SerializeField] private Button headPopButton;
        [SerializeField] private Button rocketButton;
        [SerializeField] private Button drillButton;
        [SerializeField] private Button burnGifButton;
        [SerializeField] private Button resetButton;

        private void Awake()
        {
            if (headPopButton != null)
                headPopButton.onClick.AddListener(() => PlayPreview(BombPassDeathEffectType.HeadPop));
            if (rocketButton != null)
                rocketButton.onClick.AddListener(() => PlayPreview(BombPassDeathEffectType.RocketLaunch));
            if (drillButton != null)
                drillButton.onClick.AddListener(() => PlayPreview(BombPassDeathEffectType.DrillSink));
            if (burnGifButton != null)
                burnGifButton.onClick.AddListener(() => PlayPreview(BombPassDeathEffectType.BurnGif));
            if (resetButton != null)
                resetButton.onClick.AddListener(ResetPreview);
        }

        private void Start()
        {
            SetStatus("1: 분해  |  2: 로켓 폭죽  |  3: 회전 파고듦  |  4: GIF 소멸  |  R: 초기화");
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
                return;

            if (kb.digit1Key.wasPressedThisFrame)
                PlayPreview(BombPassDeathEffectType.HeadPop);
            else if (kb.digit2Key.wasPressedThisFrame)
                PlayPreview(BombPassDeathEffectType.RocketLaunch);
            else if (kb.digit3Key.wasPressedThisFrame)
                PlayPreview(BombPassDeathEffectType.DrillSink);
            else if (kb.digit4Key.wasPressedThisFrame)
                PlayPreview(BombPassDeathEffectType.BurnGif);
            else if (kb.rKey.wasPressedThisFrame)
                ResetPreview();
        }

        public void PlayPreview(BombPassDeathEffectType type)
        {
            if (targetPlayer == null)
                return;

            string label = GetLabel(type);
            SetStatus($"재생 중: {label}");
            targetPlayer.Play(type, previewBodyColor, previewEyeColor, () =>
            {
                SetStatus($"완료: {label} (R 또는 버튼으로 초기화/재재생)");
            });
        }

        public void ResetPreview()
        {
            if (targetPlayer == null)
                return;

            targetPlayer.StopAndReset();
            SetStatus("초기화 완료  |  1: 머리 분리  |  2: 로켓 발사  |  3: 회전 땅 파고듦");
        }

        private void SetStatus(string msg)
        {
            if (statusText != null)
                statusText.text = msg;
        }

        private static string GetLabel(BombPassDeathEffectType type)
        {
            switch (type)
            {
                case BombPassDeathEffectType.HeadPop:
                    return "머리/몸 분리";
                case BombPassDeathEffectType.RocketLaunch:
                    return "로켓 발사";
                case BombPassDeathEffectType.DrillSink:
                    return "고속 회전 땅 파고듦";
                case BombPassDeathEffectType.BurnGif:
                    return "GIF 불타 소멸";
                default:
                    return type.ToString();
            }
        }
    }
}
