using UnityEngine;

namespace HaemulBibim.Tyu.FinalResult
{
    [ExecuteAlways]
    public sealed class CyberConcertStageLayout : MonoBehaviour
    {
        [Header("참가 인원수 (2~4명)")]
        [SerializeField, Range(2, 4)] private int playerCount = 4;

        [Header("승리자 위치 (안쪽 상단 2단 스테이지 중앙)")]
        [SerializeField] private Transform winnerSlot;
        [SerializeField] private Vector3 winnerLocalPosition = new Vector3(0f, 2.34f, 11.7f);

        [Header("패배자 위치 (아래 1단 메인 스테이지 가운데 정렬)")]
        [SerializeField] private Transform[] loserSlots = new Transform[3];
        [SerializeField] private float loserRowY = 1.54f;
        [SerializeField] private float loserRowZ = 8.3f;
        [SerializeField] private float loserSpacing = 2.6f;

        public int PlayerCount => playerCount;
        public Transform WinnerSlot => winnerSlot;
        public Transform[] LoserSlots => loserSlots;

        private void OnEnable()
        {
            ApplyFormation(playerCount);
        }

        private void OnValidate()
        {
            ApplyFormation(playerCount);
        }

        public void ApplyFormation(int totalPlayers)
        {
            playerCount = Mathf.Clamp(totalPlayers, 2, 4);

            if (winnerSlot != null)
            {
                winnerSlot.gameObject.SetActive(true);
                winnerSlot.localPosition = winnerLocalPosition;
                winnerSlot.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }

            if (loserSlots == null)
                return;

            int activeLosers = Mathf.Clamp(playerCount - 1, 1, loserSlots.Length);
            float startX = -((activeLosers - 1) * loserSpacing) * 0.5f;

            for (int i = 0; i < loserSlots.Length; i++)
            {
                Transform slot = loserSlots[i];
                if (slot == null)
                    continue;

                bool active = i < activeLosers;
                slot.gameObject.SetActive(active);
                if (!active)
                    continue;

                float x = startX + i * loserSpacing;
                slot.localPosition = new Vector3(x, loserRowY, loserRowZ);
                slot.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }
        }
    }
}
