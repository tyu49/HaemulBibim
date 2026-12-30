using System;
using UnityEngine;

namespace HaemulBibim.Tutorial
{
    public enum StevePose : byte { Think, Talk, Cheer }

    /// <summary>튜토리얼과 미니게임 안내의 문구와 그림. Resources/TutorialAssets.asset에서 고친다.</summary>
    public sealed class TutorialAssets : ScriptableObject
    {
        [Serializable]
        public sealed class Picture
        {
            public Sprite sprite;
            [Tooltip("그림 아래의 짧은 이름. 비우면 그림만 나온다.")]
            public string caption;
        }

        [Serializable]
        public sealed class Page
        {
            public string title;
            [TextArea] public string line;
            public StevePose pose;
            public Picture[] pictures;
        }

        [Serializable]
        public sealed class Control
        {
            public string key, action;
        }

        [Serializable]
        public sealed class Guide
        {
            [Tooltip("코드에서 부르는 이름. 룰렛 미니게임은 BoardMiniGames의 이름과 같아야 한다.")]
            public string key;
            public string title;
            [TextArea] public string line;
            public Sprite picture;
            public Control[] controls;
        }

        public Font titleFont, bodyFont;
        public Sprite rounded, circle, question;
        public Sprite steveThink, steveTalk, steveCheer;

        [Header("처음 온 사람에게 묻기")]
        public string askTitle;
        [TextArea] public string askLine;
        public string askYes, askNo;

        public Page[] pages;
        public Guide[] guides;

        private static TutorialAssets loaded;
        public static TutorialAssets Load() => loaded ? loaded : loaded = Resources.Load<TutorialAssets>("TutorialAssets");

        public Sprite Steve(StevePose pose) => pose switch { StevePose.Talk => steveTalk, StevePose.Cheer => steveCheer, _ => steveThink };

        public Guide FindGuide(string key) => Array.Find(guides, guide => guide.key == key);
    }
}
