using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HaemulBibim.Board
{
    /// <summary>보드 맵의 화면 UI. 상태를 읽어 보여주고 버튼 입력을 서버에 의도로 보낸다.</summary>
    public sealed class BoardTurnHud : MonoBehaviour
    {
        [SerializeField] private BoardTurnManager manager;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private CanvasGroup group;

        [SerializeField] private Text roundText;

        [Header("차례 안내")]
        [SerializeField] private RectTransform banner;
        [SerializeField] private Image bannerBackground;
        [SerializeField] private Text bannerText;

        [Header("주사위")]
        [SerializeField] private Button rollButton;
        [SerializeField] private RectTransform diceView;
        [SerializeField] private RectTransform sumRoot;
        [SerializeField] private Text sumText;
        [SerializeField] private Text doubleText;

        [Header("이동")]
        [SerializeField] private RectTransform stepsRoot;
        [SerializeField] private Image stepsBackground;
        [SerializeField] private Text stepsText;

        [Header("안내와 시작")]
        [SerializeField] private RectTransform promptRoot;
        [SerializeField] private Text promptText;
        [SerializeField] private Button startButton;

        private Transform stepsTarget;
        private float bannerAge = 99f, sumAge = 99f, stepsAge = 99f, diceShown;
        private float rollSince;
        private bool diceVisible, rollSent, rolling, cinematic, finishShown, specialShown;
        private SpecialDicePanel special;

        private void Awake()
        {
            rollButton.onClick.AddListener(Roll);
            special = SpecialDicePanel.Create(rollButton, bannerText.font, Roll);
            startButton.onClick.AddListener(() => manager.RequestStartRpc());
            banner.gameObject.SetActive(false);
            diceView.gameObject.SetActive(false);
            sumRoot.gameObject.SetActive(false);
            stepsRoot.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            manager.StateChanged += Refresh;
            Refresh();
        }

        private void OnDisable() => manager.StateChanged -= Refresh;

        private void Roll()
        {
            if (rollSent || !CanRoll) return;
            rollSent = true;
            if (manager.IsSpecialDice.Value) manager.RequestSpecialRollRpc(special.First, special.Second);
            else manager.RequestRollRpc();
        }

        private bool CanRoll => manager.IsMyTurn && manager.Phase.Value == BoardTurnPhase.WaitForRoll;

        // ---------- 연출에서 부르는 표시 ----------

        /// <summary>컷신 동안 UI를 숨긴다.</summary>
        public void SetCinematic(bool on)
        {
            cinematic = on;
            group.interactable = group.blocksRaycasts = !on;
        }

        public void ShowTurnBanner(int slot)
        {
            bannerAge = 0f;
            bannerBackground.color = BoardTurnView.PlayerColors[slot];
            bannerText.text = manager.IsExtraRoll.Value ? "한 번 더!" : manager.IsMyTurn ? "내 차례!" : $"{NameOf(slot)}의 차례!";
            banner.gameObject.SetActive(true);
        }

        private void ShowSpecialBanner()
        {
            bannerAge = 0f;
            bannerBackground.color = SpecialDicePanel.Gold;
            bannerText.text = "특수 주사위!";
            banner.gameObject.SetActive(true);
            HaemulAudio.OneShot(HaemulAudio.Clips.coin, 0.6f);
        }

        private void ShowFinishBanner()
        {
            bannerAge = 0f;
            bannerBackground.color = new Color(0.95f, 0.62f, 0.1f);
            bannerText.text = "게임 종료!";
            banner.gameObject.SetActive(true);
        }

        public void ShowDice(bool visible)
        {
            diceVisible = visible;
            if (visible)
            {
                diceView.gameObject.SetActive(true);
                sumRoot.gameObject.SetActive(false);
            }
        }

        public void ShowSum(int first, int second)
        {
            int total = first + second;
            sumAge = 0f;
            sumText.text = total.ToString();
            sumText.fontSize = Mathf.RoundToInt(Mathf.Lerp(130f, 210f, Mathf.InverseLerp(2f, 12f, total)));
            sumText.color = total >= 10 ? new Color(1f, 0.82f, 0.2f) : Color.white;
            doubleText.gameObject.SetActive(first == second);
            sumRoot.gameObject.SetActive(true);
        }

        public void ShowSteps(Transform target, int steps, int slot)
        {
            stepsTarget = target;
            stepsAge = 0f;
            stepsText.text = steps.ToString();
            stepsBackground.color = BoardTurnView.PlayerColors[slot];
            stepsRoot.gameObject.SetActive(steps > 0);
        }

        public void HideSteps(bool keep)
        {
            if (!keep) stepsRoot.gameObject.SetActive(false);
        }

        // ---------- 상태 반영 ----------

        private string NameOf(int slot)
        {
            foreach (BoardTurnPlayer player in manager.Players)
                if (player.Slot == slot) return player.Name.ToString();
            return string.Empty;
        }

        private void Refresh()
        {
            bool online = manager.IsSpawned;
            BoardTurnPhase phase = online ? manager.Phase.Value : BoardTurnPhase.Waiting;
            bool waiting = phase == BoardTurnPhase.Waiting;
            if (phase != BoardTurnPhase.WaitForRoll) rollSent = rolling = false;
            else if (!rolling)
            {
                rolling = true;
                rollSince = Time.time;
            }
            if (phase == BoardTurnPhase.MatchEnd && !finishShown) ShowFinishBanner();
            finishShown = phase == BoardTurnPhase.MatchEnd;

            roundText.transform.parent.gameObject.SetActive(online && !waiting);
            roundText.text = !online ? string.Empty
                : $"{manager.RoundInMap} / {manager.RoundsPerMap} 라운드";
            startButton.gameObject.SetActive(online && waiting && manager.IsServer);
            bool specialDice = online && phase == BoardTurnPhase.WaitForRoll && manager.IsSpecialDice.Value;
            rollButton.gameObject.SetActive(online && CanRoll && !specialDice);
            special.Show(specialDice && CanRoll && !rollSent);
            // 황금 주사위 아이템으로 바뀐 것은 아이템 알림이 대신 알려 준다.
            if (specialDice && !specialShown && Time.time - rollSince < 0.5f) ShowSpecialBanner();
            // 아이템 대결로 잠깐 멈췄다 돌아올 때는 같은 특수 주사위이므로 다시 알리지 않는다.
            specialShown = online && manager.IsSpecialDice.Value && (specialShown || specialDice);
        }

        private void Update()
        {
            if (!BoardSettingsMenu.IsOpen && !TaxiPanel.IsOpen && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) Roll();

            // 고르던 눈이 있으면 시간이 끝나기 직전에 그대로 굴린다.
            if (special.gameObject.activeSelf && manager.RemainingSeconds < 0.5f) Roll();

            group.alpha = Mathf.MoveTowards(group.alpha, cinematic ? 0f : 1f, Time.deltaTime * 3f);
            UpdatePrompt();
            UpdateBanner();
            UpdateDice();
            UpdateSteps();

            if (rollButton.gameObject.activeSelf)
                rollButton.transform.localScale = Vector3.one * (1f + 0.045f * Mathf.Sin(Time.time * 5f));
        }

        private void UpdatePrompt()
        {
            string message = string.Empty;
            if (manager.IsSpawned)
            {
                int seconds = Mathf.CeilToInt(manager.RemainingSeconds);
                bool mine = manager.IsMyTurn;
                switch (manager.Phase.Value)
                {
                    case BoardTurnPhase.TurnStart:
                    case BoardTurnPhase.TurnEnd:
                        if (!mine && manager.Status && manager.Status.Selecting.Value != BoardPlayerStatus.Selection.None)
                        {
                            string subject = manager.Status.Selecting.Value == BoardPlayerStatus.Selection.Job ? "직업" : "스탯";
                            message = $"{subject} 선택 중   {Mathf.Max(0, seconds - 2)}초";
                        }
                        break;
                    case BoardTurnPhase.Waiting:
                        message = manager.IsServer ? $"{manager.Players.Count}명 접속 중" : "방장이 시작하기를 기다리는 중";
                        break;
                    case BoardTurnPhase.WaitForRoll when manager.IsSpecialDice.Value && !mine:
                        message = $"특수 주사위의 눈을 고르는 중 {seconds}초";
                        break;
                    case BoardTurnPhase.WaitForRoll:
                        message = mine ? $"남은 시간 {seconds}초" : $"주사위를 기다리는 중 {seconds}초";
                        break;
                    case BoardTurnPhase.ChooseBranch:
                        message = mine ? $"남은 {manager.Remaining.Value}칸, 갈 길의 화살표를 누르세요  {seconds}초" : $"길을 고르는 중 {seconds}초";
                        break;
                }
            }

            promptRoot.gameObject.SetActive(message.Length > 0);
            if (promptText.text != message) promptText.text = message;
        }

        private void UpdateBanner()
        {
            if (!banner.gameObject.activeSelf) return;

            // 왼쪽에서 들어와 잠깐 멈췄다가 오른쪽으로 빠진다.
            bannerAge += Time.deltaTime;
            float enter = 1f - Mathf.Pow(1f - Mathf.Clamp01(bannerAge / 0.28f), 3f);
            float exit = Mathf.Pow(Mathf.Clamp01((bannerAge - 1.15f) / 0.25f), 3f);
            banner.anchoredPosition = new Vector2(Mathf.Lerp(-2200f, 0f, enter) + 2200f * exit, banner.anchoredPosition.y);
            if (bannerAge > 1.45f) banner.gameObject.SetActive(false);
        }

        private void UpdateDice()
        {
            diceShown = Mathf.MoveTowards(diceShown, diceVisible ? 1f : 0f, Time.deltaTime * 6f);
            if (!diceView.gameObject.activeSelf) return;

            float eased = 1f - Mathf.Pow(1f - diceShown, 3f);
            diceView.anchoredPosition = new Vector2(0f, Mathf.Lerp(-760f, 10f, eased));
            if (diceShown <= 0f) diceView.gameObject.SetActive(false);

            if (!sumRoot.gameObject.activeSelf) return;
            sumAge += Time.deltaTime;
            sumRoot.localScale = Vector3.one * Punch(sumAge / 0.3f);
        }

        private void UpdateSteps()
        {
            if (!stepsRoot.gameObject.activeSelf || stepsTarget == null) return;

            stepsAge += Time.deltaTime;
            stepsRoot.position = worldCamera.WorldToScreenPoint(stepsTarget.position + Vector3.up * 2.7f);
            stepsRoot.localScale = Vector3.one * Mathf.Lerp(1.45f, 1f, Mathf.Clamp01(stepsAge / 0.16f));
        }

        private static float Punch(float t)
        {
            t = Mathf.Clamp01(t) - 1f;
            return Mathf.Max(0.001f, 1f + 3.4f * t * t * t + 2.4f * t * t);
        }
    }
}
