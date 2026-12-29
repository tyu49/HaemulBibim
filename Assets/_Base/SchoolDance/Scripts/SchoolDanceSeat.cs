using HaemulBibim.Board;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace HaemulBibim.SchoolDance
{
    /// <summary>한 자리의 학생</summary>
    public sealed class SchoolDancePlayer
    {
        public string Name;
        public PlayerLook Look;
        public bool IsLocal;
    }

    /// <summary>책상 한 자리. 캐릭터의 춤과 두 가지 아웃 연출, 이름표를 맡는다.</summary>
    public sealed class SchoolDanceSeat : MonoBehaviour
    {
        private const float BlendTime = 0.1f;
        // 책상 위로 올라가는 시간과 의자로 돌아가 앉는 시간
        private const float ClimbTime = 0.2f, HideTime = 0.15f;
        private const string IdleState = "Idle", SitState = "Sit";
        // 재정의한 컨트롤러가 이 상태에서 총에 맞는 동작을 재생한다.
        private const string ShotState = "Collapse";

        [SerializeField] private BoardPlayerMotion avatar;
        [SerializeField] private TextMeshPro nameLabel;
        [Tooltip("춤추는 동안 색이 도는 조명")]
        [SerializeField] private Light discoLight;
        [Tooltip("몸 색으로 튀는 방울")]
        [SerializeField] private ParticleSystem splash;
        [Tooltip("올라가서 춤추는 책상 위")]
        [SerializeField] private Transform deskTop;
        [Tooltip("춤 재생 속도. 1이 원래 속도")]
        [SerializeField, Range(0.5f, 3f)] private float danceSpeed = 1.6f;
        [SerializeField] private Color localNameColor = new(1f, 0.86f, 0.3f);

        private Animator animator;
        private Transform view;
        private Vector3 home, labelHome;
        private Tween move;
        private bool isRanked;
        private float discoPhase;
        private Color bodyColor;

        /// <summary>총이 겨누는 곳</summary>
        public Vector3 Chest => avatar.transform.position + Vector3.up * 0.6f;
        public bool IsDancing { get; private set; }

        public void Sit(SchoolDancePlayer player, Transform cameraView)
        {
            gameObject.SetActive(true);
            view = cameraView;
            animator = avatar.GetComponent<Animator>();
            home = avatar.transform.localPosition;
            labelHome = nameLabel.transform.localPosition;
            animator.Play(SitState, 0, Random.value);
            PlayerLook look = PlayerLookCatalog.Instance.Validate(player.Look);
            PlayerLookView.Apply(avatar, look);
            bodyColor = PlayerLookCatalog.Instance.Bodies[look.Body];
            nameLabel.text = player.Name;
            nameLabel.color = player.IsLocal ? localNameColor : Color.white;
            discoPhase = transform.position.x * 0.37f;
            discoLight.enabled = false;
        }

        /// <summary>처음 모습으로 되돌려 의자에 앉힌다.</summary>
        public void Restore()
        {
            StopMoving();
            avatar.gameObject.SetActive(true);
            avatar.transform.SetLocalPositionAndRotation(home, Quaternion.identity);
            nameLabel.gameObject.SetActive(true);
            IsDancing = discoLight.enabled = false;
            animator.speed = 1f;
            animator.Play(SitState, 0, Random.value);
        }

        /// <summary>이번 판에 참가하지 않는 자리는 비워 둔다.</summary>
        public void Leave()
        {
            StopMoving();
            avatar.gameObject.SetActive(false);
            nameLabel.gameObject.SetActive(false);
            IsDancing = discoLight.enabled = false;
        }

        /// <summary>책상 위로 뛰어올라 카메라를 보며 춤춘다.</summary>
        public void Dance(string state)
        {
            StartDance(state);
            MoveTo(OnDesk, Quaternion.Euler(0f, 180f, 0f), ClimbTime, 0.22f);
        }

        /// <summary>아무 일 없었다는 듯 의자로 돌아가 앉는다.</summary>
        public void StopDancing()
        {
            if (!IsDancing) return;
            EndDance(SitState);
            MoveTo(home, Quaternion.identity, HideTime, 0.1f);
        }

        /// <summary>춤추다 걸려 책상 위에서 얼어붙은 채 선생님을 돌아본다.</summary>
        public void Freeze(Vector3 teacher)
        {
            EndDance(IdleState);
            Vector3 toward = transform.InverseTransformDirection(teacher - transform.TransformPoint(OnDesk));
            toward.y = 0f;
            MoveTo(OnDesk, Quaternion.LookRotation(toward), 0.2f, 0.12f);
        }

        /// <summary>총에 맞아 교실 바닥까지 뒤로 날아가 뻗는다.</summary>
        public void GetShot(Vector3 from)
        {
            StopMoving();
            EndDance(null);
            nameLabel.gameObject.SetActive(false);
            Transform body = avatar.transform;
            Vector3 toward = from - body.position;
            toward.y = 0f;
            body.rotation = Quaternion.LookRotation(toward);
            animator.Play(ShotState, 0, 0f);
            Emit(46, Chest);
            Vector3 start = body.position, end = start - toward.normalized * 1.9f;
            end.y = transform.position.y;
            move = Tween.Custom(0f, 1f, 0.55f, t => body.position = Vector3.Lerp(start, end, t) + Vector3.up * (0.5f * 4f * t * (1f - t)), Ease.Linear);
        }

        /// <summary>풍선처럼 부풀다가 터진다. 터지는 순간 burst를 부른다.</summary>
        public void Pop(float inflateSeconds, System.Action burst)
        {
            StopDancing();
            Tween.StopAll(avatar.transform);
            Transform body = avatar.transform;
            Tween.Custom(0f, 1f, inflateSeconds, t =>
            {
                float wobble = Mathf.Sin(t * t * 70f) * 0.09f * t;
                body.localScale = new Vector3(1f + 0.85f * t * t + wobble, 1f + 0.4f * t * t - wobble, 1f + 0.85f * t * t + wobble);
            }, Ease.Linear).OnComplete(() =>
            {
                avatar.gameObject.SetActive(false);
                nameLabel.gameObject.SetActive(false);
                Emit(170, Chest);
                burst();
            });
        }

        /// <summary>순위를 이름표에 적는다. 1등은 책상 위에서 춤춘다. 카메라가 칠판 쪽에 있어 돌아서지 않는다.</summary>
        public void ShowRank(int rank, string victoryDance)
        {
            Restore();
            nameLabel.text = $"<size=170%>{rank}등</size>\n{nameLabel.text}";
            isRanked = true;
            Tween.PunchScale(nameLabel.transform, Vector3.one * 0.4f, 0.5f, 6f);
            if (rank != 1) return;
            StartDance(victoryDance);
            avatar.transform.localPosition = OnDesk;
        }

        private Vector3 OnDesk => transform.InverseTransformPoint(deskTop.position);

        private void StartDance(string state)
        {
            IsDancing = discoLight.enabled = true;
            animator.speed = danceSpeed;
            animator.CrossFadeInFixedTime(state, BlendTime, 0, 0f);
        }

        private void EndDance(string nextState)
        {
            IsDancing = discoLight.enabled = false;
            animator.speed = 1f;
            if (nextState != null) animator.CrossFadeInFixedTime(nextState, BlendTime, 0, 0f);
        }

        private void StopMoving()
        {
            move.Stop();
            Tween.StopAll(avatar.transform);
            avatar.transform.localScale = Vector3.one;
        }

        private void MoveTo(Vector3 position, Quaternion rotation, float seconds, float hop)
        {
            StopMoving();
            Transform body = avatar.transform;
            Vector3 start = body.localPosition;
            Quaternion turned = body.localRotation;
            move = Tween.Custom(0f, 1f, seconds, t =>
            {
                Vector3 between = Vector3.Lerp(start, position, t);
                between.y += hop * 4f * t * (1f - t);
                body.SetLocalPositionAndRotation(between, Quaternion.Slerp(turned, rotation, t));
            }, Ease.OutQuad);
            Tween.PunchScale(body, new Vector3(0.12f, -0.16f, 0.12f), 0.25f, 7f);
        }

        private void Emit(int count, Vector3 position)
        {
            ParticleSystem.MainModule main = splash.main;
            Color.RGBToHSV(bodyColor, out float hue, out float saturation, out float value);
            main.startColor = new ParticleSystem.MinMaxGradient(bodyColor, Color.HSVToRGB(hue, saturation, value * 0.8f));
            splash.transform.position = position;
            splash.Emit(count);
        }

        private void LateUpdate()
        {
            if (view == null) return;
            // 이름표는 앉아 있을 때만 보여 준다. 책상 위에서는 선생님을 가린다.
            float climbed = Mathf.InverseLerp(home.z, OnDesk.z, avatar.transform.localPosition.z);
            nameLabel.transform.localPosition = labelHome + (isRanked ? new Vector3(0f, 0.55f, OnDesk.z) * climbed : Vector3.zero);
            nameLabel.enabled = isRanked || climbed < 0.5f;
            nameLabel.transform.rotation = Quaternion.LookRotation(nameLabel.transform.position - view.position);
            if (IsDancing) discoLight.color = Color.HSVToRGB(Mathf.Repeat(Time.time * 0.9f + discoPhase, 1f), 0.75f, 1f);
        }
    }
}
