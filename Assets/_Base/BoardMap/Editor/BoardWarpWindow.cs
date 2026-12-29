#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HaemulBibim.Board
{
    public sealed class BoardWarpWindow : EditorWindow
    {
        const string Menu = "Tools/HaemulBibim/칸 이동";
        BoardTurnManager board;
        BoardGraph graph;
        readonly List<int> stars = new List<int>();
        Vector2 scroll;
        string query = "";
        bool triggerLanding = true;

        [MenuItem(Menu)]
        static void Open()
        {
            var window = GetWindow<BoardWarpWindow>("칸 이동");
            window.minSize = new Vector2(335, 310);
            window.Show();
        }

        void OnInspectorUpdate()
        {
            if (EditorApplication.isPlaying && !board)
                board = FindAnyObjectByType<BoardTurnManager>();
            Repaint();
        }

        void OnGUI()
        {
            if (!EditorApplication.isPlaying || !board || !board.IsSpawned || !board.IsHost)
            {
                EditorGUILayout.HelpBox("Test_BoardMap을 Play하고 호스트로 게임을 시작하세요.", MessageType.Info);
                return;
            }
            int mapIndex = board.MapIndex.Value;
            if ((uint)mapIndex >= (uint)board.Maps.Count) return;
            var map = board.Maps[mapIndex];
            if (graph != map.Graph)
            {
                graph = map.Graph;
                scroll = Vector2.zero;
                stars.Clear();
                for (int i = 0; i < graph.Count; i++)
                    if (graph[i] && graph[i].name.EndsWith("_Roulette", StringComparison.Ordinal)) stars.Add(i);
            }

            EditorGUILayout.LabelField(map.Title, board.Phase.Value.ToString(), EditorStyles.boldLabel);
            int current = -1;
            foreach (var player in board.Players)
            {
                if (player.ClientId != board.ActiveClientId.Value) continue;
                current = player.Tile;
                if ((uint)current < (uint)graph.Count)
                    EditorGUILayout.LabelField($"현재 차례  {player.Name}   ·   {graph[current].name}");
                break;
            }
            if (!board.CanWarpInEditor)
                EditorGUILayout.HelpBox("턴 시작 또는 주사위 대기 중에 이동할 수 있어요.", MessageType.Info);
            triggerLanding = EditorGUILayout.ToggleLeft("도착 이벤트 실행 (끄면 위치만 이동)", triggerLanding);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("별 칸 바로가기", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(!board.CanWarpInEditor))
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (int index in stars)
                    if (GUILayout.Button(graph[index].name, GUILayout.Height(27))) Go(index);
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("전체 칸 · 번호 또는 이름 검색");
            EditorGUI.BeginChangeCheck();
            query = EditorGUILayout.TextField(query, EditorStyles.toolbarSearchField);
            if (EditorGUI.EndChangeCheck()) scroll = Vector2.zero;
            string key = query.Trim();
            if (int.TryParse(key, out int number)) key = $"Tile_{number:D3}";
            else if (key == "별") key = "_Roulette";
            else if (key == "물음표") key = "_Event";
            else if (key == "특수") key = "_Special";
            using (var list = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = list.scrollPosition;
                int matches = 0;
                for (int i = 0; i < graph.Count; i++)
                {
                    var node = graph[i];
                    if (!node || node.name.IndexOf(key, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    matches++;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label(node.name, i == current ? EditorStyles.boldLabel : EditorStyles.label);
                        using (new EditorGUI.DisabledScope(!board.CanWarpInEditor))
                            if (GUILayout.Button(i == current ? "다시 이동" : "이동", GUILayout.Width(76))) Go(i);
                    }
                }
                if (matches == 0) EditorGUILayout.LabelField("일치하는 칸이 없습니다.");
            }
        }

        void Go(int index)
        {
            if (!board.TryWarpInEditor(graph[index], triggerLanding))
                ShowNotification(new GUIContent("현재 차례와 맵을 확인하세요."));
            GUIUtility.ExitGUI();
        }
    }
}
#endif
