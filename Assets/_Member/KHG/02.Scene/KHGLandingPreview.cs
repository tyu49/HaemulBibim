using System;
using System.Collections.Generic;
using HaemulBibim.Board;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
[RequireComponent(typeof(BoardTurnManager), typeof(BoardPlayerStatus)), DisallowMultipleComponent]
public sealed partial class KHGLandingPreview : NetworkBehaviour
{
    [SerializeField] BoardEventSO[] randomEvents = Array.Empty<BoardEventSO>();
    [SerializeField, Min(0.1f)] float displaySeconds = 5f;
    [SerializeField, Range(0.2f, 1f)] float imageScale = 0.75f;

    BoardTurnManager turns;
    BoardPlayerStatus status;
    Text notice;
    Font noticeFont;
    Image image;
    double hideAt;
    float popupOpenedAt, cardOpenedAt;
    CanvasGroup eventGroup;
    RectTransform eventFrame;
    readonly Dictionary<ulong, KHGMoneyAccount> jobs = new();
    readonly Dictionary<ulong, KHGStats> statsByPlayer = new();
    static readonly StatType[] StatTypes = { StatType.Health, StatType.Strength, StatType.Intelligence };

    public override void OnNetworkSpawn()
    {
        turns = GetComponent<BoardTurnManager>();
        status = GetComponent<BoardPlayerStatus>();
        if (IsServer)
        {
            turns.Phase.OnValueChanged += OnPhase;
            turns.MoveStarted += TrackPath;
            turns.LandingHandlers.Add(HandleLanding);
            turns.RollReviewHandlers.Add(ReviewItemRoll);
        }
    }

    public override void OnNetworkDespawn()
    {
        StopSubwayPicker();
        if (turns)
        {
            turns.Phase.OnValueChanged -= OnPhase;
            turns.MoveStarted -= TrackPath;
            turns.LandingHandlers.Remove(HandleLanding);
            turns.RollReviewHandlers.Remove(ReviewItemRoll);
        }
        landingFinished = null;
        landingContinuationRunning = false;
        rankingAnnounced = false;
        inventory.Clear();
        itemEffects.Clear();
        decisions.Clear();
        lives.Clear();
        decisionTitle = null;
        prisonTurns.Clear();
        crimeCounts.Clear();
        inherited.Clear();
        if (overlay) overlay.SetActive(false);
        foreach (var account in jobs.Values)
            if (account) Destroy(account.gameObject);
        jobs.Clear();
        statsByPlayer.Clear();
        schoolVisits.Clear();
        facilityText = null;
    }

    Action landingFinished;
    ulong landingActor;
    bool landingContinuationRunning;

    bool HandleLanding(ulong actor, BoardPathNode node, Action finish)
    {
        if (!IsServer || !IsSpawned || !status.IsSpawned || landingFinished != null ||
            !node || !node.TryGetComponent<BoardTile>(out var tile) || !tile.TileData)
            return false;
        var life = LifeOf(actor);
        if (life.Bankrupt || life.Finished) return false;
        if (tile.TileData.TileType != BoardTileType.Event &&
            tile.TileData.TileType != BoardTileType.Special && life.PendingLaps == 0)
            return false;
        landingActor = actor;
        landingFinished = finish;
        landingContinuationRunning = true;
        StartCoroutine(BeginLanding(actor, node, turns.MapIndex.Value, turns.Maps[turns.MapIndex.Value].Graph.IndexOf(node)));
        return true;
    }

    System.Collections.IEnumerator BeginLanding(ulong actor, BoardPathNode node, int mapIndex, int index)
    {
        // LandingHandlers are called before the manager enters MiniGame.
        yield return null;
        landingContinuationRunning = false;
        if (!IsSpawned || turns.ActiveClientId.Value != actor || turns.Phase.Value != BoardTurnPhase.MiniGame)
        {
            landingFinished = null;
            yield break;
        }
        if (LifeOf(actor).PendingLaps > 0)
            HandleLapCompletion(actor, () => ResolveLanding(actor, node, mapIndex, index));
        else ResolveLanding(actor, node, mapIndex, index);
    }

    void CompleteLanding()
    {
        var finish = landingFinished;
        landingFinished = null;
        landingContinuationRunning = false;
        finish?.Invoke();
    }

    void TickLanding()
    {
        if (!IsServer || !IsSpawned) return;
        if (decisions.Count > 0 &&
            (turns.Phase.Value == BoardTurnPhase.TurnStart || turns.Phase.Value == BoardTurnPhase.WaitForRoll))
            turns.Deadline.Value = Math.Max(turns.Deadline.Value, NetworkManager.ServerTime.Time + 2);
        if (landingFinished == null || landingContinuationRunning) return;
        if (turns.ActiveClientId.Value != landingActor || turns.Phase.Value != BoardTurnPhase.MiniGame)
        {
            landingFinished = null;
            return;
        }
        double now = NetworkManager.ServerTime.Time;
        if (decisions.Count > 0 || !string.IsNullOrEmpty(decisionTitle) && now < decisionUntil ||
            !string.IsNullOrEmpty(facilityText) && now < facilityUntil ||
            overlay && overlay.activeSelf && now < hideAt) return;
        CompleteLanding();
    }

    bool MoveActivePlayer(ulong actor, int destination)
    {
        if (!IsServer || !IsSpawned || actor != turns.ActiveClientId.Value) return false;
        var graph = turns.Maps[turns.MapIndex.Value].Graph;
        if ((uint)destination >= (uint)graph.Count || !graph[destination]) return false;
        foreach (var player in turns.Players)
            if (player.ClientId == actor && player.Tile == destination) return false;
        if (turns.Phase.Value == BoardTurnPhase.MiniGame)
        {
            if (landingFinished == null) return false;
            CompleteLanding();
        }
        return turns.TryRelocateActivePlayer(actor, destination);
    }

    System.Collections.IEnumerator SkipUnavailableTurn(ulong actor)
    {
        yield return null;
        while (IsSpawned && decisions.Count > 0) yield return null;
        if (!IsSpawned || !IsServer || turns.ActiveClientId.Value != actor ||
            (turns.Phase.Value != BoardTurnPhase.TurnStart && turns.Phase.Value != BoardTurnPhase.WaitForRoll))
            yield break;
        bool anyonePlaying = false;
        foreach (var player in turns.Players)
            if (!LifeOf(player.ClientId).Bankrupt && !LifeOf(player.ClientId).Finished) anyonePlaying = true;
        turns.Remaining.Value = 0;
        turns.IsExtraRoll.Value = false;
        turns.Phase.Value = anyonePlaying ? BoardTurnPhase.TurnEnd : BoardTurnPhase.Waiting;
        turns.Deadline.Value = Math.Max(turns.Deadline.Value, NetworkManager.ServerTime.Time + 1);
    }



    // Only the final tile resolves an event. Lap and branch pauses preserve the remaining dice.
    void OnPhase(BoardTurnPhase previous, BoardTurnPhase phase)
    {
        if (IsServer && status.IsSpawned && phase == BoardTurnPhase.TurnStart)
        {
            if (!rankingAnnounced && turns.Round.Value >= 7)
            {
                rankingAnnounced = true;
                foreach (var player in turns.Players) ShowRanking(player.ClientId);
            }
            ulong actor = turns.ActiveClientId.Value;
            BeginPersonalTurn(actor);
            if (LifeOf(actor).Bankrupt || LifeOf(actor).Finished || !CanRoll(actor))
                StartCoroutine(SkipUnavailableTurn(actor));
        }
    }

    void ResolveLanding(ulong actor, BoardPathNode node, int mapIndex, int index)
    {
        if (!IsSpawned || !IsServer || !node || !node.TryGetComponent<BoardTile>(out var tile) ||
            !tile.TileData) return;
        if (tile.TileData.TileType == BoardTileType.Special)
        {
            OpenFacility(actor, node.name, mapIndex, index);
            return;
        }
        if (tile.TileData.TileType != BoardTileType.Event) return;

        int pick = UnityEngine.Random.Range(0, randomEvents.Length);
        var card = randomEvents[pick];
        if (!card || !card.EventImage) return;

        if (HandleLifeCard(actor, card)) return;
        bool personal = KHGStats.IsStat(card);
        string message = card.Description;
        if (KHGMoneyAccount.IsMoney(card)) message = ApplyMoney(actor, card);
        else if (personal) message = ApplyStats(actor, card);
        else if (card.EventName == "부모님 사망")
        {
            var stats = GetStats(actor);
            int before = stats.Stats[StatType.Health];
            if (inherited.Add(actor))
            {
                int inheritance = ReceiveItemIncome(actor, 1000);
                stats.DecreaseStat(StatType.Health, 2);
                message = $"상속금 {inheritance}만 원을 받았습니다. 건강 " + (stats.Stats[StatType.Health] - before);
            }
            else
            {
                stats.IncreaseStat(StatType.Health, 1);
                message = "부모님을 추모했습니다. 건강 +" + (stats.Stats[StatType.Health] - before);
            }
            status.SetStat(actor, StatType.Health, stats.Stats[StatType.Health]);
            personal = true;
        }

        double until = NetworkManager.ServerTime.Time + displaySeconds;
        turns.Deadline.Value = Math.Max(turns.Deadline.Value, until);
        foreach (ulong client in NetworkManager.ConnectedClientsIds)
        {
            // Never send another player's actual stat changes or totals.
            string text = personal && client != actor ? card.Description : message;
            ShowCardRpc(pick, text ?? "", until, RpcTarget.Single(client, RpcTargetUse.Temp));
        }
        Debug.Log($"[KHG] {actor} -> {node.name} : {card.EventName}", node);
    }

    string ApplyMoney(ulong actor, BoardEventSO card)
    {
        // Keep only job/debt metadata here. The balance belongs to BoardPlayerStatus.
        if (!jobs.TryGetValue(actor, out var account))
        {
            var go = new GameObject($"KHG Account {actor}");
            go.transform.SetParent(transform, false);
            jobs[actor] = account = go.AddComponent<KHGMoneyAccount>();
        }
        var life = LifeOf(actor);
        account.salary = Salary(actor);
        account.workState = life.Career == Career.Retired ? KHGMoneyAccount.WorkState.Retired :
            life.Career == Career.None || life.Career == Career.Student ? KHGMoneyAccount.WorkState.Unemployed :
            KHGMoneyAccount.WorkState.Employed;
        int id = card.MoneyEventId;
        int delta = KHGMoneyAccount.Calculate(id, card.Amount, status.GetMoney(actor),
            account.debt, account.workState, account.salary);
        bool cardBill = id == 9 && account.debt == 0;
        if (cardBill) delta = -9;

        if (delta > 0 && life.PrimeTurns > 0) delta *= 2;
        if (delta < 0 && ItemStateOf(actor).Insurance)
        {
            ItemStateOf(actor).Insurance = false;
            return "보험증이 재산 감소를 1회 막았습니다.";
        }
        if (delta > 0 && ItemStateOf(actor).GoldenPig)
        {
            delta *= 2;
            ItemStateOf(actor).GoldenPig = false;
        }
        if (id == 9 && account.debt > 0) account.debt += delta;
        if (delta > 0) delta = ReceiveItemIncome(actor, delta);
        else if (delta < 0) status.AddMoney(actor, delta);
        string template = id == 22 && account.workState == KHGMoneyAccount.WorkState.Retired
            ? "은퇴 후 연금으로 {amount}을 받았습니다." : card.Description;
        if (cardBill) template = "대출이 없어 카드값 {amount}을 냈습니다.";
        return KHGMoneyAccount.Message(id, delta, template);
    }

    KHGStats GetStats(ulong actor)
    {
        // The shared status API only exposes MyStats for the local player.
        // This scene starts at zero and these cards are its only stat writer.
        if (!statsByPlayer.TryGetValue(actor, out var stats))
        {
            var initial = new Dictionary<StatType, int>();
            foreach (var type in StatTypes) initial[type] = KHGStats.Initial;
            statsByPlayer[actor] = stats = new KHGStats(initial);
        }
        return stats;
    }

    string ApplyStats(ulong actor, BoardEventSO card)
    {
        var stats = GetStats(actor);
        var before = new Dictionary<StatType, int>(stats.Stats);
        string message = stats.Apply(card.Description, card.StatType, card.StatTarget,
            card.Amount * (card.EventType.EventType == BoardEventType.StatUp && LifeOf(actor).PrimeTurns > 0 ? 2 : 1),
            card.EventType.EventType == BoardEventType.StatUp, UnityEngine.Random.Range(0, int.MaxValue));
        foreach (var type in StatTypes)
        {
            int delta = stats.Stats[type] - before[type];
            if (delta != 0) status.AddStat(actor, type, delta);
        }
        return message;
    }

    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    void ShowCardRpc(int pick, string message, double until, RpcParams rpc = default)
    {
        if ((uint)pick >= (uint)randomEvents.Length || until <= NetworkManager.ServerTime.Time) return;
        var card = randomEvents[pick];
        if (!card || !card.EventImage) return;
        if (!image) BuildOverlay();
        KHGMoneyNotice.Show(notice, card, message);
        cardOpenedAt = Time.unscaledTime;
        image.sprite = card.EventImage;
        hideAt = until;
        overlay.SetActive(true);
    }


    readonly Dictionary<ulong, int> prisonTurns = new();
    readonly Dictionary<ulong, int> crimeCounts = new();
    readonly HashSet<ulong> inherited = new();
    const int BailPrice = 15;

    public void RegisterCrime(ulong actor)
    {
        if (!IsServer) return;
        crimeCounts.TryGetValue(actor, out int count);
        crimeCounts[actor] = Math.Min(3, count + 1);
    }

    // Called only after a court verdict has been resolved.
    public bool SendToNearestPrison(ulong actor)
    {
        if (!IsServer || !crimeCounts.TryGetValue(actor, out int crimes) || crimes == 0) return false;
        var graph = turns.Maps[turns.MapIndex.Value].Graph;
        int current = -1;
        foreach (var player in turns.Players)
            if (player.ClientId == actor) current = player.Tile;
        if ((uint)current >= (uint)graph.Count) return false;
        int nearest = -1;
        float distance = float.PositiveInfinity;
        for (int i = 0; i < graph.Count; i++)
        {
            var node = graph[i];
            if (!node || !node.name.Contains("_Special_감옥")) continue;
            float squared = (node.StandPoint.position - graph[current].StandPoint.position).sqrMagnitude;
            if (squared < distance) { nearest = i; distance = squared; }
        }
        if (nearest < 0 || (nearest != current && !MoveActivePlayer(actor, nearest))) return false;
        prisonTurns[actor] = Math.Min(5, 2 + crimes);
        return true;
    }

    bool CanRoll(ulong actor)
    {
        if (GetStats(actor).HospitalPending && GetStats(actor).Stats[StatType.Health] == 0)
        {
            GetStats(actor).IncreaseStat(StatType.Health, 5);
            status.SetStat(actor, StatType.Health, 5);
            ShowInformation(actor, "병원", "이번 턴은 입원으로 이동을 쉬고 건강 5로 회복했습니다.");
            return false;
        }
        if (!prisonTurns.TryGetValue(actor, out int remaining) || remaining <= 0) return true;
        prisonTurns[actor] = remaining - 1;
        ShowInformation(actor, "감옥", $"수감으로 이동을 쉽니다. 남은 수감 {remaining - 1}턴");
        if (remaining == 1) crimeCounts[actor] = 0;
        return false;
    }


    const int SubwayFare = 2;
    bool IsSubway => facility != null && facility.StartsWith("지하철", StringComparison.Ordinal);

    const int HospitalPrice = 2;
    const int HospitalRecovery = 3;
    ulong facilityActor;
    int offerId;
    double facilityUntil;
    string facility;
    string facilityText;
    string facilityChoice;
    bool choiceEnabled;
    bool facilityRequestPending;
    bool facilityResult;
    bool serverFacilityCompleted;
    int offeredCash;
    readonly HashSet<(ulong, int, int)> schoolVisits = new();

    void OpenFacility(ulong actor, string nodeName, int mapIndex, int tileIndex)
    {
        int marker = nodeName.IndexOf("_Special_", StringComparison.Ordinal);
        if (marker < 0) return;
        string name = nodeName.Substring(marker + "_Special_".Length).Replace('_', ' ');
        if (name == "법원") { OpenCourt(actor); return; }
        if (name == "은행") { OpenBank(actor); return; }
        if (name == "전망대") { ShowRanking(actor); return; }
        if (name == "백화점") { OpenShop(actor); return; }
        if (name == "학교") { OpenSchool(actor, mapIndex, tileIndex); return; }
        string text;
        string choice = "";
        bool enabled = false;
        int cash = status.GetMoney(actor);
        if (name.StartsWith("지하철", StringComparison.Ordinal))
        {
            text = cash >= SubwayFare ? "맵에서 이동할 발판을 클릭해 주세요." : "교통비가 부족합니다.";
            choice = $"전철 타기 · {SubwayFare}만 원";
            enabled = cash >= SubwayFare;
        }
        else switch (name)
        {
            case "병원":
                text = $"병원에서 진료를 받습니다. 건강 {GetStats(actor).Stats[StatType.Health]}/{KHGStats.Maximum}\n현금 {cash}만 → {cash - HospitalPrice}만 원";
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
                else text = "이 학교의 수업은 이미 들었습니다.";
                break;
            case "법원": text = "법정에 도착했습니다. 이번에는 소송을 진행하지 않습니다."; break;
            case "감옥":
                if (crimeCounts.TryGetValue(actor, out int crimes) && crimes > 0)
                {
                    prisonTurns[actor] = Math.Min(5, 2 + crimes);
                    text = $"수감 {prisonTurns[actor]}턴 또는 보석금 {BailPrice}만 원을 선택하세요.";
                    choice = $"보석금 납부 · {BailPrice}만 원";
                    enabled = cash >= BailPrice;
                }
                else text = "범죄 기록이 없어 수감되지 않습니다.";
                break;
            case "백화점": text = "백화점에 도착했습니다. 상품과 가격은 미정입니다."; break;
            case "전망대": text = "전망대에 도착했습니다. 중간 순위 집계는 준비 중입니다."; break;
            case "경마장": text = "경마장에 도착했습니다."; break;
            default: return;
        }

        serverFacilityCompleted = false;
        facilityActor = actor;
        facility = name;
        int id = ++offerId;
        facilityUntil = NetworkManager.ServerTime.Time + (IsSubway ? 60 : 15);
        turns.Deadline.Value = facilityUntil;
        OfferFacilityRpc(id, name, text, choice, enabled, cash, facilityUntil,
            RpcTarget.Single(actor, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    void OfferFacilityRpc(int id, string name, string text, string choice, bool enabled, int cash, double until, RpcParams rpc = default)
    {
        offerId = id;
        offeredCash = cash;
        facilityRequestPending = false;
        facilityResult = false;
        facility = name;
        facilityText = text;
        popupOpenedAt = Time.unscaledTime;
        facilityArtwork = LoadFacilityArtwork(name);
        if (IsSubway) StartSubwayPicker();
        facilityChoice = choice;
        choiceEnabled = enabled;
        facilityUntil = until;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void ChooseFacilityRpc(int id, bool accept, int destination, RpcParams rpc = default)
    {
        ulong actor = rpc.Receive.SenderClientId;
        if (!IsServer || serverFacilityCompleted || id != offerId || actor != facilityActor ||
            actor != turns.ActiveClientId.Value ||
            (turns.Phase.Value != BoardTurnPhase.TurnEnd && turns.Phase.Value != BoardTurnPhase.MiniGame) ||
            NetworkManager.ServerTime.Time >= facilityUntil) return;

        int cashBefore = status.GetMoney(actor);
        string result = "이번에는 이용하지 않았습니다.";
        if (accept && IsSubway)
        {
            if (cashBefore < SubwayFare || !MoveActivePlayer(actor, destination))
            {
                RejectFacilityRpc(id, "잔액과 선택한 발판을 확인해 주세요.", RpcTarget.Single(actor, RpcTargetUse.Temp));
                return;
            }
            status.AddMoney(actor, -SubwayFare);
            result = $"{destination + 1}번 발판으로 이동했습니다.\n교통비 {SubwayFare}만 원 · 현금 {cashBefore}만 → {status.GetMoney(actor)}만 원";
        }
        else if (accept && facility == "병원")
        {
            var stats = GetStats(actor);
            int before = stats.Stats[StatType.Health];
            if (cashBefore < HospitalPrice || before >= KHGStats.Maximum)
            {
                RejectFacilityRpc(id, cashBefore < HospitalPrice ? "진료비가 부족합니다." : "건강이 가득 찼습니다.",
                    RpcTarget.Single(actor, RpcTargetUse.Temp));
                return;
            }
            status.AddMoney(actor, -HospitalPrice);
            stats.IncreaseStat(StatType.Health, HospitalRecovery);
            int after = stats.Stats[StatType.Health];
            status.SetStat(actor, StatType.Health, after);
            result = $"진료를 받았습니다. 건강 {before} → {after}\n진료비 {HospitalPrice}만 원 · 현금 {cashBefore}만 → {status.GetMoney(actor)}만 원";
        }
        else if (accept && facility == "감옥")
        {
            if (cashBefore < BailPrice)
            {
                RejectFacilityRpc(id, "보석금이 부족합니다.", RpcTarget.Single(actor, RpcTargetUse.Temp));
                return;
            }
            if (prisonTurns.TryGetValue(actor, out int remaining) && remaining > 0)
            {
                status.AddMoney(actor, -BailPrice);
                prisonTurns[actor] = 0;
                crimeCounts[actor] = 0;
                result = $"보석금 {BailPrice}만 원을 내고 풀려났습니다.";
            }
        }
        else if (accept && facility == "은행" && jobs.TryGetValue(actor, out var bank) && bank)
        {
            int amount = Math.Max(0, Math.Min(9, Math.Min(cashBefore, bank.debt)));
            if (amount > 0)
            {
                bank.debt -= amount;
                status.AddMoney(actor, -amount);
                result = $"대출 {amount}만 원을 갚았습니다.";
            }
        }

        serverFacilityCompleted = true;
        double until = NetworkManager.ServerTime.Time + (accept ? displaySeconds : 0);
        facilityUntil = until;
        turns.Deadline.Value = until;
        FacilityResultRpc(id, result, until, RpcTarget.Single(actor, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    void RejectFacilityRpc(int id, string message, RpcParams rpc = default)
    {
        if (id != offerId) return;
        facilityRequestPending = false;
        facilityText = message;
    }

    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    void FacilityResultRpc(int id, string message, double until, RpcParams rpc = default)
    {
        if (id != offerId) return;
        facilityText = message;
        facilityChoice = "";
        facilityRequestPending = false;
        facilityResult = true;
        facilityUntil = until;
    }


    Texture2D facilityArtwork;

    static Texture2D LoadFacilityArtwork(string name)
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

    void OnGUI()
    {
        if (DrawDecision()) return;
        DrawItemBagButton();
        if (string.IsNullOrEmpty(facilityText) || !IsSpawned ||
            NetworkManager.ServerTime.Time >= facilityUntil) return;

        if (IsSubway && !facilityResult)
        {
            DrawSubwayPicker();
            return;
        }

        float scale = Mathf.Min(Screen.width / 900f, Screen.height / 690f);
        float width = 820 * scale;
        float imageHeight = facilityArtwork ? 455 * scale : 0;
        float panelHeight = 158 * scale;
        var area = new Rect((Screen.width - width) / 2, (Screen.height - imageHeight - panelHeight) / 2,
            width, imageHeight + panelHeight);
        var panel = new Rect(area.x, area.y + imageHeight, width, panelHeight);
        Color savedColor = GUI.color;
        KHGPopupSkin.Panel(area, scale);
        GUI.color = Color.white;
        if (facilityArtwork)
            KHGPopupSkin.Illustration(new Rect(area.x + 16 * scale, area.y + 12 * scale,
                width - 32 * scale, imageHeight - 12 * scale), facilityArtwork, scale);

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
        if (facilityResult) { GUI.color = savedColor; return; }
        float rowY = panel.y + 86 * scale;
        float gap = 14 * scale;
        float available = width - 2 * padding;
        float height = 50 * scale;
        bool hasChoice = !string.IsNullOrEmpty(facilityChoice);
        float primary = hasChoice ? available * .61f : 0;
        bool accept = hasChoice && FacilityButton(
            new Rect(panel.x + padding, rowY, primary, height), facilityChoice, textStyle, true, !facilityRequestPending && choiceEnabled && (!IsSubway || target >= 0));
        float offset = hasChoice ? primary + gap : 0;
        bool skip = FacilityButton(new Rect(panel.x + padding + offset, rowY, available - offset, height),
            facilityRequestPending ? "처리 중…" : "계속하기 · 무료", textStyle, false, !facilityRequestPending);
        GUI.color = savedColor;
        if (!accept && !skip) return;
        facilityRequestPending = true;
        ChooseFacilityRpc(offerId, accept, target);
    }

    static bool FacilityButton(Rect rect, string label, GUIStyle textStyle, bool primary, bool enabled)
    {
        return KHGPopupSkin.Button(rect, label, textStyle, primary, enabled);
    }

    void Update()
    {
        TickShopTestShortcut();
        TickDecisions();
        TickLanding();
        TickSubwayPicker();
        if (overlay && overlay.activeSelf && eventFrame && eventGroup)
        {
            float progress = Mathf.Clamp01((Time.unscaledTime - cardOpenedAt) / .18f);
            eventGroup.alpha = progress;
            eventFrame.anchoredPosition = new Vector2(0, Mathf.Pow(1 - progress, 3) * 18);
        }
        if (overlay && overlay.activeSelf && (!IsSpawned || NetworkManager.ServerTime.Time >= hideAt))
        {
            image.sprite = null;
            overlay.SetActive(false);
        }
    }

    GameObject overlay;
    void BuildOverlay()
    {
        overlay = new GameObject("KHG Landing Preview", typeof(RectTransform));
        overlay.transform.SetParent(transform, false);
        var canvas = overlay.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        eventGroup = overlay.AddComponent<CanvasGroup>();
        eventGroup.interactable = false;
        eventGroup.blocksRaycasts = false;
        var frame = new GameObject("Paper frame", typeof(RectTransform));
        frame.transform.SetParent(overlay.transform, false);
        var border = frame.AddComponent<Image>();
        border.sprite = KHGPopupSkin.RoundedSprite;
        border.type = Image.Type.Sliced;
        border.color = new Color32(151, 104, 64, 255);
        border.raycastTarget = false;
        var shadow = frame.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.16f, .10f, .05f, .35f);
        shadow.effectDistance = new Vector2(0, -8);
        eventFrame = border.rectTransform;
        float inset = (1f - imageScale) * 0.5f;
        eventFrame.anchorMin = Vector2.one * inset;
        eventFrame.anchorMax = Vector2.one * (1f - inset);
        eventFrame.offsetMin = new Vector2(-6, -6);
        eventFrame.offsetMax = new Vector2(6, 6);
        var go = new GameObject("Card", typeof(RectTransform));
        go.transform.SetParent(eventFrame, false);
        image = go.AddComponent<Image>();
        image.raycastTarget = false;
        image.preserveAspect = true;
        var rect = image.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(7, 7);
        rect.offsetMax = new Vector2(-7, -7);
        if (!noticeFont) noticeFont = Font.CreateDynamicFontFromOSFont(
            new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 32);
        notice = KHGMoneyNotice.Create(overlay.transform, noticeFont);
    }

    public override void OnDestroy()
    {
        base.OnDestroy();
        if (noticeFont) Destroy(noticeFont);
        if (overlay) Destroy(overlay);
    }
}
