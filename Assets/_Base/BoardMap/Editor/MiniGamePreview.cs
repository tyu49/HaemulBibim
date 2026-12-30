using System.Collections.Generic;
using System.Reflection;
using HaemulBibim.Tyu.MiniGame.FiveSecondTimer;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HaemulBibim.Board.EditorTools
{
    /// <summary>
    /// 라운드 룰렛의 미니게임을 하나 골라 봇과 바로 해 보는 메뉴. 로비와 보드를 거치지 않는다.
    /// 열어 둔 씬은 그대로 두고, Play를 끝내면 원래 상태로 돌아온다.
    /// </summary>
    [InitializeOnLoad]
    public static class MiniGamePreview
    {
        private const string Menu = "Tools/HaemulBibim/미니게임 테스트/";
        private const string PlayingKey = "HaemulBibim.MiniGamePreview";
        private const string FiveTimerScene = "Assets/_Member/tyu/TImer/FiveTimer.unity";

        static MiniGamePreview()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem(Menu + "팔씨름 대회", priority = 31)]
        private static void ArmWrestle() => Play("Assets/_Base/ArmWrestle/ArmWrestle.unity");

        [MenuItem(Menu + "기억력 시험", priority = 32)]
        private static void ColorMemory() => Play("Assets/_Base/ColorMemory/ColorMemory.unity");

        [MenuItem(Menu + "폭탄 돌리기", priority = 33)]
        private static void BombTag() => Play("Assets/_Member/tyu/BombTag.unity");

        [MenuItem(Menu + "5초 감각", priority = 34)]
        private static void FiveTimer() => Play(FiveTimerScene);

        [MenuItem(Menu + "칼퇴근 대작전", priority = 35)]
        private static void OfficeEscape() => Play("Assets/_Base/OfficeEscape/OfficeEscape.unity");

        [MenuItem(Menu + "멧돼지 라이딩", priority = 36)]
        private static void BoarRace() => Play("Assets/_Base/BoarRace/BoarRace.unity");

        [MenuItem(Menu + "폐병원 탈출", priority = 37)]
        private static void Hospital() => Play("Assets/_Base/Hospital/Hospital.unity");

        [MenuItem(Menu + "지하철 보스전", priority = 38)]
        private static void SubwayBoss() => Play("Assets/_Base/SubwayBoss/SubwayBoss.unity");

        [MenuItem("Tools/HaemulBibim/결산 화면 테스트", priority = 39)]
        private static void FinalResult() => Play("Assets/_Member/tyu/Scene/FinalResultCyber.unity");

        [MenuItem(Menu + "팔씨름 대회", true), MenuItem(Menu + "기억력 시험", true), MenuItem(Menu + "폭탄 돌리기", true),
         MenuItem(Menu + "5초 감각", true), MenuItem(Menu + "칼퇴근 대작전", true), MenuItem(Menu + "멧돼지 라이딩", true), MenuItem(Menu + "폐병원 탈출", true), MenuItem(Menu + "지하철 보스전", true),
         MenuItem("Tools/HaemulBibim/결산 화면 테스트", true)]
        private static bool CanPlay() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

        private static void Play(string path)
        {
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            if (scene == null)
            {
                Debug.LogError($"미니게임 씬을 찾지 못했습니다: {path}");
                return;
            }
            EditorSceneManager.playModeStartScene = scene;
            SessionState.SetString(PlayingKey, path);
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            string path = SessionState.GetString(PlayingKey, "");
            if (path == "") return;
            if (change == PlayModeStateChange.EnteredPlayMode && path == FiveTimerScene) FiveTimerBots.Begin();
            if (change == PlayModeStateChange.ExitingPlayMode) FiveTimerBots.End();
            if (change != PlayModeStateChange.EnteredEditMode) return;
            // 다음에 그냥 Play를 누르면 평소처럼 열어 둔 씬이 시작되게 한다.
            SessionState.EraseString(PlayingKey);
            EditorSceneManager.playModeStartScene = null;
        }

        /// <summary>
        /// 5초 감각은 접속한 사람이 둘은 되어야 시작한다. 이 컴퓨터를 방장으로 열고 봇 셋을 서버 규칙에 직접 넣는다.
        /// 게임 코드에 테스트용 통로를 만들지 않으려고 비공개 멤버를 이름으로 찾는다.
        /// </summary>
        private static class FiveTimerBots
        {
            private const int Count = 3;
            private const ulong FirstId = 1000;
            private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;

            private static readonly float[] stopAt = new float[Count];
            private static double playStart;

            public static void Begin()
            {
                playStart = -1;
                var host = new GameObject("MiniGamePreviewHost");
                var transport = host.AddComponent<UnityTransport>();
                // 포트 0은 비어 있는 포트를 고른다. 다른 테스트가 켜져 있어도 부딪히지 않는다.
                transport.SetConnectionData("127.0.0.1", 0);
                var network = host.AddComponent<NetworkManager>();
                network.NetworkConfig = new NetworkConfig { NetworkTransport = transport, EnableSceneManagement = true };
                if (!network.StartHost())
                {
                    Debug.LogError("5초 감각 테스트용 방장을 시작하지 못했습니다.");
                    return;
                }
                EditorApplication.update += Tick;
            }

            public static void End() => EditorApplication.update -= Tick;

            private static void Tick()
            {
                FiveSecondTimerGameController game = FiveSecondTimerGameController.ActiveInstance;
                if (game == null || !game.IsSpawned) return;
                FieldInfo field = typeof(FiveSecondTimerGameController).GetField("rules", Hidden);
                MethodInfo sync = typeof(FiveSecondTimerGameController).GetMethod("SyncServerRulesToNetwork", Hidden);
                if (field?.GetValue(game) is not FiveSecondTimerMatchRules rules || sync == null)
                {
                    End();
                    Debug.LogError("5초 감각의 규칙 코드가 바뀌어 봇을 넣지 못했습니다. MiniGamePreview의 FiveTimerBots를 고쳐야 합니다.");
                    return;
                }

                double now = game.NetworkManager.ServerTime.Time;
                bool changed = false;
                if (rules.Phase == FiveSecondTimerPhase.Playing && playStart != rules.PhaseStartServerTime)
                {
                    playStart = rules.PhaseStartServerTime;
                    for (int i = 0; i < Count; i++) stopAt[i] = 5f + Random.Range(0.15f, 1.1f) * (Random.value < 0.5f ? -1f : 1f);
                }
                for (int i = 0; i < Count; i++)
                {
                    ulong id = FirstId + (ulong)i;
                    changed |= rules.TryAddParticipant(id, $"봇 {i + 1}");
                    if (rules.Phase == FiveSecondTimerPhase.WaitingReady) changed |= rules.TryMarkReady(id, now);
                    else if (rules.Phase == FiveSecondTimerPhase.Playing && now - playStart >= stopAt[i]) changed |= rules.TrySubmitStop(id, now);
                }
                if (changed) sync.Invoke(game, null);
            }
        }
    }
}
