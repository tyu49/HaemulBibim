using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>캐릭터 하나에 색과 악세서리를 입힌다.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerLookView : MonoBehaviour
    {
        private const string HeadBone = "Head";

        private GameObject accessory;
        private int wornIndex;

        /// <summary>지금 쓰고 있는 악세서리. 없으면 null</summary>
        public Transform Accessory => accessory != null ? accessory.transform : null;

        /// <summary>켜져 있는 캐릭터에만 부른다. 꺼진 캐릭터는 BoardPlayerMotion이 아직 준비되지 않았다.</summary>
        public static PlayerLookView Apply(BoardPlayerMotion avatar, PlayerLook look)
        {
            if (!avatar.TryGetComponent(out PlayerLookView view)) view = avatar.gameObject.AddComponent<PlayerLookView>();
            view.Wear(avatar, PlayerLookCatalog.Instance.Validate(look));
            return view;
        }

        private void Wear(BoardPlayerMotion avatar, PlayerLook look)
        {
            PlayerLookCatalog catalog = PlayerLookCatalog.Instance;
            avatar.SetColors(catalog.Bodies[look.Body], catalog.Eyes[look.Eyes]);

            if (wornIndex == look.Accessory) return;
            wornIndex = look.Accessory;
            if (accessory != null) Destroy(accessory);
            accessory = null;

            GameObject prefab = catalog.Accessories[look.Accessory].prefab;
            if (prefab == null) return;

            foreach (Transform bone in GetComponentInChildren<SkinnedMeshRenderer>().bones)
            {
                if (bone.name != HeadBone) continue;
                accessory = Instantiate(prefab, bone, false);
                break;
            }
        }
    }
}
