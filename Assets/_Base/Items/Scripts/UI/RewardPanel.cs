using System.Collections;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>미니게임이 끝난 뒤 아이템을 고르는 화면. 가방이 가득 차 있으면 바꿀 칸을 고르거나 버린다.</summary>
    public sealed class RewardPanel : MonoBehaviour
    {
        [SerializeField] private BoardItems items;
        [SerializeField] private CanvasGroup dim;
        [SerializeField] private RectTransform medal;
        [SerializeField] private Image medalImage;
        [SerializeField] private TextMeshProUGUI rankLabel, timer;
        [SerializeField] private RewardCard[] cards;

        [Header("가방이 가득 찼을 때")]
        [SerializeField] private RectTransform swapRow;
        [SerializeField] private ItemSlotView[] swapSlots;
        [SerializeField] private Button giveUpButton;

        private static readonly Color[] MedalColors =
        {
            new Color(1f, 0.79f, 0.2f), new Color(0.78f, 0.84f, 0.95f), new Color(0.93f, 0.6f, 0.36f), new Color(0.6f, 0.66f, 0.8f)
        };

        private BoardItemType[] options;
        private int ticket, picked;
        private float closesAt;
        private bool sent;

        private void Awake()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                int option = i;
                cards[i].button.onClick.AddListener(() => Pick(option));
            }
            for (int i = 0; i < swapSlots.Length; i++)
            {
                int slot = i;
                swapSlots[i].button.onClick.AddListener(() => Send(slot));
            }
            giveUpButton.onClick.AddListener(() => Send(BoardItems.GiveUp));
            dim.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            items.RewardOffered += Offer;
            items.RewardClosed += Hide;
        }

        private void OnDisable()
        {
            items.RewardOffered -= Offer;
            items.RewardClosed -= Hide;
        }

        private void Offer(int rank, BoardItemType[] offered, float seconds, int id)
        {
            options = offered;
            ticket = id;
            picked = -1;
            sent = false;
            closesAt = Time.unscaledTime + seconds;
            StopAllCoroutines();
            dim.gameObject.SetActive(true);
            swapRow.gameObject.SetActive(false);
            Tween.Alpha(dim, 0f, 1f, 0.15f);
            HaemulAudio.OneShot(HaemulAudio.Clips.reward, 0.55f);

            rankLabel.text = rank.ToString();
            medalImage.color = MedalColors[Mathf.Clamp(rank - 1, 0, MedalColors.Length - 1)];
            Tween.Scale(medal, 2.2f, 1f, 0.35f, Ease.OutBack);
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].gameObject.SetActive(i < offered.Length);
                if (i >= offered.Length) continue;
                cards[i].Place(new Vector2((i - (offered.Length - 1) * 0.5f) * 370f, 20f));
                cards[i].Deal(items.Catalog[offered[i]], 0.35f + i * 0.16f);
            }

            if (offered.Length == 1) StartCoroutine(TakeOnlyOne());
        }

        private IEnumerator TakeOnlyOne()
        {
            yield return new WaitForSecondsRealtime(1.9f);
            Pick(0);
        }

        private void Pick(int option)
        {
            if (sent || picked == option || option >= options.Length) return;
            picked = option;
            for (int i = 0; i < options.Length; i++) cards[i].SetPicked(i == option);

            if (!items.IsMyBagFull)
            {
                Send(BoardItems.NoSlot);
                return;
            }

            bool opening = !swapRow.gameObject.activeSelf;
            swapRow.gameObject.SetActive(true);
            for (int i = 0; i < swapSlots.Length; i++)
            {
                swapSlots[i].gameObject.SetActive(i < items.MyBag.Count);
                if (i >= items.MyBag.Count) continue;
                swapSlots[i].Show(items.Catalog[items.MyBag[i]].icon);
                swapSlots[i].SetState(false, true);
            }
            if (opening) Tween.Scale(swapRow, 0.5f, 1f, 0.25f, Ease.OutBack);
        }

        private void Send(int slot)
        {
            if (sent || picked < 0) return;
            sent = true;
            items.PickRewardRpc(ticket, picked, slot);
            swapRow.gameObject.SetActive(false);
            for (int i = 0; i < options.Length; i++)
                if (i != picked || slot == BoardItems.GiveUp) cards[i].Drop();
                else cards[i].Take();
            StartCoroutine(HideSoon());
        }

        private IEnumerator HideSoon()
        {
            yield return new WaitForSecondsRealtime(0.75f);
            Hide();
        }

        private void Hide()
        {
            StopAllCoroutines();
            dim.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (dim.gameObject.activeSelf) timer.text = sent ? "" : Mathf.CeilToInt(Mathf.Max(0f, closesAt - Time.unscaledTime)).ToString();
        }
    }
}
