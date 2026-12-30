using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>
    /// B키로 여닫는 이모트 목록. 오른쪽에 붙어 있고 주사위(Space)와 갈림길 화살표 입력은 그대로 통과한다.
    /// 고르면 닫히고, 내가 갈림길을 고를 차례가 되면 화살표를 가리지 않게 저절로 닫힌다.
    /// </summary>
    public sealed class EmotePanel : MonoBehaviour
    {
        [SerializeField] private BoardEmotes emotes;
        [SerializeField] private RectTransform panel;
        [SerializeField] private CanvasGroup choices;
        [SerializeField] private EmoteChoice template;
        [SerializeField] private EmoteChoice stopChoice;
        [SerializeField] private float slide = 620f;
        [SerializeField] private float slideTime = 0.24f;

        private readonly List<Transform> buttons = new List<Transform>();
        private Vector2 home;
        private float shown;
        private bool wasChoosing;

        public bool IsOpen { get; private set; }

        private void Awake()
        {
            home = panel.anchoredPosition;
            for (int i = 0; i < emotes.Catalog.Count; i++)
            {
                EmoteCatalog.Entry entry = emotes.Catalog[i];
                EmoteChoice choice = Instantiate(template, template.transform.parent);
                choice.name = $"Emote_{entry.state}";
                choice.icon.sprite = entry.icon;
                byte index = (byte)i;
                choice.button.onClick.AddListener(() => Pick(index));
                choice.gameObject.SetActive(true);
                buttons.Add(choice.transform);
            }

            stopChoice.transform.SetAsLastSibling();
            stopChoice.button.onClick.AddListener(() => Pick(BoardEmotes.Stop));
            buttons.Add(stopChoice.transform);
            FitGrid();
            panel.gameObject.SetActive(false);
        }

        private void FitGrid()
        {
            if (!template.transform.parent.TryGetComponent(out GridLayoutGroup grid) ||
                grid.constraint != GridLayoutGroup.Constraint.FixedColumnCount) return;
            int rows = Mathf.CeilToInt((float)buttons.Count / grid.constraintCount);
            float available = ((RectTransform)grid.transform).rect.height - grid.padding.vertical
                - (rows - 1) * grid.spacing.y;
            if (available >= rows * grid.cellSize.y || available <= 0f) return;
            grid.cellSize *= available / (rows * grid.cellSize.y);
            grid.childAlignment = TextAnchor.UpperCenter;
        }

        private void Pick(byte emote)
        {
            emotes.Request(emote);
            SetOpen(false);
        }

        public void Close()
        {
            if (IsOpen) SetOpen(false);
        }

        public void Toggle() => SetOpen(!IsOpen);

        private void SetOpen(bool open)
        {
            IsOpen = open;
            // 버튼이 선택된 채로 남으면 Space가 주사위와 버튼을 같이 누른다.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private void Update()
        {
            bool ready = emotes.IsReady;
            if (!ready) IsOpen = false;
            else if (!BoardSettingsMenu.IsOpen && Keyboard.current != null)
            {
                if (Keyboard.current.bKey.wasPressedThisFrame) Toggle();
                else if (IsOpen && Keyboard.current.escapeKey.wasPressedThisFrame) SetOpen(false);
            }

            bool choosing = emotes.IsChoosingBranch;
            if (choosing && !wasChoosing) IsOpen = false;
            wasChoosing = choosing;

            Slide();
            choices.interactable = emotes.CanUse;
            choices.alpha = emotes.CanUse ? 1f : 0.45f;
        }

        private void Slide()
        {
            shown = Mathf.MoveTowards(shown, IsOpen ? 1f : 0f, Time.unscaledDeltaTime / slideTime);
            if (panel.gameObject.activeSelf != shown > 0f) panel.gameObject.SetActive(shown > 0f);
            if (shown <= 0f) return;

            // 닫히는 동안에는 화살표를 가리지 않게 클릭을 통과시킨다.
            choices.blocksRaycasts = IsOpen;
            float t = shown - 1f;
            panel.anchoredPosition = home + new Vector2((2f * -t * t * t - t * t) * slide, 0f);
            for (int i = 0; i < buttons.Count; i++)
            {
                float pop = Mathf.Clamp01(shown * 2.2f - i * 0.1f) - 1f;
                buttons[i].localScale = Vector3.one * Mathf.Max(0f, 1f + 2.7f * pop * pop * pop + 1.7f * pop * pop);
            }
        }
    }
}
