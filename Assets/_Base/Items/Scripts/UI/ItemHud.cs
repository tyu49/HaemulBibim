using System.Collections.Generic;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 왼쪽 가운데의 내 가방, 고른 아이템의 설명과 쓰기 버튼, 다시 굴리기 창, 모서리마다 걸린 효과 표시.
    /// 숫자 1~3으로도 고를 수 있다.
    /// </summary>
    public sealed class ItemHud : MonoBehaviour
    {
        [SerializeField] private BoardItems items;
        [SerializeField] private RectTransform bar;
        [SerializeField] private ItemSlotView[] slots;

        [Header("고른 아이템")]
        [SerializeField] private RectTransform detail;
        [SerializeField] private TextMeshProUGUI detailName, detailEffect;
        [SerializeField] private Button useButton;
        [SerializeField] private RectTransform faceRow;
        [SerializeField] private PlayerFace[] faces;
        [SerializeField] private float detailHeight = 176f, detailHeightWithActions = 306f;

        [Header("다시 굴리기")]
        [SerializeField] private RectTransform reroll;
        [SerializeField] private TextMeshProUGUI rerollSum;
        [SerializeField] private Button rerollButton, keepButton;
        [SerializeField] private Image rerollTime;

        [Header("걸린 효과 (자리 순서대로)")]
        [SerializeField] private EffectBadges[] badges;

        private const int Stale = -2;

        private int selected = -1, shown = Stale;
        private readonly Vector3[] moneyCorners = new Vector3[4];
        private bool rerollSent;
        private float rerollStarted;

        private BoardTurnManager Board => items.Board;
        private ulong Me => items.NetworkManager.LocalClientId;

        private Canvas canvas;
        private TaxiPanel taxi;

        private void Awake()
        {
            canvas = bar.GetComponentInParent<Canvas>(true);
            taxi = TaxiPanel.Create(Board, useButton.image, detailName.font, () => items.CanUse(BoardItemType.Taxi, Me, Me), tile => items.UseTaxiRpc(tile));
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = i;
                slots[i].button.onClick.AddListener(() => Select(slot));
            }
            foreach (PlayerFace face in faces) face.button.onClick.AddListener(() => Use(face.ClientId));
            useButton.onClick.AddListener(() => Use(Me));
            rerollButton.onClick.AddListener(Reroll);
            keepButton.onClick.AddListener(Keep);
            detail.gameObject.SetActive(false);
            reroll.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            items.Changed += Refresh;
            Board.StateChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            items.Changed -= Refresh;
            Board.StateChanged -= Refresh;
        }

        private bool IsPlaying => items.IsSpawned && Board.IsSpawned &&
            Board.Phase.Value != BoardTurnPhase.Waiting && Board.Phase.Value != BoardTurnPhase.MapChange;

        private void Refresh()
        {
            bool playing = IsPlaying;
            bar.gameObject.SetActive(playing);
            foreach (EffectBadges badge in badges) badge.gameObject.SetActive(false);
            if (!playing)
            {
                selected = -1;
                reroll.gameObject.SetActive(false);
                ShowDetail(-1);
                return;
            }

            if (selected >= items.MyBag.Count) selected = -1;
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].gameObject.SetActive(i < items.BagSize);
                bool has = i < items.MyBag.Count;
                slots[i].Show(has ? items.Catalog[items.MyBag[i]].icon : null);
                slots[i].button.interactable = has;
                slots[i].SetState(i == selected, has && IsUsable(items.MyBag[i]));
            }

            foreach (BoardTurnPlayer player in Board.Players)
                if (player.Slot < badges.Length) badges[player.Slot].Show(items.EffectsOf(player.ClientId));

            RefreshReroll();
            shown = Stale; // 상대나 단계가 바뀌었을 수 있으니 설명도 다시 그린다.
        }

        /// <summary>한 명에게라도 쓸 수 있는지</summary>
        private bool IsUsable(BoardItemType type)
        {
            if (!items.Catalog[type].targeted) return items.CanUse(type, Me, Me);
            foreach (BoardTurnPlayer player in Board.Players)
                if (items.CanUse(type, Me, player.ClientId)) return true;
            return false;
        }

        // ---------- 고르고 쓰기 ----------

        private void Select(int slot)
        {
            // 버튼이 선택된 채로 남으면 Space가 주사위와 버튼을 같이 누른다.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (slot >= items.MyBag.Count) return;
            selected = selected == slot ? -1 : slot;
            Refresh();
        }

        private void Use(ulong target)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (selected < 0 || selected >= items.MyBag.Count) return;
            BoardItemType type = items.MyBag[selected];
            if (!items.CanUse(type, Me, target)) return;
            if (type == BoardItemType.Taxi) OpenTaxi();
            else items.UseRpc(selected, type, target);
            selected = -1;
            Refresh();
        }

        private void OpenTaxi()
        {
            if (items.TryGetPlayer(Me, out BoardTurnPlayer player)) taxi.Open(player.Tile);
        }

        private void ShowDetail(int slot)
        {
            if (shown == slot) return;
            bool opening = !detail.gameObject.activeSelf;
            shown = slot;
            detail.gameObject.SetActive(slot >= 0);
            if (slot < 0) return;

            BoardItemType type = items.MyBag[slot];
            ItemCatalog.Entry entry = items.Catalog[type];
            detailName.text = entry.name;
            detailEffect.text = entry.Wrapped;

            bool usable = IsUsable(type), picked = slot == selected && usable;
            useButton.gameObject.SetActive(picked && !entry.targeted);
            faceRow.gameObject.SetActive(picked && entry.targeted);
            detail.sizeDelta = new Vector2(detail.sizeDelta.x, picked ? detailHeightWithActions : detailHeight);
            if (picked && entry.targeted)
            {
                int used = 0;
                foreach (BoardTurnPlayer player in Board.Players)
                {
                    if (player.ClientId == Me || used == faces.Length) continue;
                    faces[used].Show(items, player.ClientId);
                    faces[used++].SetUsable(items.CanUse(type, Me, player.ClientId));
                }
                for (; used < faces.Length; used++) faces[used].gameObject.SetActive(false);
            }
            if (opening) Tween.Scale(detail, 0.6f, 1f, 0.2f, Ease.OutBack);
        }

        private void Update()
        {
            // 미니게임이 보드 화면을 숨긴 동안 숫자키를 받으면 경마장 입력칸의 선택이 풀려 1, 2, 3을 적을 수 없다.
            if (!bar.gameObject.activeSelf || !canvas.enabled) return;

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) Select(0);
                if (keyboard.digit2Key.wasPressedThisFrame) Select(1);
                if (keyboard.digit3Key.wasPressedThisFrame) Select(2);
                if (reroll.gameObject.activeSelf && keyboard.spaceKey.wasPressedThisFrame) Keep();
            }

            int show = selected;
            for (int i = 0; i < items.MyBag.Count && i < slots.Length; i++)
                if (slots[i].hover.IsHovered && selected < 0) show = i;
            ShowDetail(show);

            if (reroll.gameObject.activeSelf)
                rerollTime.rectTransform.localScale = new Vector3(Mathf.Clamp01(Board.RemainingSeconds / Mathf.Max(0.1f, rerollStarted)), 1f, 1f);
        }

        private void LateUpdate()
        {
            for (int slot = 0; slot < badges.Length; slot++)
            {
                if (!badges[slot].gameObject.activeSelf) continue;
                items.Corners.MoneyOf(slot).GetWorldCorners(moneyCorners);
                bool left = slot % 2 == 0;
                float gap = 12f * transform.lossyScale.x;
                badges[slot].transform.position = new Vector3(left ? moneyCorners[2].x + gap : moneyCorners[0].x - gap, (moneyCorners[0].y + moneyCorners[2].y) * 0.5f, 0f);
            }
        }

        // ---------- 다시 굴리기 ----------

        private void RefreshReroll()
        {
            bool open = Board.IsMyTurn && Board.Phase.Value == BoardTurnPhase.Reroll;
            if (!open)
            {
                rerollSent = false;
                reroll.gameObject.SetActive(false);
                return;
            }
            rerollSum.text = Board.Remaining.Value.ToString();
            if (reroll.gameObject.activeSelf || rerollSent) return;
            rerollStarted = Board.RemainingSeconds;
            reroll.gameObject.SetActive(true);
            Tween.Scale(reroll, 0.5f, 1f, 0.25f, Ease.OutBack);
        }

        private void Reroll()
        {
            for (int i = 0; i < items.MyBag.Count; i++)
            {
                if (items.MyBag[i] != BoardItemType.Reroll) continue;
                if (CloseReroll()) items.UseRpc(i, BoardItemType.Reroll, Me);
                return;
            }
        }

        private void Keep()
        {
            if (CloseReroll()) Board.KeepRollRpc();
        }

        private bool CloseReroll()
        {
            if (rerollSent) return false;
            rerollSent = true;
            reroll.gameObject.SetActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            return true;
        }
    }
}
