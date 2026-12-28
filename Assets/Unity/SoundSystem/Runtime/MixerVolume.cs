using UnityEngine;

namespace SoundSystem
{
    public sealed class MixerVolume : MonoBehaviour
    {
        public string parameter = "Master";
        public void SetVolume(float linear) => AudioManager.Instance.SetVolume(parameter, linear);
    }
}
