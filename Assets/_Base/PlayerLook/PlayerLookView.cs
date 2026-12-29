using System;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>캐릭터 하나에 색, 머리 악세서리, 옷을 입힌다.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerLookView : MonoBehaviour
    {
        private const string HeadBone = "Head";

        private GameObject accessory;
        private int wornIndex;
        private SkinnedMeshRenderer outfit;
        private int outfitIndex;

        /// <summary>지금 쓰고 있는 악세서리. 없으면 null</summary>
        public Transform Accessory => accessory != null ? accessory.transform : null;

        /// <summary>지금 입고 있는 옷. 없으면 null</summary>
        public SkinnedMeshRenderer Outfit => outfit;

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
            WearAccessory(catalog, look);
            WearOutfit(catalog, look);
        }

        private void WearAccessory(PlayerLookCatalog catalog, PlayerLook look)
        {
            if (wornIndex == look.Accessory) return;
            wornIndex = look.Accessory;
            if (accessory != null) Destroy(accessory);
            accessory = null;

            GameObject prefab = catalog.Accessories[look.Accessory].prefab;
            if (prefab == null) return;

            accessory = Instantiate(prefab, FindBone(BodySkin, HeadBone), false);
        }

        private void WearOutfit(PlayerLookCatalog catalog, PlayerLook look)
        {
            if (outfitIndex == look.Outfit) return;
            outfitIndex = look.Outfit;
            if (outfit != null) Destroy(outfit.gameObject);
            outfit = null;

            SkinnedMeshRenderer model = catalog.Outfits[look.Outfit].model;
            if (model == null) return;

            // 옷에 딸린 뼈대 대신 캐릭터의 뼈를 써서 춤을 그대로 따라가게 한다.
            SkinnedMeshRenderer body = BodySkin;
            var cloth = new GameObject(model.name) { layer = body.gameObject.layer };
            cloth.transform.SetParent(body.transform.parent, false);
            cloth.transform.SetLocalPositionAndRotation(body.transform.localPosition, body.transform.localRotation);
            outfit = cloth.AddComponent<SkinnedMeshRenderer>();
            outfit.sharedMesh = model.sharedMesh;
            outfit.sharedMaterials = model.sharedMaterials;
            outfit.bones = Array.ConvertAll(model.bones, bone => FindBone(body, bone.name));
            outfit.rootBone = body.rootBone;
            outfit.localBounds = body.localBounds;
        }

        /// <summary>옷도 SkinnedMeshRenderer라서 몸은 이름으로 찾는다.</summary>
        private SkinnedMeshRenderer BodySkin => transform.Find("Player").GetComponent<SkinnedMeshRenderer>();

        private static Transform FindBone(SkinnedMeshRenderer body, string boneName) =>
            Array.Find(body.bones, bone => bone.name == boneName);
    }
}
