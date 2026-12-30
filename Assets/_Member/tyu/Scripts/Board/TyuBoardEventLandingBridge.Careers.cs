using System;
using System.Collections;
using System.Collections.Generic;
using HaemulBibim.Board;
using Unity.Netcode;
using UnityEngine;
using static KHGCareerCatalog;

namespace HaemulBibim.Tyu.Board
{
    public sealed partial class TyuBoardEventLandingBridge
    {
        [Header("직업과 성장")]
        [SerializeField] private Font careerFont;
        [SerializeField] private Sprite rounded;
        [SerializeField] private Sprite[] careerStatIcons;
        [SerializeField] private BoardEventSO employmentCard;

        private sealed class Life : KHGLifeState
        {
            public Career Job;
            public int PendingLaps;
            public int Pay => Job == Career.Retired ? 15 : Salary(FindJob(Job)?.Pay ?? 0);

            public void ChangeJob(Career next)
            {
                Job = next;
                Promotions = BonusPercent = 0;
            }
        }

        private readonly Dictionary<ulong, Life> lives = new();
        private BoardCareerPanel careerPanel;
        private int promptId, answer;
        private double choiceUntil;
        private ulong choosingPlayer;
        private int[] choices;
        private BoardTurnPhase choicePhase;
        private IEnumerator followUp;
        private const int NoAnswer = -2, Skip = -1;

        private Life LifeOf(ulong id)
        {
            if (!lives.TryGetValue(id, out var life)) lives[id] = life = new Life();
            return life;
        }

        private void ResetCareers()
        {
            StopAllCoroutines();
            lives.Clear();
            choices = null;
            followUp = null;
            careerPanel?.Hide();
        }

        private void TrackPath(ulong actor, int[] path)
        {
            var life = LifeOf(actor);
            int start = turns.Maps[turns.MapIndex.Value].Graph.StartIndex;
            life.Progress += path.Length;
            foreach (int tile in path)
                if (tile == start) life.PendingLaps++;
        }

        // 한 맵(8라운드)에서 한 바퀴를 다 도는 일은 드물다. 새 맵의 시작 칸에 서는 것도 완주로 쳐서 직업과 급여가 돌게 한다.
        private void CountMapAsLap(int previous, int next)
        {
            if (next <= previous || turns.Phase.Value == BoardTurnPhase.Waiting) return;
            foreach (var player in turns.Players)
                if (turns.IsPlaying(player)) LifeOf(player.ClientId).PendingLaps++;
        }

        // 가방이 가득 찼으면 현금으로 준다.
        private const int ClubCash = 10;
        private string GiveClubItem(ulong actor, BoardEventSO card)
        {
            var items = FindAnyObjectByType<BoardItems>();
            if (!items) return card.Description;
            var gift = (BoardItemType)UnityEngine.Random.Range(0, items.Catalog.Count);
            string intro = card.Description.Split('\n')[0];
            if (items.TryAdd(actor, gift)) return $"{intro}\n아이템 획득: {items.Catalog[gift].name}";
            int before = status.GetMoney(actor);
            status.AddMoney(actor, ClubCash);
            return $"{intro}\n가방이 가득 차서 현금 +{status.GetMoney(actor) - before}만 원";
        }

        // 카드를 다 보여 준 뒤 무작위 상대와 팔씨름을 한다. 이긴 사람이 카드에 적힌 돈을 받는다.
        private string CallRival(ulong actor, BoardEventSO card)
        {
            var items = FindAnyObjectByType<BoardItems>();
            var rivals = new List<BoardTurnPlayer>();
            foreach (var player in turns.Players)
                if (player.ClientId != actor && turns.IsPlaying(player)) rivals.Add(player);
            if (!items || !status.UseCareers || rivals.Count == 0) return $"{card.EventName}\n겨룰 상대가 없습니다.";

            var rival = rivals[UnityEngine.Random.Range(0, rivals.Count)];
            followUp = FaceRival(items, actor, rival.ClientId, card.Amount);
            return $"{card.EventName}\n{rival.Name}와(과) 1대1 팔씨름 · 승리 시 현금 +{card.Amount}만 원";
        }

        // 단계가 바뀌면 이 컴포넌트의 코루틴은 모두 멈추므로 대결은 BoardItems가 끝까지 진행한다.
        private static IEnumerator FaceRival(BoardItems items, ulong actor, ulong rival, int prize)
        {
            items.StartRivalDuel(actor, rival, prize);
            yield break;
        }

        private void Publish(ulong actor, Life life)
        {
            var account = GetOrCreateAccount(actor);
            account.workState = life.Job == Career.Retired ? KHGMoneyAccount.WorkState.Retired :
                FindJob(life.Job) != null ? KHGMoneyAccount.WorkState.Employed : KHGMoneyAccount.WorkState.Unemployed;
            account.salary = life.Pay;
            status.SetCareer(actor, life.Job, life.Pay, life.CompletedLaps, life.Promotions);
        }

        private double Now => NetworkManager.ServerTime.Time;

        private void OnCareerPhase(ulong actor, BoardTurnPhase previous, BoardTurnPhase phase)
        {
            // 진행 중인 플레이어의 퇴장이나 강제 맵 전환으로 끝난 선택을 폐기한다.
            StopAllCoroutines();
            choices = null;
            followUp = null;
            status.Selecting.Value = BoardPlayerStatus.Selection.None;
            var life = LifeOf(actor);
            if (phase == BoardTurnPhase.TurnStart && !turns.IsExtraRoll.Value)
            {
                life.BeginTurn();
                if (!life.Rehire) return;
                life.Rehire = false;
                StartCoroutine(Choose(actor, "재취업"));
            }
            else if (phase == BoardTurnPhase.TurnEnd)
                StartCoroutine(EndLanding(actor, life, previous == BoardTurnPhase.Moving));
        }

        private IEnumerator EndLanding(ulong actor, Life life, bool landed)
        {
            // 건물이나 미니게임에서 끝난 이동도 완주로 인정하되 재착지는 하지 않는다.
            if (life.PendingLaps > 0)
            {
                int laps = life.PendingLaps;
                life.PendingLaps = 0;
                life.CompletedLaps += laps;
                Publish(actor, life);
                if (life.Job == Career.None)
                    yield return Choose(actor, "직업 선택");
                else
                {
                    int pay = 0;
                    for (int i = 0; i < laps; i++) pay += life.RegularPay(life.Pay);
                    int before = status.GetMoney(actor);
                    status.AddMoney(actor, pay);
                    int received = status.GetMoney(actor) - before;
                    yield return Notice(actor, life.Job == Career.Retired ? "연금 지급" : "정기 급여",
                        $"{life.CompletedLaps}바퀴 완주   +{received}만 원");
                }
            }

            if (!landed || turns.ActiveClientId.Value != actor) yield break;
            ResolveLanding(actor);
            if (followUp == null) yield break;
            var request = followUp;
            followUp = null;
            double until = Now + displaySeconds;
            turns.Deadline.Value = until + 2;
            while (Now < until) yield return null;
            yield return request;
        }

        private IEnumerator Notice(ulong actor, string title, string message)
        {
            double until = Now + 2.4;
            turns.Deadline.Value = until + 1;
            NoticeRpc(title, message, until, RpcTarget.Single(actor, RpcTargetUse.Temp));
            while (Now < until) yield return null;
            turns.Deadline.Value = Now + 0.3;
        }

        private bool Eligible(ulong actor, JobDefinition job)
        {
            if (job == null || status.StatsOf(actor)[job.Stat] < job.Required) return false;
            foreach (var player in turns.Players)
                if (lives.TryGetValue(player.ClientId, out var other) && other.Job == job.Career) return false;
            return true;
        }

        // amount == 0 이면 직업 선택, 양수면 재능 발견 또는 인생 상담의 능력치 선택.
        private IEnumerator Choose(ulong actor, string title, int amount = 0, bool lowestOnly = false)
        {
            var life = LifeOf(actor);
            var options = new List<int>();
            var stats = status.StatsOf(actor);
            if (amount == 0)
            {
                foreach (var job in JobDefinitions)
                    if (Eligible(actor, job)) options.Add((int)job.Career);
                if (options.Count == 0)
                {
                    yield return Notice(actor, title, "조건에 맞는 빈 직업이 없어요. 다음 바퀴에 다시 도전하세요!");
                    yield break;
                }
            }
            else
            {
                int lowest = Math.Min(stats.Health, Math.Min(stats.Strength, stats.Intelligence));
                foreach (var type in StatTypes)
                    if (!lowestOnly || stats[type] == lowest) options.Add((int)type);
                if (options.Count == 1)
                {
                    yield return Notice(actor, title, ChangeStat(actor, (StatType)options[0], amount));
                    yield break;
                }
            }

            status.Selecting.Value = amount == 0 ? BoardPlayerStatus.Selection.Job : BoardPlayerStatus.Selection.Stat;
            choicePhase = turns.Phase.Value;
            choosingPlayer = actor;
            choices = options.ToArray();
            answer = NoAnswer;
            choiceUntil = Now + 30;
            turns.Deadline.Value = choiceUntil + 2;
            OfferCareerRpc(++promptId, title, choices, amount, stats, life.Job != Career.None, choiceUntil,
                RpcTarget.Single(actor, RpcTargetUse.Temp));
            while (answer == NoAnswer && Now < choiceUntil && turns.ActiveClientId.Value == actor)
                yield return null;
            choices = null;
            status.Selecting.Value = BoardPlayerStatus.Selection.None;
            if (turns.ActiveClientId.Value != actor) yield break;
            turns.Deadline.Value = Now + 0.35;
            if (amount != 0)
            {
                int selected = answer < 0 ? options[0] : answer;
                yield return Notice(actor, title, ChangeStat(actor, (StatType)selected, amount));
                yield break;
            }
            if (answer < 0) yield break;
            var jobChoice = FindJob((Career)answer);
            if (!Eligible(actor, jobChoice))
            {
                yield return Notice(actor, title, "선택한 직업의 조건이 바뀌었습니다.");
                yield break;
            }
            life.ChangeJob(jobChoice.Career);
            Publish(actor, life);
            yield return Notice(actor, "취업 성공!", $"{jobChoice.Name}  ·  다음 바퀴부터 월급 {life.Pay}만 원");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void AnswerCareerRpc(int id, int option, RpcParams rpc = default)
        {
            if (choices == null || id != promptId || answer != NoAnswer || Now >= choiceUntil ||
                choosingPlayer != rpc.Receive.SenderClientId || turns.ActiveClientId.Value != choosingPlayer ||
                turns.Phase.Value != choicePhase || option != Skip && Array.IndexOf(choices, option) < 0) return;
            answer = option;
        }

        private BoardCareerPanel Panel => careerPanel ??= new BoardCareerPanel(transform, careerFont, rounded, careerStatIcons);

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void OfferCareerRpc(int id, string title, int[] options, int amount, PlayerStats stats,
            bool employed, double until, RpcParams rpc = default)
        {
            if (until > Now)
                Panel.Show(title, options, amount, stats, employed, until, value => AnswerCareerRpc(id, value));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void NoticeRpc(string title, string message, double until, RpcParams rpc = default)
        {
            if (until > Now) Panel.Notice(title, message, until);
        }

        private string ChangeStat(ulong actor, StatType type, int amount)
        {
            int before = status.StatsOf(actor)[type];
            status.AddStat(actor, type, amount);
            int after = status.StatsOf(actor)[type];
            return $"{StatName(type)} {after - before:+0;-0;0}  ({before} → {after})";
        }

        private bool IsCareerCard(BoardEventSO card) => card == employmentCard ||
            card.LifeEffect is not (KHGLifeEffect.None or KHGLifeEffect.Lawsuit or KHGLifeEffect.Club or KHGLifeEffect.Rival);

        private string ResolveCareerCard(ulong actor, BoardEventSO card)
        {
            var life = LifeOf(actor);
            var job = FindJob(life.Job);
            int n = card.Amount;
            string Cash(int amount)
            {
                int before = status.GetMoney(actor);
                status.AddMoney(actor, amount);
                return $"현금 +{status.GetMoney(actor) - before}만 원";
            }
            string Offer()
            {
                if (life.CompletedLaps == 0 && !life.Graduated)
                    return "첫 바퀴를 마치면 직업을 선택할 수 있습니다.";
                followUp = Choose(actor, job == null ? "직업 선택" : "이직");
                return job == null ? "직업을 선택하세요!" : "이직하면 승진 횟수가 초기화됩니다.";
            }
            string Effect()
            {
                if (card == employmentCard) return life.Job == Career.None ? Offer() : Cash(15);
                switch (card.LifeEffect)
                {
                    case KHGLifeEffect.Promotion:
                        if (life.Job == Career.Retired) return Cash(15);
                        if (job == null) return Offer();
                        if (!life.Promote(n, card.Threshold)) return Cash(card.SecondaryAmount);
                        return $"승진 {life.Promotions}회!  월급 {life.Pay}만 원";
                    case KHGLifeEffect.JobChange:
                        return life.Job == Career.Retired ? Cash(n) : Offer();
                    case KHGLifeEffect.Fired:
                        if (job == null) return "재직 중인 직업이 없습니다.";
                        life.ChangeJob(Career.None);
                        life.Rehire = true;
                        return "다음 개인 턴에 재취업할 수 있습니다.";
                    case KHGLifeEffect.Retirement:
                        if (job != null && life.Progress >= card.Threshold)
                        {
                            life.ChangeJob(Career.Retired);
                            return Cash(n) + "  ·  완주 시 연금 15만 원";
                        }
                        return life.Job != Career.None ? Cash(card.SecondaryAmount) : "재직 중인 직업이 없습니다.";
                    case KHGLifeEffect.Boom:
                    case KHGLifeEffect.Recession:
                        int change = card.LifeEffect == KHGLifeEffect.Boom ? n : -n;
                        foreach (var player in turns.Players)
                            if (turns.IsPlaying(player)) LifeOf(player.ClientId).SalaryAdjustment = change;
                        return $"모두의 다음 정기 급여 {change:+0;-0}만 원";
                    case KHGLifeEffect.Prime:
                        life.ActivatePrime(card.DurationTurns, n);
                        return $"다음 개인 턴 {card.DurationTurns}회 동안 수입과 성장 보상 {n}배";
                    case KHGLifeEffect.Talent:
                        if (job != null) return ChangeStat(actor, life.Job == Career.Cook ? StatType.Health : job.Stat, n);
                        followUp = Choose(actor, card.EventName, n);
                        return $"원하는 스탯 하나 +{n}";
                    case KHGLifeEffect.Counseling:
                        followUp = Choose(actor, card.EventName, n, true);
                        return $"가장 낮은 스탯 +{n}";
                    case KHGLifeEffect.EarlyGraduation:
                        return ChangeStat(actor, card.StatType, n);
                    case KHGLifeEffect.Marriage:
                        if (life.Married) return ChangeStat(actor, card.StatType, card.SecondaryAmount);
                        life.Married = true;
                        return Cash(n);
                    case KHGLifeEffect.Bereavement:
                        if (life.Inherited) return ChangeStat(actor, card.StatType, card.RepeatAmount);
                        life.Inherited = true;
                        return Cash(n) + "  ·  " + ChangeStat(actor, card.StatType, -card.SecondaryAmount);
                    default: return card.Description;
                }
            }
            string result = Effect();
            Publish(actor, life);
            return card.EventName + "\n" + result;
        }
    }
}
