using UnityEngine;
using HaemulBibim.Board;

public sealed partial class KHGLandingPreview
{
    int subwayTarget = -1;
    bool subwayPickerActive;
    bool subwayTravelRequested;
    BoardFollowCamera subwayCamera;
    Camera subwayView;
    Vector3 savedSubwayCenter;
    float savedSubwayDistance;

    void StartSubwayPicker()
    {
        subwayTarget = -1;
        subwayTravelRequested = false;
        subwayView = Camera.main;
        subwayCamera = subwayView ? subwayView.GetComponent<BoardFollowCamera>() : null;
        if (!subwayCamera) subwayCamera = FindAnyObjectByType<BoardFollowCamera>();
        if (subwayCamera) subwayView = subwayCamera.GetComponent<Camera>();
        if (!subwayView || !subwayCamera) return;
        int mapIndex = turns.MapIndex.Value;
        if ((uint)mapIndex >= (uint)turns.Maps.Count) return;
        var graph = turns.Maps[mapIndex].Graph;
        if (!graph || graph.Count == 0) return;
        savedSubwayCenter = subwayCamera.Center;
        savedSubwayDistance = subwayCamera.Distance;
        Bounds bounds = new Bounds(graph[0].StandPoint.position, Vector3.zero);
        for (int i = 1; i < graph.Count; i++)
            if (graph[i]) bounds.Encapsulate(graph[i].StandPoint.position);
        float halfFov = subwayView.fieldOfView * 0.5f * Mathf.Deg2Rad;
        float vertical = Mathf.Max(bounds.extents.z + bounds.extents.y, 5f);
        float horizontal = Mathf.Max(bounds.extents.x, 5f) / Mathf.Max(0.1f, subwayView.aspect);
        float distance = Mathf.Max(vertical, horizontal) / Mathf.Tan(halfFov) * 1.5f + 12;
        subwayCamera.Drive(bounds.center, distance, 85f);
        subwayPickerActive = true;
    }

    void StopSubwayPicker()
    {
        if (subwayPickerActive && subwayCamera)
        {
            Vector3 center = savedSubwayCenter;
            if (subwayTravelRequested && facilityResult && subwayTarget >= 0 && turns && turns.IsSpawned)
            {
                var graph = turns.Maps[turns.MapIndex.Value].Graph;
                if (subwayTarget < graph.Count && graph[subwayTarget]) center = graph[subwayTarget].StandPoint.position;
            }
            subwayCamera.LookAtPoint(center, savedSubwayDistance);
        }
        subwayPickerActive = false;
        subwayTarget = -1;
        subwayTravelRequested = false;
    }

    void TickSubwayPicker()
    {
        if (subwayPickerActive && (!IsSpawned || facilityResult || !IsSubway ||
            string.IsNullOrEmpty(facilityText) || NetworkManager.ServerTime.Time >= facilityUntil))
            StopSubwayPicker();
    }

    static string SubwayDestinationName(BoardPathNode node, int index)
    {
        int special = node.name.IndexOf("_Special_", System.StringComparison.Ordinal);
        if (special >= 0) return $"{index + 1}번 · {node.name.Substring(special + 9).Replace('_', ' ')}";
        if (node.TryGetComponent<BoardTile>(out var tile) && tile.TileData)
            return $"{index + 1}번 · " + (tile.TileData.TileType == BoardTileType.Event ? "이벤트 발판" : "일반 발판");
        return $"{index + 1}번 발판";
    }

    void DrawSubwayPicker()
    {
        float scale = Mathf.Min(Screen.width / 900f, Screen.height / 650f);
        float pad = 15 * scale;
        float header = 80 * scale, footer = 122 * scale;
        Color old = GUI.color;
        GUI.color = new Color32(255, 246, 222, 255);
        GUI.DrawTexture(new Rect(pad, pad, Screen.width - pad * 2, header), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(pad, Screen.height - footer - pad, Screen.width - pad * 2, footer), Texture2D.whiteTexture);
        GUI.color = Color.white;
        if (!noticeFont) noticeFont = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 30);
        var label = new GUIStyle(GUI.skin.label)
        {
            font = noticeFont, fontSize = Mathf.Max(13, (int)(23 * scale)),
            wordWrap = true, alignment = TextAnchor.MiddleCenter
        };
        label.normal.textColor = new Color32(73, 47, 31, 255);
        float artWidth = 120 * scale;
        if (facilityArtwork)
            GUI.DrawTexture(new Rect(pad, pad, artWidth, header), facilityArtwork, ScaleMode.ScaleToFit);
        GUI.Label(new Rect(pad + artWidth, pad, Screen.width - 2 * pad - artWidth, header),
            "전철 · 원하는 발판을 클릭하세요\n선택한 발판에 표시가 생기면 이동 확인을 누르세요.", label);

        var graph = turns.Maps[turns.MapIndex.Value].Graph;
        int current = -1;
        foreach (var player in turns.Players)
            if (player.ClientId == NetworkManager.LocalClientId) current = player.Tile;

        Vector2 mouse = Event.current.mousePosition;
        int hovered = -1;
        float closest = float.MaxValue;
        float radius = Mathf.Max(8, 12 * scale);
        for (int i = 0; subwayView && i < graph.Count; i++)
        {
            if (!graph[i]) continue;
            Vector3 point = subwayView.WorldToScreenPoint(graph[i].StandPoint.position + Vector3.up * .15f);
            if (point.z <= 0) continue;
            Vector2 screen = new Vector2(point.x, Screen.height - point.y);
            if (screen.y <= pad + header || screen.y >= Screen.height - pad - footer) continue;
            float squared = (screen - mouse).sqrMagnitude;
            if (i != current && squared <= radius * radius && squared < closest)
            {
                hovered = i;
                closest = squared;
            }
            Color dot = i == subwayTarget ? new Color32(45, 180, 95, 255) :
                i == current ? new Color32(100, 100, 100, 255) : new Color32(255, 201, 72, 230);
            GUI.color = dot;
            float size = i == subwayTarget ? radius * 1.8f : radius;
            GUI.DrawTexture(new Rect(screen.x - size / 2, screen.y - size / 2, size, size), Texture2D.whiteTexture);
        }
        GUI.color = Color.white;
        if (hovered >= 0 && !facilityRequestPending && Event.current.type == EventType.MouseDown && Event.current.button == 0)
        {
            subwayTarget = hovered;
            Event.current.Use();
        }
        float y = Screen.height - footer - pad;
        string destination = subwayTarget >= 0 ? SubwayDestinationName(graph[subwayTarget], subwayTarget) : "아직 목적지를 선택하지 않았습니다.";
        GUI.Label(new Rect(pad, y, Screen.width - 2 * pad, 52 * scale),
            destination + $"\n교통비 {SubwayFare}만 원 · 결제 후 {offeredCash - SubwayFare}만 원", label);
        float buttonWidth = (Screen.width - 3 * pad) / 2;
        bool confirm = FacilityButton(new Rect(pad, y + 66 * scale, buttonWidth, 43 * scale),
            facilityRequestPending ? "처리 중…" : "선택한 발판으로 이동", label, true,
            subwayTarget >= 0 && choiceEnabled && !facilityRequestPending);
        bool cancel = FacilityButton(new Rect(pad * 2 + buttonWidth, y + 66 * scale, buttonWidth, 43 * scale),
            "이용하지 않기", label, false, !facilityRequestPending);
        GUI.color = old;
        if (!confirm && !cancel) return;
        facilityRequestPending = true;
        subwayTravelRequested = confirm;
        ChooseFacilityRpc(offerId, confirm, confirm ? subwayTarget : -1);
    }
}

