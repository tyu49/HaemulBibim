using System.Collections.Generic;
using HaemulBibim.Tyu.MiniGame.Ui;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    /// <summary>5초 감각 화면. 누를 수 있을 때만 뜨는 버저 아이콘, 시작 숫자, 전원 동점 표시, 순위를 맡는다. 기록은 무대의 전광판이 보여 준다.</summary>
    public sealed class FiveTimerHud : MonoBehaviour
    {
        [SerializeField] private FiveSecondTimerGameController controller;
        [SerializeField] private CanvasGroup press;
        [SerializeField] private RectTransform pressIcon;
        [SerializeField] private TextMeshProUGUI number;
        [Tooltip("모두 동점이라 다시 한다는 표시")]
        [SerializeField] private RectTransform tied;
        [SerializeField] private CanvasGroup flash;
        [SerializeField] private MiniGameRankList ranks;

        private FiveSecondTimerPhase shownPhase;
        private int shownNumber;
        private bool shownRanks;

        private void Awake()
        {
            press.alpha = flash.alpha = 0f;
            number.text = string.Empty;
            tied.gameObject.SetActive(false);
        }

        private void Update()
        {
            FiveSecondTimerPhase phase = controller.CurrentPhase;
            press.alpha = Mathf.MoveTowards(press.alpha, controller.CanPress ? 1f : 0f, Time.deltaTime * 8f);
            // 시계가 숨은 동안 박자를 알려 주지 않도록 경기 중에는 움직이지 않는다.
            pressIcon.localScale = Vector3.one * (phase == FiveSecondTimerPhase.WaitingReady ? 1f + 0.06f * Mathf.Sin(Time.time * 6f) : 1f);
            ShowNumber(phase == FiveSecondTimerPhase.Countdown ? Mathf.Max(1, Mathf.CeilToInt(controller.CountdownRemainingSeconds)) : 0);

            if (phase == FiveSecondTimerPhase.Ended && !shownRanks) TryShowRanks();
            if (phase == shownPhase) return;
            shownPhase = phase;
            if (phase == FiveSecondTimerPhase.Playing) Tween.Alpha(flash, 0.45f, 0f, 0.35f);
            tied.gameObject.SetActive(phase == FiveSecondTimerPhase.ResultReveal && controller.IsAllTiedThisRound.Value);
            if (tied.gameObject.activeSelf) Tween.Scale(tied, 0f, 1f, 0.3f, Ease.OutBack);
        }

        private void ShowNumber(int value)
        {
            if (shownNumber == value) return;
            shownNumber = value;
            number.text = value > 0 ? value.ToString() : string.Empty;
            if (value > 0) Tween.Scale(number.transform, 2f, 1f, 0.2f, Ease.OutQuad);
        }

        // 참가자 목록은 단계보다 늦게 도착할 수 있어 등수가 다 찰 때까지 기다린다.
        private void TryShowRanks()
        {
            var places = new List<MiniGameRankList.Place>();
            for (int i = 0; i < controller.Players.Count; i++)
            {
                FiveSecondTimerPlayerState player = controller.Players[i];
                if (player.FinalRank == 0) return;
                places.Add(new MiniGameRankList.Place(player.FinalRank, player.DisplayName.ToString(), FiveSecondTimerGameController.BodyColorOf(player.ClientId, i)));
            }
            shownRanks = true;
            ranks.Show(places);
        }
    }
}
