using System;
using HaemulBibim.Board;
using PrimeTween;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace HaemulBibim.ArmWrestle
{
    /// <summary>구경하는 사람이 B키로 여닫는 이모트 목록. 보드의 목록(EmotePanel)은 보드와 함께 숨으므로 따로 둔다.</summary>
    public sealed class ArmWrestleEmotePanel : MonoBehaviour
    {
        [SerializeField] private EmoteCatalog catalog;
        [SerializeField] private RectTransform panel;
        [SerializeField] private EmoteChoice template;
        [SerializeField] private EmoteChoice stopChoice;
        [SerializeField] private float slide = 620f;

        private Vector2 home;
        private bool isOpen;

        /// <summary>구경하는 동안에만 열린다.</summary>
        public bool CanOpen { get; set; }
        public EmoteCatalog Catalog => catalog;
        public event Action<byte> Picked;

        private void Awake()
        {
            home = panel.anchoredPosition;
            for (int i = 0; i < catalog.Count; i++)
            {
                EmoteChoice choice = Instantiate(template, template.transform.parent);
                choice.name = $"Emote_{catalog[i].state}";
                choice.icon.sprite = catalog[i].icon;
                byte index = (byte)i;
                choice.button.onClick.AddListener(() => Pick(index));
                choice.gameObject.SetActive(true);
            }
            stopChoice.transform.SetAsLastSibling();
            stopChoice.button.onClick.AddListener(() => Pick(BoardEmotes.Stop));
            panel.gameObject.SetActive(false);
        }

        private void Pick(byte emote)
        {
            if (!isOpen) return;
            Picked?.Invoke(emote);
            SetOpen(false);
        }

        private void SetOpen(bool open)
        {
            if (isOpen == open) return;
            isOpen = open;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Tween.StopAll(panel);
            Vector2 away = home + Vector2.right * slide;
            if (open)
            {
                panel.gameObject.SetActive(true);
                Tween.UIAnchoredPosition(panel, away, home, 0.24f, Ease.OutBack);
            }
            else Tween.UIAnchoredPosition(panel, away, 0.18f, Ease.InQuad).OnComplete(panel.gameObject, target => target.SetActive(false));
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (!CanOpen) SetOpen(false);
            else if (keyboard?.bKey.wasPressedThisFrame == true) SetOpen(!isOpen);
            else if (keyboard?.escapeKey.wasPressedThisFrame == true) SetOpen(false);
        }
    }
}
