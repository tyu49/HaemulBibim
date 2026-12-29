using TMPro;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>모서리 하나에 걸린 효과 그림들. 감옥은 남은 차례 수를 같이 보여 준다.</summary>
    public sealed class EffectBadges : MonoBehaviour
    {
        [SerializeField] private GameObject jail, payCut, goldenPig, banana;
        [SerializeField] private TextMeshProUGUI jailTurns;

        public void Show(BoardItemEffects effects)
        {
            gameObject.SetActive(true);
            jail.SetActive(effects.JailTurns > 0);
            jailTurns.text = effects.JailTurns.ToString();
            payCut.SetActive(effects.PayCut);
            goldenPig.SetActive(effects.GoldenPig);
            banana.SetActive(effects.Banana);
        }
    }
}
