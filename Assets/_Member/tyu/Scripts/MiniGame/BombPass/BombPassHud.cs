using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    public sealed class BombPassHud : MonoBehaviour
    {
        [SerializeField] private BombPassGameController controller;
        [SerializeField] private Camera worldCamera;

        [Header("상단 HUD")]
        [SerializeField] private UnityEngine.UI.Text roundText;
        [SerializeField] private UnityEngine.UI.Text timerText;
        [SerializeField] private UnityEngine.UI.Text holderText;
        [SerializeField] private UnityEngine.UI.Text participantListText;

        [Header("머리 위 폭탄 타이머")]
        [SerializeField] private RectTransform overheadTimerRoot;
        [SerializeField] private UnityEngine.UI.Text overheadTimerText;
        [SerializeField] private Vector3 overheadWorldOffset = new Vector3(0f, 1.38f, 0f);
        [SerializeField] private float dangerThresholdSeconds = 5f;
        [SerializeField] private bool showDecimalOnOverheadTimer = false;

        [Header("중앙 알림 및 카운트다운")]
        [SerializeField] private GameObject centerBannerRoot;
        [SerializeField] private UnityEngine.UI.Text centerBannerText;

        [Header("결과 패널")]
        [SerializeField] private GameObject resultPanelRoot;
        [SerializeField] private UnityEngine.UI.Text resultRankingText;
        [SerializeField] private UnityEngine.UI.Button restartButton;
        [SerializeField] private UnityEngine.UI.Button[] playerCountButtons = new UnityEngine.UI.Button[3];

        private readonly StringBuilder listBuilder = new StringBuilder(256);
        private float toastRemaining;
        private string toastMessage = string.Empty;

        private void Awake()
        {
            if (restartButton != null)
                restartButton.onClick.AddListener(OnClickRestart);

            for (int i = 0; i < playerCountButtons.Length; i++)
            {
                UnityEngine.UI.Button button = playerCountButtons[i];
                if (button == null)
                    continue;

                int count = BombPassMatchRules.MinPlayers + i;
                button.onClick.AddListener(() => OnClickRestartWithCount(count));
            }

            if (worldCamera == null)
                worldCamera = Camera.main;

            if (resultPanelRoot != null)
                resultPanelRoot.SetActive(false);

            if (overheadTimerRoot != null)
                overheadTimerRoot.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (controller == null)
                return;

            controller.StateChanged += RefreshImmediate;
            controller.BombPassed += HandleBombPassed;
            controller.ParticipantEliminated += HandleParticipantEliminated;
            controller.MatchFinished += HandleMatchFinished;
            RefreshImmediate();
        }

        private void OnDisable()
        {
            if (controller == null)
                return;

            controller.StateChanged -= RefreshImmediate;
            controller.BombPassed -= HandleBombPassed;
            controller.ParticipantEliminated -= HandleParticipantEliminated;
            controller.MatchFinished -= HandleMatchFinished;
        }

        private void Update()
        {
            if (controller == null)
                return;

            if (toastRemaining > 0f)
            {
                toastRemaining = Mathf.Max(0f, toastRemaining - Time.deltaTime);
            }

            UpdateDynamicTexts();
        }

        private void LateUpdate()
        {
            UpdateOverheadBombTimer();
        }

        public void ShowResultPanel(IReadOnlyList<BombPassRankingEntry> rankings)
        {
            if (resultPanelRoot != null)
                resultPanelRoot.SetActive(true);

            if (resultRankingText == null || rankings == null)
                return;

            listBuilder.Clear();
            for (int i = 0; i < rankings.Count; i++)
            {
                BombPassRankingEntry entry = rankings[i];
                string suffix = entry.IsWinner ? " (생존 우승)" : $" ({entry.EliminatedRound}라운드 탈락)";
                listBuilder.Append(entry.Rank);
                listBuilder.Append("등  ");
                listBuilder.Append(entry.DisplayName);
                listBuilder.Append(suffix);
                if (i < rankings.Count - 1)
                    listBuilder.Append('\n');
            }

            resultRankingText.text = listBuilder.ToString();
        }

        private void RefreshImmediate()
        {
            if (controller == null)
                return;

            bool isFinished = controller.CurrentPhase == BombPassPhase.Finished;
            if (resultPanelRoot != null && !isFinished)
                resultPanelRoot.SetActive(false);

            UpdateParticipantList();
            UpdateDynamicTexts();
            UpdateOverheadBombTimer();
        }

        private void UpdateDynamicTexts()
        {
            BombPassPhase phase = controller.CurrentPhase;

            if (roundText != null)
            {
                roundText.text = $"라운드 {controller.CurrentRound} / {controller.TotalRounds}  ({controller.PlayerCount}인)";
            }

            if (timerText != null)
            {
                if (overheadTimerRoot != null)
                {
                    timerText.gameObject.SetActive(false);
                }
                else if (phase == BombPassPhase.Countdown)
                {
                    timerText.text = "준비 중";
                    timerText.color = Color.white;
                }
                else if (phase == BombPassPhase.Finished)
                {
                    timerText.text = "게임 종료";
                    timerText.color = new Color(0.45f, 0.92f, 0.6f, 1f);
                }
                else
                {
                    float remaining = controller.BombRemainingTime;
                    timerText.text = $"{remaining:0.0}초";
                    timerText.color = remaining <= dangerThresholdSeconds
                        ? new Color(1f, 0.35f, 0.3f, 1f)
                        : Color.white;
                }
            }

            if (holderText != null)
            {
                BombPassParticipant holder = controller.GetParticipant(controller.BombHolderId);
                holderText.text = holder != null
                    ? $"폭탄 보유: {holder.DisplayName}"
                    : "폭탄 대기 중";
            }

            UpdateCenterBanner(phase);
        }

        private void UpdateCenterBanner(BombPassPhase phase)
        {
            if (centerBannerRoot == null || centerBannerText == null)
                return;

            if (phase == BombPassPhase.Countdown)
            {
                int seconds = Mathf.Max(1, Mathf.CeilToInt(controller.PhaseRemainingTime));
                centerBannerRoot.SetActive(true);
                centerBannerText.text = seconds.ToString();
                return;
            }

            if (toastRemaining > 0f && !string.IsNullOrEmpty(toastMessage))
            {
                centerBannerRoot.SetActive(true);
                centerBannerText.text = toastMessage;
                return;
            }

            centerBannerRoot.SetActive(false);
        }

        private void UpdateOverheadBombTimer()
        {
            if (overheadTimerRoot == null || overheadTimerText == null || controller == null)
                return;

            if (controller.CurrentPhase != BombPassPhase.Playing)
            {
                if (overheadTimerRoot.gameObject.activeSelf)
                    overheadTimerRoot.gameObject.SetActive(false);
                return;
            }

            BombPassParticipant holder = controller.GetParticipant(controller.BombHolderId);
            if (holder == null || !holder.IsAlive)
            {
                if (overheadTimerRoot.gameObject.activeSelf)
                    overheadTimerRoot.gameObject.SetActive(false);
                return;
            }

            if (worldCamera == null)
                worldCamera = Camera.main;

            if (worldCamera == null)
                return;

            Vector3 screenPos = worldCamera.WorldToScreenPoint(holder.CenterPosition + overheadWorldOffset);
            if (screenPos.z <= 0f)
            {
                if (overheadTimerRoot.gameObject.activeSelf)
                    overheadTimerRoot.gameObject.SetActive(false);
                return;
            }

            if (!overheadTimerRoot.gameObject.activeSelf)
                overheadTimerRoot.gameObject.SetActive(true);

            overheadTimerRoot.position = screenPos;

            float remaining = Mathf.Max(0f, controller.BombRemainingTime);
            string formatted = showDecimalOnOverheadTimer
                ? remaining.ToString("0.0")
                : Mathf.Max(1, Mathf.CeilToInt(remaining)).ToString();

            if (overheadTimerText.text != formatted)
                overheadTimerText.text = formatted;

            bool isDanger = remaining <= dangerThresholdSeconds;
            overheadTimerText.color = isDanger
                ? new Color(1f, 0.24f, 0.20f, 1f)
                : new Color(1f, 0.95f, 0.72f, 1f);

            float scale = isDanger
                ? 1.08f + 0.10f * Mathf.Abs(Mathf.Sin(Time.time * 7f))
                : 1f;
            overheadTimerRoot.localScale = Vector3.one * scale;
        }

        private void UpdateParticipantList()
        {
            if (participantListText == null || controller == null)
                return;

            IReadOnlyList<BombPassParticipant> participants = controller.ActiveParticipants;
            int holderId = controller.BombHolderId;

            listBuilder.Clear();
            for (int i = 0; i < participants.Count; i++)
            {
                BombPassParticipant participant = participants[i];
                listBuilder.Append(participant.DisplayName);
                listBuilder.Append(" : ");

                if (!participant.IsAlive)
                    listBuilder.Append("탈락");
                else if (participant.ParticipantId == holderId)
                    listBuilder.Append("폭탄 보유!");
                else
                    listBuilder.Append("생존");

                if (i < participants.Count - 1)
                    listBuilder.Append('\n');
            }

            participantListText.text = listBuilder.ToString();
        }

        private void HandleBombPassed(BombPassParticipant from, BombPassParticipant to)
        {
            toastMessage = $"{from.DisplayName} → {to.DisplayName} 전달!";
            toastRemaining = 0.8f;
            UpdateParticipantList();
        }

        private void HandleParticipantEliminated(BombPassParticipant participant, int rank)
        {
            toastMessage = $"{participant.DisplayName} 폭발! ({rank}등)";
            toastRemaining = 1.4f;
            UpdateParticipantList();
        }

        private void HandleMatchFinished(IReadOnlyList<BombPassRankingEntry> rankings)
        {
            toastRemaining = 0f;
            ShowResultPanel(rankings);
            UpdateParticipantList();
        }

        private void OnClickRestart()
        {
            toastRemaining = 0f;
            controller?.RestartMatch();
        }

        private void OnClickRestartWithCount(int count)
        {
            toastRemaining = 0f;
            controller?.StartMatch(count);
        }
    }
}
