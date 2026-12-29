using static KHGCareerCatalog;
using System;
using System.Collections.Generic;
using HaemulBibim.Board;
using UnityEngine;

public sealed partial class KHGLandingPreview
{
    sealed class Life : KHGLifeState
    {
        public Career Career;
        public int PendingLaps;
    }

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
        return job == null ? 0 : life.Salary(job.Pay);
    }

    string ChangeStat(ulong actor, StatType type, int amount)
    {
        var stats = GetStats(actor);
        int before = stats.Stats[type];
        if (amount >= 0) stats.IncreaseStat(type, amount);
        else stats.DecreaseStat(type, -amount);
        status.SetStat(actor, type, stats.Stats[type]);
        return $"{StatName(type)} {stats.Stats[type] - before:+0;-0;0} ({before} → {stats.Stats[type]})";
    }

    static string StatName(StatType type) => type == StatType.Health ? "건강" :
        type == StatType.Strength ? "근력" : "지력";


    void OfferJob(ulong actor, bool changing, Action onCompleted = null)
    {
        var life = LifeOf(actor);
        if (life.CompletedLaps == 0 && !life.Graduated)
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
                    NetworkManager.ConnectedClients.ContainsKey(pair.Key)) taken = true;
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
                    NetworkManager.ConnectedClients.ContainsKey(pair.Key))
                { OfferJob(actor, changing, onCompleted); return; }
            life.Career = selected.Career;
            life.Promotions = life.BonusPercent = 0;
            AccountOf(actor).workState = KHGMoneyAccount.WorkState.Employed;
            AccountOf(actor).salary = Salary(actor);
            ShowInformation(actor, "취업", $"{selected.Name}을 선택했습니다.\n다음 바퀴부터 월급 {selected.Pay}만 원을 받습니다.");
            if (onCompleted != null) StartCoroutine(AfterNotice(actor, onCompleted));
        }, labels.Count - 1);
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
        if (types.Count == 1) { ShowInformation(actor, title, ChangeStat(actor, types[0], amount)); return; }
        OfferDecision(actor, title, "능력치를 선택하세요.", labels.ToArray(),
            index => ShowInformation(actor, title, ChangeStat(actor, types[index], amount)), 0);
    }


    Texture2D DecisionArtwork(string title)
    {
        var art = LoadFacilityArtwork(title);
        if (art) return art;
        foreach (var card in randomEvents)
            if (card && card.EventName == title && card.EventImage) return card.EventImage.texture;
        return null;
    }

    void StartPersonalTurn(ulong actor)
    {
        var life = LifeOf(actor);
        life.BeginTurn();
        if (life.Rehire)
        {
            life.Rehire = false;
            OfferJob(actor, false);
        }
    }

    void TrackPath(ulong actor, int[] path, int total, int left, int moveId)
    {
        if (!IsServer || path == null) return;
        var life = LifeOf(actor);
        int start = turns.Maps[turns.MapIndex.Value].Graph.StartIndex;
        life.Progress += path.Length;
        foreach (int tile in path)
            if (tile == start) life.PendingLaps++;
    }

    // Dedicated servers do not receive the ClientsAndHost move animation RPC.
    // Between two branch stops every subsequent exit is deterministic.
    int segmentOrigin = -1, segmentBudget;
    void TrackServerSegment(BoardTurnPhase previous, BoardTurnPhase phase)
    {
        ulong actor = turns.ActiveClientId.Value;
        int tile = -1;
        foreach (var player in turns.Players)
            if (player.ClientId == actor) { tile = player.Tile; break; }
        if (tile < 0) return;
        if (previous == BoardTurnPhase.Moving && segmentOrigin >= 0 &&
            (phase == BoardTurnPhase.ChooseBranch || phase == BoardTurnPhase.TurnEnd || phase == BoardTurnPhase.MiniGame))
        {
            int count = segmentBudget - turns.Remaining.Value;
            var graph = turns.Maps[turns.MapIndex.Value].Graph;
            if (count > 0 && segmentOrigin < graph.Count)
            {
                var path = new int[count];
                foreach (var first in graph[segmentOrigin].Next)
                {
                    var node = first;
                    int i = 0;
                    while (node && i < count)
                    {
                        path[i++] = graph.IndexOf(node);
                        if (node.Next.Count != 1) break;
                        node = node.Next[0];
                    }
                    if (i != count || path[count - 1] != tile) continue;
                    TrackPath(actor, path, 0, 0, 0);
                    break;
                }
            }
            segmentOrigin = -1;
        }
        if (phase == BoardTurnPhase.TurnStart) segmentOrigin = -1;
        if (phase == BoardTurnPhase.Rolling || phase == BoardTurnPhase.ChooseBranch)
        {
            segmentOrigin = tile;
            segmentBudget = turns.Remaining.Value;
        }
    }

    void FinishLaps(ulong actor, Action resume)
    {
        var life = LifeOf(actor);
        int count = life.PendingLaps;
        life.PendingLaps = 0;
        life.CompletedLaps += count;
        if (life.Career == Career.Student || life.Career == Career.None)
        {
            if (life.Career == Career.Student) Graduate(life);
            OfferJob(actor, false, resume);
            return;
        }
        int total = 0;
        for (int i = 0; i < count; i++) total += life.RegularPay(Salary(actor));
        total = ApplyPayCut(actor, total);
        status.AddMoney(actor, total);
        ShowInformation(actor, "정기 급여", $"완주 {life.CompletedLaps}바퀴 · 현금 +{total}만 원");
        StartCoroutine(AfterNotice(actor, resume));
    }

    System.Collections.IEnumerator AfterNotice(ulong actor, Action resume)
    {
        double until = NetworkManager.ServerTime.Time + displaySeconds;
        turns.Deadline.Value = Math.Max(turns.Deadline.Value, until + 0.5);
        while (IsSpawned && NetworkManager.ServerTime.Time < until) yield return null;
        if (IsSpawned && IsServer && turns.ActiveClientId.Value == actor &&
            turns.Phase.Value == BoardTurnPhase.TurnEnd) resume();
    }

    static void Graduate(Life life)
    {
        life.Graduated = true;
        life.Career = Career.None;
    }

    void OpenSchool(ulong actor, int map, int tile)
    {
        var life = LifeOf(actor);
        if (schoolVisits.Contains((actor, map, tile)))
        { ShowInformation(actor, "학교", "이 학교의 수업은 이미 들었습니다."); return; }
        bool canStudy = !life.Graduated && life.Career == Career.None && status.GetMoney(actor) >= 20;
        var labels = new List<string> { "교과 과정 · 무작위 스탯 +2" };
        if (canStudy) labels.Add("대학 진학 · 20만 원 · 지력 +2, 선택 스탯 +1");
        labels.Add("계속하기");
        OfferDecision(actor, "학교", "수업을 선택하세요.", labels.ToArray(), i =>
        {
            if (i == labels.Count - 1) return;
            if (i == 0)
            {
                schoolVisits.Add((actor, map, tile));
                ShowInformation(actor, "학교", ChangeStat(actor, StatTypes[UnityEngine.Random.Range(0, 3)], 2));
            }
            else if (canStudy && status.GetMoney(actor) >= 20)
            {
                schoolVisits.Add((actor, map, tile));
                status.AddMoney(actor, -20);
                life.Career = Career.Student;
                ChangeStat(actor, StatType.Intelligence, 2);
                ChooseStat(actor, "대학 진학", false, 1);
            }
        }, labels.Count - 1);
    }
}
