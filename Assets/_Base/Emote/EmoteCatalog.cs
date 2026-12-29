using System;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>B키 목록에 나오는 이모트. 순서가 네트워크로 보내는 번호이므로 새 이모트는 맨 뒤에 추가한다.</summary>
    [CreateAssetMenu(menuName = "HaemulBibim/Emote Catalog")]
    public sealed class EmoteCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("구분용 이름. 화면에는 나오지 않는다.")]
            public string label;
            [Tooltip("BoardPlayer.controller의 상태 이름")]
            public string state;
            public Sprite icon;
        }

        [SerializeField] private Entry[] emotes = Array.Empty<Entry>();

        public int Count => emotes.Length;
        public Entry this[int index] => emotes[index];
    }
}
