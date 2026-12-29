using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    public sealed class FiveSecondTimerStageRig : MonoBehaviour
    {
        [Header("고정 간격 중앙 정렬 배치")]
        [SerializeField] private Vector3 layoutOrigin = new Vector3(0f, 1.2f, 0f);
        [SerializeField] private float fixedParticipantSpacing = 3.2f;
        [SerializeField] private FiveSecondTimerParticipantView[] participantSlots =
            new FiveSecondTimerParticipantView[FiveSecondTimerMatchRules.MaxPlayers];

        public static FiveSecondTimerStageRig Instance { get; private set; }

        public Vector3 LayoutOrigin => layoutOrigin;
        public float FixedParticipantSpacing => fixedParticipantSpacing;
        public FiveSecondTimerParticipantView[] ParticipantSlots => participantSlots;

        private void Awake()
        {
            Instance = this;
            HideAllSlots();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void HideAllSlots()
        {
            if (participantSlots == null)
                return;

            for (int i = 0; i < participantSlots.Length; i++)
            {
                if (participantSlots[i] != null)
                    participantSlots[i].gameObject.SetActive(false);
            }
        }
    }
}
