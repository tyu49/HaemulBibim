using System;
using System.Collections.Generic;
using HaemulBibim.Board;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Tyu.Board
{
    [RequireComponent(typeof(BoardTurnManager)), DisallowMultipleComponent]
    public sealed partial class TyuBoardEventLandingBridge : NetworkBehaviour
    {
        [SerializeField] private BoardEventSO[] randomEvents = Array.Empty<BoardEventSO>();
        [SerializeField] private BoardEventPopupPanel popupPanel;
        [SerializeField, Min(0.1f)] private float displaySeconds = 5f;
        [Tooltip("?칸에서 아이템을 주는 카드가 나올 확률(%). 나머지는 다른 카드가 같은 확률로 나온다.")]
        [SerializeField, Range(0f, 100f)] private float itemEventPercent = 15f;
        [Tooltip("고정 건물은 보드의 기존 착지 핸들러에 맡기고 ?칸만 처리합니다.")]
        [SerializeField] private bool randomTilesOnly;

        [Header("은행 대출 UI")]
        [SerializeField] private BoardBankLoanPopupPanel bankLoanPopup;
        [SerializeField, Min(10)] private int maxLoanLimit = BankLoanRules.DefaultMaxLoanLimit;
        [SerializeField, Min(1)] private int loanStepAmount = BankLoanRules.DefaultStepAmount;
        [SerializeField, Min(5f)] private float bankTimeoutSeconds = 20f;

        private BoardTurnManager turns;
        private BoardPlayerStatus status;
        private Font noticeFont;
        private double hideAt;
        private bool bankPopupActive;
        private readonly Dictionary<ulong, KHGMoneyAccount> jobs = new();
        private readonly Dictionary<ulong, KHGStats> statsByPlayer = new();
        private static readonly StatType[] StatTypes = { StatType.Health, StatType.Strength, StatType.Intelligence };

        public override void OnNetworkSpawn()
        {
            turns = GetComponent<BoardTurnManager>();
            status = turns.Status ? turns.Status : GetComponent<BoardPlayerStatus>();
            if (popupPanel != null)
                popupPanel.Closed += OnPopupClosed;
            if (bankLoanPopup != null)
            {
                bankLoanPopup.Confirmed += OnBankLoanConfirmed;
                bankLoanPopup.Cancelled += OnBankLoanCancelled;
            }
            if (IsServer)
            {
                turns.Phase.OnValueChanged += OnPhase;
                if (status && status.UseCareers)
                {
                    turns.PathAdvanced += TrackPath;
                    turns.MapIndex.OnValueChanged += CountMapAsLap;
                }
            }
        }

        public override void OnNetworkDespawn()
        {
            if (turns)
            {
                turns.Phase.OnValueChanged -= OnPhase;
                turns.PathAdvanced -= TrackPath;
                turns.MapIndex.OnValueChanged -= CountMapAsLap;
            }
            ResetCareers();
            if (popupPanel != null)
                popupPanel.Closed -= OnPopupClosed;
            if (bankLoanPopup != null)
            {
                bankLoanPopup.Confirmed -= OnBankLoanConfirmed;
                bankLoanPopup.Cancelled -= OnBankLoanCancelled;
                bankLoanPopup.Hide();
            }

            hideAt = 0;
            bankPopupActive = false;
            if (popupPanel != null)
                popupPanel.Hide();

            foreach (var account in jobs.Values)
            {
                if (account)
                    Destroy(account.gameObject);
            }

            jobs.Clear();
            statsByPlayer.Clear();
            schoolVisits.Clear();
            facilityText = null;
        }

        // 최종 착지 시에만 TurnEnd로 진입한다. 갈림길에서는 ChooseBranch에 머문다.
        private void OnPhase(BoardTurnPhase previous, BoardTurnPhase phase)
        {
            if (!IsServer || !IsSpawned || !status || !status.IsSpawned) return;
            ulong actor = turns.ActiveClientId.Value;
            if (status.UseCareers)
            {
                OnCareerPhase(actor, previous, phase);
                return;
            }
            if (phase == BoardTurnPhase.TurnEnd && previous == BoardTurnPhase.Moving)
                ResolveLanding(actor);
        }

        private void ResolveLanding(ulong actor)
        {
            if (randomEvents.Length == 0) return;
            int index = -1;
            foreach (var player in turns.Players)
            {
                if (player.ClientId == actor)
                {
                    index = player.Tile;
                    break;
                }
            }

            int mapIndex = turns.MapIndex.Value;
            if ((uint)mapIndex >= (uint)turns.Maps.Count)
                return;

            var map = turns.Maps[mapIndex];
            if (!map || !map.Graph || (uint)index >= (uint)map.Graph.Count)
                return;

            var node = map.Graph[index];
            if (!node || !node.TryGetComponent<BoardTile>(out var tile) || !tile.TileData)
                return;

            if (!randomTilesOnly && tile.TileData.TileType == BoardTileType.Special)
            {
                OpenFacility(actor, node.name, mapIndex, index);
                return;
            }

            if (tile.TileData.TileType != BoardTileType.Event)
                return;

            int pick = PickCard();
            var card = randomEvents[pick];
            if (!card || !card.EventImage)
                return;

            bool personal = KHGStats.IsStat(card) || status.UseCareers && IsCareerCard(card);
            string message = card.Description;
            int moneyDelta = 0;
            if (status.UseCareers && IsCareerCard(card))
                message = ResolveCareerCard(actor, card);
            else if (KHGMoneyAccount.IsMoney(card))
                message = ApplyMoney(actor, card, out moneyDelta);
            else if (personal)
                message = ApplyStats(actor, card);
            else if (card.LifeEffect == KHGLifeEffect.Club)
                message = GiveClubItem(actor, card);
            else if (card.LifeEffect == KHGLifeEffect.Rival)
                message = CallRival(actor, card);

            double until = NetworkManager.ServerTime.Time + displaySeconds;
            turns.Deadline.Value = Math.Max(turns.Deadline.Value, until);
            foreach (ulong client in NetworkManager.ConnectedClientsIds)
            {
                // 다른 플레이어에게는 실제 스탯 변동 내역을 노출하지 않는다.
                string text = personal && client != actor ? card.Description : message;
                ShowCardRpc(pick, text ?? "", moneyDelta, until, RpcTarget.Single(client, RpcTargetUse.Temp));
            }
        }

        private int PickCard()
        {
            bool gift = UnityEngine.Random.Range(0f, 100f) < itemEventPercent;
            var cards = new List<int>();
            for (int i = 0; i < randomEvents.Length; i++)
                if (randomEvents[i] && (randomEvents[i].LifeEffect == KHGLifeEffect.Club) == gift) cards.Add(i);
            return cards.Count > 0 ? cards[UnityEngine.Random.Range(0, cards.Count)] : UnityEngine.Random.Range(0, randomEvents.Length);
        }

        private KHGMoneyAccount GetOrCreateAccount(ulong actor)
        {
            if (!jobs.TryGetValue(actor, out var account) || !account)
            {
                var go = new GameObject($"KHG Account {actor}");
                go.transform.SetParent(transform, false);
                jobs[actor] = account = go.AddComponent<KHGMoneyAccount>();
            }
            return account;
        }

        private string ApplyMoney(ulong actor, BoardEventSO card, out int delta)
        {
            var account = GetOrCreateAccount(actor);

            int id = card.MoneyEventId;
            delta = KHGMoneyAccount.Calculate(id, card.Amount, status.GetMoney(actor),
                account.debt, account.workState, account.salary);

            if (status.UseCareers) delta = LifeOf(actor).Reward(delta);
            if (id == 9 && account.debt == 0)
            {
                delta = 0;
                return "갚을 대출금이 없습니다.";
            }

            if (id == 9)
                account.debt += delta;
            if (delta != 0)
            {
                int balance = status.GetMoney(actor);
                status.AddMoney(actor, delta);
                delta = status.GetMoney(actor) - balance;
            }

            string template = id == 22 && account.workState == KHGMoneyAccount.WorkState.Retired
                ? "은퇴 후 연금으로 {amount}을 받았습니다."
                : card.Description;

            return KHGMoneyAccount.Message(id, delta, template);
        }

        private KHGStats GetStats(ulong actor)
        {
            if (!statsByPlayer.TryGetValue(actor, out var stats))
            {
                var initial = new Dictionary<StatType, int>();
                foreach (var type in StatTypes)
                    initial[type] = KHGStats.Initial;
                statsByPlayer[actor] = stats = new KHGStats(initial);
            }
            // 물약과 교재로 오른 수치도 같은 직업 조건에 반영한다.
            if (status.UseCareers)
            {
                PlayerStats current = status.StatsOf(actor);
                foreach (var type in StatTypes) stats.Stats[type] = current[type];
            }
            return stats;
        }

        private string ApplyStats(ulong actor, BoardEventSO card)
        {
            var stats = GetStats(actor);
            var before = new Dictionary<StatType, int>(stats.Stats);
            bool gain = card.EventType.EventType == BoardEventType.StatUp;
            int amount = gain && status.UseCareers ? LifeOf(actor).Reward(card.Amount) : card.Amount;
            string message = stats.Apply(card.Description, card.StatType, card.StatTarget, amount, gain,
                UnityEngine.Random.Range(0, int.MaxValue));
            foreach (var type in StatTypes)
            {
                int delta = stats.Stats[type] - before[type];
                if (delta != 0)
                    status.AddStat(actor, type, delta);
            }
            return message;
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void ShowCardRpc(int pick, string message, int moneyDelta, double until, RpcParams rpc = default)
        {
            if ((uint)pick >= (uint)randomEvents.Length || until <= NetworkManager.ServerTime.Time)
                return;

            var card = randomEvents[pick];
            if (!card || !card.EventImage)
                return;

            if (card.LifeEffect == KHGLifeEffect.Fired)
                HaemulAudio.OneShot(HaemulAudio.Clips.fired);
            else if (card.LifeEffect is KHGLifeEffect.Lawsuit or KHGLifeEffect.Bereavement)
                HaemulAudio.OneShot(HaemulAudio.Clips.shock);
            else if (moneyDelta < 0 || card.LifeEffect == KHGLifeEffect.Recession ||
                     (card.EventType && card.EventType.EventType == BoardEventType.StatDown))
                HaemulAudio.OneShot(HaemulAudio.Clips.badCard);
            else
                HaemulAudio.OneShot(HaemulAudio.Clips.goodCard, .55f);
            hideAt = until;
            float remaining = (float)Math.Max(0.1, until - NetworkManager.ServerTime.Time);
            if (popupPanel != null)
                popupPanel.Show(card.EventImage, message, remaining, moneyDelta);
        }

        private const int SubwayFare = 20;
        private string subwayDestination = "1";
        private bool IsSubway => facility != null && facility.StartsWith("지하철", StringComparison.Ordinal);

        private const int HospitalPrice = 10;
        private const int HospitalRecovery = 2;
        private ulong facilityActor;
        private int offerId;
        private double facilityUntil;
        private string facility;
        private string facilityText;
        private string facilityChoice;
        private bool choiceEnabled;
        private readonly HashSet<(ulong, int, int)> schoolVisits = new();

        private void OpenFacility(ulong actor, string nodeName, int mapIndex, int tileIndex)
        {
            int marker = nodeName.IndexOf("_Special_", StringComparison.Ordinal);
            if (marker < 0)
                return;

            string name = nodeName.Substring(marker + "_Special_".Length).Replace('_', ' ');
            int cash = status.GetMoney(actor);
            if (name == "은행" && bankLoanPopup != null)
            {
                int debt = jobs.TryGetValue(actor, out var acc) && acc ? acc.debt : 0;
                facilityActor = actor;
                facility = name;
                int bankOfferId = ++offerId;
                facilityUntil = NetworkManager.ServerTime.Time + bankTimeoutSeconds;
                turns.Deadline.Value = facilityUntil;
                OfferBankLoanRpc(bankOfferId, cash, debt, maxLoanLimit, loanStepAmount, facilityUntil,
                    RpcTarget.Single(actor, RpcTargetUse.Temp));
                return;
            }

            string text;
            string choice = "";
            bool enabled = false;

            if (name.StartsWith("지하철", StringComparison.Ordinal))
            {
                text = cash >= SubwayFare ? "현재 맵에서 이동할 발판 번호를 골라 주세요." : "교통비가 부족합니다.";
                choice = $"전철 타기 · {SubwayFare}만 원";
                enabled = cash >= SubwayFare;
            }
            else
            {
                switch (name)
                {
                    case "병원":
                        text = "병원에서 진료를 받습니다.";
                        int recovery = Math.Max(0, Math.Min(HospitalRecovery, KHGStats.Maximum - GetStats(actor).Stats[StatType.Health]));
                        choice = $"진료받기 · {HospitalPrice}만 원 · 건강 +{recovery}";
                        enabled = cash >= HospitalPrice && recovery > 0;
                        if (recovery == 0) text = "건강이 가득 찼습니다.";
                        else if (cash < HospitalPrice) text = "진료비가 부족합니다.";
                        break;
                    case "은행":
                        text = "은행에서 거래를 선택하세요. 적금과 신규 대출 조건은 미정입니다.";
                        int debt = jobs.TryGetValue(actor, out var account) && account ? account.debt : 0;
                        int repay = Math.Max(0, Math.Min(9, Math.Min(cash, debt)));
                        choice = $"대출 상환 · {repay}만 원";
                        enabled = repay > 0;
                        break;
                    case "학교":
                        text = "수업에서 새로운 것을 배웠습니다.";
                        if (schoolVisits.Add((actor, mapIndex, tileIndex)))
                        {
                            StatType type = StatTypes[UnityEngine.Random.Range(0, StatTypes.Length)];
                            text = GetStats(actor).Apply(text, type, KHGStatTarget.Single, 2, true, 0);
                            status.SetStat(actor, type, GetStats(actor).Stats[type]);
                        }
                        else
                        {
                            text = "이 학교의 수업은 이미 들었습니다.";
                        }
                        break;
                    case "법원": text = "법정에 도착했습니다. 이번에는 소송을 진행하지 않습니다."; break;
                    case "감옥": text = "감옥에 도착했습니다. 수감 기준과 보석금은 미정입니다."; break;
                    case "백화점": text = "백화점에 도착했습니다. 상품과 가격은 미정입니다."; break;
                    case "전망대": text = "전망대에 도착했습니다. 중간 순위 집계는 준비 중입니다."; break;
                    case "경마장": text = "경마장에 도착했습니다."; break;
                    default: return;
                }
            }

            facilityActor = actor;
            facility = name;
            int id = ++offerId;
            facilityUntil = NetworkManager.ServerTime.Time + 15;
            turns.Deadline.Value = facilityUntil;
            OfferFacilityRpc(id, name, text, choice, enabled, facilityUntil,
                RpcTarget.Single(actor, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void OfferBankLoanRpc(int id, int cash, int debt, int limit, int step, double until, RpcParams rpc = default)
        {
            offerId = id;
            facility = "은행";
            facilityUntil = until;
            bankPopupActive = true;
            float remaining = (float)Math.Max(1.0, until - NetworkManager.ServerTime.Time);
            if (bankLoanPopup != null)
                bankLoanPopup.Open(cash, debt, limit, step, remaining, LoadFacilityArtwork("은행"));
        }

        private void OnBankLoanConfirmed(BankTransactionMode mode, int amount)
        {
            bankPopupActive = false;
            SubmitBankLoanRpc(offerId, true, (byte)mode, amount);
        }

        private void OnBankLoanCancelled()
        {
            bankPopupActive = false;
            SubmitBankLoanRpc(offerId, false, 0, 0);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SubmitBankLoanRpc(int id, bool execute, byte modeByte, int requestedAmount, RpcParams rpc = default)
        {
            ulong actor = rpc.Receive.SenderClientId;
            if (randomTilesOnly || !IsServer || id != offerId || actor != facilityActor ||
                actor != turns.ActiveClientId.Value || turns.Phase.Value != BoardTurnPhase.TurnEnd ||
                NetworkManager.ServerTime.Time >= facilityUntil)
                return;

            if (execute)
            {
                var mode = (BankTransactionMode)modeByte;
                var account = GetOrCreateAccount(actor);
                int cash = status.GetMoney(actor);
                int amount = BankLoanRules.ClampAmount(mode, requestedAmount, cash, account.debt, maxLoanLimit);
                if (amount > 0)
                {
                    if (mode == BankTransactionMode.Borrow)
                    {
                        account.debt += amount;
                        status.AddMoney(actor, amount);
                    }
                    else
                    {
                        account.debt -= amount;
                        status.AddMoney(actor, -amount);
                    }
                }
            }

            double now = NetworkManager.ServerTime.Time;
            facilityUntil = now;
            turns.Deadline.Value = now;
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void OfferFacilityRpc(int id, string name, string text, string choice, bool enabled, double until, RpcParams rpc = default)
        {
            offerId = id;
            facility = name;
            facilityText = text;
            facilityArtwork = LoadFacilityArtwork(name);
            subwayDestination = "1";
            facilityChoice = choice;
            choiceEnabled = enabled;
            facilityUntil = until;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ChooseFacilityRpc(int id, bool accept, int destination, RpcParams rpc = default)
        {
            ulong actor = rpc.Receive.SenderClientId;
            if (randomTilesOnly || !IsServer || id != offerId || actor != facilityActor ||
                actor != turns.ActiveClientId.Value || turns.Phase.Value != BoardTurnPhase.TurnEnd ||
                NetworkManager.ServerTime.Time >= facilityUntil)
                return;

            if (accept && IsSubway)
            {
                if (status.GetMoney(actor) < SubwayFare || !turns.TryRelocateActivePlayer(actor, destination))
                    return;
                status.AddMoney(actor, -SubwayFare);
            }

            double now = NetworkManager.ServerTime.Time;
            facilityUntil = now;
            if (accept && facility == "병원" && status.GetMoney(actor) >= HospitalPrice)
            {
                var stats = GetStats(actor);
                if (stats.Stats[StatType.Health] < KHGStats.Maximum)
                {
                    status.AddMoney(actor, -HospitalPrice);
                    stats.IncreaseStat(StatType.Health, HospitalRecovery);
                    status.SetStat(actor, StatType.Health, stats.Stats[StatType.Health]);
                }
            }
            else if (accept && facility == "은행" && jobs.TryGetValue(actor, out var bank) && bank)
            {
                int amount = Math.Max(0, Math.Min(9, Math.Min(status.GetMoney(actor), bank.debt)));
                if (amount > 0)
                {
                    bank.debt -= amount;
                    status.AddMoney(actor, -amount);
                }
            }
            turns.Deadline.Value = now;
        }

        private Texture2D facilityArtwork;

        private static Texture2D LoadFacilityArtwork(string name)
        {
            string file = name.StartsWith("지하철", StringComparison.Ordinal) ? "09_지하철" : name switch
            {
                "학교" => "02_교과 과정",
                "전망대" => "06_중간 점검",
                "법원" => "07_법정",
                "은행" => "08_은행",
                "병원" => "10_병원",
                "감옥" => "11_감옥",
                "경마장" => "12_경마장",
                "백화점" => "13_백화점",
                _ => null
            };
            return file == null ? null : Resources.Load<Texture2D>("KHGFixedEvents/" + file);
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(facilityText) || !IsSpawned ||
                NetworkManager.ServerTime.Time >= facilityUntil)
                return;

            float scale = Mathf.Min(Screen.width / 900f, Screen.height / (IsSubway ? 735f : 690f));
            float width = 820 * scale;
            float imageHeight = facilityArtwork ? 455 * scale : 0;
            float panelHeight = (IsSubway ? 203 : 158) * scale;
            var area = new Rect((Screen.width - width) / 2, (Screen.height - imageHeight - panelHeight) / 2,
                width, imageHeight + panelHeight);
            var panel = new Rect(area.x, area.y + imageHeight, width, panelHeight);
            Color savedColor = GUI.color;
            GUI.color = new Color32(255, 246, 222, 255);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (facilityArtwork)
                GUI.DrawTexture(new Rect(area.x, area.y, width, imageHeight), facilityArtwork, ScaleMode.ScaleToFit);

            if (!noticeFont)
                noticeFont = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Arial" }, 32);
            var textStyle = new GUIStyle(GUI.skin.label)
            {
                font = noticeFont,
                fontSize = Mathf.Max(12, Mathf.RoundToInt(22 * scale)),
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter
            };
            textStyle.normal.textColor = new Color32(73, 47, 31, 255);
            float padding = 24 * scale;
            var textArea = new Rect(panel.x + padding, panel.y + 8 * scale, width - 2 * padding, 65 * scale);
            GUI.Label(textArea, facilityText, textStyle);

            int target = -1;
            if (IsSubway)
            {
                var graph = turns.Maps[turns.MapIndex.Value].Graph;
                int current = -1;
                foreach (var player in turns.Players)
                {
                    if (player.ClientId == NetworkManager.LocalClientId)
                        current = player.Tile;
                }

                var input = new Rect(panel.x + padding, panel.y + 70 * scale, 112 * scale, 38 * scale);
                var fieldStyle = new GUIStyle(GUI.skin.textField)
                {
                    font = noticeFont,
                    fontSize = textStyle.fontSize,
                    alignment = TextAnchor.MiddleCenter
                };
                subwayDestination = GUI.TextField(input, subwayDestination, 4, fieldStyle);
                string destinationLabel = $"발판 번호 1~{graph.Count}";
                if (int.TryParse(subwayDestination, out int number) && number >= 1 && number <= graph.Count)
                {
                    var node = graph[number - 1];
                    if (node && number - 1 != current)
                        target = number - 1;
                    destinationLabel = target >= 0
                        ? $"{number}번 발판 · {node.name.Replace('_', ' ')}"
                        : "다른 발판을 선택하세요.";
                }
                GUI.Label(new Rect(input.xMax + 12 * scale, input.y, width - 2 * padding - 124 * scale, input.height),
                    destinationLabel, textStyle);
            }

            float rowY = panel.y + (IsSubway ? 131 : 86) * scale;
            float gap = 14 * scale;
            float available = width - 2 * padding;
            float height = 50 * scale;
            bool hasChoice = !string.IsNullOrEmpty(facilityChoice);
            float primary = hasChoice ? available * .61f : 0;
            bool accept = hasChoice && FacilityButton(
                new Rect(panel.x + padding, rowY, primary, height), facilityChoice, textStyle, true, choiceEnabled && (!IsSubway || target >= 0));
            float offset = hasChoice ? primary + gap : 0;
            bool skip = FacilityButton(new Rect(panel.x + padding + offset, rowY, available - offset, height),
                "계속하기 · 무료", textStyle, false, true);
            GUI.color = savedColor;
            if (!accept && !skip)
                return;

            facilityText = null;
            ChooseFacilityRpc(offerId, accept, target);
        }

        private static bool FacilityButton(Rect rect, string label, GUIStyle textStyle, bool primary, bool enabled)
        {
            Color saved = GUI.color;
            GUI.color = !enabled ? new Color32(231, 220, 197, 255)
                : primary ? new Color32(154, 85, 42, 255) : new Color32(242, 217, 173, 255);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            var style = new GUIStyle(textStyle) { fontStyle = FontStyle.Bold };
            style.normal.textColor = enabled && primary ? Color.white : new Color32(83, 53, 35, 255);
            bool result = enabled && GUI.Button(rect, label, style);
            if (result) HaemulAudio.Click();
            if (!enabled)
                GUI.Label(rect, label, style);
            GUI.color = saved;
            return result;
        }

        private void OnPopupClosed()
        {
            hideAt = 0;
        }

        private void Update()
        {
            if (careerPanel != null && IsSpawned) careerPanel.Tick(NetworkManager.ServerTime.Time);
            if (hideAt > 0 && (!IsSpawned || NetworkManager.ServerTime.Time >= hideAt))
            {
                hideAt = 0;
                if (popupPanel != null)
                    popupPanel.Hide();
            }

            if (bankPopupActive && (!IsSpawned || NetworkManager.ServerTime.Time >= facilityUntil))
            {
                bankPopupActive = false;
                if (bankLoanPopup != null)
                    bankLoanPopup.Hide();
            }
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (noticeFont)
                Destroy(noticeFont);
        }
    }
}
