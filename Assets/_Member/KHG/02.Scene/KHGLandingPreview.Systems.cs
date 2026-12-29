using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using HaemulBibim.Board;

public sealed partial class KHGLandingPreview
{
    enum Career
    {
        None, Athlete, Cook, Developer, PartTime, Student, Retired,
        Doctor, Teacher, Lawyer, CivilServant, Scientist, Architect, Designer,
        GamePlanner, GameArtist, ProGamer, Hairdresser, BroadcastProducer
    }

    sealed class JobDefinition
    {
        public readonly Career Career;
        public readonly string Name;
        public readonly StatType Stat;
        public readonly int Required;
        public readonly int Pay;

        public JobDefinition(Career career, string name, StatType stat, int required, int pay)
        {
            Career = career;
            Name = name;
            Stat = stat;
            Required = required;
            Pay = pay;
        }
    }

    static readonly JobDefinition[] JobDefinitions =
    {
        new(Career.Developer, "게임 개발자", StatType.Intelligence, 6, 400),
        new(Career.Doctor, "의사", StatType.Intelligence, 7, 550),
        new(Career.Teacher, "교사", StatType.Intelligence, 5, 370),
        new(Career.Lawyer, "변호사", StatType.Intelligence, 7, 450),
        new(Career.CivilServant, "공무원", StatType.Health, 7, 350),
        new(Career.Scientist, "과학자", StatType.Intelligence, 7, 450),
        new(Career.Architect, "건축가", StatType.Strength, 7, 400),
        new(Career.Designer, "디자이너", StatType.Strength, 5, 320),
        new(Career.Athlete, "운동선수", StatType.Strength, 7, 500),
        new(Career.Cook, "요리사", StatType.Strength, 5, 300),
        new(Career.GamePlanner, "게임 기획자", StatType.Intelligence, 5, 350),
        new(Career.GameArtist, "게임 아티스트", StatType.Strength, 5, 350),
        new(Career.ProGamer, "프로게이머", StatType.Health, 7, 450),
        new(Career.Hairdresser, "미용사", StatType.Health, 5, 300),
        new(Career.BroadcastProducer, "방송 프로듀서", StatType.Health, 6, 400)
    };

    static JobDefinition FindJob(Career career)
    {
        foreach (var job in JobDefinitions)
            if (job.Career == career) return job;
        return null;
    }


    sealed class Life
    {
        public Career Career;
        public int CompletedLaps, PendingLaps;
        public int Promotions, SavingsPaid, PrimeTurns, Economy, Progress = 1;
        public bool Savings, Loan, Married, Rehire, Graduated, Finished, Bankrupt;
        public bool AdultOffered;
        public bool BankTransactionUsed;
    }

    bool rankingAnnounced;

    readonly Dictionary<ulong, Life> lives = new();
    Life LifeOf(ulong actor)
    {
        if (!lives.TryGetValue(actor, out var life)) lives[actor] = life = new Life();
        return life;
    }

    KHGMoneyAccount AccountOf(ulong actor)
    {
        if (!jobs.TryGetValue(actor, out var account))
        {
            var go = new GameObject($"KHG Account {actor}");
            go.transform.SetParent(transform, false);
            jobs[actor] = account = go.AddComponent<KHGMoneyAccount>();
        }
        return account;
    }

    int Salary(ulong actor)
    {
        var life = LifeOf(actor);
        if (life.Career == Career.Retired) return 15;
        var job = FindJob(life.Career);
        return job == null ? 0 : job.Pay * (5 + life.Promotions) / 5;
    }

    string ChangeStat(ulong actor, StatType type, int amount)
    {
        var stats = GetStats(actor);
        int before = stats.Stats[type];
        if (amount >= 0) stats.IncreaseStat(type, amount);
        else stats.DecreaseStat(type, -amount);
        status.SetStat(actor, type, stats.Stats[type]);
        return $"{StatName(type)} {before} → {stats.Stats[type]}";
    }

    static string StatName(StatType type) => type == StatType.Health ? "건강" :
        type == StatType.Strength ? "근력" : "지력";

    void BeginPersonalTurn(ulong actor)
    {
        var life = LifeOf(actor);
        if (life.Finished || life.Bankrupt) return;
        life.BankTransactionUsed = false;
        var bank = AccountOf(actor);
        if (bank.debt > 0 && status.GetMoney(actor) >= Math.Min(9, bank.debt))
        {
            int amount = Math.Min(9, bank.debt);
            status.AddMoney(actor, -amount);
            bank.debt -= amount;
            if (bank.debt == 0) life.Loan = false;
        }
        if (life.Savings && status.GetMoney(actor) >= 10)
        {
            status.AddMoney(actor, -10);
            if (++life.SavingsPaid == 5)
            {
                status.AddMoney(actor, 55);
                life.Savings = false;
                life.SavingsPaid = 0;
            }
        }
        if (life.PrimeTurns > 0) life.PrimeTurns--;
        if (life.Rehire)
        {
            life.Rehire = false;
            OfferJob(actor, false);
        }
    }

    void TrackPath(ulong actor, int[] path, int total, int left, int moveId)
    {
        if (!IsServer || path == null || path.Length == 0) return;
        var life = LifeOf(actor);
        if (life.Finished || life.Bankrupt) return;
        var graph = turns.Maps[turns.MapIndex.Value].Graph;
        var account = AccountOf(actor);
        foreach (int tile in path)
        {
            life.Progress++;
            if (tile != graph.StartIndex) continue;
            if (life.Loan && account.debt > 0)
            {
                life.Bankrupt = true;
                ShowInformation(actor, "파산", "한 바퀴를 돌 때까지 대출을 상환하지 못해 파산했습니다.");
                break;
            }
            life.PendingLaps++;
        }
    }

    void HandleLapCompletion(ulong actor, Action continueLanding)
    {
        var life = LifeOf(actor);
        int salaryPaid = 0;
        while (life.PendingLaps > 0)
        {
            life.PendingLaps--;
            life.CompletedLaps++;
            if (FindJob(life.Career) != null || life.Career == Career.Retired)
            {
                int pay = Math.Max(0, Salary(actor) + life.Economy);
                life.Economy = 0;
                pay = ReceiveItemIncome(actor, pay);
                salaryPaid += pay;
            }
        }

        if (life.CompletedLaps > 0 && (life.Career == Career.None || life.Career == Career.Student))
        {
            if (life.Career == Career.Student) life.Graduated = true;
            OfferJob(actor, false, continueLanding);
            return;
        }
        if (salaryPaid > 0)
        {
            ShowInformation(actor, "월급", $"{CareerName(life.Career)} 월급 {salaryPaid}만 원을 받았습니다.\n완료한 바퀴 {life.CompletedLaps} · 현금 {status.GetMoney(actor)}만 원");
            StartCoroutine(ResumeLandingAfterNotice(actor, continueLanding));
            return;
        }
        continueLanding();
    }

    System.Collections.IEnumerator ResumeLandingAfterNotice(ulong actor, Action continueLanding)
    {
        landingContinuationRunning = true;
        double until = NetworkManager.ServerTime.Time + displaySeconds;
        turns.Deadline.Value = Math.Max(turns.Deadline.Value, until + 0.5);
        while (IsSpawned && NetworkManager.ServerTime.Time < until) yield return null;
        landingContinuationRunning = false;
        if (IsSpawned && IsServer && turns.ActiveClientId.Value == actor &&
            (turns.Phase.Value == BoardTurnPhase.TurnEnd || turns.Phase.Value == BoardTurnPhase.MiniGame))
            continueLanding();
    }


    void OpenBank(ulong actor)
    {
        var life = LifeOf(actor);
        if (life.BankTransactionUsed)
        {
            ShowInformation(actor, "은행", "이번 개인 턴의 수동 거래는 이미 마쳤습니다.");
            return;
        }
        var bank = AccountOf(actor);
        string text = $"현금 {status.GetMoney(actor)}만 원 · 적금 원금 {life.SavingsPaid * 10}만 원\n" +
            $"상환 잔액 {bank.debt}만 원 · 다음 상환 {Math.Min(9, bank.debt)}만 원";
        var labels = new List<string>();
        var actions = new List<Action>();
        if (!life.Loan && bank.debt == 0)
        {
            labels.Add("대출 신청 · 30만 원 수령 · 총 36만 원 상환");
            actions.Add(() =>
            {
                if (bank.debt > 0) return;
                bank.debt = 36;
                life.Loan = true;
                status.AddMoney(actor, 30);
                ShowInformation(actor, "은행", "30만 원을 받았습니다. 다음 개인 턴부터 9만 원씩 상환합니다.");
            });
        }
        else
        {
            int amount = Math.Max(0, Math.Min(bank.debt, status.GetMoney(actor)));
            labels.Add($"대출 수동 상환 · {amount}만 원");
            actions.Add(() =>
            {
                int repayment = Math.Max(0, Math.Min(bank.debt, status.GetMoney(actor)));
                bank.debt -= repayment;
                if (bank.debt == 0) life.Loan = false;
                status.AddMoney(actor, -repayment);
                ShowInformation(actor, "은행", $"{repayment}만 원을 상환했습니다. 남은 빚 {bank.debt}만 원");
            });
        }
        if (!life.Savings)
        {
            labels.Add("적금 가입 · 다음 턴부터 10만 원씩 5회");
            actions.Add(() =>
            {
                life.Savings = true;
                life.SavingsPaid = 0;
                ShowInformation(actor, "은행", "적금에 가입했습니다. 5회 납입 완료 시 55만 원을 받습니다.");
            });
        }
        else
        {
            labels.Add($"적금 해지 · 납입 원금 {life.SavingsPaid * 10}만 원 반환");
            actions.Add(() =>
            {
                status.AddMoney(actor, life.SavingsPaid * 10);
                life.SavingsPaid = 0;
                life.Savings = false;
                ShowInformation(actor, "은행", "적금을 해지하고 납입 원금을 돌려받았습니다.");
            });
        }
        labels.Add("거래하지 않고 나가기");
        OfferDecision(actor, "은행", text, labels.ToArray(), index =>
        {
            if (index < actions.Count)
            {
                life.BankTransactionUsed = true;
                actions[index]();
            }
        }, labels.Count - 1);
    }

    void OfferJob(ulong actor, bool changing, Action onCompleted = null)
    {
        var life = LifeOf(actor);
        if (life.CompletedLaps == 0)
        {
            OfferDecision(actor, "취업", "첫 바퀴를 마친 후 직업을 선택할 수 있습니다.",
                new[] { "계속하기" }, _ => onCompleted?.Invoke(), 0);
            return;
        }

        var stats = GetStats(actor).Stats;
        var careers = new List<Career>();
        var labels = new List<string>();
        foreach (var job in JobDefinitions)
        {
            if (changing && life.Career == job.Career || stats[job.Stat] < job.Required) continue;
            bool taken = false;
            foreach (var pair in lives)
                if (pair.Key != actor && pair.Value.Career == job.Career &&
                    !pair.Value.Finished && !pair.Value.Bankrupt) taken = true;
            if (taken) continue;
            careers.Add(job.Career);
            labels.Add($"{job.Name} · 월급 {job.Pay}만 원 · {StatName(job.Stat)} {job.Required} 이상 (현재 {stats[job.Stat]})");
        }
        string summary = $"완료 {life.CompletedLaps}바퀴 · 건강 {stats[StatType.Health]} / 근력 {stats[StatType.Strength]} / 지능 {stats[StatType.Intelligence]}";
        if (careers.Count == 0) summary += "\n조건을 충족하는 빈 직업이 없습니다. 스탯을 올리고 다음 바퀴에 다시 선택하세요.";
        labels.Add(life.Career == Career.None || life.Career == Career.Student ? "이번에는 선택하지 않기" : "현재 직업 유지");
        OfferDecision(actor, "취업", summary, labels.ToArray(), index =>
        {
            if (index >= careers.Count) { onCompleted?.Invoke(); return; }
            var selected = FindJob(careers[index]);
            if (selected == null || GetStats(actor).Stats[selected.Stat] < selected.Required)
            { OfferJob(actor, changing, onCompleted); return; }
            foreach (var pair in lives)
                if (pair.Key != actor && pair.Value.Career == selected.Career &&
                    !pair.Value.Finished && !pair.Value.Bankrupt)
                { OfferJob(actor, changing, onCompleted); return; }
            life.Career = selected.Career;
            life.Promotions = 0;
            AccountOf(actor).workState = KHGMoneyAccount.WorkState.Employed;
            AccountOf(actor).salary = Salary(actor);
            ShowInformation(actor, "취업", $"{selected.Name}을 선택했습니다.\n다음 바퀴부터 월급 {selected.Pay}만 원을 받습니다.");
            if (onCompleted != null) StartCoroutine(ResumeLandingAfterNotice(actor, onCompleted));
        }, labels.Count - 1);
    }

    static string CareerName(Career career)
    {
        var job = FindJob(career);
        if (job != null) return job.Name;
        return career == Career.Student ? "대학생" : career == Career.Retired ? "은퇴자" : "무직";
    }



    bool HandleLifeCard(ulong actor, BoardEventSO card)
    {
        var life = LifeOf(actor);
        string name = card.EventName.Replace(" ", "");
        switch (name)
        {
            case "승진":
                if (life.Career == Career.None || life.Career == Career.Student) OfferJob(actor, false);
                else if (life.Career == Career.Retired) { int pension = ReceiveItemIncome(actor, 15); ShowInformation(actor, "연금", $"{pension}만 원을 받았습니다."); }
                else if (life.Promotions == 3 || life.Career == Career.PartTime)
                { int bonus = ReceiveItemIncome(actor, 30); ShowInformation(actor, "성과급", $"{bonus}만 원을 받았습니다."); }
                else { life.Promotions++; ShowInformation(actor, "승진", $"승진 {life.Promotions}회 · 다음 급여 {Salary(actor)}만 원"); }
                return true;
            case "해고":
                if (life.Career != Career.None && life.Career != Career.Student && life.Career != Career.Retired)
                { life.Career = Career.None; life.Promotions = 0; life.Rehire = true; }
                ShowInformation(actor, "해고", "직업 상태를 확인했습니다. 재직자는 다음 개인 턴에 재취업합니다.");
                return true;
            case "이직":
                if (life.Career == Career.Retired) { int pension = ReceiveItemIncome(actor, 15); ShowInformation(actor, "연금", $"{pension}만 원을 받았습니다."); }
                else OfferJob(actor, true);
                return true;
            case "은퇴":
                if (life.Career == Career.Retired) ReceiveItemIncome(actor, 15);
                else if (life.Career != Career.None && life.Career != Career.Student)
                {
                    if (life.Progress >= 80) { ReceiveItemIncome(actor, 110); life.Career = Career.Retired; life.Promotions = 0; }
                    else ReceiveItemIncome(actor, 15);
                }
                ShowInformation(actor, "은퇴", $"현재 상태 {CareerName(life.Career)} · 현금 {status.GetMoney(actor)}만 원");
                return true;
            case "결혼":
                if (life.Married) ShowInformation(actor, "가족 행사", ChangeStat(actor, StatType.Health, 2));
                else
                {
                    life.Married = true;
                    int gift = ReceiveItemIncome(actor, 1);
                    ShowInformation(actor, "결혼", $"가족이 생겼습니다. 현금 {gift}만 원을 받았습니다.");
                }
                return true;
            case "조기졸업":
                if (life.Career == Career.Student) { life.Graduated = true; OfferJob(actor, false); }
                else ShowInformation(actor, "조기졸업", ChangeStat(actor, StatType.Intelligence, 2));
                return true;
            case "경제불황":
            case "경제호황":
                foreach (var player in turns.Players) LifeOf(player.ClientId).Economy = name == "경제호황" ? 6 : -6;
                ShowInformation(actor, card.EventName, "다음 정기 급여 1회에 " + (name == "경제호황" ? "+6" : "-6") + "만 원을 적용합니다.");
                return true;
            case "재능발견":
                var definition = FindJob(life.Career);
                if (definition != null) ShowInformation(actor, card.EventName, ChangeStat(actor, definition.Stat, 3));
                else ChooseStat(actor, "재능 발견", false, 3);
                return true;
            case "인생상담": ChooseStat(actor, card.EventName, true, 3); return true;
            case "인생의전성기":
                life.PrimeTurns = 4;
                ShowInformation(actor, card.EventName, "다음 개인 턴 3회 동안 수입·성장 카드의 보상이 2배가 됩니다.");
                return true;
            case "소송": OpenCourt(actor); return true;
            case "동창회": case "동호회": OpenClub(actor); return true;
        }
        return false;
    }

    void ChooseStat(ulong actor, string title, bool lowestOnly, int amount)
    {
        var stats = GetStats(actor).Stats;
        int min = Math.Min(stats[StatType.Health], Math.Min(stats[StatType.Strength], stats[StatType.Intelligence]));
        var types = new List<StatType>();
        var labels = new List<string>();
        foreach (var type in StatTypes)
        {
            if (lowestOnly && stats[type] != min) continue;
            types.Add(type);
            labels.Add($"{StatName(type)} +{amount} · 현재 {stats[type]}");
        }
        OfferDecision(actor, title, "능력치를 선택하세요.", labels.ToArray(),
            index => ShowInformation(actor, title, ChangeStat(actor, types[index], amount)), 0);
    }

    void OpenAdult(ulong actor)
    {
        var life = LifeOf(actor);
        if (life.AdultOffered || life.Career != Career.None || life.Graduated)
        { ShowInformation(actor, "성인", "이미 진로 선택을 마쳤습니다."); return; }
        var options = status.GetMoney(actor) >= 20
            ? new[] { "사회 진출 · 직업 선택", "대학 진학 · 20만 원 · 지력 +2, 선택 스탯 +1" }
            : new[] { "사회 진출 · 직업 선택" };
        OfferDecision(actor, "성인", "대학에 갈까요, 바로 일을 시작할까요?", options, index =>
        {
            if (index == 0) { life.AdultOffered = true; OfferJob(actor, false); return; }
            if (status.GetMoney(actor) < 20) { OpenAdult(actor); return; }
            status.AddMoney(actor, -20);
            life.AdultOffered = true;
            life.Career = Career.Student;
            ChangeStat(actor, StatType.Intelligence, 2);
            ChooseStat(actor, "대학 입학", false, 1);
        }, 0);
    }

    void ShowRanking(ulong actor)
    {
        int maximum = int.MinValue;
        var names = new List<string>();
        foreach (var player in turns.Players)
        {
            int cash = status.GetMoney(player.ClientId);
            if (cash > maximum) { maximum = cash; names.Clear(); }
            if (cash == maximum) names.Add(player.Name.ToString());
        }
        ShowInformation(actor, "중간 점검", "현금 1위 " + string.Join(", ", names) + $" · {maximum}만 원");
    }
}

