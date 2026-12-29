using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>백화점 창. 진열대에서 고르면 사고, 내 가방에서 고르면 판다.</summary>
    public sealed class ShopPanel : FacilityPanel
    {
        private static readonly Color Buy = new Color(1f, 0.76f, 0.16f), Sell = new Color(0.31f, 0.78f, 0.4f), Off = new Color(0.6f, 0.62f, 0.68f);

        [SerializeField] private BoardShop shop;
        [Tooltip("BoardItemType 순서")]
        [SerializeField] private ItemSlotView[] shelf;
        [SerializeField] private ItemSlotView[] bag;

        [Header("고른 물건")]
        [SerializeField] private Image icon;
        [SerializeField] private TextMeshProUGUI nameLabel, effectLabel, priceLabel;
        [SerializeField] private Button dealButton;
        [SerializeField] private Image dealImage;

        private int shelfPick, bagPick = -1;

        protected override BoardFacility Facility => shop;

        protected override void Awake()
        {
            base.Awake();
            for (int i = 0; i < shelf.Length; i++)
            {
                int index = i;
                shelf[i].button.onClick.AddListener(() => Choose(index, -1));
            }
            for (int i = 0; i < bag.Length; i++)
            {
                int index = i;
                bag[i].button.onClick.AddListener(() => Choose(-1, index));
            }
            dealButton.onClick.AddListener(Deal);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Items.Changed += Refresh;
            shop.Status.Changed += Refresh;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Items.Changed -= Refresh;
            shop.Status.Changed -= Refresh;
        }

        protected override void OnOpened() => Choose(0, -1);

        private int Money => shop.Status.GetMoney(shop.NetworkManager.LocalClientId);

        private void Choose(int fromShelf, int fromBag)
        {
            shelfPick = fromShelf;
            bagPick = fromBag;
            Refresh();
            Tween.Scale(icon.transform, 0.6f, 1f, 0.25f, Ease.OutBack);
        }

        private void Refresh()
        {
            if (!IsOpen) return;
            if (bagPick >= Items.MyBag.Count)
            {
                bagPick = -1;
                shelfPick = 0;
            }

            for (int i = 0; i < shelf.Length; i++)
            {
                ItemCatalog.Entry entry = Items.Catalog[(BoardItemType)i];
                shelf[i].Show(entry.icon, entry.price);
                shelf[i].SetState(i == shelfPick, false, entry.price > Money);
            }
            for (int i = 0; i < bag.Length; i++)
            {
                bool has = i < Items.MyBag.Count;
                bag[i].gameObject.SetActive(i < Items.BagSize);
                bag[i].Show(has ? Items.Catalog[Items.MyBag[i]].icon : null, has ? Items.Catalog.SellPrice(Items.MyBag[i]) : (int?)null);
                bag[i].button.interactable = has;
                bag[i].SetState(has && i == bagPick, false);
            }

            bool selling = bagPick >= 0;
            BoardItemType type = selling ? Items.MyBag[bagPick] : (BoardItemType)shelfPick;
            ItemCatalog.Entry shown = Items.Catalog[type];
            icon.sprite = shown.icon;
            nameLabel.text = shown.name;
            effectLabel.text = shown.Wrapped;
            priceLabel.text = selling ? "+" + MoneyFormatter.Format(Items.Catalog.SellPrice(type)) : "-" + MoneyFormatter.Format(shown.price);
            dealImage.color = selling ? Sell : CanBuy(shown) ? Buy : Off;
        }

        private bool CanBuy(ItemCatalog.Entry entry) => entry.price <= Money && !Items.IsMyBagFull;

        private void Deal()
        {
            if (bagPick >= 0)
            {
                shop.SellRpc(bagPick, Items.MyBag[bagPick]);
                return;
            }

            ItemCatalog.Entry entry = Items.Catalog[(BoardItemType)shelfPick];
            if (CanBuy(entry))
            {
                shop.BuyRpc((BoardItemType)shelfPick);
                return;
            }

            // 가방이 꽉 찼으면 가방이, 돈이 모자라면 값이 고개를 젓는다.
            if (entry.price > Money) Refuse(priceLabel.transform);
            else foreach (ItemSlotView slot in bag) Refuse(slot.Icon.transform);
        }
    }
}
