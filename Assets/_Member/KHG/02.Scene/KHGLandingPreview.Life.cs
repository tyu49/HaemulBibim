using static KHGCareerCatalog;
using System;
using System.Collections.Generic;
using UnityEngine;
using HaemulBibim.Board;

public sealed partial class KHGLandingPreview
{
    // Card numbers are data, never inferred from translated titles or descriptions.
    string ApplyLife(ulong actor, BoardEventSO card)
    {
        var life = LifeOf(actor);
        var job = FindJob(life.Career);
        int n = card.Amount;
        string result;
        string intro = card.Description.Split('\n')[0];
        string Cash(int amount)
        {
            status.AddMoney(actor, amount);
            return $"현금 {amount:+0;-0;0}만 원";
        }
        void Prompt(Action action) => StartCoroutine(AfterNotice(actor, action));

        switch (card.LifeEffect)
        {
            case KHGLifeEffect.Prime:
                life.ActivatePrime(card.DurationTurns, n);
                result = $"다음 개인 턴 {card.DurationTurns}회 · 수입·성장 보상 {n}배 (동호회 제외)";
                break;
            case KHGLifeEffect.Boom:
            case KHGLifeEffect.Recession:
                int adjustment = card.LifeEffect == KHGLifeEffect.Boom ? n : -n;
                foreach (var player in turns.Players)
                    if (turns.IsPlaying(player)) LifeOf(player.ClientId).SalaryAdjustment = adjustment;
                result = $"모든 플레이어 다음 정기 급여 {adjustment:+0;-0;0}만 원 (1회)";
                break;
            case KHGLifeEffect.Talent:
                if (job == null)
                {
                    Prompt(() => ChooseStat(actor, card.EventName, false, n));
                    result = $"원하는 스탯 1개 +{n}";
                }
                else result = ChangeStat(actor, life.Career == Career.Cook ? StatType.Health : job.Stat, n);
                break;
            case KHGLifeEffect.Counseling:
                Prompt(() => ChooseStat(actor, card.EventName, true, n));
                result = $"가장 낮은 스탯 +{n}";
                break;
            case KHGLifeEffect.Marriage:
                result = life.Married ? ChangeStat(actor, card.StatType, card.SecondaryAmount) : Cash(n);
                life.Married = true;
                break;
            case KHGLifeEffect.Bereavement:
                result = life.Inherited ? ChangeStat(actor, card.StatType, card.RepeatAmount)
                    : Cash(n) + " · " + ChangeStat(actor, card.StatType, -card.SecondaryAmount);
                life.Inherited = true;
                break;
            case KHGLifeEffect.EarlyGraduation:
                if (life.Career != Career.Student) result = ChangeStat(actor, card.StatType, n);
                else
                {
                    Graduate(life);
                    Prompt(() => OfferJob(actor, false));
                    result = "조기 졸업 · 직업 선택";
                }
                break;
            case KHGLifeEffect.Fired:
                if (job == null) result = "재직 중인 직업이 없어 변화 없음";
                else
                {
                    life.Career = Career.None;
                    life.Promotions = life.BonusPercent = 0;
                    life.Rehire = true;
                    result = "승진 0회 · 다음 개인 턴에 재취업";
                }
                break;
            case KHGLifeEffect.JobChange:
            case KHGLifeEffect.Promotion:
                if (life.Career == Career.Retired) result = Cash(card.LifeEffect == KHGLifeEffect.JobChange ? n : 15);
                else if (job == null || card.LifeEffect == KHGLifeEffect.JobChange)
                {
                    if (life.CompletedLaps == 0 && !life.Graduated) result = "첫 바퀴를 마치면 직업을 고를 수 있습니다.";
                    else
                    {
                        Prompt(() => OfferJob(actor, job != null));
                        result = job == null ? "직업 선택" : "다른 직업 선택 시 승진 0회";
                    }
                }
                else if (!life.Promote(n, card.Threshold)) result = Cash(card.SecondaryAmount);
                else result = $"기본급 +{n}% · 승진 {life.Promotions}회 · 월급 {Salary(actor)}만 원";
                break;
            case KHGLifeEffect.Retirement:
                if (job != null && life.Progress >= card.Threshold)
                {
                    life.Career = Career.Retired;
                    life.Promotions = life.BonusPercent = 0;
                    result = Cash(n) + " · 은퇴 후 연금 15만 원";
                }
                else result = job != null || life.Career == Career.Retired ? Cash(card.SecondaryAmount) : "재직 중이 아니어서 변화 없음";
                break;
            case KHGLifeEffect.Lawsuit:
                Prompt(() => OpenCourt(actor, n));
                result = $"승소 시 상대 변호사비의 {n}% 획득";
                break;
            case KHGLifeEffect.Club:
                result = GrantGift(actor);
                break;
            default: return card.Description;
        }
        return intro + "\n" + result;
    }

    readonly Dictionary<ulong, List<string>> gifts = new();
    static readonly string[] GiftNames = { "소매치기 장갑", "감봉 통지서", "한 번 더", "보험증",
        "황금 돼지", "단백질 보충제", "영양제", "전공 서적", "바나나 껍질", "방패", "도전장" };

    public IReadOnlyList<string> GetClubGifts(ulong actor) =>
        IsServer && gifts.TryGetValue(actor, out var bag) ? bag.AsReadOnly() : Array.Empty<string>();

    string GrantGift(ulong actor)
    {
        if (!gifts.TryGetValue(actor, out var bag)) gifts[actor] = bag = new List<string>();
        var gift = GiftNames[UnityEngine.Random.Range(0, GiftNames.Length)];
        if (bag.Count < 5)
        {
            bag.Add(gift);
            SyncBag(actor, "");
            return $"{gift} 1개 획득 · {bag.Count}/5";
        }
        var options = bag.ConvertAll(name => name + " 대신 받기");
        options.Add("받지 않기");
        StartCoroutine(AfterNotice(actor, () => OfferDecision(actor, "동호회", gift + " 선물 · 교체할 아이템 선택",
            options.ToArray(), i =>
            {
                if ((uint)i >= (uint)bag.Count) return;
                bag[i] = gift;
                SyncBag(actor, "");
                ShowInformation(actor, "동호회", gift + " 1개를 가방에 넣었습니다.");
            }, bag.Count)));
        return gift + " 1개 · 가방이 가득 찼습니다.";
    }
}
