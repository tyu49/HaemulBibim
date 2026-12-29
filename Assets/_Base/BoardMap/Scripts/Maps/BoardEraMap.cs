using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>한 시대의 맵. 이 오브젝트 아래에 지형, 건물, 칸이 모두 들어 있다.</summary>
    [DisallowMultipleComponent]
    public sealed class BoardEraMap : MonoBehaviour
    {
        [SerializeField] private string title = "맵 이름";
        [SerializeField] private Color titleColor = Color.white;
        [SerializeField] private BoardGraph graph;

        [Header("맵과 함께 바뀌는 섬 재질")]
        [SerializeField] private Material islandMaterial;

        public string Title => title;
        public Color TitleColor => titleColor;
        public BoardGraph Graph => graph;
        public Material IslandMaterial => islandMaterial;
        /// <summary>섬 둘레를 도는 기차. 없으면 null.</summary>
        public BoardTrain Train => Group("Train") != null ? Group("Train").GetComponent<BoardTrain>() : null;

        /// <summary>Terrain, Water, Buildings처럼 바로 아래 묶음을 이름으로 찾는다. 없으면 null.</summary>
        public Transform Group(string groupName) => transform.Find(groupName);
    }
}
