using System;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>아이템의 이름, 설명, 가격, 그림. 기획표의 값을 여기서 고친다.</summary>
    [CreateAssetMenu(fileName = "ItemCatalog", menuName = "SO/ItemCatalog")]
    public sealed class ItemCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string name;
            public string effect;
            [Tooltip("1이 1만이다.")]
            public int price;
            public Sprite icon;
            [Tooltip("쓸 때 상대를 고른다.")]
            public bool targeted;
            [Tooltip("갖고 있으면 저절로 쓰인다. 직접 쓸 수 없다.")]
            public bool automatic;

            /// <summary>줄이 바뀔 때 낱말이 쪼개지지 않게 묶은 설명</summary>
            public string Wrapped => "<nobr>" + effect.Replace(" ", "</nobr> <nobr>") + "</nobr>";
        }

        [Tooltip("BoardItemType과 같은 순서")]
        [SerializeField] private Entry[] items = new Entry[0];
        [Tooltip("백화점에 되팔 때 받는 값(가격의 %)")]
        [SerializeField, Range(0, 100)] private int sellPercent = 50;

        public int Count => items.Length;
        public Entry this[BoardItemType type] => items[(int)type];
        public int SellPrice(BoardItemType type) => this[type].price * sellPercent / 100;
    }
}
