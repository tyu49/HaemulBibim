using System;
using UnityEngine;
using _Member.tyu.Scripts.GameFlow;

// All amounts, including MyWallet.Money, are in 10,000 won units.
[DisallowMultipleComponent]
public sealed class KHGMoneyAccount : MonoBehaviour
{
    public enum WorkState { Unemployed, Employed, Retired }
    public WorkState workState;
    [Min(0)] public int salary;
    [Min(0)] public int debt;
    public string LastMessage { get; private set; }

    public static bool IsMoney(BoardEventSO card) =>
        card && card.EventType && card.MoneyEventId >= 1 && card.MoneyEventId <= 32;

    public static int Calculate(int id, int amount, int cash, int outstanding,
        WorkState state, int pay)
    {
        if (id < 1 || id > 32) return 0;
        if (id == 9) return -Math.Max(0, Math.Min(amount, Math.Min(cash, outstanding)));
        if (id == 22)
        {
            if (state == WorkState.Retired) return 15;
            if (state == WorkState.Employed) return Math.Max(0, pay);
        }
        return id <= 16 ? -amount : amount;
    }

    public static string Message(int id, int delta, string template = null)
    {
        if (delta == 0)
            return id == 9 ? "이번에는 갚을 수 있는 대출금이 없습니다." : "받을 급여가 없습니다.";

        string amount = MoneyFormatter.Format(Math.Abs((long)delta)) + " 원";
        if (!string.IsNullOrEmpty(template) && template.Contains("{amount}"))
            return template.Replace("{amount}", amount);

        return amount + (delta > 0 ? "을 받았습니다." : "을 지출했습니다.");
    }

    // For a tyu turn, pass its completion callback. Local tests use the wallet directly.
    public void Resolve(Player player, BoardEventSO card, Action<GameEventResult> complete = null)
    {
        if (!player || !IsMoney(card))
        {
            complete?.Invoke(default);
            return;
        }
        player.EnsureComponents();
        int before = player.MyWallet.Money;
        int id = card.MoneyEventId;
        int delta = Calculate(id, card.Amount, before, debt, workState, salary);
        if (id == 9) debt += delta;
        string template = card.Description;
        if (id == 22 && workState == WorkState.Retired)
            template = "은퇴 후 연금으로 {amount}을 받았습니다.";
        if (id == 9 && debt == 0 && delta == 0)
            LastMessage = "갚을 대출금이 없습니다.";
        else
            LastMessage = Message(id, delta, template);
        Debug.Log($"[E{id:D2}] {player.name} / {card.EventName} / {LastMessage}", player);
        if (complete != null) complete(new GameEventResult { MoneyDelta = delta });
        else player.MyWallet.Money = before + delta;
    }

    public static KHGMoneyAccount For(Player player)
    {
        if (!player.TryGetComponent<KHGMoneyAccount>(out var account))
            account = player.gameObject.AddComponent<KHGMoneyAccount>();
        return account;
    }
}

