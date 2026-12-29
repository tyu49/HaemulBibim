using System;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.Roulette
{
    public enum MiniGameTarget : byte
    {
        None = 0,
        BombTag = 1,
        FiveTimer = 2
    }

    [Serializable]
    public struct MiniGameRouletteEntry
    {
        public MiniGameTarget target;
        public string displayName;
        public Sprite thumbnail;
    }
}
