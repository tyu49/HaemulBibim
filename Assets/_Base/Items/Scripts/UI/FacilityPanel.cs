using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>들른 사람에게만 뜨는 건물 창의 공통 부분: 열고 닫기, 남은 시간, 나가기</summary>
    public abstract class FacilityPanel : MonoBehaviour
    {
        [SerializeField] private CanvasGroup dim;
        [SerializeField] private RectTransform card;
        [SerializeField] private TextMeshProUGUI timer;
        [SerializeField] private Button leaveButton;

        private float closesAt;

        protected abstract BoardFacility Facility { get; }
        protected BoardItems Items => Facility.Items;
        protected bool IsOpen => dim.gameObject.activeSelf;

        protected virtual void Awake()
        {
            leaveButton.onClick.AddListener(Leave);
            dim.gameObject.SetActive(false);
        }

        protected virtual void OnEnable()
        {
            Facility.Opened += Open;
            Facility.Closed += Hide;
        }

        protected virtual void OnDisable()
        {
            Facility.Opened -= Open;
            Facility.Closed -= Hide;
        }

        private void Open(ulong visitor, float seconds)
        {
            if (visitor != Facility.NetworkManager.LocalClientId) return;
            closesAt = Time.unscaledTime + seconds;
            dim.gameObject.SetActive(true);
            dim.interactable = true;
            Tween.Alpha(dim, 0f, 1f, 0.15f);
            Tween.Scale(card, 0.5f, 1f, 0.35f, Ease.OutBack);
            OnOpened();
        }

        protected abstract void OnOpened();

        private void Leave()
        {
            if (!dim.interactable) return;
            dim.interactable = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Facility.LeaveRpc();
        }

        private void Hide() => dim.gameObject.SetActive(false);

        protected virtual void Update()
        {
            if (IsOpen) timer.text = Mathf.CeilToInt(Mathf.Max(0f, closesAt - Time.unscaledTime)).ToString();
        }

        /// <summary>할 수 없는 것을 눌렀을 때 고개를 젓는다.</summary>
        protected static void Refuse(Transform target)
        {
            Tween.StopAll(target);
            Tween.ShakeLocalPosition(target, new Vector3(14f, 0f, 0f), 0.3f, 22f);
        }
    }
}
