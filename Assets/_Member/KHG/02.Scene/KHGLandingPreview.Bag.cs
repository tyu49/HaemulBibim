using System;
using System.Collections.Generic;
using HaemulBibim.Board;
using Unity.Netcode;
using UnityEngine;

public sealed partial class KHGLandingPreview
{
    sealed class Buffs { public bool Shield, Insurance, Pig, PayCut; }
    readonly Dictionary<ulong, Buffs> buffs = new();
    readonly Dictionary<ulong, int> bagVersions = new();
    Buffs Effects(ulong id)
    {
        if (!buffs.TryGetValue(id, out var value)) buffs[id] = value = new Buffs();
        return value;
    }

    void ResetBag()
    {
        gifts.Clear();
        buffs.Clear();
        bagVersions.Clear();
        localItems = Array.Empty<string>();
        bagOpen = targeting = false;
        selected = -1;
        bagVersion = 0;
        hint = "";
    }

    void SyncBag(ulong actor, string message)
    {
        bagVersions.TryGetValue(actor, out int version);
        bagVersions[actor] = ++version;
        if (!NetworkManager.ConnectedClients.ContainsKey(actor)) return;
        string json = JsonUtility.ToJson(new DecisionLabels { Values = gifts[actor].ToArray() });
        BagSnapshotRpc(version, json, message, RpcTarget.Single(actor, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    void BagSnapshotRpc(int version, string json, string message, RpcParams rpc = default)
    {
        bagVersion = version;
        localItems = JsonUtility.FromJson<DecisionLabels>(json).Values;
        selected = -1;
        targeting = false;
        hint = message;
    }

    bool BeforeRoll(ulong actor) => IsSpawned && turns && turns.IsSpawned && status.IsSpawned &&
        turns.ActiveClientId.Value == actor && turns.Phase.Value == BoardTurnPhase.WaitForRoll;

    bool ActiveParticipant(ulong id)
    {
        foreach (var p in turns.Players)
            if (p.ClientId == id) return turns.IsPlaying(p) && NetworkManager.ConnectedClients.ContainsKey(id);
        return false;
    }

    static bool Attack(string item) => item == "소매치기 장갑" || item == "감봉 통지서" || item == "바나나 껍질";
    static bool NeedsOpponent(string item) => Attack(item) || item == "도전장";

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void UseGiftRpc(int version, int slot, ulong target, RpcParams rpc = default)
    {
        ulong actor = rpc.Receive.SenderClientId;
        if (!BeforeRoll(actor) || !ActiveParticipant(actor) || decisions.Count != 0 ||
            !bagVersions.TryGetValue(actor, out int current) || current != version ||
            !gifts.TryGetValue(actor, out var bag) || (uint)slot >= (uint)bag.Count) return;
        string item = bag[slot];
        if (NeedsOpponent(item) ? target == actor || !ActiveParticipant(target) : actor != target)
        {
            SyncBag(actor, "사용할 수 있는 상대를 다시 선택하세요.");
            return;
        }
        bool consumed = TryUseGift(actor, target, item, out string message);
        if (consumed) bag.RemoveAt(slot);
        SyncBag(actor, message);
    }

    bool TryUseGift(ulong actor, ulong target, string item, out string message)
    {
        var own = Effects(actor);
        var other = Effects(target);
        message = "이미 같은 효과가 적용 중입니다.";
        if (item == "한 번 더" || item == "바나나 껍질" || item == "도전장")
        {
            message = item == "도전장" ? "1대1 미니게임 연결 전입니다. 도전장을 보관합니다."
                : "주사위 이동 연결 전입니다. 아이템을 보관합니다.";
            return false;
        }
        if (Attack(item) && other.Shield)
        {
            other.Shield = false;
            message = "상대의 방패가 공격을 막았습니다.";
            ShowInformation(target, "방패", "아이템 공격을 1회 막았습니다.");
            return true;
        }
        switch (item)
        {
            case "소매치기 장갑":
                int amount = Math.Max(0, status.GetMoney(target)) / 5;
                if (amount == 0) { message = "가져올 수 있는 금액이 없습니다."; return false; }
                if (other.Insurance)
                {
                    other.Insurance = false;
                    message = "상대의 보험증이 현금 감소를 막았습니다.";
                    ShowInformation(target, "보험증", "소매치기를 막았습니다.");
                    return true;
                }
                status.AddMoney(target, -amount);
                int received = ApplyPayCut(actor, amount);
                status.AddMoney(actor, received);
                message = $"소매치기 성공 · 현금 +{received}만 원";
                ShowInformation(target, item, $"현금 -{amount}만 원");
                return true;
            case "감봉 통지서":
                if (other.PayCut) return false;
                other.PayCut = true;
                message = "상대의 다음 수입이 25% 줄어듭니다.";
                ShowInformation(target, item, "다음 수입이 25% 줄어듭니다.");
                return true;
            case "보험증":
                if (own.Insurance) return false;
                own.Insurance = true;
                message = "다음 지출 카드나 소매치기를 1회 막습니다.";
                return true;
            case "황금 돼지":
                if (own.Pig) return false;
                own.Pig = true;
                message = "다음 수입 카드 보상이 2배가 됩니다.";
                return true;
            case "방패":
                if (own.Shield) return false;
                own.Shield = true;
                message = "상대의 아이템 공격을 1회 막습니다.";
                return true;
            case "영양제":
            case "단백질 보충제":
            case "전공 서적":
                var type = item == "영양제" ? StatType.Health :
                    item == "단백질 보충제" ? StatType.Strength : StatType.Intelligence;
                if (GetStats(actor).Stats[type] >= KHGStats.Maximum)
                { message = StatName(type) + " 최대치입니다. 아이템을 보관합니다."; return false; }
                message = ChangeStat(actor, type, 3);
                return true;
            default: message = "아이템을 사용할 수 없습니다."; return false;
        }
    }

    int ApplyPayCut(ulong actor, int amount)
    {
        if (amount <= 0 || !Effects(actor).PayCut) return amount;
        Effects(actor).PayCut = false;
        return (int)((long)amount * 75 / 100);
    }

    int GiftIncome(ulong actor, int amount)
    {
        if (amount <= 0) return amount;
        if (Effects(actor).Pig)
        {
            Effects(actor).Pig = false;
            amount *= 2;
        }
        return ApplyPayCut(actor, amount);
    }
}
