using System;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    public sealed class FiveSecondTimerHud : MonoBehaviour
    {
        [Serializable]
        private sealed class PlayerBadgeView
        {
            public RectTransform root;
            public UnityEngine.UI.Image accentBar;
            public UnityEngine.UI.Image background;
            public UnityEngine.UI.Text nameText;
            public UnityEngine.UI.Text statusText;
        }

        [Header("핵심 참조")]
        [SerializeField] private FiveSecondTimerGameController controller;
        [SerializeField] private Camera worldCamera;

        [Header("상단 상태 HUD")]
        [SerializeField] private GameObject topStatusRoot;
        [SerializeField] private UnityEngine.UI.Text phaseBadgeText;
        [SerializeField] private UnityEngine.UI.Text playerCountText;
        [SerializeField] private UnityEngine.UI.Text progressText;

        [Header("중앙 스테이지 카드")]
        [SerializeField] private GameObject centerCardRoot;
        [SerializeField] private RectTransform centerCardRect;
        [SerializeField] private float compactCardHeight = 132f;
        [SerializeField] private float expandedCardHeight = 258f;
        [SerializeField] private float endedCardHeight = 206f;
        [SerializeField] private UnityEngine.UI.Text centerTitleText;
        [SerializeField] private UnityEngine.UI.Text centerSubText;
        [SerializeField] private GameObject timerDisplayRoot;
        [SerializeField] private UnityEngine.UI.Text timerValueText;
        [SerializeField] private CanvasGroup timerBlindOverlayGroup;
        [SerializeField] private RectTransform timerBlindCurtain;
        [SerializeField] private UnityEngine.UI.Text timerBlindText;
        [SerializeField] private UnityEngine.UI.Button restartButton;

        [Header("하단 조작 가이드")]
        [SerializeField] private GameObject controlsGuideRoot;
        [SerializeField] private UnityEngine.UI.Text controlsGuideText;

        [Header("참가자 상태 배지 (최대 4명)")]
        [SerializeField] private PlayerBadgeView[] playerBadges = new PlayerBadgeView[FiveSecondTimerMatchRules.MaxPlayers];

        [Header("사운드 훅 (선택)")]
        [SerializeField] private AudioSource uiAudioSource;
        [SerializeField] private AudioClip buttonClickClip;

        private static readonly Color BadgeIdleBg = new Color(0.09f, 0.12f, 0.19f, 0.88f);
        private static readonly Color BadgeReadyBg = new Color(0.11f, 0.27f, 0.21f, 0.92f);
        private static readonly Color BadgeSubmittedBg = new Color(0.10f, 0.24f, 0.36f, 0.94f);
        private static readonly Color StatusMutedColor = new Color(0.75f, 0.80f, 0.88f, 1f);
        private static readonly Color StatusReadyColor = new Color(0.38f, 0.94f, 0.62f, 1f);
        private static readonly Color StatusPlayingColor = new Color(1.00f, 0.84f, 0.32f, 1f);
        private static readonly Color StatusDoneColor = new Color(0.45f, 0.86f, 1.00f, 1f);

        private bool boundToController;

        private void Awake()
        {
            if (worldCamera == null)
                worldCamera = Camera.main;

            if (restartButton != null)
                restartButton.onClick.AddListener(HandleRestartClicked);

            HideAllPlayerBadges();
        }

        private void OnEnable()
        {
            FiveSecondTimerGameController.ActiveInstanceChanged += HandleActiveControllerChanged;

            if (controller == null)
                controller = FiveSecondTimerGameController.ActiveInstance;

            BindController(controller);
            RefreshState();
        }

        private void OnDisable()
        {
            FiveSecondTimerGameController.ActiveInstanceChanged -= HandleActiveControllerChanged;
            UnbindController();
        }

        private void Update()
        {
            RefreshDynamicViews();
        }

        private void LateUpdate()
        {
            UpdatePlayerBadges();
        }

        private void HandleActiveControllerChanged(FiveSecondTimerGameController activeController)
        {
            BindController(activeController);
            RefreshState();
        }

        private void BindController(FiveSecondTimerGameController nextController)
        {
            if (controller == nextController && boundToController)
                return;

            UnbindController();
            controller = nextController;
            if (controller != null)
            {
                controller.StateChanged += RefreshState;
                boundToController = true;
            }
        }

        private void UnbindController()
        {
            if (controller != null && boundToController)
                controller.StateChanged -= RefreshState;

            boundToController = false;
        }

        private void HandleRestartClicked()
        {
            if (uiAudioSource != null && buttonClickClip != null)
                uiAudioSource.PlayOneShot(buttonClickClip);

            controller?.RequestRestartRound();
        }

        private void RefreshState()
        {
            bool spawned = controller != null && controller.IsSpawned;

            if (topStatusRoot != null)
                topStatusRoot.SetActive(true);

            if (centerCardRoot != null)
                centerCardRoot.SetActive(true);

            if (controlsGuideRoot != null)
                controlsGuideRoot.SetActive(true);

            if (!spawned)
            {
                ShowSessionWaitingState();
                HideAllPlayerBadges();
                return;
            }

            RefreshDynamicViews();
        }

        private void ShowSessionWaitingState()
        {
            if (phaseBadgeText != null)
                phaseBadgeText.text = "세션 대기";

            if (playerCountText != null)
                playerCountText.text = $"참가 인원  0 / {FiveSecondTimerMatchRules.MaxPlayers}명";

            if (progressText != null)
                progressText.text = "서버 연결 대기";

            if (timerDisplayRoot != null)
                timerDisplayRoot.SetActive(false);

            if (restartButton != null)
                restartButton.gameObject.SetActive(false);

            ApplyCenterCardHeight(compactCardHeight);
            SetCenterTexts("네트워크 세션 대기 중", "기존 서버 시스템을 통해 씬에 진입하면 자동으로 시작됩니다.");

            if (controlsGuideText != null)
                controlsGuideText.text = "2~4명 접속 후 전원이 [SPACE]를 누르면 3초 뒤 시작합니다.";
        }

        private void RefreshDynamicViews()
        {
            if (controller == null || !controller.IsSpawned)
                return;

            FiveSecondTimerPhase phase = controller.CurrentPhase;
            int total = controller.ActivePlayerCount;
            int alive = controller.CountAlivePlayers();
            int readyCount = controller.CountReadyPlayers();
            int submittedCount = controller.CountSubmittedPlayers();
            bool hasLocal = controller.TryGetLocalPlayerState(out FiveSecondTimerPlayerState localState);

            UpdateTopStatus(phase, alive > 0 ? alive : total, readyCount, submittedCount);
            UpdateCenterStage(phase, alive > 0 ? alive : total, readyCount, submittedCount, hasLocal, localState);
            UpdateControlsGuide(phase, hasLocal, localState);
        }

        private void UpdateTopStatus(FiveSecondTimerPhase phase, int total, int readyCount, int submittedCount)
        {
            if (phaseBadgeText != null)
            {
                switch (phase)
                {
                    case FiveSecondTimerPhase.WaitingPlayers:
                        phaseBadgeText.text = "인원 대기";
                        break;
                    case FiveSecondTimerPhase.WaitingReady:
                        phaseBadgeText.text = "준비 확인";
                        break;
                    case FiveSecondTimerPhase.Countdown:
                        phaseBadgeText.text = "시작 카운트다운";
                        break;
                    case FiveSecondTimerPhase.Playing:
                        phaseBadgeText.text = $"{controller.CurrentRound.Value}라운드 진행 중";
                        break;
                    case FiveSecondTimerPhase.ResultReveal:
                        phaseBadgeText.text = controller.IsAllTiedThisRound.Value ? "전원 동점!" : "기록 공개";
                        break;
                    case FiveSecondTimerPhase.Ended:
                        phaseBadgeText.text = "최종 순위 확정";
                        break;
                    default:
                        phaseBadgeText.text = "대기";
                        break;
                }
            }

            if (playerCountText != null)
                playerCountText.text = $"참가 인원  {total} / {FiveSecondTimerMatchRules.MaxPlayers}명";

            if (progressText != null)
            {
                if (phase == FiveSecondTimerPhase.WaitingPlayers)
                    progressText.text = $"최소 {FiveSecondTimerMatchRules.MinPlayers}명 필요";
                else if (phase == FiveSecondTimerPhase.WaitingReady)
                    progressText.text = $"준비 완료  {readyCount} / {total}";
                else if (phase == FiveSecondTimerPhase.Playing || phase == FiveSecondTimerPhase.Ended)
                    progressText.text = $"입력 완료  {submittedCount} / {total}";
                else
                    progressText.text = "전원 준비 완료";
            }
        }

        private void UpdateCenterStage(
            FiveSecondTimerPhase phase,
            int total,
            int readyCount,
            int submittedCount,
            bool hasLocal,
            FiveSecondTimerPlayerState localState)
        {
            bool showTimerBox = phase == FiveSecondTimerPhase.Countdown || phase == FiveSecondTimerPhase.Playing;
            if (timerDisplayRoot != null && timerDisplayRoot.activeSelf != showTimerBox)
                timerDisplayRoot.SetActive(showTimerBox);

            bool showRestart = phase == FiveSecondTimerPhase.Ended && controller.IsServer;
            if (restartButton != null && restartButton.gameObject.activeSelf != showRestart)
                restartButton.gameObject.SetActive(showRestart);

            float targetHeight = showTimerBox
                ? expandedCardHeight
                : (showRestart ? endedCardHeight : compactCardHeight);
            ApplyCenterCardHeight(targetHeight);

            switch (phase)
            {
                case FiveSecondTimerPhase.WaitingPlayers:
                    SetCenterTexts(
                        "플레이어를 기다리는 중",
                        $"현재 {total}명 접속 중 — 최소 {FiveSecondTimerMatchRules.MinPlayers}명부터 시작합니다.");
                    break;

                case FiveSecondTimerPhase.WaitingReady:
                    SetCenterTexts(
                        hasLocal && localState.IsReady ? "준비 완료!" : "SPACE를 눌러 준비하세요",
                        $"전원이 한 번씩 SPACE를 누르면 3초 뒤 시작합니다 ({readyCount} / {total})");
                    break;

                case FiveSecondTimerPhase.Countdown:
                    int sec = Mathf.Max(1, Mathf.CeilToInt(controller.CountdownRemainingSeconds));
                    SetCenterTexts("곧 시작합니다!", "목표: 정확히 5.00초에 SPACE 누르기");
                    SetCountdownVisual(sec);
                    break;

                case FiveSecondTimerPhase.Playing:
                    float elapsed = controller.PlayElapsedSeconds;
                    string title = hasLocal && localState.HasSubmitted
                        ? "입력 완료!"
                        : "5.00초에 맞춰 SPACE!";
                    string sub = hasLocal && localState.HasSubmitted
                        ? $"다른 플레이어 입력 대기 중 ({submittedCount} / {total})"
                        : "1초 이후부터 타이머가 서서히 가려집니다 (최대 10초)";
                    SetCenterTexts(title, sub);
                    SetPlayingTimerVisual(elapsed);
                    break;

                case FiveSecondTimerPhase.ResultReveal:
                    SetCenterTexts(
                        controller.IsAllTiedThisRound.Value ? "전원 동점! 재경기!" : "기록 동시 공개!",
                        controller.IsAllTiedThisRound.Value
                            ? "오차 차이가 0.001초 이하입니다. 다시 시작합니다."
                            : "5초에서 가장 먼 참가자가 탈락합니다.");
                    break;

                case FiveSecondTimerPhase.Ended:
                    SetCenterTexts(
                        "최종 순위 확정!",
                        "결과는 메인 게임으로 돌아가서 발표됩니다.");
                    break;
            }
        }

        private void ApplyCenterCardHeight(float targetHeight)
        {
            if (centerCardRect == null)
                return;

            Vector2 size = centerCardRect.sizeDelta;
            if (!Mathf.Approximately(size.y, targetHeight))
            {
                size.y = targetHeight;
                centerCardRect.sizeDelta = size;
            }
        }

        private void SetCenterTexts(string title, string sub)
        {
            if (centerTitleText != null && centerTitleText.text != title)
                centerTitleText.text = title;

            if (centerSubText != null && centerSubText.text != sub)
                centerSubText.text = sub;
        }

        private void SetCountdownVisual(int secondsRemaining)
        {
            if (timerValueText != null)
            {
                timerValueText.text = secondsRemaining.ToString();
                timerValueText.color = new Color(1f, 0.86f, 0.28f, 1f);
            }

            if (timerBlindOverlayGroup != null)
                timerBlindOverlayGroup.alpha = 0f;

            if (timerBlindCurtain != null)
                timerBlindCurtain.localScale = new Vector3(1f, 0f, 1f);
        }

        private void SetPlayingTimerVisual(float elapsedSeconds)
        {
            float numberAlpha = FiveSecondTimerMatchRules.CalculateTimerNumberAlpha(elapsedSeconds, controller.Config);
            float blindProgress = 1f - numberAlpha;

            if (timerValueText != null)
            {
                if (numberAlpha > 0.005f)
                {
                    timerValueText.text = $"{elapsedSeconds:0.00}s";
                    timerValueText.color = new Color(0.96f, 0.98f, 1f, numberAlpha);
                }
                else
                {
                    timerValueText.text = string.Empty;
                    timerValueText.color = new Color(0.96f, 0.98f, 1f, 0f);
                }
            }

            if (timerBlindOverlayGroup != null)
            {
                timerBlindOverlayGroup.alpha = blindProgress;
            }

            if (timerBlindCurtain != null)
            {
                float curtainScaleY = Mathf.SmoothStep(0f, 1f, blindProgress);
                timerBlindCurtain.localScale = new Vector3(1f, curtainScaleY, 1f);
            }

            if (timerBlindText != null)
            {
                timerBlindText.text = blindProgress >= 0.99f ? "?.??s" : "가려지는 중...";
                timerBlindText.color = new Color(0.85f, 0.90f, 1f, blindProgress);
            }
        }

        private void UpdateControlsGuide(
            FiveSecondTimerPhase phase,
            bool hasLocal,
            FiveSecondTimerPlayerState localState)
        {
            if (controlsGuideText == null)
                return;

            string guide = phase switch
            {
                FiveSecondTimerPhase.WaitingPlayers => "다른 플레이어가 접속하면 SPACE로 준비할 수 있습니다.",
                FiveSecondTimerPhase.WaitingReady => hasLocal && localState.IsReady
                    ? "준비 완료 — 다른 플레이어가 SPACE를 누를 때까지 대기 중"
                    : "[SPACE] 준비 완료",
                FiveSecondTimerPhase.Countdown => "카운트다운 중 — 시작 후 5초를 마음속으로 세세요",
                FiveSecondTimerPhase.Playing => hasLocal && localState.HasSubmitted
                    ? "기록 잠금 완료 — 결과 공개 전까지 대기"
                    : "[SPACE] 5초 타이머 정지",
                FiveSecondTimerPhase.ResultReveal => controller.IsAllTiedThisRound.Value
                    ? "전원 동점 — 잠시 후 재경기 시작"
                    : "꼴등 탈락 — 잠시 후 남은 인원으로 다음 라운드 시작",
                FiveSecondTimerPhase.Ended => controller.IsServer
                    ? "순위 확정 완료 — [F4]로 메인 게임 복귀 또는 [다시 하기]"
                    : "순위 확정 완료 — 메인 게임 복귀 대기 중",
                _ => string.Empty
            };

            if (controlsGuideText.text != guide)
                controlsGuideText.text = guide;
        }

        private void UpdatePlayerBadges()
        {
            if (controller == null || !controller.IsSpawned || controller.Players == null)
            {
                HideAllPlayerBadges();
                return;
            }

            if (worldCamera == null)
                worldCamera = Camera.main;

            if (worldCamera == null)
                return;

            int activeCount = controller.Players.Count;
            ulong localClientId = controller.NetworkManager != null ? controller.NetworkManager.LocalClientId : ulong.MaxValue;
            FiveSecondTimerPhase phase = controller.CurrentPhase;

            for (int i = 0; i < playerBadges.Length; i++)
            {
                PlayerBadgeView badge = playerBadges[i];
                if (badge == null || badge.root == null)
                    continue;

                if (i >= activeCount)
                {
                    if (badge.root.gameObject.activeSelf)
                        badge.root.gameObject.SetActive(false);
                    continue;
                }

                FiveSecondTimerParticipantView view = controller.GetParticipantView(i);
                if (view == null || !view.gameObject.activeSelf)
                {
                    if (badge.root.gameObject.activeSelf)
                        badge.root.gameObject.SetActive(false);
                    continue;
                }

                Vector3 screenPos = worldCamera.WorldToScreenPoint(view.OverheadWorldPosition);
                if (screenPos.z <= 0f)
                {
                    if (badge.root.gameObject.activeSelf)
                        badge.root.gameObject.SetActive(false);
                    continue;
                }

                if (!badge.root.gameObject.activeSelf)
                    badge.root.gameObject.SetActive(true);

                badge.root.position = screenPos;

                FiveSecondTimerPlayerState playerState = controller.Players[i];
                bool isLocal = playerState.ClientId == localClientId;
                Color slotColor = FiveSecondTimerGameController.GetSlotColor(i);

                if (badge.accentBar != null)
                    badge.accentBar.color = slotColor;

                if (badge.nameText != null)
                {
                    string display = isLocal
                        ? $"{playerState.DisplayName} (나)"
                        : playerState.DisplayName.ToString();
                    if (badge.nameText.text != display)
                        badge.nameText.text = display;
                }

                UpdateBadgeStatusVisual(badge, phase, playerState);
            }
        }

        private static void UpdateBadgeStatusVisual(
            PlayerBadgeView badge,
            FiveSecondTimerPhase phase,
            FiveSecondTimerPlayerState state)
        {
            string statusText;
            Color statusColor;
            Color bgColor;

            switch (phase)
            {
                case FiveSecondTimerPhase.WaitingPlayers:
                    statusText = "접속 완료";
                    statusColor = StatusMutedColor;
                    bgColor = BadgeIdleBg;
                    break;
                case FiveSecondTimerPhase.WaitingReady:
                    statusText = state.IsReady ? "준비 완료" : "SPACE 대기";
                    statusColor = state.IsReady ? StatusReadyColor : StatusMutedColor;
                    bgColor = state.IsReady ? BadgeReadyBg : BadgeIdleBg;
                    break;
                case FiveSecondTimerPhase.Countdown:
                    statusText = "준비 완료";
                    statusColor = StatusReadyColor;
                    bgColor = BadgeReadyBg;
                    break;
                case FiveSecondTimerPhase.Playing:
                    statusText = state.HasSubmitted ? "입력 완료!" : "측정 중...";
                    statusColor = state.HasSubmitted ? StatusDoneColor : StatusPlayingColor;
                    bgColor = state.HasSubmitted ? BadgeSubmittedBg : BadgeIdleBg;
                    break;
                case FiveSecondTimerPhase.ResultReveal:
                    statusText = state.IsRoundLoser
                        ? "탈락!"
                        : (state.IsTimedOut ? "시간 초과" : $"{state.RecordedSeconds:0.00}s");
                    statusColor = state.IsRoundLoser || state.IsTimedOut ? StatusPlayingColor : StatusReadyColor;
                    bgColor = state.IsRoundLoser ? BadgeIdleBg : BadgeReadyBg;
                    break;
                case FiveSecondTimerPhase.Ended:
                    statusText = state.FinalRank == 1 ? "생존!" : $"{state.FinalRank}등";
                    statusColor = state.FinalRank == 1 ? StatusReadyColor : StatusMutedColor;
                    bgColor = state.FinalRank == 1 ? BadgeReadyBg : BadgeIdleBg;
                    break;
                default:
                    statusText = string.Empty;
                    statusColor = StatusMutedColor;
                    bgColor = BadgeIdleBg;
                    break;
            }

            if (badge.statusText != null)
            {
                if (badge.statusText.text != statusText)
                    badge.statusText.text = statusText;
                badge.statusText.color = statusColor;
            }

            if (badge.background != null)
                badge.background.color = bgColor;
        }

        private void HideAllPlayerBadges()
        {
            if (playerBadges == null)
                return;

            for (int i = 0; i < playerBadges.Length; i++)
            {
                if (playerBadges[i]?.root != null)
                    playerBadges[i].root.gameObject.SetActive(false);
            }
        }
    }
}
