using BoardGameRelayLobby;
using HaemulBibim.Board;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    public sealed class FiveSecondTimerParticipantView : MonoBehaviour
    {
        [Header("실제 플레이어 모델")]
        [SerializeField] private BoardPlayerMotion playerAvatar;
        [SerializeField] private CharacterOutlineHighlighter outlineHighlighter;
        [SerializeField] private FiveSecondTimerDefeatEffectPlayer defeatEffectPlayer;
        [SerializeField] private Color defaultEyeColor = new Color(0.14f, 0.16f, 0.22f, 1f);

        [Header("포디움 버저 (PlayerPodium_Buzzer)")]
        [SerializeField] private Renderer podiumRenderer;
        [SerializeField] private Transform podiumTransform;
        [SerializeField] private int podiumAccentSubMeshIndex = 3;
        [SerializeField] private int podiumBuzzerSubMeshIndex = 7;
        [SerializeField] private UnityEngine.UI.Text podiumNameText;

        [Header("개인 전광판 (PlayerDisplayBoard - 숫자 전용)")]
        [SerializeField] private Renderer displayBoardRenderer;
        [SerializeField] private int displayLampSubMeshIndex = 4;
        [SerializeField] private UnityEngine.UI.Text boardTimerText;
        [SerializeField] private CanvasGroup boardBlindOverlayGroup;
        [SerializeField] private RectTransform boardBlindCurtain;

        [Header("레거시/단순 슬롯 폴백 (선택)")]
        [SerializeField] private Renderer bodyRenderer;
        [SerializeField] private Renderer pedestalRenderer;
        [SerializeField] private Renderer indicatorRenderer;
        [SerializeField] private Transform indicatorTransform;
        [SerializeField] private Vector3 overheadOffset = new Vector3(0f, -1.65f, 0f);

        [Header("배치 및 연출")]
        [SerializeField] private float positionLerpSpeed = 12f;
        [SerializeField] private float buzzerPunchDuration = 0.22f;
        [SerializeField] private float buzzerPunchScale = 0.08f;

        [Header("상태 색상")]
        [SerializeField] private Color idleLampColor = new Color(0.35f, 0.39f, 0.48f, 1f);
        [SerializeField] private Color readyLampColor = new Color(0.24f, 0.88f, 0.52f, 1f);
        [SerializeField] private Color readyMarkColor = new Color(0.45f, 0.96f, 0.38f, 1f);
        [SerializeField] private Color notReadyMarkColor = new Color(1.00f, 0.28f, 0.28f, 1f);
        [SerializeField] private Color playingLampColor = new Color(1.00f, 0.80f, 0.22f, 1f);
        [SerializeField] private Color submittedLampColor = new Color(0.28f, 0.78f, 1.00f, 1f);
        [SerializeField] private Color timedOutLampColor = new Color(0.94f, 0.30f, 0.30f, 1f);
        [SerializeField] private Color buzzerIdleColor = new Color(0.76f, 0.14f, 0.14f, 1f);
        [SerializeField] private Color buzzerActiveColor = new Color(1.00f, 0.28f, 0.22f, 1f);

        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropertyId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorPropertyId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SlapTriggerHash = Animator.StringToHash("Slap");
        private static readonly int RunningBoolHash = Animator.StringToHash("Running");

        private MaterialPropertyBlock propertyBlock;
        private Vector3 targetPosition;
        private bool hasTargetPosition;
        private Vector3 podiumBaseScale = Vector3.one;
        private float buzzerPunchRemaining;
        private ulong appliedLookClientId = ulong.MaxValue;
        private bool hasAppliedLook;
        private bool lastReadyState;
        private bool lastSubmittedState;
        private FiveSecondTimerPhase currentPhase = FiveSecondTimerPhase.Idle;
        private FiveSecondTimerPlayerState currentPlayerState;

        public Vector3 OverheadWorldPosition => transform.position + overheadOffset;

        private void Awake()
        {
            propertyBlock = new MaterialPropertyBlock();
            if (podiumTransform != null)
                podiumBaseScale = podiumTransform.localScale;
            if (outlineHighlighter == null)
                outlineHighlighter = GetComponent<CharacterOutlineHighlighter>();
            if (defeatEffectPlayer == null)
                defeatEffectPlayer = GetComponent<FiveSecondTimerDefeatEffectPlayer>();

            if (boardTimerText != null)
            {
                boardTimerText.text = "X";
                boardTimerText.color = notReadyMarkColor;
            }
        }

        public void PlayDefeatEffect(FiveSecondTimerDefeatEffectType effectType, System.Action onComplete = null)
        {
            if (outlineHighlighter != null)
                outlineHighlighter.SetOutlineVisible(false);

            bool hideStructure = effectType == FiveSecondTimerDefeatEffectType.TruckHit;
            if (hideStructure)
                SetStructureVisible(false);

            if (defeatEffectPlayer != null)
            {
                defeatEffectPlayer.Play(effectType, () =>
                {
                    if (hideStructure)
                        SetStructureVisible(true);
                    onComplete?.Invoke();
                });
                return;
            }

            SetCharacterOnlyVisible(false);
            if (hideStructure)
                SetStructureVisible(true);
            onComplete?.Invoke();
        }

        public void ResetDefeatEffect()
        {
            if (defeatEffectPlayer != null)
                defeatEffectPlayer.StopAndReset();
            SetStructureVisible(true);
            SetCharacterOnlyVisible(true);
        }

        public void SetStructureVisible(bool visible)
        {
            // Opaque 머티리얼 특성상 런타임 알파 변경이 깨질 수 있어 렌더러/캔버스를 임시 비활성화 후 복원
            if (podiumRenderer != null)
                podiumRenderer.enabled = visible;
            if (displayBoardRenderer != null)
                displayBoardRenderer.enabled = visible;
            if (pedestalRenderer != null)
                pedestalRenderer.enabled = visible;
            if (indicatorRenderer != null)
                indicatorRenderer.enabled = visible;

            Transform avatarRoot = playerAvatar != null ? playerAvatar.transform : null;
            foreach (Canvas canvas in GetComponentsInChildren<Canvas>(true))
            {
                if (avatarRoot != null && canvas.transform.IsChildOf(avatarRoot))
                    continue;
                canvas.enabled = visible;
            }
        }

        public void SetCharacterOnlyVisible(bool visible)
        {
            if (defeatEffectPlayer != null)
            {
                defeatEffectPlayer.SetCharacterOnlyVisible(visible);
                return;
            }

            if (playerAvatar != null)
            {
                foreach (var r in playerAvatar.GetComponentsInChildren<Renderer>(true))
                    r.enabled = visible;
            }
        }

        public float GetDefeatEffectDuration(FiveSecondTimerDefeatEffectType effectType)
        {
            if (defeatEffectPlayer != null)
                return defeatEffectPlayer.GetDuration(effectType);
            return 3.5f;
        }

        private void Update()
        {
            if (hasTargetPosition)
            {
                float t = 1f - Mathf.Exp(-positionLerpSpeed * Time.deltaTime);
                transform.localPosition = Vector3.Lerp(transform.localPosition, targetPosition, t);
            }

            if (podiumTransform != null && buzzerPunchRemaining > 0f)
            {
                buzzerPunchRemaining = Mathf.Max(0f, buzzerPunchRemaining - Time.deltaTime);
                float normalized = 1f - (buzzerPunchRemaining / Mathf.Max(0.01f, buzzerPunchDuration));
                float wave = Mathf.Sin(normalized * Mathf.PI);
                float sy = 1f - wave * buzzerPunchScale;
                float sxz = 1f + wave * (buzzerPunchScale * 0.5f);
                podiumTransform.localScale = new Vector3(
                    podiumBaseScale.x * sxz,
                    podiumBaseScale.y * sy,
                    podiumBaseScale.z * sxz);

                if (buzzerPunchRemaining <= 0f)
                    podiumTransform.localScale = podiumBaseScale;
            }
        }

        public void SetTargetPosition(Vector3 localPosition, bool immediate)
        {
            targetPosition = localPosition;
            hasTargetPosition = true;
            if (immediate)
                transform.localPosition = localPosition;
        }

        public void TriggerBuzzerPunch()
        {
            buzzerPunchRemaining = 0f;
            if (podiumTransform != null)
                podiumTransform.localScale = podiumBaseScale;
            TriggerSlapAnimation();
        }

        public void TriggerSlapAnimation()
        {
            if (playerAvatar == null)
                return;

            Animator avatarAnimator = playerAvatar.GetComponent<Animator>();
            if (avatarAnimator == null || !avatarAnimator.isActiveAndEnabled)
                return;

            avatarAnimator.SetBool(RunningBoolHash, false);
            avatarAnimator.ResetTrigger(SlapTriggerHash);
            avatarAnimator.SetTrigger(SlapTriggerHash);
        }

        public void ApplyVisualState(
            Color slotColor,
            FiveSecondTimerPhase phase,
            FiveSecondTimerPlayerState state,
            bool isLocal)
        {
            bool pressedReadyNow = (phase == FiveSecondTimerPhase.WaitingReady || phase == FiveSecondTimerPhase.Countdown)
                && state.IsReady && !lastReadyState;
            bool pressedStopNow = (phase == FiveSecondTimerPhase.Playing || phase == FiveSecondTimerPhase.ResultReveal || phase == FiveSecondTimerPhase.Ended)
                && state.HasSubmitted && !lastSubmittedState;

            if (pressedReadyNow)
                FiveSecondTimerAudio.Instance?.PlayReadyBuzzer();
            else if (pressedStopNow)
                FiveSecondTimerAudio.Instance?.PlayStopBuzzer();

            if (pressedReadyNow || pressedStopNow)
                TriggerBuzzerPunch();

            lastReadyState = state.IsReady;
            lastSubmittedState = state.HasSubmitted;
            currentPhase = phase;
            currentPlayerState = state;

            // 탈락한 참가자는 포디움/전광판/버튼은 유지하고 캐릭터만 숨김
            bool showCharacter = !state.IsEliminated;
            if (defeatEffectPlayer == null || !defeatEffectPlayer.IsPlaying)
            {
                SetCharacterOnlyVisible(showCharacter);
                ApplyAvatarAppearance(slotColor, state.ClientId);
            }

            if (outlineHighlighter != null)
            {
                bool showOutline = isLocal && showCharacter && (defeatEffectPlayer == null || !defeatEffectPlayer.IsPlaying);
                outlineHighlighter.SetOutlineVisible(showOutline);
                if (showOutline)
                    outlineHighlighter.RefreshOutfit();
            }
            ApplyPodiumAppearance(slotColor, phase, state);
            ApplyDisplayBoardAppearance(phase, state);
            ApplyLegacyVisualsIfPresent(slotColor, phase, state);
        }

        public void UpdateLiveBoardDisplay(
            FiveSecondTimerPhase phase,
            float countdownRemainingSeconds,
            float playElapsedSeconds,
            FiveSecondTimerConfig config)
        {
            if (boardTimerText == null)
                return;

            // 탈락한 사람의 전광판에 다음 라운드의 시계가 다시 돌지 않게 한다.
            if (currentPlayerState.IsEliminated)
            {
                boardTimerText.text = "OUT";
                boardTimerText.color = timedOutLampColor;
                SetBoardBlind(0f);
                return;
            }

            if (phase == FiveSecondTimerPhase.Countdown)
            {
                int sec = Mathf.Max(1, Mathf.CeilToInt(countdownRemainingSeconds));
                boardTimerText.text = sec.ToString();
                boardTimerText.color = new Color(1.00f, 0.86f, 0.28f, 1f);
                SetBoardBlind(0f);
                return;
            }

            if (phase == FiveSecondTimerPhase.Playing)
            {
                if (currentPlayerState.HasSubmitted)
                {
                    boardTimerText.text = string.Empty;
                    boardTimerText.color = new Color(0.96f, 0.98f, 1f, 0f);
                    SetBoardBlind(1f);
                    return;
                }

                float numberAlpha = FiveSecondTimerMatchRules.CalculateTimerNumberAlpha(playElapsedSeconds, config);
                float blindProgress = 1f - numberAlpha;

                if (numberAlpha > 0.005f)
                {
                    boardTimerText.text = $"{playElapsedSeconds:0.00}";
                    boardTimerText.color = new Color(0.96f, 0.98f, 1f, numberAlpha);
                }
                else
                {
                    boardTimerText.text = string.Empty;
                    boardTimerText.color = new Color(0.96f, 0.98f, 1f, 0f);
                }

                SetBoardBlind(blindProgress);
            }
        }

        private void ApplyAvatarAppearance(Color slotColor, ulong clientId)
        {
            if (playerAvatar == null || !playerAvatar.isActiveAndEnabled)
                return;

            LobbyNetworkState lobby = LobbyNetworkState.Instance;
            if (lobby != null && lobby.TryGetLook(clientId, out PlayerLook look))
            {
                if (!hasAppliedLook || appliedLookClientId != clientId)
                {
                    PlayerLookView.Apply(playerAvatar, look);
                    appliedLookClientId = clientId;
                    hasAppliedLook = true;
                }
                return;
            }

            playerAvatar.SetColors(slotColor, defaultEyeColor);
        }

        private void ApplyPodiumAppearance(
            Color slotColor,
            FiveSecondTimerPhase phase,
            FiveSecondTimerPlayerState state)
        {
            if (podiumRenderer != null)
            {
                ApplySubMeshColor(podiumRenderer, podiumAccentSubMeshIndex, slotColor, false);

                bool buzzerLit = (phase == FiveSecondTimerPhase.WaitingReady && state.IsReady)
                    || (phase == FiveSecondTimerPhase.Playing && state.HasSubmitted)
                    || (phase == FiveSecondTimerPhase.Ended && state.HasSubmitted);
                Color buzzerColor = buzzerLit ? buzzerActiveColor : buzzerIdleColor;
                ApplySubMeshColor(podiumRenderer, podiumBuzzerSubMeshIndex, buzzerColor, buzzerLit);
            }

            if (podiumNameText != null)
            {
                string nickname = ResolveNicknameForView(state);
                if (podiumNameText.text != nickname)
                    podiumNameText.text = nickname;
            }
        }

        private void ApplyDisplayBoardAppearance(
            FiveSecondTimerPhase phase,
            FiveSecondTimerPlayerState state)
        {
            Color lampColor = ResolveLampColor(phase, state);
            if (displayBoardRenderer != null)
            {
                bool lit = phase != FiveSecondTimerPhase.WaitingPlayers && phase != FiveSecondTimerPhase.Idle;
                ApplySubMeshColor(displayBoardRenderer, displayLampSubMeshIndex, lampColor, lit);
            }

            if (phase == FiveSecondTimerPhase.Countdown || phase == FiveSecondTimerPhase.Playing)
                return;

            if (boardTimerText == null)
                return;

            if (state.IsEliminated && phase != FiveSecondTimerPhase.Ended)
            {
                SetBoardBlind(0f);
                boardTimerText.text = "OUT";
                boardTimerText.color = timedOutLampColor;
                return;
            }

            switch (phase)
            {
                case FiveSecondTimerPhase.WaitingPlayers:
                    SetBoardBlind(0f);
                    boardTimerText.text = "X";
                    boardTimerText.color = notReadyMarkColor;
                    break;

                case FiveSecondTimerPhase.WaitingReady:
                    SetBoardBlind(0f);
                    boardTimerText.text = state.IsReady ? "O" : "X";
                    boardTimerText.color = state.IsReady ? readyMarkColor : notReadyMarkColor;
                    break;

                case FiveSecondTimerPhase.ResultReveal:
                    SetBoardBlind(0f);
                    if (state.IsTimedOut || state.RecordedSeconds < 0f)
                    {
                        boardTimerText.text = "OUT";
                        boardTimerText.color = timedOutLampColor;
                    }
                    else
                    {
                        boardTimerText.text = $"{state.RecordedSeconds:0.00}";
                        boardTimerText.color = state.IsRoundLoser
                            ? timedOutLampColor
                            : readyLampColor;
                    }
                    break;

                case FiveSecondTimerPhase.Ended:
                    SetBoardBlind(0f);
                    if (state.IsTimedOut || state.RecordedSeconds < 0f)
                    {
                        boardTimerText.text = "OUT";
                        boardTimerText.color = timedOutLampColor;
                    }
                    else
                    {
                        boardTimerText.text = $"{state.RecordedSeconds:0.00}";
                        boardTimerText.color = state.FinalRank == 1
                            ? new Color(1.00f, 0.86f, 0.28f, 1f)
                            : new Color(0.96f, 0.98f, 1f, 1f);
                    }
                    break;

                default:
                    SetBoardBlind(0f);
                    boardTimerText.text = "X";
                    boardTimerText.color = notReadyMarkColor;
                    break;
            }
        }

        private static string ResolveNicknameForView(FiveSecondTimerPlayerState state)
        {
            LobbyNetworkState lobby = LobbyNetworkState.Instance;
            if (lobby != null && lobby.Players != null)
            {
                for (int i = 0; i < lobby.Players.Count; i++)
                {
                    LobbyPlayerState lobbyPlayer = lobby.Players[i];
                    if (lobbyPlayer.ClientId == state.ClientId && lobbyPlayer.PlayerName.Length > 0)
                        return lobbyPlayer.PlayerName.ToString();
                }
            }

            return state.DisplayName.ToString();
        }

        private void SetBoardBlind(float blindProgress)
        {
            if (boardBlindOverlayGroup != null)
                boardBlindOverlayGroup.alpha = blindProgress;

            if (boardBlindCurtain != null)
            {
                float scaleY = Mathf.SmoothStep(0f, 1f, blindProgress);
                boardBlindCurtain.localScale = new Vector3(1f, scaleY, 1f);
            }
        }

        private Color ResolveLampColor(FiveSecondTimerPhase phase, FiveSecondTimerPlayerState state)
        {
            return phase switch
            {
                FiveSecondTimerPhase.WaitingReady => state.IsReady ? readyLampColor : idleLampColor,
                FiveSecondTimerPhase.Countdown => readyLampColor,
                FiveSecondTimerPhase.Playing => state.HasSubmitted ? submittedLampColor : playingLampColor,
                FiveSecondTimerPhase.ResultReveal => state.IsRoundLoser || state.IsTimedOut
                    ? timedOutLampColor
                    : readyLampColor,
                FiveSecondTimerPhase.Ended => state.FinalRank == 1
                    ? readyLampColor
                    : (state.IsTimedOut ? timedOutLampColor : submittedLampColor),
                _ => idleLampColor
            };
        }

        private void ApplyLegacyVisualsIfPresent(
            Color slotColor,
            FiveSecondTimerPhase phase,
            FiveSecondTimerPlayerState state)
        {
            if (bodyRenderer != null)
                ApplySubMeshColor(bodyRenderer, 0, slotColor, false);

            if (pedestalRenderer != null)
            {
                Color pedColor = Color.Lerp(slotColor, new Color(0.12f, 0.14f, 0.20f, 1f), 0.55f);
                ApplySubMeshColor(pedestalRenderer, 0, pedColor, false);
            }

            if (indicatorRenderer != null)
                ApplySubMeshColor(indicatorRenderer, 0, ResolveLampColor(phase, state), false);
        }

        private void ApplySubMeshColor(Renderer targetRenderer, int subMeshIndex, Color color, bool emit)
        {
            if (targetRenderer == null || subMeshIndex < 0)
                return;

            if (subMeshIndex >= targetRenderer.sharedMaterials.Length)
                return;

            if (propertyBlock == null)
                propertyBlock = new MaterialPropertyBlock();

            targetRenderer.GetPropertyBlock(propertyBlock, subMeshIndex);
            propertyBlock.SetColor(BaseColorPropertyId, color);
            propertyBlock.SetColor(ColorPropertyId, color);
            if (emit)
                propertyBlock.SetColor(EmissionColorPropertyId, color * 1.4f);
            else
                propertyBlock.SetColor(EmissionColorPropertyId, Color.black);
            targetRenderer.SetPropertyBlock(propertyBlock, subMeshIndex);
        }
    }
}
