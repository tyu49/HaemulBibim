using HaemulBibim.Board;
using PrimeTween;
using UnityEngine;

namespace HaemulBibim.Court
{
    /// <summary>변호사 한 명. 낸 돈의 등급에 따라 차림이 바뀐다. 아무도 고용하지 않았으면 보이지 않는다.</summary>
    public sealed class CourtLawyer : MonoBehaviour
    {
        [SerializeField] private CourtActor actor;
        [Tooltip("등급 순서대로 쓰는 넥타이와 서류가방. 없는 등급은 비워 둔다.")]
        [SerializeField] private GameObject[] ties, cases;

        // 파티 모자를 쓴 초보, 안경, 검은 정장, 왕관을 쓴 황금 변호사
        private static readonly PlayerLook[] Looks =
        {
            new() { Body = 8, Accessory = 5 }, new() { Body = 7, Eyes = 1, Accessory = 2 }, new() { Body = 9, Eyes = 1, Accessory = 2 }, new() { Body = 2, Accessory = 4 }
        };

        public CourtActor Actor => actor;
        public int Tier { get; private set; } = -1;

        /// <summary>등급이 바뀌었으면 true</summary>
        public bool Show(int tier)
        {
            if (tier == Tier && gameObject.activeSelf == tier >= 0) return false;
            Tier = tier;
            gameObject.SetActive(tier >= 0);
            if (tier < 0) return true;
            actor.Dress(Looks[tier]);
            for (int i = 0; i < ties.Length; i++)
            {
                if (ties[i] != null) ties[i].SetActive(false);
                if (cases[i] != null) cases[i].SetActive(false);
            }
            if (ties[tier] != null) ties[tier].SetActive(true);
            if (cases[tier] != null) cases[tier].SetActive(true);
            Tween.StopAll(transform);
            Tween.Scale(transform, 0.3f, 1f, 0.32f, Ease.OutBack);
            return true;
        }
    }
}
