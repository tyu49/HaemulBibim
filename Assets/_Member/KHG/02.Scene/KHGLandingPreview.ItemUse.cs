using System;
using System.Collections.Generic;
using HaemulBibim.Board;
using Unity.Netcode;
using UnityEngine;

public sealed partial class KHGLandingPreview
{
    sealed class ItemEffects
    {
        public bool Insurance, Shield, GoldenPig, PayCut;
    }
    readonly Dictionary<ulong, ItemEffects> itemEffects = new();
    ItemEffects ItemStateOf(ulong actor)
    {
        if (!itemEffects.TryGetValue(actor, out var state)) itemEffects[actor] = state = new ItemEffects();
        return state;
    }


    // Called by the server after dice animation; wait one frame for MiniGame phase to be entered.
    bool ReviewItemRoll(ulong actor, int first, int second, Action<bool> finish)
    {
        if (!IsServer || !IsSpawned) return false;
        var item = Bag(actor).Find(candidate => candidate.Id == "03");
        if (item == null) return false;
        StartCoroutine(ShowRerollChoice(actor, first, second, item, finish));
        return true;
    }

    System.Collections.IEnumerator ShowRerollChoice(ulong actor, int first, int second, ShopItem item, Action<bool> finish)
    {
        yield return null;
        if (!IsSpawned || !IsServer || turns.ActiveClientId.Value != actor || turns.Phase.Value != BoardTurnPhase.MiniGame)
            yield break;
        OfferDecision(actor, item.Name, $"주사위 {first} + {second} = {first + second}\n다시 굴리면 새 결과로 이동합니다. 바나나 효과는 최종 결과에 적용됩니다.",
            new[] { "다시 굴리기 · 아이템 1개 사용", "현재 결과로 이동 · 아이템 보관" }, choice =>
            {
                if (!IsSpawned || turns.ActiveClientId.Value != actor || turns.Phase.Value != BoardTurnPhase.MiniGame) return;
                bool reroll = choice == 0 && Bag(actor).Remove(item);
                finish(reroll);
            }, 1);
    }
    void EnsureItemCatalog()
    {
        if (shopItems.Length > 0) { if (clubGifts.Length == 0) clubGifts = shopItems; return; }
        string[] names = { "소매치기 장갑", "감봉 통지서", "한 번 더", "복권", "보험증", "황금 돼지",
            "단백질 보충제", "영양제", "전공 서적", "바나나 껍질", "방패", "도전장" };
        string[] files = { "01_소매치기장갑", "02_감봉통지서", "03_한번더", "04_복권", "05_보험증", "06_황금돼지",
            "07_단백질보충제", "08_영양제", "09_전공서적", "10_바나나껍질", "11_방패", "12_도전장" };
        int[] prices = { 20, 12, 12, 10, 15, 10, 5, 5, 5, 20, 15, 10 };
        string[] descriptions = { "상대 현금의 20%를 가져옵니다. 1만 원 미만은 버립니다.",
            "상대가 다음에 받을 수입을 25% 감소시킵니다. 1만 원 미만은 버립니다.",
            "주사위 결과를 본 뒤 재굴림을 선택할 수 있습니다. 재굴림을 선택할 때만 소모됩니다.",
            "당첨 50% · 꽝 50%. 당첨 시 5만~30만 원을 받습니다.",
            "사용 후 다음 재산 감소를 1회 막습니다. 구매·대출 상환 등 자발적 지출은 제외합니다.",
            "사용 후 다음 돈 수입 이벤트 보상을 2배로 받습니다.", "근력 +3", "건강 +3", "지력 +3",
            "상대의 다음 주사위 이동 거리를 절반으로 줄입니다. 홀수는 버림, 최소 1칸. 중복 적용 불가.",
            "사용 후 상대의 아이템 공격을 1회 막습니다.",
            "1대1 미니게임 연결 대기 중입니다. 승리 +30만 원 / 패배 -5만 원." };
        shopItems = new ShopItem[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            var texture = Resources.Load<Texture2D>("KHGItems/" + files[i]);
            shopItems[i] = new ShopItem {
                Id = (i + 1).ToString("D2"), Name = names[i], Price = prices[i], Description = descriptions[i],
                Image = texture ? Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f)) : null
            };
        }
        if (clubGifts.Length == 0) clubGifts = shopItems;
    }

    internal static int LotteryPayout(int percentRoll, int prize)
        => percentRoll < 50 ? Mathf.Clamp(prize, 5, 30) : 0;

    int ReceiveItemIncome(ulong actor, int amount)
    {
        if (amount <= 0) return 0;
        if (ItemStateOf(actor).PayCut)
        {
            amount = amount * 75 / 100;
            ItemStateOf(actor).PayCut = false;
        }
        status.AddMoney(actor, amount);
        return amount;
    }

    bool CanUseItems(ulong actor) => IsSpawned && status.IsSpawned && turns.ActiveClientId.Value == actor &&
        (turns.Phase.Value == BoardTurnPhase.TurnStart || turns.Phase.Value == BoardTurnPhase.WaitForRoll) &&
        !LifeOf(actor).Bankrupt && !LifeOf(actor).Finished;

    void DrawItemBagButton()
    {
        if (!IsSpawned || !turns || !turns.IsMyTurn ||
            (turns.Phase.Value != BoardTurnPhase.WaitForRoll && turns.Phase.Value != BoardTurnPhase.TurnStart) ||
            !string.IsNullOrEmpty(facilityText) && NetworkManager.ServerTime.Time < facilityUntil) return;
        var style = new GUIStyle(GUI.skin.button) { fontSize = Math.Max(14, Screen.height / 48) };
        if (!noticeFont) noticeFont = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 28);
        style.font = noticeFont;
        float width = Mathf.Clamp(Screen.width * .13f, 120, 220);
        if (KHGPopupSkin.Button(new Rect(Screen.width - width - 20, 90, width, 48), "아이템 가방", style, true, true))
            RequestItemBagRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void RequestItemBagRpc(RpcParams rpc = default)
    {
        ulong actor = rpc.Receive.SenderClientId;
        if (!CanUseItems(actor) || decisions.Count > 0) return;
        OpenItemBag(actor);
    }

    void OpenItemBag(ulong actor)
    {
        var bag = Bag(actor);
        var effects = ItemStateOf(actor);
        string active = $"보험 {(effects.Insurance ? "ON" : "OFF")} · 방패 {(effects.Shield ? "ON" : "OFF")} · 황금 돼지 {(effects.GoldenPig ? "ON" : "OFF")}";
        var options = new List<string>();
        foreach (var item in bag) options.Add(item.Name);
        options.Add("닫기");
        OfferDecision(actor, "아이템 가방", $"{bag.Count}/{bagCapacity} · 주사위를 굴리기 전에 사용하세요.\n{active}", options.ToArray(), index => {
            if (!CanUseItems(actor) || index >= bag.Count) return;
            var item = bag[index];
            OfferDecision(actor, item.Name, item.Description, new[] { "사용하기", "가방으로" }, choice => {
                if (!CanUseItems(actor)) return;
                if (choice == 1) { OpenItemBag(actor); return; }
                if (item.Id == "01" || item.Id == "02" || item.Id == "10") PickItemTarget(actor, item);
                else UseOwnedItem(actor, item, actor);
            }, 1);
        }, options.Count - 1);
    }

    void PickItemTarget(ulong actor, ShopItem item)
    {
        var targets = new List<ulong>();
        var labels = new List<string>();
        foreach (var player in turns.Players)
            if (player.ClientId != actor && turns.IsPlaying(player) && NetworkManager.ConnectedClients.ContainsKey(player.ClientId) &&
                !LifeOf(player.ClientId).Bankrupt && !LifeOf(player.ClientId).Finished)
            { targets.Add(player.ClientId); labels.Add(player.Name.ToString()); }
        labels.Add("취소");
        OfferDecision(actor, item.Name, "아이템을 사용할 상대를 고르세요.", labels.ToArray(), index => {
            if (CanUseItems(actor) && index < targets.Count) UseOwnedItem(actor, item, targets[index]);
        }, labels.Count - 1);
    }

    void UseOwnedItem(ulong actor, ShopItem item, ulong target)
    {
        if (!CanUseItems(actor) || !Bag(actor).Contains(item)) return;
        if (target != actor && (!NetworkManager.ConnectedClients.ContainsKey(target) || LifeOf(target).Finished || LifeOf(target).Bankrupt)) return;
        var own = ItemStateOf(actor);
        var other = ItemStateOf(target);
        string text;
        bool attack = item.Id == "01" || item.Id == "02" || item.Id == "10";
        // Pending effects must not consume a shield or the attacking item.
        if (item.Id == "12")
        { ShowInformation(actor, item.Name, "관련 기능 연결 대기 중입니다. 아이템은 소모되지 않았습니다."); return; }
        if (attack && other.Shield)
        {
            other.Shield = false;
            Bag(actor).Remove(item);
            ShowInformation(actor, item.Name, "상대 방패가 공격을 막았습니다.");
            ShowInformation(target, "방패", "상대의 아이템 공격을 1회 막았습니다.");
            return;
        }
        switch (item.Id)
        {
            case "01":
                int stolen = Math.Max(0, status.GetMoney(target)) / 5;
                if (other.Insurance && stolen > 0) { other.Insurance = false; text = "상대 보험증이 재산 감소를 막았습니다."; }
                else { status.AddMoney(target, -stolen); int received = ReceiveItemIncome(actor, stolen); text = $"상대에게서 {stolen}만 원을 가져왔습니다. 실제 수입 {received}만 원"; }
                break;
            case "02":
                if (other.PayCut) { ShowInformation(actor, item.Name, "상대에게 이미 감봉 효과가 있습니다. 아이템을 보관합니다."); return; }
                other.PayCut = true; text = "상대의 다음 수입이 25% 감소합니다."; break;
            case "03":
                ShowInformation(actor, item.Name, "주사위를 굴리면 결과를 본 뒤 재굴림 여부를 선택할 수 있습니다.\n지금은 아이템을 소모하지 않습니다.");
                return;
            case "04":
                int payout = LotteryPayout(UnityEngine.Random.Range(0, 100), UnityEngine.Random.Range(5, 31));
                int actual = ReceiveItemIncome(actor, payout);
                text = payout == 0 ? "꽝! 당첨되지 않았습니다." : $"복권에 당첨되어 {actual}만 원을 받았습니다."; break;
            case "05":
                if (own.Insurance) { ShowInformation(actor, item.Name, "이미 보험증 효과가 있습니다. 아이템을 보관합니다."); return; }
                own.Insurance = true; text = "다음 재산 감소를 1회 막습니다."; break;
            case "06":
                if (own.GoldenPig) { ShowInformation(actor, item.Name, "이미 황금 돼지 효과가 있습니다. 아이템을 보관합니다."); return; }
                own.GoldenPig = true; text = "다음 수입 이벤트 보상이 2배가 됩니다."; break;
            case "07": text = ChangeStat(actor, StatType.Strength, 3); break;
            case "08": text = ChangeStat(actor, StatType.Health, 3); break;
            case "09": text = ChangeStat(actor, StatType.Intelligence, 3); break;
            case "10":
                if (!turns.TryApplyNextMoveHalf(actor, target))
                { ShowInformation(actor, item.Name, "이미 이동 감소 효과가 있거나 지금은 적용할 수 없습니다. 아이템을 보관합니다."); return; }
                text = "상대의 다음 이동 거리가 절반이 됩니다."; break;
            case "11":
                if (own.Shield) { ShowInformation(actor, item.Name, "이미 방패 효과가 있습니다. 아이템을 보관합니다."); return; }
                own.Shield = true; text = "상대의 아이템 공격을 1회 막습니다."; break;
            default: return;
        }
        Bag(actor).Remove(item);
        ShowInformation(actor, item.Name, text);
        if (attack) ShowInformation(target, item.Name, "상대가 나에게 아이템을 사용했습니다.\n" + text);
    }
}
