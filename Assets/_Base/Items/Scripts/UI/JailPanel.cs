using System.Collections;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 감옥 룰렛. 내 얼굴(내가 갇힘)과 손가락(남을 지목) 사이를 불빛이 오가다 멈춘다. 모두가 같은 화면을 본다.
    /// 지목하게 되면 걸린 사람에게만 얼굴 버튼이 뜬다.
    /// </summary>
    public sealed class JailPanel : MonoBehaviour
    {
        private static readonly Color Lit = new Color(1f, 0.76f, 0.16f), Dark = new Color(0.17f, 0.22f, 0.36f);

        [SerializeField] private BoardJail jail;
        [SerializeField] private CanvasGroup dim;
        [SerializeField] private RectTransform wheel;
        [Tooltip("0은 내가 갇힘, 1은 다른 사람 지목")]
        [SerializeField] private RectTransform[] sides;
        [SerializeField] private Image[] frames;
        [SerializeField] private PlayerFace actorFace;
        [SerializeField] private Graphic bars;
        [SerializeField] private RectTransform row;
        [SerializeField] private PlayerFace[] faces;
        [Tooltip("얼굴마다 지목당하면 떨어지는 창살")]
        [SerializeField] private RectTransform[] faceBars;
        [SerializeField] private RectTransform waiting;
        [SerializeField] private TextMeshProUGUI timer;

        private float closesAt;
        private bool sent;

        private void Awake()
        {
            foreach (PlayerFace face in faces) face.button.onClick.AddListener(() => Choose(face));
            Hide();
        }

        private void OnEnable()
        {
            jail.Spun += Spin;
            jail.Asked += Ask;
            jail.Picked += Slam;
            jail.Decided += Hide;
            jail.Closed += Hide;
        }

        private void OnDisable()
        {
            jail.Spun -= Spin;
            jail.Asked -= Ask;
            jail.Picked -= Slam;
            jail.Decided -= Hide;
            jail.Closed -= Hide;
        }

        private void Spin(ulong actor, bool sendsOther, float seconds)
        {
            StopAllCoroutines();
            actorFace.Show(jail.Items, actor);
            dim.gameObject.SetActive(true);
            wheel.gameObject.SetActive(true);
            row.gameObject.SetActive(false);
            waiting.gameObject.SetActive(false);
            timer.text = "";
            Tween.Alpha(dim, 0f, 1f, 0.15f);
            Tween.Scale(wheel, 0.5f, 1f, 0.3f, Ease.OutBack);
            StartCoroutine(PlaySpin(sendsOther ? 1 : 0, seconds));
        }

        private IEnumerator PlaySpin(int result, float seconds)
        {
            // 점점 느려지다가 정해진 쪽에서 멈춘다. 짝수 번 옮기면 처음 켠 쪽으로 돌아온다.
            const int hops = 18;
            int lit = result;
            float total = 0f;
            for (int i = 1; i <= hops; i++) total += Gap(i, hops);
            Light(lit);
            for (int i = 1; i <= hops; i++)
            {
                yield return new WaitForSecondsRealtime(Gap(i, hops) / total * (seconds - 0.1f));
                lit = 1 - lit;
                Light(lit);
            }

            sides[1 - result].localScale = Vector3.one * 0.82f;
            frames[1 - result].color = Dark;
            Tween.Scale(sides[result], 1.45f, 1.18f, 0.4f, Ease.OutBounce);
            Tween.PunchLocalPosition(wheel, new Vector3(0f, 26f, 0f), 0.35f, 10f);
            if (result == 0)
            {

                Tween.UIAnchoredPositionY(bars.rectTransform, 260f, 0f, 0.22f, Ease.InCubic);
            }
        }

        private static float Gap(int hop, int hops)
        {
            float t = (float)hop / hops;
            return 0.05f + 0.55f * t * t * t;
        }

        private void Light(int side)
        {
            for (int i = 0; i < sides.Length; i++)
            {
                frames[i].color = i == side ? Lit : Dark;
                sides[i].localScale = Vector3.one * (i == side ? 1.08f : 0.94f);
            }
        }

        private void Ask(ulong actor, ulong[] targets, float seconds)
        {
            sent = false;
            closesAt = Time.unscaledTime + seconds;
            bool mine = actor == jail.NetworkManager.LocalClientId;
            wheel.gameObject.SetActive(false);
            row.gameObject.SetActive(true);
            for (int i = 0; i < faces.Length; i++)
            {
                bool used = i < targets.Length && faces[i].Show(jail.Items, targets[i]);
                faces[i].gameObject.SetActive(used);
                faceBars[i].gameObject.SetActive(false);
                faces[i].transform.localScale = Vector3.one;
                if (used) faces[i].button.interactable = mine;
            }
            waiting.gameObject.SetActive(!mine);
            Tween.Scale(row, 0.5f, 1f, 0.3f, Ease.OutBack);
        }

        private void Choose(PlayerFace face)
        {
            if (sent) return;
            sent = true;
            foreach (PlayerFace other in faces) other.SetUsable(other == face);
            jail.ChooseRpc(face.ClientId);
        }

        /// <summary>고른 얼굴에 창살이 쾅 떨어지고 나머지는 흐려진다.</summary>
        private void Slam(ulong target)
        {
            sent = true;
            waiting.gameObject.SetActive(false);
            timer.text = "";
            for (int i = 0; i < faces.Length; i++)
            {
                if (!faces[i].gameObject.activeSelf) continue;
                bool caught = faces[i].ClientId == target;
                faces[i].SetUsable(caught);
                faces[i].transform.localScale = Vector3.one * (caught ? 1.2f : 0.8f);
                if (!caught) continue;
                faceBars[i].gameObject.SetActive(true);
                Tween.UIAnchoredPositionY(faceBars[i], 320f, 0f, 0.2f, Ease.InCubic);
                Tween.PunchLocalPosition(dim.transform, new Vector3(0f, 34f, 0f), 0.4f, 12f, startDelay: 0.2f);
            }
        }

        private void Hide()
        {
            StopAllCoroutines();
            dim.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!sent && row.gameObject.activeInHierarchy) timer.text = Mathf.CeilToInt(Mathf.Max(0f, closesAt - Time.unscaledTime)).ToString();
        }
    }
}
