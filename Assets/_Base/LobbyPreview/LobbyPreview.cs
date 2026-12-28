using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    public sealed class LobbyPreview : MonoBehaviour
    {
        [Serializable]
        private sealed class Seat
        {
            public Animator avatar;
            public Transform nameAnchor;
            public Text nameLabel;
            public string pose;
            public Color color = Color.white;
        }

        [SerializeField] private Camera sceneCamera;
        [SerializeField] private RectTransform nameLayer;
        [SerializeField] private Seat[] seatsByArrival; // Lobby02, Lobby01, Lobby03, Lobby04.
        [SerializeField] private Button addButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private Text countLabel;

        private readonly List<string> names = new(4);

        private void Awake()
        {
            addButton.onClick.AddListener(AddPreviewPlayer);
            resetButton.onClick.AddListener(ResetPreview);
            RefreshSeats();
        }

        /// <summary>Apply the current display names in server arrival order.</summary>
        public void SetPlayers(IReadOnlyList<string> displayNames)
        {
            names.Clear();
            if (displayNames != null)
            {
                int count = Mathf.Min(seatsByArrival.Length, displayNames.Count);
                for (int i = 0; i < count; i++)
                    names.Add(displayNames[i]);
            }

            RefreshSeats();
        }

        public void AddPreviewPlayer()
        {
            if (names.Count >= seatsByArrival.Length) return;
            names.Add($"플레이어 {names.Count + 1:00}");
            RefreshSeats();
        }

        public void ResetPreview()
        {
            names.Clear();
            RefreshSeats();
        }

        private void RefreshSeats()
        {
            for (int i = 0; i < seatsByArrival.Length; i++)
            {
                Seat seat = seatsByArrival[i];
                bool occupied = i < names.Count;
                bool wasActive = seat.avatar.gameObject.activeSelf;
                seat.avatar.gameObject.SetActive(occupied);
                seat.nameLabel.text = occupied && !string.IsNullOrWhiteSpace(names[i])
                    ? names[i].Trim()
                    : occupied ? $"플레이어 {i + 1:00}" : "빈자리";

                if (occupied && !wasActive)
                {
                    seat.avatar.Play(seat.pose, 0, 0f);
                    seat.avatar.GetComponent<BoardPlayerMotion>().SetColors(seat.color, new Color(.015f, .019f, .027f));
                }
            }

            countLabel.text = $"{names.Count} / {seatsByArrival.Length}";
            addButton.interactable = names.Count < seatsByArrival.Length;
            resetButton.interactable = names.Count > 0;
            UpdateNameplates();
        }

        private void LateUpdate() => UpdateNameplates();

        private void UpdateNameplates()
        {
            foreach (Seat seat in seatsByArrival)
            {
                Vector3 screenPoint = sceneCamera.WorldToScreenPoint(seat.nameAnchor.position);
                if (screenPoint.z > 0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    nameLayer, screenPoint, null, out Vector2 localPoint))
                {
                    seat.nameLabel.rectTransform.parent.GetComponent<RectTransform>().anchoredPosition = localPoint;
                }
            }
        }
    }
}
