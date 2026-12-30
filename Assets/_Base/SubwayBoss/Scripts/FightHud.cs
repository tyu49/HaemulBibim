using System.Collections.Generic;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HaemulBibim.SubwayBoss
{
    /// <summary>싸우는 동안의 화면. 체력과 스태미나, 물약, 동료, 보스의 체력을 그림과 막대로 보여 준다.</summary>
    public sealed class FightHud : MonoBehaviour
    {
        /// <summary>줄어든 만큼 잠깐 남았다가 따라 줄어드는 막대</summary>
        private sealed class Bar
        {
            private readonly RectTransform fill, ghost;
            private float shown = 1f, late = 1f, wait;

            public Bar(RectTransform root)
            {
                ghost = (RectTransform)root.Find("Ghost");
                fill = (RectTransform)root.Find("Fill");
            }

            public void Set(float amount)
            {
                if (amount < shown - 0.001f) wait = 0.55f;
                shown = amount;
                wait -= Time.deltaTime;
                late = shown > late ? shown : wait > 0f ? late : Mathf.MoveTowards(late, shown, Time.deltaTime * 0.7f);
                fill.anchorMax = new Vector2(shown, 1f);
                ghost.anchorMax = new Vector2(late, 1f);
            }
        }

        [SerializeField] private CanvasGroup fight;
        [Header("나")]
        [SerializeField] private RectTransform health, stamina;
        [SerializeField] private TextMeshProUGUI flasks;
        [SerializeField] private RectTransform flaskIcon;
        [Header("동료")]
        [Tooltip("이름(Name), 막대(Bar), 쓰러짐(Down)을 가진 줄")]
        [SerializeField] private RectTransform[] mates;
        [Tooltip("쓰러진 동료의 머리 위. 채워지는 고리(Fill)와 E 키(Key)")]
        [SerializeField] private RectTransform[] rescues;
        [Header("보스")]
        [SerializeField] private RectTransform bossHealth;
        [SerializeField] private TextMeshProUGUI bossDamage;
        [SerializeField] private RectTransform lockMark;
        [Header("알림")]
        [SerializeField] private CanvasGroup keys;
        [SerializeField] private CanvasGroup hurt, flash, danger, titleGroup, resultGroup, moneyGroup, again;
        [SerializeField] private RectTransform title;
        [SerializeField] private TextMeshProUGUI resultText, moneyText;
        [SerializeField] private Color winColor, loseColor;
        [SerializeField] private RectTransform[] letterbox;

        private readonly List<Bar> mateBars = new();
        private Bar myHealth, myStamina, bossBar;
        private RectTransform canvas;
        private float box = 1f, damageSum, damageLeft, low;
        private int shownFlasks = -1;

        public bool Letterbox { get; set; } = true;

        private void Awake()
        {
            canvas = (RectTransform)transform;
            fight.alpha = keys.alpha = hurt.alpha = flash.alpha = danger.alpha = titleGroup.alpha = resultGroup.alpha = moneyGroup.alpha = again.alpha = 0f;
            myHealth = new Bar(health);
            myStamina = new Bar(stamina);
            bossBar = new Bar(bossHealth);
            bossDamage.text = string.Empty;
            foreach (RectTransform row in mates)
            {
                mateBars.Add(new Bar((RectTransform)row.Find("Bar")));
                row.gameObject.SetActive(false);
            }
            foreach (RectTransform mark in rescues) mark.gameObject.SetActive(false);
            lockMark.gameObject.SetActive(false);
        }

        public void SetupMate(int row, HeroView hero)
        {
            mates[row].gameObject.SetActive(true);
            var label = mates[row].Find("Name").GetComponent<TextMeshProUGUI>();
            label.text = hero.PlayerName;
            label.color = Color.Lerp(hero.BodyColor, Color.white, 0.45f);
        }

        public void ShowFight(bool visible) => Tween.Alpha(fight, visible ? 1f : 0f, 0.4f);

        public void ShowKeys(float seconds)
        {
            keys.alpha = 1f;
            Tween.Alpha(keys, 0f, 0.6f, startDelay: seconds);
        }

        public void SetMe(in HeroState hero)
        {
            float share = hero.Health / HeroRules.MaxHealth;
            myHealth.Set(share);
            myStamina.Set(hero.Stamina / HeroRules.MaxStamina);
            low = hero.IsUp ? Mathf.InverseLerp(0.4f, 0.12f, share) : 0.8f;
            if (shownFlasks == hero.Flasks) return;
            if (shownFlasks >= 0) Tween.PunchScale(flaskIcon, Vector3.one * 0.35f, 0.3f, 7f);
            shownFlasks = hero.Flasks;
            flasks.text = shownFlasks.ToString();
        }

        /// <summary>스태미나나 물약이 없어 못 했다.</summary>
        public void Refuse(bool isFlask)
        {
            RectTransform target = isFlask ? flaskIcon : stamina;
            Tween.StopAll(target);
            target.localRotation = Quaternion.identity;
            Tween.PunchLocalRotation(target, new Vector3(0f, 0f, isFlask ? 25f : 3f), 0.3f, 14f);
        }

        public void SetMate(int row, in HeroState hero)
        {
            mateBars[row].Set(hero.Health / HeroRules.MaxHealth);
            mates[row].Find("Down").gameObject.SetActive(!hero.IsUp);
        }

        /// <summary>쓰러진 사람의 자리를 알린다. 화면 밖이면 가장자리에 붙는다.</summary>
        public void SetRescue(int index, bool isVisible, Vector3 world, float share, bool isNear, Camera view)
        {
            RectTransform mark = rescues[index];
            if (mark.gameObject.activeSelf != isVisible) mark.gameObject.SetActive(isVisible);
            if (!isVisible) return;
            Vector3 point = view.WorldToViewportPoint(world);
            if (point.z < 0f) point = new Vector3(1f - point.x, 0.12f, 0f);
            Place(mark, new Vector2(Mathf.Clamp(point.x, 0.06f, 0.94f), Mathf.Clamp(point.y, 0.2f, 0.86f)));
            mark.Find("Fill").GetComponent<Image>().fillAmount = share;
            mark.Find("Key").gameObject.SetActive(isNear);
            mark.localScale = Vector3.one * (isNear ? 1.25f : 1f + 0.08f * Mathf.Sin(Time.time * 6f));
        }

        public void SetBoss(in BossState boss) => bossBar.Set(boss.Health / Mathf.Max(1f, boss.MaxHealth));

        public void SetLock(Vector3? world, Camera view)
        {
            Vector3 point = world.HasValue ? view.WorldToViewportPoint(world.Value) : Vector3.back;
            bool isVisible = point.z > 0f;
            if (lockMark.gameObject.activeSelf != isVisible) lockMark.gameObject.SetActive(isVisible);
            if (isVisible) Place(lockMark, point);
        }

        private void Place(RectTransform item, Vector2 viewport)
        {
            item.anchorMin = item.anchorMax = Vector2.zero;
            item.anchoredPosition = Vector2.Scale(viewport, canvas.rect.size);
        }

        /// <summary>내가 준 피해. 이어서 때리면 더해진다.</summary>
        public void AddDamage(float amount, bool isCritical)
        {
            damageSum = damageLeft > 0f ? damageSum + amount : amount;
            damageLeft = 2.2f;
            bossDamage.text = Mathf.RoundToInt(damageSum).ToString();
            bossDamage.color = isCritical ? new Color(1f, 0.8f, 0.3f) : Color.white;
            Tween.StopAll(bossDamage.transform);
            Tween.Scale(bossDamage.transform, isCritical ? 1.7f : 1.25f, 1f, 0.2f, Ease.OutQuad);
        }

        public void ShowTitle()
        {
            titleGroup.alpha = 1f;
            Tween.Scale(title, 2.6f, 1f, 0.18f, Ease.InQuad);
            Tween.Alpha(titleGroup, 0f, 0.5f, startDelay: 2f);
        }

        public void Hurt(float strength)
        {
            Tween.StopAll(hurt);
            Tween.Alpha(hurt, strength, 0f, 0.7f, Ease.OutQuad);
        }

        public void Flash(float strength)
        {
            Tween.StopAll(flash);
            Tween.Alpha(flash, strength, 0f, 0.3f, Ease.OutQuad);
        }

        public void ShowResult(bool won)
        {
            low = 0f;
            resultText.text = won ? "단소살인마 격퇴" : "전멸";
            resultText.color = won ? winColor : loseColor;
            Tween.Alpha(resultGroup, 1f, 1.1f);
            Tween.Scale(resultText.transform, 0.86f, 1f, 5f, Ease.OutQuad);
            // 글자 사이가 천천히 벌어진다.
            Tween.Custom(resultText, 4f, 34f, 5f, (label, space) => label.characterSpacing = space, Ease.OutQuad);
        }

        /// <summary>돈은 1이 1만이다.</summary>
        public void ShowMoney(int amount)
        {
            if (amount == 0) return;
            moneyText.text = $"{amount:+#;-#}만";
            moneyText.color = amount > 0 ? new Color(1f, 0.86f, 0.4f) : new Color(1f, 0.45f, 0.4f);
            Tween.Alpha(moneyGroup, 1f, 0.4f);
            Tween.PunchScale(moneyGroup.transform, Vector3.one * 0.25f, 0.4f, 6f);
        }

        public void ShowAgain() => Tween.Alpha(again, 1f, 0.3f);

        private void Update()
        {
            box = Mathf.MoveTowards(box, Letterbox ? 1f : 0f, Time.deltaTime * 3f);
            foreach (RectTransform bar in letterbox) bar.localScale = new Vector3(1f, box, 1f);
            danger.alpha = Mathf.Lerp(danger.alpha, low * (0.65f + 0.35f * Mathf.Sin(Time.time * 5f)), 1f - Mathf.Exp(-6f * Time.deltaTime));
            if (damageLeft <= 0f || (damageLeft -= Time.deltaTime) > 0f) return;
            bossDamage.text = string.Empty;
        }
    }
}
