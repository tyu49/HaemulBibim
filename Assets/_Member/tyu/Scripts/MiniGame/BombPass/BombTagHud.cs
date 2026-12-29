using System;
using System.Collections.Generic;
using System.Linq;
using HaemulBibim.Tyu.MiniGame.Ui;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    /// <summary>폭탄 돌리기 화면. 위쪽의 이름표, 폭탄 든 사람 머리 위의 초, 시작 숫자, 조작 아이콘, 순위를 맡는다.</summary>
    public sealed class BombTagHud : MonoBehaviour
    {
        [Serializable]
        private struct Tag
        {
            public CanvasGroup group;
            public Image body;
            public TextMeshProUGUI playerName;
            public RectTransform bomb;
        }

        [SerializeField] private BombPassGameController controller;
        [SerializeField] private Camera view;
        [SerializeField] private Tag[] tags;
        [SerializeField] private RectTransform fuse;
        [SerializeField] private TextMeshProUGUI fuseSeconds;
        [SerializeField] private Vector3 fuseOffset = new(0f, 1.38f, 0f);
        [SerializeField] private float hurrySeconds = 5f;
        [SerializeField] private TextMeshProUGUI number;
        [SerializeField] private CanvasGroup controls;
        [SerializeField] private RectTransform slapIcon;
        [SerializeField] private MiniGameRankList ranks;
        [SerializeField] private GameObject retry;
        [SerializeField] private Color calm = new(1f, 0.95f, 0.72f), hurry = new(1f, 0.3f, 0.25f);

        private int shownNumber, shownFuse, shownHolder = BombPassMatchRules.InvalidParticipantId;

        private void Awake()
        {
            controls.alpha = 0f;
            number.text = string.Empty;
            fuse.gameObject.SetActive(false);
            retry.SetActive(false);
            foreach (Tag tag in tags) tag.group.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            controller.StateChanged += Refresh;
            controller.SlapSwingPerformed += OnSlap;
            controller.MatchFinished += OnFinished;
            Refresh();
        }

        private void OnDisable()
        {
            controller.StateChanged -= Refresh;
            controller.SlapSwingPerformed -= OnSlap;
            controller.MatchFinished -= OnFinished;
        }

        private void Refresh()
        {
            IReadOnlyList<BombPassParticipant> people = controller.ActiveParticipants;
            for (int i = 0; i < tags.Length; i++)
            {
                bool used = i < people.Count;
                tags[i].group.gameObject.SetActive(used);
                if (!used) continue;
                BombPassParticipant person = people[i];
                tags[i].group.alpha = person.IsAlive ? 1f : 0.35f;
                tags[i].body.color = person.BodyColor;
                tags[i].playerName.text = person.DisplayName;
                tags[i].playerName.fontStyle = person.IsAlive ? FontStyles.Normal : FontStyles.Strikethrough;
            }
        }

        private void OnSlap(BombPassParticipant person)
        {
            if (person.ParticipantId != controller.LocalParticipantId) return;
            Tween.StopAll(slapIcon);
            Tween.Scale(slapIcon, 0.78f, 1f, 0.15f);
        }

        private void OnFinished(IReadOnlyList<BombPassRankingEntry> rankings)
        {
            ranks.Show(rankings.Select(entry => new MiniGameRankList.Place(entry.Rank, entry.DisplayName, controller.GetParticipant(entry.ParticipantId).BodyColor)));
            retry.SetActive(!controller.IsOnline);
        }

        private void Update()
        {
            BombPassPhase phase = controller.CurrentPhase;
            bool playing = phase == BombPassPhase.Playing;
            controls.alpha = Mathf.MoveTowards(controls.alpha, playing || phase == BombPassPhase.Countdown ? 1f : 0f, Time.deltaTime * 4f);
            ShowNumber(phase == BombPassPhase.Countdown ? Mathf.Max(1, Mathf.CeilToInt(controller.PhaseRemainingTime)) : 0);
            ShowHolder(playing ? controller.BombHolderId : BombPassMatchRules.InvalidParticipantId);

            if (!retry.activeSelf || Keyboard.current?.spaceKey.wasPressedThisFrame != true) return;
            retry.SetActive(false);
            ranks.Hide();
            controller.RestartMatch();
        }

        private void ShowNumber(int value)
        {
            if (shownNumber == value) return;
            shownNumber = value;
            number.text = value > 0 ? value.ToString() : string.Empty;
            if (value > 0) Tween.Scale(number.transform, 2f, 1f, 0.2f, Ease.OutQuad);
        }

        private void ShowHolder(int holder)
        {
            if (shownHolder == holder) return;
            shownHolder = holder;
            for (int i = 0; i < tags.Length; i++)
            {
                bool holds = i < controller.ActiveParticipants.Count && controller.ActiveParticipants[i].ParticipantId == holder;
                tags[i].bomb.gameObject.SetActive(holds);
                if (holds) Tween.Scale(tags[i].bomb, 2.2f, 1f, 0.25f, Ease.OutBack);
            }
        }

        // 말이 움직인 다음에 따라간다.
        private void LateUpdate()
        {
            BombPassParticipant holder = controller.CurrentPhase == BombPassPhase.Playing ? controller.GetParticipant(controller.BombHolderId) : null;
            bool shown = holder != null && holder.IsAlive;
            fuse.gameObject.SetActive(shown);
            if (!shown) return;

            fuse.position = view.WorldToScreenPoint(holder.CenterPosition + fuseOffset);
            float left = controller.BombRemainingTime;
            bool hurried = left <= hurrySeconds;
            int seconds = Mathf.Max(1, Mathf.CeilToInt(left));
            fuseSeconds.text = seconds.ToString();
            fuseSeconds.color = hurried ? hurry : calm;
            if (seconds == shownFuse) return;
            shownFuse = seconds;
            Tween.CompleteAll(fuse);
            if (hurried) Tween.PunchScale(fuse, Vector3.one * 0.6f, 0.3f, 5f);
        }
    }
}
