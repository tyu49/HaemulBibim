using System;
using UnityEngine;
using HaemulBibim.Board;

public sealed partial class KHGLandingPreview
{
    int bagVersion, selected = -1;
    bool bagOpen, targeting;
    string[] localItems = Array.Empty<string>();
    string hint = "";
    readonly Texture2D[] giftArt = new Texture2D[GiftNames.Length];
    static string GiftDescription(string item) => item switch
    {
        "소매치기 장갑" => "상대 현금의 20%를 가져옵니다.",
        "감봉 통지서" => "상대의 다음 수입을 25% 줄입니다.",
        "한 번 더" => "주사위를 다시 굴립니다.",
        "보험증" => "지출 카드나 소매치기를 한 번 막습니다.",
        "황금 돼지" => "다음 수입 카드의 보상을 2배로 받습니다.",
        "단백질 보충제" => "근력 +3",
        "영양제" => "건강 +3",
        "전공 서적" => "지력 +3",
        "바나나 껍질" => "상대의 다음 이동 거리를 절반으로 줄입니다.",
        "방패" => "상대의 아이템 공격을 한 번 막습니다.",
        "도전장" => "상대에게 1대1 미니게임을 신청합니다.",
        _ => ""
    };

    bool DrawBag()
    {
        if (!IsSpawned || !IsClient || !turns || !turns.IsSpawned ||
            turns.Phase.Value == BoardTurnPhase.Waiting || turns.Phase.Value == BoardTurnPhase.MapChange ||
            (overlay && overlay.activeSelf) ||
            (!string.IsNullOrEmpty(facilityText) && NetworkManager.ServerTime.Time < facilityUntil))
        { bagOpen = false; return false; }

        if (!noticeFont) noticeFont = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Arial" }, 28);
        var style = new GUIStyle(GUI.skin.label) { font = noticeFont, alignment = TextAnchor.MiddleCenter,
            wordWrap = true, fontSize = Mathf.Clamp(Screen.height / 44, 14, 25) };
        style.normal.textColor = new Color32(73,47,31,255);
        if (!bagOpen)
        {
            float w = style.fontSize * 10f;
            if (FacilityButton(new Rect(Screen.width - w - 14, Screen.height * .37f, w, style.fontSize * 2.5f),
                $"아이템 가방 {localItems.Length}/5", style, true, true))
            { bagOpen = true; selected = -1; targeting = false; hint = ""; }
            return false;
        }

        ulong actor = NetworkManager.LocalClientId;
        bool ready = BeforeRoll(actor);
        if (!ready) targeting = false;
        var matrix = GUI.matrix;
        float scale = Mathf.Min(Screen.width / 940f, Screen.height / 620f);
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 860 * scale) / 2, (Screen.height - 470 * scale) / 2, 0),
            Quaternion.identity, new Vector3(scale, scale, 1));
        var saved = GUI.color;
        void Fill(Rect rect, Color32 color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
        Fill(new Rect(0,7,860,470), new Color32(91,52,29,255));
        Fill(new Rect(0,0,860,470), new Color32(255,246,222,255));
        style.fontSize = 29;
        style.fontStyle = FontStyle.Bold;
        GUI.Label(new Rect(20,12,820,50), $"아이템 가방   {localItems.Length}/5", style);
        style.fontSize = 20;
        for (int i = 0; i < 5; i++)
        {
            float x = 30 + 162 * i;
            var slot = new Rect(x,80,152,172);
            Fill(slot, i == selected ? new Color32(170,86,40,255) : new Color32(243,219,179,255));
            if (i >= localItems.Length) continue;
            string name = localItems[i];
            int index = Array.IndexOf(GiftNames, name);
            if (index >= 0)
            {
                if (!giftArt[index]) giftArt[index] = Resources.Load<Texture2D>("KHGItems/" + name.Replace(" ", ""));
                if (giftArt[index]) GUI.DrawTexture(new Rect(x+5,86,142,120),giftArt[index],ScaleMode.ScaleToFit);
            }
            style.normal.textColor = selected == i ? Color.white : new Color32(73,47,31,255);
            GUI.Label(new Rect(x,209,152,40), name, style);
            if (GUI.Button(slot, GUIContent.none, GUIStyle.none)) { selected = i; targeting = false; hint = ""; }
        }
        style.normal.textColor = new Color32(73,47,31,255);
        string item = (uint)selected < (uint)localItems.Length ? localItems[selected] : null;
        string text = hint != "" ? hint : item != null ? GiftDescription(item) :
            localItems.Length == 0 ? "가방이 비어 있습니다." : "아이템을 선택하세요.";
        GUI.Label(new Rect(24,263,812,60), text, style);
        if (targeting && item != null)
        {
            int n = 0;
            foreach (var p in turns.Players)
            {
                if (p.ClientId == actor || !turns.IsPlaying(p)) continue;
                if (FacilityButton(new Rect(30 + n++ * 270,325,260,54), p.Name.ToString(),style,true,true))
                { UseGiftRpc(bagVersion,selected,p.ClientId); targeting = false; break; }
            }
            if (n == 0) GUI.Label(new Rect(30,325,800,54),"선택할 상대가 없습니다.",style);
            if (FacilityButton(new Rect(280,392,300,54),"돌아가기",style,false,true)) targeting = false;
        }
        else
        {
            GUI.Label(new Rect(30,320,800,45),ready ? "주사위를 굴리기 전에 사용하세요." : "내 차례에 주사위를 굴리기 전에 사용할 수 있습니다.",style);
            if (FacilityButton(new Rect(30,385,385,58),"닫기",style,false,true)) bagOpen = false;
            if (FacilityButton(new Rect(445,385,385,58), NeedsOpponent(item) ? "상대 선택" : "사용하기",style,true,ready && item != null))
            {
                if (NeedsOpponent(item)) targeting = true;
                else UseGiftRpc(bagVersion,selected,actor);
            }
        }
        GUI.color = saved;
        GUI.matrix = matrix;
        return true;
    }
}
