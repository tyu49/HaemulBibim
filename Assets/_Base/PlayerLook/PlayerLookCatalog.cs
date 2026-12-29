using System;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 고를 수 있는 몸 색, 눈 색, 머리 악세서리, 옷 목록. 에셋에 항목을 더하면 Customize 화면에 버튼이 생긴다.
    /// 저장과 통신에 순번을 쓰므로 새 항목은 맨 뒤에 붙인다.
    /// </summary>
    [CreateAssetMenu(menuName = "HaemulBibim/Player Look Catalog")]
    public sealed class PlayerLookCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Accessory
        {
            public string label;
            public Sprite icon;
            [Tooltip("Head 뼈 아래에 그대로 붙는다. 없음 항목은 비워 둔다.")]
            public GameObject prefab;
        }

        [Serializable]
        public sealed class Outfit
        {
            public string label;
            public Sprite icon;
            [Tooltip("캐릭터와 같은 뼈 이름으로 스키닝한 메시. 없음 항목은 비워 둔다.")]
            public SkinnedMeshRenderer model;
        }

        private const string ResourcePath = "PlayerLookCatalog";

        [SerializeField] private Color[] bodies;
        [SerializeField] private Color[] eyes;
        [Tooltip("0번은 악세서리 없음")]
        [SerializeField] private Accessory[] accessories;
        [Tooltip("0번은 옷 없음")]
        [SerializeField] private Outfit[] outfits;
        [Tooltip("아직 고른 적 없는 사람의 몸 색 순번")]
        [SerializeField] private byte defaultBody;

        private static PlayerLookCatalog instance;

        public static PlayerLookCatalog Instance =>
            instance != null ? instance : instance = Resources.Load<PlayerLookCatalog>(ResourcePath);

        public Color[] Bodies => bodies;
        public Color[] Eyes => eyes;
        public Accessory[] Accessories => accessories;
        public Outfit[] Outfits => outfits;
        public byte DefaultBody => defaultBody;

        /// <summary>목록에 없는 순번은 기본값으로 바꾼다.</summary>
        public PlayerLook Validate(PlayerLook look)
        {
            if (look.Body >= bodies.Length) look.Body = defaultBody;
            if (look.Eyes >= eyes.Length) look.Eyes = 0;
            if (look.Accessory >= accessories.Length) look.Accessory = 0;
            if (look.Outfit >= outfits.Length) look.Outfit = 0;
            return look;
        }
    }
}
