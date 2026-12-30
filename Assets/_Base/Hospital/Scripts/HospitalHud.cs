using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.Hospital
{
    /// <summary>탈출 화면의 아이콘들. 글자는 시간, 이름, 바뀐 돈과 건강 숫자뿐이다.</summary>
    public sealed class HospitalHud : MonoBehaviour
    {
        private static readonly Color Missing = new(1f, 1f, 1f, 0.22f), Found = new(1f, 0.72f, 0.28f), Green = new(0.36f, 1f, 0.6f), Red = new(1f, 0.33f, 0.28f);
        private const float RippleSeconds = 1.6f;

        [SerializeField] private CanvasGroup play, personKeys, monsterKeys, use, stamina, claw, watch, danger, cover, flash, role;
        [SerializeField] private Image exitIcon, staminaFill, useIcon, clawFill, roleIcon;
        [SerializeField] private Image[] fuses, ripples;
        [SerializeField] private Sprite hideSprite, leaveSprite, searchSprite, monsterSprite, personSprite, exitSprite;
        [SerializeField] private TextMeshProUGUI timer, watchName, roleName, countdown;
        [SerializeField] private GameObject roleMonster, retry;

        [Header("한 사람에 하나씩")]
        [SerializeField] private RectTransform[] rows;
        [SerializeField] private Image[] faces;
        [Tooltip("한 줄에 3개씩")]
        [SerializeField] private Image[] hearts;
        [SerializeField] private RectTransform[] rewards;
        [SerializeField] private TextMeshProUGUI[] moneyLabels, healthLabels;

        private readonly Vector3[] rewardPlaces = new Vector3[4];
        private Vector3[] ripplePlaces;
        private float[] rippleAges, rippleSizes;
        private Canvas canvas;
        private Camera view;
        private int shownFuses, nextRipple;
        private bool showsRewards;

        private void Awake()
        {
            foreach (CanvasGroup group in new[] { play, personKeys, monsterKeys, use, stamina, claw, watch, danger, flash, role }) group.alpha = 0f;
            canvas = GetComponent<Canvas>();
            cover.alpha = 1f;
            foreach (Image fuse in fuses) fuse.color = Missing;
            exitIcon.color = Missing;
            countdown.text = "";
            retry.SetActive(false);
            foreach (RectTransform reward in rewards) reward.gameObject.SetActive(false);
            ripplePlaces = new Vector3[ripples.Length];
            rippleAges = new float[ripples.Length];
            rippleSizes = new float[ripples.Length];
            foreach (Image ripple in ripples) ripple.enabled = false;
        }

        public void Setup(Camera camera, int fuseCount, Color?[] people)
        {
            view = camera;
            for (int i = 0; i < fuses.Length; i++) fuses[i].gameObject.SetActive(i < fuseCount);
            int line = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                // 괴물은 줄에 넣지 않는다.
                bool isShown = i < people.Length && people[i].HasValue;
                rows[i].gameObject.SetActive(isShown);
                if (!isShown) continue;
                rows[i].anchoredPosition += Vector2.down * (line++ * 66f);
                faces[i].color = people[i].Value;
            }
        }

        // ---------- 역할 ----------

        /// <summary>깜깜한 화면에 내 역할과, 누가 괴물인지 보여 준다.</summary>
        public void ShowRole(bool isMonster, string monsterName)
        {
            roleIcon.sprite = isMonster ? monsterSprite : personSprite;
            roleIcon.color = isMonster ? Red : Color.white;
            roleMonster.SetActive(!isMonster);
            roleName.text = monsterName;
            Tween.Alpha(role, 1f, 0.12f);
            Tween.Scale(roleIcon.transform, 1.6f, 1f, 0.35f, Ease.OutExpo);
            Tween.ShakeLocalPosition(role.transform, Vector3.one * (isMonster ? 26f : 8f), 0.5f);
        }

        public void HideRole() => Tween.Alpha(role, 0f, 0.35f);

        public void ShowPlay(bool isMonster)
        {
            Tween.Alpha(play, 1f, 0.6f);
            claw.alpha = isMonster ? 1f : 0f;
            CanvasGroup keys = isMonster ? monsterKeys : personKeys;
            Tween.Alpha(keys, 1f, 0.4f);
            Tween.Alpha(keys, 0f, 0.8f, startDelay: 10f);
        }

        /// <summary>붙잡혔거나 나간 뒤에 다른 사람의 눈으로 지켜본다.</summary>
        public void ShowWatch(string playerName)
        {
            HideTools();
            watchName.text = playerName;
            Tween.Alpha(watch, 1f, 0.4f);
        }

        private void HideTools()
        {
            Tween.StopAll(personKeys);
            Tween.StopAll(monsterKeys);
            foreach (CanvasGroup group in new[] { personKeys, monsterKeys, use, stamina, claw, danger }) group.alpha = 0f;
        }

        public void HidePlay()
        {
            HideTools();
            Tween.StopAll(play);
            Tween.StopAll(watch);
            play.alpha = watch.alpha = 0f;
            countdown.text = "";
            foreach (Image ripple in ripples) ripple.enabled = false;
        }

        // ---------- 하는 동안 ----------

        public void SetFuses(int collected)
        {
            if (collected == shownFuses) return;
            // 어느 것을 주웠든 왼쪽부터 켠다.
            int before = HospitalRules.BitCount(shownFuses), now = HospitalRules.BitCount(collected);
            shownFuses = collected;
            for (int i = before; i < now; i++)
            {
                fuses[i].color = Found;
                Tween.PunchScale(fuses[i].transform, Vector3.one * 0.7f, 0.5f);
            }
        }

        public void ShowExitOpen()
        {
            exitIcon.color = Green;
            Tween.PunchScale(exitIcon.transform, Vector3.one * 0.9f, 0.7f);
        }

        public void SetPerson(int seat, in HospitalPose pose)
        {
            for (int i = 0; i < 3; i++)
            {
                Image heart = hearts[seat * 3 + i];
                bool isLeft = i < pose.Lives && pose.State == PersonState.Active;
                if (heart.enabled == isLeft) continue;
                heart.enabled = isLeft;
                if (!isLeft) Tween.PunchScale(rows[seat], Vector3.one * 0.4f, 0.4f);
            }
            if (pose.State == PersonState.Caught) faces[seat].color = Missing;
            else if (pose.State == PersonState.Escaped && faces[seat].sprite != exitSprite)
            {
                faces[seat].sprite = exitSprite;
                faces[seat].color = Green;
            }
        }

        public void SetTime(float seconds)
        {
            timer.text = Mathf.CeilToInt(seconds).ToString();
            bool isShort = seconds <= 15f;
            timer.color = isShort ? Red : Color.white;
            timer.transform.localScale = Vector3.one * (isShort ? 1f + 0.18f * (1f - Mathf.Repeat(-seconds, 1f)) : 1f);
        }

        /// <summary>괴물이 풀려날 때까지 남은 시간. 0이면 숨긴다.</summary>
        public void SetCountdown(float seconds) => countdown.text = seconds > 0f ? Mathf.CeilToInt(seconds).ToString() : "";

        /// <summary>가득 차 있으면 막대를 숨긴다.</summary>
        public void SetStamina(float amount, bool isSpent)
        {
            stamina.alpha = Mathf.MoveTowards(stamina.alpha, amount < 0.995f ? 1f : 0f, Time.deltaTime * 4f);
            staminaFill.fillAmount = amount;
            staminaFill.color = isSpent ? Red : Color.white;
        }

        public void SetClaw(float ready)
        {
            if (clawFill.fillAmount < 1f && ready >= 1f) Tween.PunchScale(claw.transform, Vector3.one * 0.35f, 0.35f);
            clawFill.fillAmount = ready;
            clawFill.color = ready >= 1f ? Red : Color.white;
        }

        public void SetUse(bool canUse, bool isMonster, bool isHidden)
        {
            use.alpha = Mathf.MoveTowards(use.alpha, canUse ? 1f : 0f, Time.deltaTime * 6f);
            useIcon.sprite = isMonster ? searchSprite : isHidden ? leaveSprite : hideSprite;
        }

        public void SetDanger(float amount) => danger.alpha = amount;

        /// <summary>괴물의 귀. 소리가 난 곳을 벽 너머로 보여 준다.</summary>
        public void Ripple(Vector3 place, float size, Color color)
        {
            int i = nextRipple++ % ripples.Length;
            ripplePlaces[i] = place;
            rippleAges[i] = 0f;
            rippleSizes[i] = size;
            ripples[i].color = color;
            ripples[i].enabled = true;
        }

        private void LateUpdate()
        {
            for (int i = 0; i < ripples.Length; i++)
            {
                if (!ripples[i].enabled) continue;
                rippleAges[i] += Time.deltaTime;
                float age = rippleAges[i] / RippleSeconds;
                if (age >= 1f) { ripples[i].enabled = false; continue; }
                Vector3 screen = view.WorldToScreenPoint(ripplePlaces[i]);
                // 등 뒤에서 난 소리는 화면 가장자리에 걸친다.
                if (screen.z < 0f) screen = new Vector3(screen.x < Screen.width * 0.5f ? Screen.width : 0f, Screen.height * 0.35f, 1f);
                screen.x = Mathf.Clamp(screen.x, Screen.width * 0.02f, Screen.width * 0.98f);
                screen.y = Mathf.Clamp(screen.y, Screen.height * 0.06f, Screen.height * 0.94f);
                Place(ripples[i].rectTransform, screen);
                float near = Mathf.Clamp(9f / Mathf.Max(2f, screen.z), 0.5f, 2.2f);
                ripples[i].transform.localScale = Vector3.one * (rippleSizes[i] * near * Mathf.Lerp(0.15f, 1f, 1f - (1f - age) * (1f - age)));
                Color color = ripples[i].color;
                color.a = (1f - age) * 0.85f;
                ripples[i].color = color;
            }
            if (!showsRewards) return;
            for (int i = 0; i < rewards.Length; i++)
                if (rewards[i].gameObject.activeSelf) Place(rewards[i], view.WorldToScreenPoint(rewardPlaces[i]));
        }

        private void Place(RectTransform target, Vector2 screen)
        {
            var root = (RectTransform)transform;
            Camera lens = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(root, screen, lens, out Vector3 point)) target.position = point;
        }

        // ---------- 전환과 끝 ----------

        public void Cover(float alpha, float seconds)
        {
            Tween.StopAll(cover);
            if (seconds <= 0f) cover.alpha = alpha;
            else Tween.Alpha(cover, alpha, seconds);
        }

        public void Flash(Color color, float seconds)
        {
            Tween.StopAll(flash);
            flash.GetComponent<Image>().color = color;
            flash.alpha = 1f;
            Tween.Alpha(flash, 0f, seconds, Ease.OutQuad);
        }

        /// <summary>머리 위에 바뀐 돈과 건강을 띄운다.</summary>
        public void ShowReward(int seat, Vector3 place, int money, int health)
        {
            showsRewards = true;
            rewardPlaces[seat] = place;
            Fill(moneyLabels[seat], money);
            Fill(healthLabels[seat], health);
            rewards[seat].gameObject.SetActive(money != 0 || health != 0);
            Tween.Scale(rewards[seat], 0.4f, 1f, 0.4f, Ease.OutBack);
        }

        private static void Fill(TextMeshProUGUI label, int amount)
        {
            label.transform.parent.gameObject.SetActive(amount != 0);
            label.text = amount > 0 ? $"+{amount}" : amount.ToString();
            label.color = amount > 0 ? Green : Red;
        }

        public void ShowRetry() => retry.SetActive(true);
    }
}
