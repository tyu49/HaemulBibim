using HaemulBibim.Tyu.MiniGame.BombPass;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    public sealed class FiveSecondTimerDefeatPreviewController : MonoBehaviour
    {
        [Header("5초 타이머 전용 패배 연출 (1번: 블랙홀 흡수)")]
        [SerializeField] private FiveSecondTimerDefeatEffectPlayer defeatEffectPlayer;

        [Header("연출 대상 (기존 폭탄 돌리기 사망 연출 컴포넌트 재사용)")]
        [SerializeField] private BombPassDeathEffectPlayer targetPlayer;
        [SerializeField] private Color previewBodyColor = new Color(0.95f, 0.35f, 0.30f, 1f);
        [SerializeField] private Color previewEyeColor = new Color(0.16f, 0.17f, 0.24f, 1f);

        [Header("UI 연결")]
        [SerializeField] private Text statusText;
        [SerializeField] private Button headPopButton;
        [SerializeField] private Button rocketButton;
        [SerializeField] private Button drillButton;
        [SerializeField] private Button burnGifButton;
        [SerializeField] private Button resetButton;

        private void Awake()
        {
            if (headPopButton != null)
                headPopButton.onClick.AddListener(() => PlayDefeatPreview(FiveSecondTimerDefeatEffectType.BlackHole));
            if (rocketButton != null)
                rocketButton.onClick.AddListener(() => PlayDefeatPreview(FiveSecondTimerDefeatEffectType.RoadRoller));
            if (drillButton != null)
                drillButton.onClick.AddListener(() => PlayDefeatPreview(FiveSecondTimerDefeatEffectType.AngelAscension));
            if (burnGifButton != null)
                burnGifButton.onClick.AddListener(() => PlayDefeatPreview(FiveSecondTimerDefeatEffectType.TruckHit));
            if (resetButton != null)
                resetButton.onClick.AddListener(ResetPreview);
        }

        private void Start()
        {
            SetStatus("5초 타이머 패배 모션  |  1: 블랙홀 흡수  |  2: 로드롤러 낙하  |  3: 천사 승천  |  4: 트럭 충돌  |  R: 초기화");
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
                return;

            if (kb.digit1Key.wasPressedThisFrame)
                PlayDefeatPreview(FiveSecondTimerDefeatEffectType.BlackHole);
            else if (kb.digit2Key.wasPressedThisFrame)
                PlayDefeatPreview(FiveSecondTimerDefeatEffectType.RoadRoller);
            else if (kb.digit3Key.wasPressedThisFrame)
                PlayDefeatPreview(FiveSecondTimerDefeatEffectType.AngelAscension);
            else if (kb.digit4Key.wasPressedThisFrame)
                PlayDefeatPreview(FiveSecondTimerDefeatEffectType.TruckHit);
            else if (kb.rKey.wasPressedThisFrame)
                ResetPreview();
        }

        public void PlayDefeatPreview(FiveSecondTimerDefeatEffectType type)
        {
            if (defeatEffectPlayer == null)
                return;

            if (targetPlayer != null)
                targetPlayer.StopAndReset();

            string label = GetDefeatLabel(type);
            SetStatus($"재생 중: {label}");
            defeatEffectPlayer.Play(type, () =>
            {
                SetStatus($"완료: {label} (캐릭터만 소멸 — R 또는 버튼으로 초기화)");
            });
        }

        public void PlayPreview(BombPassDeathEffectType type)
        {
            if (targetPlayer == null)
                return;

            if (defeatEffectPlayer != null)
                defeatEffectPlayer.StopAndReset();

            string label = GetLabel(type);
            SetStatus($"재생 중: {label}");
            targetPlayer.Play(type, previewBodyColor, previewEyeColor, () =>
            {
                SetStatus($"완료: {label} (R 또는 버튼으로 초기화/재재생)");
            });
        }

        public void ResetPreview()
        {
            if (defeatEffectPlayer != null)
                defeatEffectPlayer.StopAndReset();
            if (targetPlayer != null)
                targetPlayer.StopAndReset();

            SetStatus("초기화 완료  |  1: 블랙홀 흡수  |  2: 로드롤러 낙하  |  3: 천사 승천  |  4: 트럭 충돌");
        }

        private static string GetDefeatLabel(FiveSecondTimerDefeatEffectType type)
        {
            switch (type)
            {
                case FiveSecondTimerDefeatEffectType.BlackHole:
                    return "블랙홀 흡수";
                case FiveSecondTimerDefeatEffectType.RoadRoller:
                    return "로드롤러 낙하";
                case FiveSecondTimerDefeatEffectType.AngelAscension:
                    return "천사 승천";
                case FiveSecondTimerDefeatEffectType.CowerPose:
                    return "공포 웅크리기 포즈";
                case FiveSecondTimerDefeatEffectType.TruckHit:
                    return "트럭 충돌";
                default:
                    return type.ToString();
            }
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
                    return "전신 분해 폭발";
                case BombPassDeathEffectType.RocketLaunch:
                    return "로켓 발사 & 폭죽";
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
