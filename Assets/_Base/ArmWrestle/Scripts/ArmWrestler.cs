using HaemulBibim.Board;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace HaemulBibim.ArmWrestle
{
    public sealed class ArmWrestlePlayer
    {
        public string Name;
        public PlayerLook Look;
        public bool IsLocal;
    }

    /// <summary>캐릭터 한 명. 선수일 때는 춤 대신 뼈를 직접 움직여 팔을 맞잡고, 구경할 때는 이모트를 한다.</summary>
    public sealed class ArmWrestler : MonoBehaviour
    {
        private const string IdleState = "Idle", VictoryState = "VictoryRide", DeathState = "Collapse";
        // 머리가 커서 서로 떨어져 서야 하므로 팔을 키워 손이 닿게 한다.
        private const float ArmScale = 1.3f;

        [SerializeField] private BoardPlayerMotion avatar;
        [SerializeField] private TextMeshPro nameLabel;
        [SerializeField] private Color localNameColor = new(1f, 0.86f, 0.3f);

        private Animator animator;
        private Transform chest, head, armR, forearmR, handR, armL, forearmL, handL, view;
        private float bulge;

        public Color BodyColor { get; private set; }

        public void Setup(ArmWrestlePlayer player, Transform cameraView)
        {
            gameObject.SetActive(true);
            Tween.StopAll(this);
            view = cameraView;
            animator = avatar.GetComponent<Animator>();
            animator.Play(IdleState, 0, Random.value);
            foreach (Transform bone in avatar.GetComponentsInChildren<Transform>())
            {
                switch (bone.name)
                {
                    case "Chest": chest = bone; break;
                    case "Head": head = bone; break;
                    case "Arm.R": armR = bone; break;
                    case "Forearm.R": forearmR = bone; break;
                    case "Hand.R": handR = bone; break;
                    case "Arm.L": armL = bone; break;
                    case "Forearm.L": forearmL = bone; break;
                    case "Hand.L": handL = bone; break;
                }
            }
            Release();
            nameLabel.gameObject.SetActive(true);
            PlayerLook look = PlayerLookCatalog.Instance.Validate(player.Look);
            PlayerLookView.Apply(avatar, look);
            BodyColor = PlayerLookCatalog.Instance.Bodies[look.Body];
            nameLabel.text = player.Name;
            nameLabel.color = player.IsLocal ? localNameColor : Color.white;
        }

        /// <summary>선수의 이름은 화면 위쪽 막대에 나오므로 머리 위 이름표를 끈다.</summary>
        public void HideName() => nameLabel.gameObject.SetActive(false);

        public void PlayEmote(string state) => animator.CrossFadeInFixedTime(state ?? IdleState, 0.15f, 0, 0f);

        /// <summary>힘을 준 순간 주먹이 부푼다.</summary>
        public void Bulge(float power) => bulge = Mathf.Max(bulge, power);

        /// <summary>애니메이션이 끝난 뒤(LateUpdate)에 부른다. clasp는 맞잡은 손, brace는 반대 손이 짚는 곳, winning은 -1(지는 중)~1(이기는 중)</summary>
        public void Grip(Vector3 clasp, Vector3 brace, float winning, float strain)
        {
            Transform body = avatar.transform;
            body.localPosition = Vector3.zero;
            armR.localScale = armL.localScale = Vector3.one * ArmScale;
            float shiver = Mathf.Sin(Time.time * 67f + transform.position.x * 9f) * strain;
            chest.rotation = Quaternion.AngleAxis(8f + 8f * winning + shiver * 1.5f, transform.right)
                * Quaternion.AngleAxis(-13f * winning, transform.up)
                * Quaternion.AngleAxis(9f * winning + shiver, transform.forward) * chest.rotation;
            head.rotation = Quaternion.AngleAxis(Mathf.Lerp(-16f, 12f, winning * 0.5f + 0.5f), transform.right)
                * Quaternion.AngleAxis(shiver * 5f, transform.forward) * head.rotation;

            Vector3 wrist = clasp - transform.forward * 0.06f - transform.up * 0.03f;
            Vector3 reach = wrist - armR.position;
            float length = (Vector3.Distance(armR.position, forearmR.position) + Vector3.Distance(forearmR.position, handR.position)) * 0.97f;
            // 팔이 닿지 않으면 몸째 끌려간다.
            if (reach.magnitude > length) body.position += Vector3.ProjectOnPlane(reach.normalized * (reach.magnitude - length), Vector3.up);
            Bend(armR, forearmR, handR, wrist, Vector3.down + transform.right * 0.25f);
            Bend(armL, forearmL, handL, brace, Vector3.down - transform.right * 0.6f);

            bulge = Mathf.MoveTowards(bulge, 0f, Time.deltaTime * 2.4f);
            handR.localScale = Vector3.one * (1f + 0.5f * bulge);
        }

        /// <summary>팔을 놓고 원래 자세로 돌아온다.</summary>
        public void Release()
        {
            avatar.transform.localPosition = Vector3.zero;
            armR.localScale = armL.localScale = handR.localScale = Vector3.one;
        }

        public void Celebrate(Vector3 spot)
        {
            WalkOut(spot);
            animator.CrossFadeInFixedTime(VictoryState, 0.1f, 0, 0f);
        }

        public void Die(Vector3 spot)
        {
            WalkOut(spot);
            animator.Play(DeathState, 0, 0f);
        }

        // 결과 카메라는 링 앞(-Z)에 있다.
        private void WalkOut(Vector3 spot)
        {
            Release();
            Vector3 start = transform.position;
            Quaternion turned = transform.rotation, facing = Quaternion.LookRotation(Vector3.back);
            Tween.Custom(this, 0f, 1f, 0.4f, (self, t) => self.transform.SetPositionAndRotation(
                Vector3.Lerp(start, spot, t) + Vector3.up * (0.35f * 4f * t * (1f - t)), Quaternion.Slerp(turned, facing, t)), Ease.Linear);
        }

        // 두 마디 팔을 target에 닿게 굽힌다. 팔꿈치는 pole 쪽으로 나온다.
        private static void Bend(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 pole)
        {
            float a = Vector3.Distance(upper.position, lower.position), b = Vector3.Distance(lower.position, end.position);
            Vector3 to = target - upper.position;
            float c = Mathf.Clamp(to.magnitude, 0.05f, a + b - 0.001f);
            Vector3 way = to.normalized;
            float cos = Mathf.Clamp((a * a + c * c - b * b) / (2f * a * c), -1f, 1f);
            Vector3 elbow = upper.position + way * (a * cos) + Vector3.ProjectOnPlane(pole, way).normalized * (a * Mathf.Sqrt(1f - cos * cos));
            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, elbow - upper.position) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, target - lower.position) * lower.rotation;
        }

        private void LateUpdate()
        {
            if (view != null) nameLabel.transform.rotation = Quaternion.LookRotation(nameLabel.transform.position - view.position);
        }
    }
}
