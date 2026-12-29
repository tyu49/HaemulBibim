using UnityEngine;

namespace HaemulBibim.Board
{
    public sealed class StarAssets : ScriptableObject
    {
        public Font font;
        public GameObject fire;
        public GameObject sansRig;
        public ParticleSystem meteorDust;
        public AudioClip meteorImpact;
        public AudioClip cardFlip, danceMusic, voltageMusic, voltageBurst;
        public AudioClip bearLaser, bearBlast, tacoRain;
        public Shader meteorBurst;
        public Shader facets;
    }
}
