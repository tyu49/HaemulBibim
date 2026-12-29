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
        [SerializeField] private float slotSpacing = 1.45f;
        [SerializeField] private Vector3 centerOffset = new Vector3(0f, 0f, -0.25f);
        [SerializeField] private bool hideEmptySeats = true;

        private readonly List<string> names = new(4);
        private readonly List<bool> readyStates = new(4);
        private readonly List<bool> hostStates = new(4);
        private readonly List<PlayerLook> looks = new(4); // 미리보기에서는 비어 있고 자리 색을 쓴다.

        private void Awake()
        {
            if (addButton != null) addButton.onClick.AddListener(AddPreviewPlayer);
            if (resetButton != null) resetButton.onClick.AddListener(ResetPreview);
            RefreshSeats();
        }

        public void SetPlayers(IReadOnlyList<string> displayNames)
        {
            SetPlayers(displayNames, null, null);
        }

        public void SetPlayers(
            IReadOnlyList<string> displayNames,
            IReadOnlyList<bool> isReadyList,
            IReadOnlyList<bool> isHostList,
            IReadOnlyList<PlayerLook> lookList = null)
        {
            names.Clear();
            readyStates.Clear();
            hostStates.Clear();
            looks.Clear();
            if (lookList != null) looks.AddRange(lookList);

            if (displayNames != null)
            {
                int count = Mathf.Min(seatsByArrival.Length, displayNames.Count);
                for (int i = 0; i < count; i++)
                {
                    names.Add(displayNames[i]);
                    readyStates.Add(isReadyList != null && i < isReadyList.Count && isReadyList[i]);
                    hostStates.Add(isHostList != null && i < isHostList.Count && isHostList[i]);
                }
            }

            RefreshSeats();
        }

        /// <summary>그 자리의 캐릭터가 뽀잉 튀어 올라 한 바퀴 돈다. 준비 취소는 반대 방향이다.</summary>
        public void PlayReadySpin(int seatIndex, bool ready)
        {
            if (seatIndex < 0 || seatIndex >= seatsByArrival.Length) return;
            Animator avatar = seatsByArrival[seatIndex].avatar;
            if (avatar == null || !avatar.isActiveAndEnabled) return;
            if (!avatar.TryGetComponent(out ReadySpin spin)) spin = avatar.gameObject.AddComponent<ReadySpin>();
            spin.Play(ready);
        }

        public void AddPreviewPlayer()
        {
            if (names.Count >= seatsByArrival.Length) return;
            names.Add($"플레이어 {names.Count + 1:00}");
            readyStates.Add(false);
            hostStates.Add(names.Count == 1);
            RefreshSeats();
        }

        public void ResetPreview()
        {
            names.Clear();
            readyStates.Clear();
            hostStates.Clear();
            looks.Clear();
            RefreshSeats();
        }

        private void RefreshSeats()
        {
            int activeCount = names.Count;

            for (int i = 0; i < seatsByArrival.Length; i++)
            {
                Seat seat = seatsByArrival[i];
                if (seat == null || seat.avatar == null) continue;

                bool occupied = i < activeCount;
                bool wasActive = seat.avatar.gameObject.activeSelf;

                Transform slotRoot = seat.avatar.transform.parent;
                if (slotRoot != null)
                {
                    slotRoot.gameObject.SetActive(occupied || !hideEmptySeats);
                    if (occupied && activeCount > 0)
                    {
                        float offsetIndex = i - (activeCount - 1) * 0.5f;
                        Vector3 localPos = slotRoot.localPosition;
                        localPos.x = centerOffset.x + offsetIndex * slotSpacing;
                        localPos.z = centerOffset.z;
                        slotRoot.localPosition = localPos;
                    }
                }

                seat.avatar.gameObject.SetActive(occupied);

                if (seat.nameLabel != null)
                {
                    Transform nameplateRoot = seat.nameLabel.rectTransform.parent;
                    if (nameplateRoot != null)
                    {
                        nameplateRoot.gameObject.SetActive(occupied || !hideEmptySeats);
                    }

                    if (occupied)
                    {
                        string baseName = !string.IsNullOrWhiteSpace(names[i])
                            ? names[i].Trim()
                            : $"플레이어 {i + 1:00}";
                        string hostTag = (i < hostStates.Count && hostStates[i]) ? "[방장] " : string.Empty;
                        string readyTag = (i < readyStates.Count && readyStates[i]) ? " ✓" : string.Empty;
                        seat.nameLabel.text = $"{hostTag}{baseName}{readyTag}";
                        seat.nameLabel.color = (i < readyStates.Count && readyStates[i])
                            ? new Color(0.50f, 0.96f, 0.68f, 1f)
                            : Color.white;
                    }
                    else
                    {
                        seat.nameLabel.text = "빈자리";
                        seat.nameLabel.color = Color.white;
                    }
                }

                if (!occupied) continue;

                if (!wasActive) seat.avatar.Play(seat.pose, 0, 0f);
                if (seat.avatar.TryGetComponent(out BoardPlayerMotion motion))
                {
                    // 앞사람이 나가면 자리가 당겨지므로 매번 다시 입힌다.
                    if (i < looks.Count) PlayerLookView.Apply(motion, looks[i]);
                    else if (!wasActive) motion.SetColors(seat.color, new Color(.015f, .019f, .027f));
                }
            }

            if (countLabel != null)
                countLabel.text = $"{names.Count} / {seatsByArrival.Length}";
            if (addButton != null)
                addButton.interactable = names.Count < seatsByArrival.Length;
            if (resetButton != null)
                resetButton.interactable = names.Count > 0;
            UpdateNameplates();
        }

        private void LateUpdate() => UpdateNameplates();

        private void UpdateNameplates()
        {
            if (sceneCamera == null || nameLayer == null || seatsByArrival == null)
                return;

            for (int i = 0; i < seatsByArrival.Length; i++)
            {
                Seat seat = seatsByArrival[i];
                if (seat == null || seat.nameAnchor == null || seat.nameLabel == null)
                    continue;

                Transform nameplateRoot = seat.nameLabel.rectTransform.parent;
                if (nameplateRoot == null || !nameplateRoot.gameObject.activeSelf)
                    continue;

                Vector3 screenPoint = sceneCamera.WorldToScreenPoint(seat.nameAnchor.position);
                if (screenPoint.z > 0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    nameLayer, screenPoint, null, out Vector2 localPoint))
                {
                    nameplateRoot.GetComponent<RectTransform>().anchoredPosition = localPoint;
                }
            }
        }
    }
}
