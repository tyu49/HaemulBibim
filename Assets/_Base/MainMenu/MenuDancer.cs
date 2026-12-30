using UnityEngine;
using UnityEngine.EventSystems;

namespace HaemulBibim.Menu
{
    /// <summary>
    /// 메인 메뉴 캐릭터가 춤을 무작위로 추고, 일정 시간마다 또는 클릭하면 다른 춤으로 바꾼다.
    /// Customize 화면에서는 가만히 서 있다가 그 시간 동안 만지지 않으면 춤을 추고, 만지면 바로 멈춘다.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Animator), typeof(Collider))]
    public sealed class MenuDancer : MonoBehaviour, IPointerClickHandler
    {
        [Tooltip("BoardPlayer.controller의 상태 이름. 춤을 추가하면 여기에도 적는다.")]
        [SerializeField] private string[] dances =
        {
            "VictoryRide", "TakeTheL", "SixSeven", "Breakdance", "Twerk",
            "BadChallenge", "HipThrust", "Headspin", "Dolphin", "KungFuCat",
            "SigmaFace", "PlankGroove"
        };
        [SerializeField] private string idleState = "Idle";
        [Tooltip("춤을 바꾸는 간격(초). Customize에서 춤을 시작하기까지의 시간이기도 하다.")]
        [SerializeField, Min(1f)] private float interval = 20f;
        [SerializeField, Min(0f)] private float blendTime = 0.3f;
        [Tooltip("춤추다가 만졌을 때 Idle로 돌아오는 시간")]
        [SerializeField, Min(0f)] private float stopTime = 0.12f;
        [Tooltip("춤이 바뀔 때 몸이 눌렸다 튀어 오르는 정도")]
        [SerializeField, Range(0f, 0.4f)] private float punch = 0.16f;

        private Animator animator;
        private int current = -1;
        private float timer, punchAge;
        private bool waiting;
        private Vector3 homeScale;

        public string CurrentDance => current >= 0 ? dances[current] : string.Empty;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            homeScale = transform.localScale;
        }

        private void OnEnable() => PlayRandomDance(0f);

        // 카메라의 PhysicsRaycaster가 불러 준다. 20초는 클릭한 때부터 다시 센다.
        public void OnPointerClick(PointerEventData eventData)
        {
            HaemulAudio.Click();
            if (waiting) Touch(false);
            else PlayRandomDance(blendTime);
        }

        /// <summary>true면 Idle로 기다리고, false면 바로 춤을 춘다.</summary>
        public void SetWaiting(bool value)
        {
            waiting = value;
            if (waiting) PlayIdle();
            else PlayRandomDance(blendTime);
        }

        /// <summary>Customize에서 무언가 만졌을 때 부른다. 기다리는 시간을 처음부터 다시 센다.</summary>
        public void Touch(bool pop)
        {
            if (!waiting) return;
            timer = 0f;
            if (pop) punchAge = 0f;
            if (current >= 0) PlayIdle();
        }

        private void PlayIdle()
        {
            timer = 0f;
            current = -1;
            animator.CrossFadeInFixedTime(idleState, stopTime, 0, 0f);
        }

        private void Update()
        {
            timer += Time.deltaTime;
            punchAge += Time.deltaTime;
            if (timer >= interval || HasDanceEnded()) PlayRandomDance(blendTime);

            // 바뀐 직후 0.5초 동안만 눌렸다가 튕긴다.
            float t = Mathf.Clamp01(punchAge / 0.5f);
            float squash = -Mathf.Sin(t * Mathf.PI * 3f) * (1f - t) * punch;
            transform.localScale = Vector3.Scale(homeScale, new Vector3(1f - squash * 0.5f, 1f + squash, 1f - squash * 0.5f));
        }

        /// <summary>시그마처럼 한 번만 하고 스스로 Idle로 돌아가는 동작이 끝났는지. 끝나면 20초를 채우지 않고 다음 춤으로 넘어간다.</summary>
        private bool HasDanceEnded() =>
            current >= 0 && timer > blendTime + 0.2f && !animator.IsInTransition(0)
            && animator.GetCurrentAnimatorStateInfo(0).IsName(idleState);

        /// <summary>방금 춘 춤은 빼고 고른다.</summary>
        private void PlayRandomDance(float blend)
        {
            timer = punchAge = 0f;
            if (dances.Length == 0) return;

            int next = Random.Range(0, dances.Length);
            if (next == current) next = (next + Random.Range(1, dances.Length)) % dances.Length;
            current = next;
            animator.CrossFadeInFixedTime(dances[current], blend, 0, 0f);
        }
    }
}
