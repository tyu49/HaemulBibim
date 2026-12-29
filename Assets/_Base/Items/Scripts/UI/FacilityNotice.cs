using PrimeTween;
using TMPro;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>다른 사람이 백화점이나 은행에 들러 있는 동안 아래에 뜨는 얼굴과 건물 그림</summary>
    public sealed class FacilityNotice : MonoBehaviour
    {
        [SerializeField] private BoardFacility facility;
        [SerializeField] private RectTransform root;
        [SerializeField] private PlayerFace face;
        [SerializeField] private TextMeshProUGUI timer;

        private float closesAt;

        private void Awake() => root.gameObject.SetActive(false);

        private void OnEnable()
        {
            facility.Opened += Open;
            facility.Closed += Hide;
        }

        private void OnDisable()
        {
            facility.Opened -= Open;
            facility.Closed -= Hide;
        }

        private void Open(ulong visitor, float seconds)
        {
            if (visitor == facility.NetworkManager.LocalClientId || !face.Show(facility.Items, visitor)) return;
            closesAt = Time.unscaledTime + seconds;
            root.gameObject.SetActive(true);
            Tween.Scale(root, 0.6f, 1f, 0.25f, Ease.OutBack);
        }

        private void Hide() => root.gameObject.SetActive(false);

        private void Update()
        {
            if (root.gameObject.activeSelf) timer.text = Mathf.CeilToInt(Mathf.Max(0f, closesAt - Time.unscaledTime)).ToString();
        }
    }
}
