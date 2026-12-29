using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    public sealed class FiveSecondTimerStageRig : MonoBehaviour
    {
        [Header("고정 간격 중앙 정렬 배치")]
        [SerializeField] private Vector3 layoutOrigin = new Vector3(0f, 0.4f, 0f);
        [SerializeField] private Vector3 layoutAxis = new Vector3(-1f, 0f, 0f);
        [SerializeField] private float fixedParticipantSpacing = 2.4f;
        [SerializeField] private FiveSecondTimerParticipantView[] participantSlots =
            new FiveSecondTimerParticipantView[FiveSecondTimerMatchRules.MaxPlayers];

        public static FiveSecondTimerStageRig Instance { get; private set; }

        public Vector3 LayoutOrigin => layoutOrigin;
        public Vector3 LayoutAxis => layoutAxis;
        public float FixedParticipantSpacing => fixedParticipantSpacing;
        public FiveSecondTimerParticipantView[] ParticipantSlots => participantSlots;

        private void Awake()
        {
            Instance = this;
            HideAllSlots();

            if (FiveSecondTimerGameController.ActiveInstance != null)
                FiveSecondTimerGameController.ActiveInstance.NotifyStageRigReady(this);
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
