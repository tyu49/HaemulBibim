using System;
using HaemulBibim.Board;
using PrimeTween;
using UnityEngine;

namespace HaemulBibim.Court
{
    public sealed class CourtPlayer
    {
        public string Name;
        public PlayerLook Look;
        public bool IsLocal;
        public int Money;
    }

    /// <summary>법정의 캐릭터 한 명. 평소에는 애니메이션을 하고, 법봉을 들거나 무언가를 던질 때는 팔만 직접 움직인다.</summary>
    public sealed class CourtActor : MonoBehaviour
    {
        public const string Idle = "Idle", Victory = "VictoryRide", Fall = "Collapse", Balance = "SixSeven";
        // 손잡이 끝에서 머리까지의 길이와, 내려친 순간 머리 중심이 받침보다 높은 정도
        private const float GavelLength = 0.37f, GavelRest = 0.12f;
        // 시그마 얼굴은 이마 옆이 원래 머리보다 좁아서 꽃을 안쪽으로 당긴다(SigmaFaceSwap과 같은 값).
        private static readonly Vector3 FlowerShift = new(0.01f, 0f, -0.045f);

        [SerializeField] private BoardPlayerMotion avatar;
        [SerializeField] private GameObject sigmaFace;

        private Animator animator;
        private SkinnedMeshRenderer skin;
        private Transform head, shrunkHead, face, armR, forearmR, handR, armL, forearmL, handL;
        private PlayerLook look;
        private Transform gavel;
        private Vector3 gavelAnchor, reachR, reachL;
        private float swing, reach;
        private bool bothHands;
        private int headIndex;

        public Color BodyColor { get; private set; } = Color.white;
        public Transform Head { get { Prepare(); return head; } }
        public bool HoldsGavel => gavel != null;

        /// <summary>1이면 법봉을 치켜들고 0이면 내려친 자세다.</summary>
        public float Swing { set => swing = value; }

        private void Prepare()
        {
            if (animator != null) return;
            animator = avatar.GetComponent<Animator>();
            skin = avatar.transform.Find("Player").GetComponent<SkinnedMeshRenderer>();
            headIndex = Array.FindIndex(skin.bones, bone => bone.name == "Head");
            foreach (Transform bone in skin.bones)
            {
                switch (bone.name)
                {
                    case "Head": head = bone; break;
                    case "Arm.R": armR = bone; break;
                    case "Forearm.R": forearmR = bone; break;
                    case "Hand.R": handR = bone; break;
                    case "Arm.L": armL = bone; break;
                    case "Forearm.L": forearmL = bone; break;
                    case "Hand.L": handL = bone; break;
                }
            }
        }

        public void Setup(CourtPlayer player)
        {
            gameObject.SetActive(true);
            Dress(player.Look);
        }

        public void Dress(PlayerLook newLook)
        {
            Prepare();
            look = PlayerLookCatalog.Instance.Validate(newLook);
            PlayerLookView.Apply(avatar, look);
            BodyColor = PlayerLookCatalog.Instance.Bodies[look.Body];
            animator.Play(Idle, 0, UnityEngine.Random.value);
        }

        /// <summary>눈빛이 바뀐다. null이면 원래 눈으로 돌아온다.</summary>
        public void SetEyes(Color? color) => avatar.SetColors(BodyColor, color ?? PlayerLookCatalog.Instance.Eyes[look.Eyes]);

        public void Play(string state, float fade = 0.15f)
        {
            Prepare();
            animator.speed = 1f;
            animator.CrossFadeInFixedTime(state, fade, 0, 0f);
        }

        /// <summary>그대로 굳는다. 다음 Play에서 풀린다.</summary>
        public void Freeze() => animator.speed = 0f;

        /// <summary>이미 쓰러져 있는 자세</summary>
        public void Lie()
        {
            animator.speed = 1f;
            animator.Play(Fall, 0, 0.98f);
        }

        /// <summary>폴짝 뛰어 옮겨 간다.</summary>
        public void Hop(Vector3 spot, Vector3 facing, float seconds = 0.4f, float height = 0.35f)
        {
            Tween.StopAll(this);
            Vector3 start = transform.position;
            Quaternion turned = transform.rotation, facingRotation = Quaternion.LookRotation(facing);
            Tween.Custom(this, 0f, 1f, seconds, (self, t) => self.transform.SetPositionAndRotation(
                Vector3.Lerp(start, spot, t) + Vector3.up * (height * 4f * t * (1f - t)), Quaternion.Slerp(turned, facingRotation, t)), Ease.Linear);
        }

        public void PlaceAt(Vector3 spot, Vector3 facing)
        {
            Tween.StopAll(this);
            transform.SetPositionAndRotation(spot, Quaternion.LookRotation(facing));
        }

        // ---------- 시그마 얼굴 ----------

        /// <summary>춤을 추는 내내 시그마 얼굴을 하고 있는다. SigmaFace 이모트와 달리 손가락은 없다.</summary>
        public void WearSigma()
        {
            Prepare();
            if (face != null) return;
            // Head 뼈를 줄이면 모자까지 줄어든다. 머리 살만 따라오는 뼈를 하나 끼워 그것만 줄인다.
            if (shrunkHead == null)
            {
                shrunkHead = new GameObject(head.name).transform;
                shrunkHead.SetParent(head, false);
                Transform[] bones = skin.bones;
                bones[headIndex] = shrunkHead;
                skin.bones = bones;
            }
            shrunkHead.localScale = Vector3.one * 0.001f;
            face = Instantiate(sigmaFace, head, false).transform;
            Transform glint = face.Find("Glint");
            if (glint != null) glint.gameObject.SetActive(false);
            Tween.Scale(face, 0.2f, 1f, 0.35f, Ease.OutBack);
            MoveFlower(FlowerShift);
        }

        public void RemoveSigma()
        {
            if (face == null) return;
            Destroy(face.gameObject);
            face = null;
            shrunkHead.localScale = Vector3.one;
            MoveFlower(Vector3.zero);
        }

        private void MoveFlower(Vector3 shift)
        {
            if (avatar.TryGetComponent(out PlayerLookView worn) && worn.Accessory != null && worn.Accessory.name.StartsWith("Flower"))
                worn.Accessory.localPosition = shift;
        }

        // ---------- 팔 ----------

        /// <summary>anchor는 내려친 순간 법봉 머리가 닿는 받침의 윗면(이 캐릭터 기준)이다.</summary>
        public void TakeGavel(Transform newGavel, Vector3 anchor, bool withBothHands)
        {
            gavel = newGavel;
            gavelAnchor = anchor;
            bothHands = withBothHands;
            swing = 0.6f;
        }

        public Transform DropGavel()
        {
            Transform dropped = gavel;
            gavel = null;
            return dropped;
        }

        /// <summary>두 손을 이 캐릭터 기준의 위치로 뻗는다. weight가 0이면 애니메이션 그대로다.</summary>
        public void Reach(Vector3 right, Vector3 left, float weight)
        {
            reachR = right;
            reachL = left;
            reach = weight;
        }

        private void LateUpdate()
        {
            if (animator == null) return;
            if (gavel != null)
            {
                Quaternion aim = transform.rotation * Quaternion.Euler(-78f * swing, 0f, 0f);
                Vector3 grip = transform.TransformPoint(gavelAnchor + new Vector3(0f, GavelRest + 0.2f * swing, -GavelLength + 0.03f * swing));
                gavel.SetPositionAndRotation(grip, aim);
                Bend(armR, forearmR, handR, grip, -transform.up + transform.right * 0.5f, 1f);
                if (bothHands) Bend(armL, forearmL, handL, grip + aim * Vector3.forward * 0.07f, -transform.up - transform.right * 0.5f, 1f);
                return;
            }
            if (reach <= 0f) return;
            Bend(armR, forearmR, handR, transform.TransformPoint(reachR), transform.right, reach);
            Bend(armL, forearmL, handL, transform.TransformPoint(reachL), -transform.right, reach);
        }

        // 두 마디 팔을 target에 닿게 굽힌다. 팔꿈치는 pole 쪽으로 나온다.
        private static void Bend(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole, float weight)
        {
            Quaternion upperBefore = upper.localRotation, lowerBefore = lower.localRotation;
            float a = Vector3.Distance(upper.position, lower.position), b = Vector3.Distance(lower.position, end.position);
            Vector3 to = target - upper.position;
            float c = Mathf.Clamp(to.magnitude, 0.05f, a + b - 0.001f);
            Vector3 way = to.normalized;
            float cos = Mathf.Clamp((a * a + c * c - b * b) / (2f * a * c), -1f, 1f);
            Vector3 elbow = upper.position + way * (a * cos) + Vector3.ProjectOnPlane(pole, way).normalized * (a * Mathf.Sqrt(1f - cos * cos));
            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, elbow - upper.position) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, target - lower.position) * lower.rotation;
            if (weight >= 1f) return;
            upper.localRotation = Quaternion.Slerp(upperBefore, upper.localRotation, weight);
            lower.localRotation = Quaternion.Slerp(lowerBefore, lower.localRotation, weight);
        }
    }
}
