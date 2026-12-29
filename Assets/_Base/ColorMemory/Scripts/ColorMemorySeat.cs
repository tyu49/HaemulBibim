using HaemulBibim.Board;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace HaemulBibim.ColorMemory
{
    /// <summary>한 자리에 앉은 사람</summary>
    public sealed class ColorMemoryPlayer
    {
        public string Name;
        public PlayerLook Look;
        public bool IsLocal;
    }

    /// <summary>한 사람의 자리. 캐릭터의 움직임, 발판, 입력한 색을 보여 주는 전구, 이름표를 맡는다.</summary>
    public sealed class ColorMemorySeat : MonoBehaviour
    {
        private const float HopTime = 0.13f;

        [SerializeField] private BoardPlayerMotion avatar;
        [SerializeField] private TextMeshPro nameLabel;
        [Tooltip("내 자리에만 보이는 키 글자. 발판과 같은 순서다.")]
        [SerializeField] private GameObject keys;
        [Tooltip("내 자리를 비추는 고리")]
        [SerializeField] private GameObject localMark;
        [SerializeField] private Transform[] pads;
        [SerializeField] private Renderer[] bulbs;
        [SerializeField] private Material[] padColors, litColors;
        [SerializeField] private Material bulbOff, bulbHidden, bulbUnused;
        [SerializeField] private Color localNameColor = new(1f, 0.86f, 0.3f);

        private Animator animator;
        private Transform view;
        private Vector3 home, padHome;
        private Vector3 bulbScale;
        private string playerName;
        private Tween move;
        private int litPad = -1;
        private float unlightAt;

        public Vector3 Center => avatar.transform.position + Vector3.up * 0.8f;

        private void Awake()
        {
            animator = avatar.GetComponent<Animator>();
            home = avatar.transform.localPosition;
            padHome = pads[0].localPosition;
            bulbScale = bulbs[0].transform.localScale;
            avatar.gameObject.SetActive(false);
            nameLabel.gameObject.SetActive(false);
            ShowKeys(false);
            localMark.SetActive(false);
        }

        public void Setup(ColorMemoryPlayer player, Transform cameraView)
        {
            view = cameraView;
            avatar.gameObject.SetActive(true);
            PlayerLookView.Apply(avatar, PlayerLookCatalog.Instance.Validate(player.Look));
            playerName = nameLabel.text = player.Name;
            nameLabel.color = player.IsLocal ? localNameColor : Color.white;
            localMark.SetActive(player.IsLocal);
        }

        /// <summary>가운데로 돌아가 화면을 본다. 전구는 끄고, 이번에 쓰지 않는 칸은 판과 같은 검은색으로 감춘다.</summary>
        public void Restore(int length)
        {
            animator.CrossFadeInFixedTime("Idle", 0.1f, 0, 0f);
            MoveTo(home, 0.25f, 0.2f);
            avatar.transform.localRotation = Quaternion.identity;
            nameLabel.gameObject.SetActive(true);
            for (int i = 0; i < bulbs.Length; i++)
            {
                bulbs[i].sharedMaterial = i < length ? bulbOff : bulbUnused;
                bulbs[i].transform.localScale = bulbScale;
            }
        }

        public void ShowKeys(bool show)
        {
            keys.SetActive(show);
            nameLabel.enabled = !show;
        }

        /// <summary>발판으로 뛰어 밟는다.</summary>
        public void StepOn(int color)
        {
            Vector3 target = pads[color].localPosition;
            Vector3 way = target - avatar.transform.localPosition;
            way.y = 0f;
            if (way.sqrMagnitude > 0.01f) avatar.transform.localRotation = Quaternion.LookRotation(way);
            target.y = home.y + 0.12f;
            MoveTo(target, HopTime, 0.4f);
            Unlight();
            litPad = color;
            unlightAt = Time.time + 0.28f;
            pads[color].GetComponentInChildren<Renderer>().sharedMaterial = litColors[color];
            Tween.StopAll(pads[color]);
            pads[color].localPosition = new Vector3(pads[color].localPosition.x, padHome.y, pads[color].localPosition.z);
            Tween.PunchLocalPosition(pads[color], Vector3.down * 0.12f, 0.25f, 4f);
        }

        /// <summary>남의 자리는 무슨 색을 골랐는지 숨기고 제자리에서만 뛴다.</summary>
        public void HopInPlace() => MoveTo(home, HopTime * 1.4f, 0.5f);

        public void SetBulb(int index, int color)
        {
            bulbs[index].sharedMaterial = color < 0 ? bulbHidden : litColors[color];
            Punch(bulbs[index].transform);
        }

        /// <summary>고른 색을 보여 주고 틀렸으면 전구를 꺼뜨린다.</summary>
        public void RevealBulb(int index, int color, bool right)
        {
            Transform bulb = bulbs[index].transform;
            bulbs[index].sharedMaterial = color < 0 ? bulbOff : litColors[color];
            Tween.StopAll(bulb);
            bulb.localScale = bulbScale;
            if (right) Punch(bulb);
            else Tween.Scale(bulb, bulbScale * 0.45f, 0.2f, Ease.OutQuad);
        }

        /// <summary>맞히면 뛰고 틀리면 움찔한다.</summary>
        public void React(bool right)
        {
            if (right) MoveTo(home, 0.3f, 0.55f);
            else
            {
                StopMoving();
                avatar.transform.localPosition = home;
                Tween.ShakeLocalPosition(avatar.transform, new Vector3(0.22f, 0f, 0f), 0.3f, 24f);
            }
        }

        public void FaceCamera() => avatar.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        public void ShowTotal(int total)
        {
            nameLabel.text = $"<size=170%>{total}</size>\n{playerName}";
            Punch(nameLabel.transform);
        }

        public void ShowRank(int rank, bool isLast)
        {
            Restore(0);
            FaceCamera();
            nameLabel.text = $"<size=190%>{rank}등</size>\n{playerName}";
            Punch(nameLabel.transform);
            if (rank == 1) animator.CrossFadeInFixedTime("VictoryRide", 0.1f, 0, 0f);
            else if (isLast) animator.CrossFadeInFixedTime("Collapse", 0.1f, 0, 0f);
        }

        /// <summary>화면의 점에서 가장 가까운 발판. 멀면 -1</summary>
        public int PadAt(Vector2 point, Camera camera)
        {
            int found = -1;
            float nearest = Screen.height * 0.045f;
            for (int i = 0; i < pads.Length; i++)
            {
                float distance = Vector2.Distance(point, camera.WorldToScreenPoint(pads[i].position));
                if (distance >= nearest) continue;
                nearest = distance;
                found = i;
            }
            return found;
        }

        private void MoveTo(Vector3 target, float seconds, float height)
        {
            StopMoving();
            Transform body = avatar.transform;
            Vector3 start = body.localPosition;
            move = Tween.Custom(0f, 1f, seconds, t => body.localPosition = Vector3.Lerp(start, target, t) + Vector3.up * (height * 4f * t * (1f - t)), Ease.Linear);
        }

        private void StopMoving()
        {
            move.Stop();
            Tween.StopAll(avatar.transform);
        }

        private static void Punch(Transform target)
        {
            Tween.CompleteAll(target);
            Tween.PunchScale(target, target.localScale * 0.7f, 0.3f, 5f);
        }

        private void Unlight()
        {
            if (litPad < 0) return;
            pads[litPad].GetComponentInChildren<Renderer>().sharedMaterial = padColors[litPad];
            litPad = -1;
        }

        private void LateUpdate()
        {
            if (litPad >= 0 && Time.time >= unlightAt) Unlight();
            if (view != null) nameLabel.transform.rotation = view.rotation;
        }
    }
}
