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
        [SerializeField] private RectTransform runIcon;
        [SerializeField] private CanvasGroup stamina;
        [SerializeField] private Image staminaFill;
        [SerializeField] private Vector3 staminaOffset = new(0f, -0.57f, -0.75f);
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip tiredSound;
        [SerializeField] private Color staminaFull = new(0.36f, 0.86f, 0.42f), staminaLow = new(1f, 0.72f, 0.16f);
        [SerializeField] private MiniGameRankList ranks;
        [SerializeField] private GameObject retry;
        [SerializeField] private Color calm = new(1f, 0.95f, 0.72f), hurry = new(1f, 0.3f, 0.25f);

        private float staminaWidth;
        private bool wasTired, wasRunning;
        private int shownNumber, shownFuse, shownHolder = BombPassMatchRules.InvalidParticipantId;

        private void Awake()
        {
            controls.alpha = 0f;
            stamina.alpha = 0f;
            staminaWidth = staminaFill.rectTransform.sizeDelta.x;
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

        // 내 말 발밑의 스태미나. 다른 사람이 지친 것은 땀과 느린 걸음으로 보인다.
        private void FollowStamina()
        {
            BombPassParticipant mine = controller.CurrentPhase == BombPassPhase.Playing ? controller.GetParticipant(controller.LocalParticipantId) : null;
            bool shown = mine != null && mine.IsAlive;
            stamina.alpha = Mathf.MoveTowards(stamina.alpha, shown ? 1f : 0f, Time.deltaTime * 6f);
            if (!shown) return;

            stamina.transform.position = view.WorldToScreenPoint(mine.CenterPosition + staminaOffset);
            RectTransform fill = staminaFill.rectTransform;
            float height = fill.sizeDelta.y;
            fill.sizeDelta = new Vector2(Mathf.Lerp(height, staminaWidth, mine.Stamina), height);
            bool blink = mine.IsTired && Mathf.Repeat(Time.time * 6f, 1f) < 0.5f;
            staminaFill.color = blink ? Color.white : mine.IsTired ? hurry : Color.Lerp(staminaLow, staminaFull, mine.Stamina * 1.6f - 0.3f);

            if (mine.IsTired && !wasTired)
            {
                source.PlayOneShot(tiredSound);
                Tween.CompleteAll(stamina.transform);
                Tween.PunchScale(stamina.transform, Vector3.one * 0.5f, 0.4f, 8f);
            }
            wasTired = mine.IsTired;

            bool running = mine.Gait == BombPassGait.Run;
            if (running && !wasRunning)
            {
                Tween.StopAll(runIcon);
                Tween.Scale(runIcon, 0.78f, 1f, 0.15f);
            }
            wasRunning = running;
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
            FollowStamina();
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
