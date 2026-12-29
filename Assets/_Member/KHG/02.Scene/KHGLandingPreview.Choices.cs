using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using HaemulBibim.Board;

public sealed partial class KHGLandingPreview
{
    [Serializable]
    sealed class DecisionLabels
    {
        public string[] Values = Array.Empty<string>();
    }

    sealed class Decision
    {
        public ulong TurnActor;
        public int Id, Default;
        public double Until;
        public string Title;
        public Action<int> Complete;
        public int Count;
        public bool Fee;
    }

    readonly Dictionary<ulong, Decision> decisions = new();
    int nextDecision;
    int decisionId;
    bool decisionPending, decisionFee;
    double decisionUntil;
    string decisionTitle, decisionText, feeText = "0";
    string[] decisionOptions = Array.Empty<string>();
    Vector2 decisionScroll;

    void OfferDecision(ulong actor, string title, string text, string[] options, Action<int> complete, int fallback, bool fee = false)
    {
        if (!IsServer || options.Length == 0) return;
        if (!NetworkManager.ConnectedClients.ContainsKey(actor))
        {
            complete?.Invoke(fallback);
            return;
        }
        double until = NetworkManager.ServerTime.Time + 30;
        decisions[actor] = new Decision
        {
            TurnActor = turns.ActiveClientId.Value, Id = ++nextDecision,
            Until = until, Complete = complete, Default = fallback,
            Count = options.Length, Fee = fee, Title = title
        };
        turns.Deadline.Value = Math.Max(turns.Deadline.Value, until + 0.5);
        DecisionRpc(nextDecision, title, text, JsonUtility.ToJson(new DecisionLabels { Values = options }), fee, until, RpcTarget.Single(actor, RpcTargetUse.Temp));
    }

    void ShowInformation(ulong actor, string title, string text)
    {
        if (!NetworkManager.ConnectedClients.ContainsKey(actor)) return;
        double until = NetworkManager.ServerTime.Time + displaySeconds;
        foreach (var request in decisions.Values) until = Math.Max(until, request.Until + 0.5);
        turns.Deadline.Value = Math.Max(NetworkManager.ServerTime.Time + 0.1, until);
        DecisionRpc(++nextDecision, title, text, JsonUtility.ToJson(new DecisionLabels()), false, until, RpcTarget.Single(actor, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    void DecisionRpc(int id, string title, string text, string optionsJson, bool fee, double until, RpcParams rpc = default)
    {
        popupOpenedAt = Time.unscaledTime;
        decisionId = id;
        decisionTitle = title;
        decisionText = text;
        decisionOptions = JsonUtility.FromJson<DecisionLabels>(optionsJson)?.Values ?? Array.Empty<string>();
        decisionPending = false;
        decisionFee = fee;
        decisionUntil = until;
        feeText = "0";
        decisionScroll = Vector2.zero;
        facilityText = null;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void DecisionReplyRpc(int id, int value, RpcParams rpc = default)
    {
        ulong actor = rpc.Receive.SenderClientId;
        if (!decisions.TryGetValue(actor, out var request) || request.Id != id ||
            request.TurnActor != turns.ActiveClientId.Value || NetworkManager.ServerTime.Time > request.Until) return;
        if (request.Fee)
        {
            if (value < 0 || value > Math.Max(0, status.GetMoney(actor))) return;
        }
        else if ((uint)value >= (uint)request.Count) return;
        CompleteDecision(actor, request, value);
    }

    void CompleteDecision(ulong actor, Decision request, int value)
    {
        decisions.Remove(actor);
        if (NetworkManager.ConnectedClients.ContainsKey(actor))
            CloseDecisionRpc(request.Id, RpcTarget.Single(actor, RpcTargetUse.Temp));
        turns.Deadline.Value = NetworkManager.ServerTime.Time + displaySeconds;
        request.Complete?.Invoke(value);
        foreach (var remaining in decisions.Values)
            turns.Deadline.Value = Math.Max(turns.Deadline.Value, remaining.Until + 0.5);
    }

    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    void CloseDecisionRpc(int id, RpcParams rpc = default)
    {
        if (decisionId == id) decisionTitle = null;
    }

    bool HasPendingDecisions() => decisions.Count > 0;

    void TickDecisions()
    {
        if (!IsServer || decisions.Count == 0) return;
        var expired = new List<ulong>();
        foreach (var pair in decisions)
            if (NetworkManager.ServerTime.Time >= pair.Value.Until ||
                !NetworkManager.ConnectedClients.ContainsKey(pair.Key)) expired.Add(pair.Key);
        foreach (ulong actor in expired)
            if (decisions.TryGetValue(actor, out var request)) CompleteDecision(actor, request, request.Default);
    }

    bool DrawDecision()
    {
        if (string.IsNullOrEmpty(decisionTitle) || !IsSpawned ||
            NetworkManager.ServerTime.Time >= decisionUntil) return false;

        var artwork = DecisionArtwork(decisionTitle);
        int rows = Math.Min(6, Math.Max(decisionFee ? 2 : 1, decisionOptions.Length));
        float hero = artwork ? 300 : 24;
        float baseHeight = hero + 132 + rows * 52;
        float scale = Mathf.Min(1.25f, Mathf.Min(Screen.width / 950f, Screen.height / (baseHeight + 50)));
        float width = 820 * scale;
        float pictureHeight = hero * scale;
        float height = baseHeight * scale;
        var panel = KHGPopupSkin.PopIn(
            new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height), popupOpenedAt, scale);
        var old = GUI.color;
        GUI.color = Color.white;
        KHGPopupSkin.Panel(panel, scale);
        if (artwork)
            KHGPopupSkin.Illustration(new Rect(panel.x + 22 * scale, panel.y + 18 * scale,
                width - 44 * scale, pictureHeight - 14 * scale), artwork, scale);
        if (!noticeFont)
            noticeFont = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 28);
        var style = new GUIStyle(GUI.skin.label)
        {
            font = noticeFont, fontSize = Math.Max(12, (int)(23 * scale)),
            alignment = TextAnchor.MiddleCenter, wordWrap = true
        };
        style.normal.textColor = new Color32(91, 61, 39, 255);
        float y = panel.y + pictureHeight + 8 * scale;
        string text = artwork ? decisionText : decisionTitle + "\n" + decisionText;
        GUI.Label(new Rect(panel.x + 34 * scale, y, width - 68 * scale, 98 * scale), text, style);
        y += 102 * scale;
        int reply = -1;
        if (decisionFee)
        {
            var field = new GUIStyle(GUI.skin.textField)
            {
                font = noticeFont, fontSize = style.fontSize, alignment = TextAnchor.MiddleCenter
            };
            feeText = GUI.TextField(new Rect(panel.x + 30 * scale, y, width - 60 * scale, 40 * scale),
                feeText, 9, field);
            y += 49 * scale;
            bool valid = int.TryParse(feeText, out int fee) && fee >= 0 &&
                fee <= Math.Max(0, status.GetMoney(NetworkManager.LocalClientId));
            if (FacilityButton(new Rect(panel.x + 30 * scale, y, width - 60 * scale, 46 * scale),
                decisionPending ? "제출 중…" : "변호사비 확정", style, true, valid && !decisionPending)) reply = fee;
        }
        else
        {
            float viewHeight = Math.Min(6, decisionOptions.Length) * 52 * scale + 5 * scale;
            var viewport = new Rect(panel.x + 30 * scale, y, width - 60 * scale, viewHeight);
            var content = new Rect(0, 0, viewport.width - 22 * scale, decisionOptions.Length * 52 * scale + 5 * scale);
            decisionScroll = GUI.BeginScrollView(viewport, decisionScroll, content);
            for (int i = 0; i < decisionOptions.Length; i++)
                if (FacilityButton(new Rect(0, i * 52 * scale, content.width, 46 * scale),
                    decisionOptions[i], style, i == 0, !decisionPending)) reply = i;
            GUI.EndScrollView();
        }
        GUI.color = old;
        if (reply >= 0)
        {
            decisionPending = true;
            DecisionReplyRpc(decisionId, reply);
        }
        return true;
    }


    internal static void CalculateCourtSettlement(int firstFee, int secondFee, out int firstDelta, out int secondDelta)
    {
        if (firstFee < 0 || secondFee < 0) throw new ArgumentOutOfRangeException(nameof(firstFee));
        firstDelta = 0;
        secondDelta = 0;
        if (firstFee > secondFee) { firstDelta = secondFee / 5; secondDelta = -secondFee; }
        else if (secondFee > firstFee) { secondDelta = firstFee / 5; firstDelta = -firstFee; }
    }

    void OpenCourt(ulong actor)
    {
        var targets = new List<ulong>();
        var labels = new List<string>();
        foreach (var player in turns.Players)
        {
            if (player.ClientId == actor || LifeOf(player.ClientId).Bankrupt || LifeOf(player.ClientId).Finished) continue;
            targets.Add(player.ClientId);
            labels.Add(player.Name.ToString());
        }
        if (targets.Count == 0) { ShowInformation(actor, "법원", "지목할 상대가 없습니다."); return; }
        labels.Add("소송하지 않고 나가기");
        OfferDecision(actor, "법원", "소송할 상대 한 명을 선택하세요.", labels.ToArray(), index =>
        {
            if (index < targets.Count) StartCourt(actor, targets[index]);
        }, labels.Count - 1);
    }

    void StartCourt(ulong actor, ulong opponent)
    {
        int firstFee = -1, secondFee = -1;
        bool settled = false;
        void Finish()
        {
            if (settled || firstFee < 0 || secondFee < 0) return;
            settled = true;
            firstFee = Math.Min(firstFee, Math.Max(0, status.GetMoney(actor)));
            secondFee = Math.Min(secondFee, Math.Max(0, status.GetMoney(opponent)));
            CalculateCourtSettlement(firstFee, secondFee, out int firstDelta, out int secondDelta);
            if (firstDelta > 0) firstDelta = ReceiveItemIncome(actor, firstDelta);
            else if (firstDelta < 0) status.AddMoney(actor, firstDelta);
            if (secondDelta > 0) secondDelta = ReceiveItemIncome(opponent, secondDelta);
            else if (secondDelta < 0) status.AddMoney(opponent, secondDelta);
            string result = firstFee == secondFee ? "동액으로 양쪽 변호사비를 돌려받았습니다."
                : $"변호사비 {firstFee}만 원 대 {secondFee}만 원. 높은 금액을 낸 사람이 승소했습니다.";
            ShowInformation(actor, "법원", result + $"\n내 현금 변동 {firstDelta:+0;-0;0}만 원");
            ShowInformation(opponent, "법원", result + $"\n내 현금 변동 {secondDelta:+0;-0;0}만 원");
        }
        string instruction = "변호사비를 만 원 단위로 입력하세요. 높은 쪽이 승소합니다.\n승자는 원금 반환 + 상대 비용의 20%, 패자는 자기 비용을 잃습니다.";
        OfferDecision(actor, "법원", instruction, new[] { "확정" }, fee => { firstFee = fee; Finish(); }, 0, true);
        OfferDecision(opponent, "법원", instruction, new[] { "확정" }, fee => { secondFee = fee; Finish(); }, 0, true);
    }
}

