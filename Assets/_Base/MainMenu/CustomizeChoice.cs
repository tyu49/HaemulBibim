using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Menu
{
    /// <summary>Customize 화면의 고르기 버튼 하나. 색 버튼과 악세서리 버튼이 같이 쓴다.</summary>
    public sealed class CustomizeChoice : MonoBehaviour
    {
        public Button button;
        [Tooltip("색 버튼은 색칠되는 면, 악세서리 버튼은 아이콘")]
        public Image picture;
        [Tooltip("고른 상태일 때만 보이는 테두리")]
        public GameObject selectedMark;
        public Text label;
    }
}
