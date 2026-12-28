#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using HaemulBibim.TurnFlow;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace HaemulBibim.TurnFlow.Editor
{
    /// <summary>
    /// Unity 6.7.1 LTS + NGO 3.3.1 + URP 17.7 + Input System 6.7 환경에 맞춰
    /// TurnFlowScene.unity 및 TurnNetworkManager.prefab을 네이티브 에셋으로 생성·등록하는 에디터 도구입니다.
    /// </summary>
    public sealed class TurnFlowSetupWindow : EditorWindow
    {
        private const string RootFolder = "Assets/BoardGameTurnFlow";
        private const string PrefabsFolder = "Assets/BoardGameTurnFlow/Prefabs";
        private const string ScenesFolder = "Assets/BoardGameTurnFlow/Scenes";
        private const string TurnManagerPrefabPath = "Assets/BoardGameTurnFlow/Prefabs/TurnNetworkManager.prefab";
        private const string TurnScenePath = "Assets/BoardGameTurnFlow/Scenes/TurnFlowScene.unity";
        private const string ExistingGameScenePath = "Assets/BoardGameRelayLobby/Scenes/GameScene.unity";

        [MenuItem("Tools/HaemulBibim/Turn Flow Setup Window", priority = 10)]
        public static void OpenWindow()
        {
            var window = GetWindow<TurnFlowSetupWindow>("Turn Flow Setup");
            window.minSize = new Vector2(460f, 340f);
            window.Show();
        }

        [MenuItem("Tools/HaemulBibim/Build Turn Flow Scene & Prefabs", priority = 11)]
        public static void QuickBuildMenuItem()
        {
            BuildAllAssetsAndScenes(showCompletionDialog: true);
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("HaemulBibim 멀티플레이 턴 진행 씬 빌더", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Unity 6.7.1 LTS / NGO 3.3.1 / URP / Input System 환경에 맞춰\n" +
                "• TurnNetworkManager.prefab 생성 및 NetworkPrefabsList 자동 등록\n" +
                "• TurnFlowScene.unity 생성 (16칸 보드 + 턴 HUD + 단독/로비 겸용 실행)\n" +
                "• Build Settings 자동 등록을 1클릭으로 처리합니다.",
                MessageType.Info);

            EditorGUILayout.Space(10);

            GUI.backgroundColor = new Color(0.32f, 0.80f, 0.50f);
            if (GUILayout.Button("1. TurnFlowScene 및 프리팹 빌드 (권장)", GUILayout.Height(40)))
            {
                BuildAllAssetsAndScenes(showCompletionDialog: true);
            }
            GUI.backgroundColor = Color.white;

            EditorGUILayout.Space(6);

            if (GUILayout.Button("2. TurnFlowScene.unity 열기", GUILayout.Height(30)))
            {
                if (File.Exists(TurnScenePath))
                {
                    EditorSceneManager.OpenScene(TurnScenePath, OpenSceneMode.Single);
                }
                else
                {
                    EditorUtility.DisplayDialog("안내", "먼저 1번 버튼으로 TurnFlowScene을 빌드해 주세요.", "확인");
                }
            }

            EditorGUILayout.Space(14);
            EditorGUILayout.LabelField("기존 Lobby -> GameScene 바로 연동 (선택)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "기존 Assets/BoardGameRelayLobby/Scenes/GameScene.unity를 백업(.bak)한 뒤\n" +
                "턴 진행 씬 구성을 GameScene.unity에 바로 적용합니다. MainMenu -> Lobby -> 게임 시작 흐름으로 바로 테스트할 수 있습니다.",
                MessageType.None);

            if (GUILayout.Button("3. 기존 GameScene.unity에 턴 진행 씬 적용 (자동 백업)", GUILayout.Height(32)))
            {
                ApplyToExistingGameScene();
            }
        }

        public static void BuildAllAssetsAndScenes(bool showCompletionDialog = true)
        {
            EnsureFolder(RootFolder);
            EnsureFolder(PrefabsFolder);
            EnsureFolder(ScenesFolder);

            GameObject managerPrefab = CreateOrUpdateTurnManagerPrefab();
            RegisterPrefabIntoAllNetworkPrefabLists(managerPrefab);

            BuildTurnFlowSceneAtPath(TurnScenePath, managerPrefab);
            AddSceneToBuildSettings(TurnScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (showCompletionDialog)
            {
                EditorUtility.DisplayDialog(
                    "빌드 완료",
                    "TurnFlowScene.unity와 TurnNetworkManager.prefab이 성공적으로 생성되었습니다!\n\n" +
                    "• 바로 Play를 누르면 단독 로컬 Host/Client로 턴 진행을 테스트할 수 있습니다.\n" +
                    "• MainMenu -> Lobby와 연동하려면 Setup Window의 3번 버튼을 사용하세요.",
                    "확인");
            }
        }

        public static void ApplyToExistingGameScene(bool showDialogs = true)
        {
            if (showDialogs && !EditorUtility.DisplayDialog(
                    "GameScene 교체 확인",
                    $"기존 {ExistingGameScenePath} 파일을 백업한 뒤 턴 진행 씬으로 덮어쓸까요?",
                    "적용",
                    "취소"))
            {
                return;
            }

            GameObject managerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TurnManagerPrefabPath);
            if (managerPrefab == null)
            {
                managerPrefab = CreateOrUpdateTurnManagerPrefab();
                RegisterPrefabIntoAllNetworkPrefabLists(managerPrefab);
            }

            string directory = Path.GetDirectoryName(ExistingGameScenePath);
            if (!string.IsNullOrEmpty(directory))
            {
                EnsureFolder(directory.Replace("\\", "/"));
            }

            if (File.Exists(ExistingGameScenePath))
            {
                string backupPath = ExistingGameScenePath + ".bak";
                File.Copy(ExistingGameScenePath, backupPath, overwrite: true);
            }

            BuildTurnFlowSceneAtPath(ExistingGameScenePath, managerPrefab);
            AddSceneToBuildSettings(ExistingGameScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (showDialogs)
            {
                EditorUtility.DisplayDialog(
                    "GameScene 적용 완료",
                    "GameScene.unity가 턴 진행 씬으로 갱신되었습니다.\nMainMenu -> Lobby -> 게임 시작 흐름으로 바로 테스트하세요!",
                    "확인");
            }
        }

        private static GameObject CreateOrUpdateTurnManagerPrefab()
        {
            var tempObj = new GameObject("TurnNetworkManager");
            tempObj.AddComponent<NetworkObject>();
            tempObj.AddComponent<TurnNetworkManager>();

            GameObject prefabAsset = PrefabUtility.SaveAsPrefabAsset(tempObj, TurnManagerPrefabPath);
            UnityEngine.Object.DestroyImmediate(tempObj);
            return prefabAsset;
        }

        private static void RegisterPrefabIntoAllNetworkPrefabLists(GameObject prefabAsset)
        {
            if (prefabAsset == null)
            {
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:NetworkPrefabsList");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(path);
                if (list == null)
                {
                    continue;
                }

                if (!list.Contains(prefabAsset))
                {
                    list.Add(new NetworkPrefab { Prefab = prefabAsset });
                    EditorUtility.SetDirty(list);
                }
            }
        }

        private static void BuildTurnFlowSceneAtPath(string scenePath, GameObject managerPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Main Camera (보드 전체를 내려다보는 아이소메트릭 각도)
            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.10f, 0.15f, 1f);
            cam.fieldOfView = 45f;
            camObj.transform.position = new Vector3(0f, 12.2f, -10.5f);
            camObj.transform.rotation = Quaternion.Euler(49f, 0f, 0f);
            camObj.AddComponent<AudioListener>();

            // 2. Directional Light
            var lightObj = new GameObject("Directional Light");
            var dirLight = lightObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.intensity = 1.15f;
            dirLight.color = new Color(1f, 0.98f, 0.94f);
            lightObj.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

            // 3. EventSystem (Unity 6 Input System 우선 대응)
            var eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            var inputModule = eventSystemObj.AddComponent<InputSystemUIInputModule>();
            inputModule.AssignDefaultActions();
#else
            eventSystemObj.AddComponent<StandaloneInputModule>();
#endif

            // 4. TurnNetworkManager (씬 배치 NetworkObject 프리팹 인스턴스)
            GameObject managerObj = (GameObject)PrefabUtility.InstantiatePrefab(managerPrefab, scene);
            managerObj.name = "TurnNetworkManager";
            var turnManager = managerObj.GetComponent<TurnNetworkManager>();

            // 5. TurnBoardVisualizer (16칸 3D 보드판)
            var boardObj = new GameObject("TurnBoardVisualizer");
            var visualizer = boardObj.AddComponent<TurnBoardVisualizer>();
            visualizer.BuildBoardInEditorOrRuntime();
            WireObjectReference(visualizer, "_turnManager", turnManager);

            // 6. Canvas 및 턴 HUD
            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasObj = new GameObject("TurnFlowCanvas");
            var canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();
            canvasObj.AddComponent<TurnKoreanFontHelper>();

            var uiController = canvasObj.AddComponent<TurnSceneUIController>();
            WireObjectReference(uiController, "_turnManager", turnManager);

            // 6-1. 상단 바 (라운드 / 단계 / 타이머 / 배너)
            RectTransform topBar = CreatePanel(canvasObj.transform, "TopBar",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -120f), new Vector2(0f, 0f),
                new Color(0.06f, 0.08f, 0.13f, 0.88f));

            Text roundText = CreateText(topBar, "RoundText", "라운드 1 / 5", builtinFont, 30, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0.24f, 1f), new Vector2(28f, -6f), new Vector2(-8f, -8f), Color.white);
            Text phaseText = CreateText(topBar, "PhaseText", "단계: 대기 중", builtinFont, 26, TextAnchor.MiddleCenter,
                new Vector2(0.24f, 0.5f), new Vector2(0.76f, 1f), new Vector2(8f, -6f), new Vector2(-8f, -8f), new Color(0.55f, 0.88f, 1f));
            Text timerText = CreateText(topBar, "TimerText", "남은 시간: -", builtinFont, 28, TextAnchor.MiddleRight,
                new Vector2(0.76f, 0.5f), new Vector2(1f, 1f), new Vector2(8f, -6f), new Vector2(-28f, -8f), new Color(1f, 0.86f, 0.40f));
            Text bannerText = CreateText(topBar, "BannerText", "세션 연결 대기 중...", builtinFont, 26, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0f), new Vector2(0.95f, 0.52f), new Vector2(0f, 6f), new Vector2(0f, 0f), new Color(0.95f, 0.96f, 0.99f));

            // 6-2. 좌측 점수판 패널
            RectTransform leftPanel = CreatePanel(canvasObj.transform, "ScoreboardPanel",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(24f, -240f), new Vector2(400f, 260f),
                new Color(0.07f, 0.09f, 0.14f, 0.82f));

            CreateText(leftPanel, "ScoreboardTitle", "플레이어 현황", builtinFont, 26, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -54f), new Vector2(-18f, -10f), new Color(0.98f, 0.84f, 0.36f));
            Text scoreboardText = CreateText(leftPanel, "ScoreboardText", "대기 중...", builtinFont, 22, TextAnchor.UpperLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(18f, 18f), new Vector2(-18f, -62f), Color.white);

            // 6-3. 우측 주사위 및 진행 로그 패널
            RectTransform rightPanel = CreatePanel(canvasObj.transform, "LogPanel",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-430f, -240f), new Vector2(-24f, 260f),
                new Color(0.07f, 0.09f, 0.14f, 0.82f));

            Text diceResultText = CreateText(rightPanel, "DiceResultText", "최근 주사위: -", builtinFont, 28, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -56f), new Vector2(-18f, -10f), new Color(0.45f, 0.92f, 0.72f));
            Text actionLogText = CreateText(rightPanel, "ActionLogText", "• 턴 진행 로그가 여기에 표시됩니다.", builtinFont, 20, TextAnchor.UpperLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(18f, 18f), new Vector2(-18f, -66f), new Color(0.88f, 0.90f, 0.95f));

            // 6-4. 하단 조작 바
            RectTransform bottomBar = CreatePanel(canvasObj.transform, "BottomActionBar",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, 116f),
                new Color(0.06f, 0.08f, 0.13f, 0.88f));

            Button startMatchBtn = CreateButton(bottomBar, "StartMatchButton", "현재 인원으로 게임 시작 (Host)", builtinFont,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-470f, -34f), new Vector2(-150f, 34f),
                new Color(0.22f, 0.68f, 0.45f, 1f));

            Button rollDiceBtn = CreateButton(bottomBar, "RollDiceButton", "주사위 굴리기", builtinFont,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-130f, -34f), new Vector2(130f, 34f),
                new Color(0.20f, 0.52f, 0.88f, 1f));

            Button endTurnBtn = CreateButton(bottomBar, "EndTurnButton", "턴 종료", builtinFont,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(150f, -34f), new Vector2(360f, 34f),
                new Color(0.84f, 0.52f, 0.18f, 1f));

            Button leaveBtn = CreateButton(bottomBar, "LeaveButton", "메인 메뉴", builtinFont,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-190f, -30f), new Vector2(-24f, 30f),
                new Color(0.58f, 0.24f, 0.26f, 1f));

            // 6-5. 게임 종료 모달
            RectTransform gameOverPanel = CreatePanel(canvasObj.transform, "GameOverPanel",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-340f, -200f), new Vector2(340f, 200f),
                new Color(0.06f, 0.08f, 0.14f, 0.96f));

            Text winnerText = CreateText(gameOverPanel, "WinnerText", "게임 종료!", builtinFont, 32, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.42f), new Vector2(1f, 0.92f), new Vector2(24f, 0f), new Vector2(-24f, 0f), new Color(1f, 0.86f, 0.35f));

            Button restartBtn = CreateButton(gameOverPanel, "RestartButton", "다시 하기 (Host)", builtinFont,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-250f, 36f), new Vector2(-16f, 102f),
                new Color(0.20f, 0.65f, 0.44f, 1f));

            Button gameOverLeaveBtn = CreateButton(gameOverPanel, "GameOverLeaveButton", "메인 메뉴로", builtinFont,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(16f, 36f), new Vector2(250f, 102f),
                new Color(0.58f, 0.24f, 0.26f, 1f));

            gameOverPanel.gameObject.SetActive(false);

            // UI Controller 필드 연결
            WireObjectReference(uiController, "_roundText", roundText);
            WireObjectReference(uiController, "_phaseText", phaseText);
            WireObjectReference(uiController, "_timerText", timerText);
            WireObjectReference(uiController, "_bannerText", bannerText);
            WireObjectReference(uiController, "_scoreboardText", scoreboardText);
            WireObjectReference(uiController, "_diceResultText", diceResultText);
            WireObjectReference(uiController, "_actionLogText", actionLogText);
            WireObjectReference(uiController, "_startMatchButton", startMatchBtn);
            WireObjectReference(uiController, "_rollDiceButton", rollDiceBtn);
            WireObjectReference(uiController, "_endTurnButton", endTurnBtn);
            WireObjectReference(uiController, "_leaveButton", leaveBtn);
            WireObjectReference(uiController, "_gameOverPanel", gameOverPanel.gameObject);
            WireObjectReference(uiController, "_winnerText", winnerText);
            WireObjectReference(uiController, "_restartButton", restartBtn);
            WireObjectReference(uiController, "_gameOverLeaveButton", gameOverLeaveBtn);

            // 6-6. 단독 실행 테스트용 로컬 Host/Client 폴백 오버레이
            RectTransform fallbackPanel = CreatePanel(canvasObj.transform, "StandaloneFallbackPanel",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-340f, -155f), new Vector2(340f, 155f),
                new Color(0.08f, 0.11f, 0.18f, 0.95f));

            CreateText(fallbackPanel, "FallbackTitle", "단독 턴 테스트 런처 (로컬 127.0.0.1)", builtinFont, 28, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.72f), new Vector2(1f, 0.96f), new Vector2(16f, 0f), new Vector2(-16f, 0f), new Color(0.55f, 0.88f, 1f));

            Text fallbackStatus = CreateText(fallbackPanel, "FallbackStatus",
                "MainMenu/Lobby 없이 단독 실행되었습니다.\n로컬 Host 또는 Client를 선택해 턴 진행을 테스트하세요.",
                builtinFont, 21, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.36f), new Vector2(1f, 0.72f), new Vector2(20f, 0f), new Vector2(-20f, 0f), Color.white);

            Button localHostBtn = CreateButton(fallbackPanel, "LocalHostButton", "로컬 Host 시작", builtinFont,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-260f, 28f), new Vector2(-16f, 94f),
                new Color(0.20f, 0.65f, 0.44f, 1f));

            Button localClientBtn = CreateButton(fallbackPanel, "LocalClientButton", "로컬 Client 접속", builtinFont,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(16f, 28f), new Vector2(260f, 94f),
                new Color(0.22f, 0.52f, 0.88f, 1f));

            var fallbackComp = canvasObj.AddComponent<StandaloneNetworkFallback>();
            WireObjectReference(fallbackComp, "_panelRoot", fallbackPanel.gameObject);
            WireObjectReference(fallbackComp, "_statusText", fallbackStatus);
            WireObjectReference(fallbackComp, "_hostButton", localHostBtn);
            WireObjectReference(fallbackComp, "_clientButton", localClientBtn);

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static void WireObjectReference(UnityEngine.Object target, string propertyName, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                Debug.LogWarning($"[TurnFlowSetupWindow] Property not found: {target.GetType().Name}.{propertyName}");
            }
        }

        private static RectTransform CreatePanel(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Color color)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var rect = obj.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            var img = obj.AddComponent<Image>();
            img.color = color;
            return rect;
        }

        private static Text CreateText(
            Transform parent,
            string name,
            string content,
            Font font,
            int fontSize,
            TextAnchor alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Color color)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var rect = obj.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            var text = obj.AddComponent<Text>();
            text.text = content;
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static Button CreateButton(
            Transform parent,
            string name,
            string label,
            Font font,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Color bgColor)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var rect = obj.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;

            var img = obj.AddComponent<Image>();
            img.color = bgColor;

            var btn = obj.AddComponent<Button>();
            btn.targetGraphic = img;

            var labelObj = new GameObject("Label");
            labelObj.transform.SetParent(obj.transform, false);
            var labelRect = labelObj.AddComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(8f, 4f);
            labelRect.offsetMax = new Vector2(-8f, -4f);

            var txt = labelObj.AddComponent<Text>();
            txt.text = label;
            txt.font = font;
            txt.fontSize = 24;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;

            return btn;
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (string.Equals(scenes[i].path, scenePath, StringComparison.OrdinalIgnoreCase))
                {
                    scenes[i].enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                    return;
                }
            }

            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath))
            {
                return;
            }

            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
#endif
