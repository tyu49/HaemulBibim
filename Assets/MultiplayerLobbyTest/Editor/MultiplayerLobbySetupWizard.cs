using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MultiplayerLobbyTest.Editor
{
    public class MultiplayerLobbySetupWizard : EditorWindow
    {
        private const string BaseFolder = "Assets/MultiplayerLobbyTest";
        private const string ScenesFolder = BaseFolder + "/Scenes";
        private const string PrefabsFolder = BaseFolder + "/Prefabs";
        private const string LobbyScenePath = ScenesFolder + "/LobbyScene.unity";
        private const string GameScenePath = ScenesFolder + "/GameScene.unity";
        private const string PlayerRowPrefabPath = PrefabsFolder + "/PlayerRowPrefab.prefab";
        private const string PlayerPrefabPath = PrefabsFolder + "/PlayerPrefab.prefab";

        private static AddRequest _activeInstallRequest;
        private static string _installingPackageName;

        [MenuItem("Tools/Multiplayer Lobby Test/1. Setup Wizard (Unity 6.7 LTS 설정 마법사)")]
        public static void ShowWindow()
        {
            var window = GetWindow<MultiplayerLobbySetupWizard>("Multiplayer Lobby Setup (6.7)");
            window.minSize = new Vector2(480, 410);
            window.Show();
        }

        [MenuItem("Tools/Multiplayer Lobby Test/2. Quick Generate Scenes (씬 즉시 생성)")]
        public static void QuickGenerateScenes()
        {
            GenerateAllAssets();
        }

        private void OnGUI()
        {
            GUILayout.Space(10);
            GUILayout.Label("유니티 6.7 LTS (6000.7.1f1) 멀티플레이어 로비 테스트 패키지", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                $"현재 에디터 버전: {Application.unityVersion}\n" +
                "로비 UI 씬(LobbyScene), 게임 씬(GameScene), 프리팹 및 Build Settings(Build Profiles) 등록을 한 번에 구성합니다.",
                MessageType.Info);

            GUILayout.Space(8);

            // 1. NGO 2.x Status
            bool hasNgo = FindTypeInAssemblies("Unity.Netcode.NetworkManager") != null;
            EditorGUILayout.LabelField("1단계: 멀티플레이어 필수 패키지 (Unity 6.7 권장)", EditorStyles.boldLabel);

            if (hasNgo)
            {
                EditorGUILayout.HelpBox("Netcode for GameObjects 2.x (NGO)가 감지되었습니다! 실제 Host/Client 멀티플레이어 씬으로 생성됩니다.", MessageType.None);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "Netcode for GameObjects (NGO)가 설치되어 있지 않습니다.\n" +
                    "• 미설치 상태에서도 로컬 Mock 모드로 로비 UI를 바로 테스트할 수 있습니다.\n" +
                    "• 실제 멀티플레이어 테스트를 하려면 아래 버튼으로 NGO를 설치하세요.",
                    MessageType.Warning);

                GUI.enabled = _activeInstallRequest == null;
                if (GUILayout.Button("Netcode for GameObjects (NGO 2.x) 자동 설치", GUILayout.Height(28)))
                {
                    InstallPackage("com.unity.netcode.gameobjects");
                }
                GUI.enabled = true;
            }

            GUILayout.Space(4);

            // 2. Multiplayer Play Mode Status (Unity 6 feature)
            bool hasMppm = FindTypeInAssemblies("Unity.Multiplayer.Playmode.CurrentPlayer") != null;
            if (hasMppm)
            {
                EditorGUILayout.HelpBox("Multiplayer Play Mode가 설치되어 있습니다! 빌드 없이 에디터에서 바로 2인 테스트가 가능합니다. (Window > Multiplayer > Multiplayer Play Mode)", MessageType.None);
            }
            else
            {
                GUI.enabled = _activeInstallRequest == null;
                if (GUILayout.Button("Multiplayer Play Mode 자동 설치 (에디터 내 2인 동시 테스트용)", GUILayout.Height(26)))
                {
                    InstallPackage("com.unity.multiplayer.playmode");
                }
                GUI.enabled = true;
            }

            if (_activeInstallRequest != null)
            {
                EditorGUILayout.HelpBox($"'{_installingPackageName}' 패키지를 설치하는 중입니다... 잠시만 기다려 주세요.", MessageType.Info);
            }

            GUILayout.Space(12);
            EditorGUILayout.LabelField("2단계: 로비 UI & 테스트 씬 생성", EditorStyles.boldLabel);

            GUI.enabled = _activeInstallRequest == null;
            if (GUILayout.Button("로비 UI 씬 + 게임 씬 + 프리팹 일괄 생성", GUILayout.Height(38)))
            {
                GenerateAllAssets();
            }
            GUI.enabled = true;

            GUILayout.Space(8);
            if (File.Exists(LobbyScenePath))
            {
                if (GUILayout.Button("LobbyScene 열기", GUILayout.Height(28)))
                {
                    EditorSceneManager.OpenScene(LobbyScenePath);
                }
            }
        }

        private static void InstallPackage(string packageId)
        {
            _installingPackageName = packageId;
            Debug.Log($"[MultiplayerLobbySetup] {packageId} 패키지 설치를 시작합니다...");
            _activeInstallRequest = Client.Add(packageId);
            EditorApplication.update += MonitorPackageInstall;
        }

        private static void MonitorPackageInstall()
        {
            if (_activeInstallRequest == null || !_activeInstallRequest.IsCompleted) return;

            EditorApplication.update -= MonitorPackageInstall;
            if (_activeInstallRequest.Status == StatusCode.Success)
            {
                Debug.Log($"[MultiplayerLobbySetup] {_installingPackageName} 설치 완료! 컴파일이 끝나면 씬 생성 버튼을 눌러주세요.");
            }
            else
            {
                Debug.LogError($"[MultiplayerLobbySetup] {_installingPackageName} 설치 실패: {_activeInstallRequest.Error?.message}");
            }

            _activeInstallRequest = null;
            _installingPackageName = null;
        }

        public static void GenerateAllAssets()
        {
            EnsureFolder(BaseFolder);
            EnsureFolder(ScenesFolder);
            EnsureFolder(PrefabsFolder);

            PlayerRowUI rowPrefab = CreatePlayerRowPrefab();
            GameObject playerPrefab = CreatePlayerPrefab();

            CreateLobbyScene(rowPrefab, playerPrefab);
            CreateGameScene(playerPrefab);
            UpdateBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorSceneManager.OpenScene(LobbyScenePath);
            EditorUtility.DisplayDialog(
                "Unity 6.7 LTS 테스트 씬 생성 완료",
                "로비 UI 씬(LobbyScene), 게임 씬(GameScene), 프리팹 및 씬 목록 등록이 완료되었습니다!\n\n" +
                "• Play 버튼을 눌러 바로 테스트할 수 있습니다.\n" +
                "• Multiplayer Play Mode가 설치되어 있다면 Window > Multiplayer > Multiplayer Play Mode에서 Virtual Player를 활성화해 에디터에서 2인 테스트를 진행해 보세요.",
                "확인");
        }

        private static void EnsureFolder(string folderPath)
        {
            if (!AssetDatabase.IsValidFolder(folderPath))
            {
                string parent = Path.GetDirectoryName(folderPath).Replace("\\", "/");
                string folderName = Path.GetFileName(folderPath);
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }

        private static Font GetDefaultFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return font;
        }

        private static PlayerRowUI CreatePlayerRowPrefab()
        {
            GameObject root = new GameObject("PlayerRowPrefab", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement), typeof(PlayerRowUI));
            var rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0, 44);

            var le = root.GetComponent<LayoutElement>();
            le.minHeight = 44;
            le.preferredHeight = 44;

            var bg = root.GetComponent<Image>();
            bg.color = new Color(0.16f, 0.19f, 0.25f, 0.9f);

            var hlg = root.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(16, 16, 6, 6);
            hlg.spacing = 12;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            Text roleText = CreateText(root.transform, "RoleBadge", "[HOST]", 14, TextAnchor.MiddleLeft, new Color(0.95f, 0.78f, 0.25f, 1f));
            roleText.gameObject.AddComponent<LayoutElement>().preferredWidth = 80;

            Text nameText = CreateText(root.transform, "PlayerName", "Player_001", 16, TextAnchor.MiddleLeft, Color.white);
            nameText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            Text readyText = CreateText(root.transform, "ReadyStatus", "READY", 14, TextAnchor.MiddleRight, new Color(0.18f, 0.72f, 0.42f, 1f));
            readyText.fontStyle = FontStyle.Bold;
            readyText.gameObject.AddComponent<LayoutElement>().preferredWidth = 90;

            var rowUI = root.GetComponent<PlayerRowUI>();
            rowUI.backgroundImage = bg;
            rowUI.roleBadgeText = roleText;
            rowUI.playerNameText = nameText;
            rowUI.readyStatusText = readyText;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PlayerRowPrefabPath);
            DestroyImmediate(root);
            return prefab.GetComponent<PlayerRowUI>();
        }

        private static GameObject CreatePlayerPrefab()
        {
            GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "PlayerPrefab";
            player.transform.position = new Vector3(0, 1, 0);

            Type netObjType = FindTypeInAssemblies("Unity.Netcode.NetworkObject");
            Type netTransformType = FindTypeInAssemblies("Unity.Netcode.Components.NetworkTransform");
            Type ngoPlayerType = FindTypeInAssemblies("MultiplayerLobbyTest.NGO.NGOPlayerController");

            if (netObjType != null && ngoPlayerType != null)
            {
                player.AddComponent(netObjType);
                if (netTransformType != null)
                {
                    player.AddComponent(netTransformType);
                }
                player.AddComponent(ngoPlayerType);
            }
            else
            {
                player.AddComponent<SimplePlayerController>();
            }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(player, PlayerPrefabPath);
            DestroyImmediate(player);
            return prefab;
        }

        private static void CreateLobbyScene(PlayerRowUI rowPrefab, GameObject playerPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Main Camera
            GameObject camObj = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camObj.tag = "MainCamera";
            var cam = camObj.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.10f, 0.14f, 1f);

            // EventSystem (Unity 6.7 New Input System aware)
            CreateEventSystem();

            // NetworkManager (if NGO 2.x installed)
            Type networkManagerType = FindTypeInAssemblies("Unity.Netcode.NetworkManager");
            Type transportType = FindTypeInAssemblies("Unity.Netcode.Transports.UTP.UnityTransport");
            Type ngoBackendType = FindTypeInAssemblies("MultiplayerLobbyTest.NGO.NGOLobbyBackend");
            Type netObjType = FindTypeInAssemblies("Unity.Netcode.NetworkObject");

            if (networkManagerType != null && transportType != null)
            {
                GameObject nmObj = new GameObject("NetworkManager");
                Component nm = nmObj.AddComponent(networkManagerType);
                Component utp = nmObj.AddComponent(transportType);

                var configProp = networkManagerType.GetProperty("NetworkConfig");
                if (configProp != null)
                {
                    object config = configProp.GetValue(nm);
                    if (config != null)
                    {
                        var transportField = config.GetType().GetField("NetworkTransport");
                        if (transportField != null) transportField.SetValue(config, utp);

                        var playerPrefabField = config.GetType().GetField("PlayerPrefab");
                        if (playerPrefabField != null && playerPrefab != null) playerPrefabField.SetValue(config, playerPrefab);

                        var enableSceneMgmtField = config.GetType().GetField("EnableSceneManagement");
                        if (enableSceneMgmtField != null) enableSceneMgmtField.SetValue(config, true);
                    }
                }
            }

            // LobbyManager
            GameObject managerObj = new GameObject("LobbyManager");
            managerObj.AddComponent<LobbyManager>();
            if (ngoBackendType != null && netObjType != null)
            {
                managerObj.AddComponent(netObjType);
                managerObj.AddComponent(ngoBackendType);
            }
            else
            {
                managerObj.AddComponent<MockLobbyBackend>();
            }

            // Canvas
            GameObject canvasObj = CreateCanvas("LobbyCanvas");
            var uiController = canvasObj.AddComponent<LobbyUIController>();
            uiController.playerRowPrefab = rowPrefab;

            // Background Panel
            GameObject bg = CreatePanel(canvasObj.transform, "Background", new Color(0.09f, 0.11f, 0.15f, 1f));
            StretchFull(bg.GetComponent<RectTransform>());

            // Top Title
            Text titleText = CreateText(bg.transform, "TitleText", "MULTIPLAYER LOBBY TEST (UNITY 6.7)", 26, TextAnchor.MiddleCenter, Color.white);
            titleText.fontStyle = FontStyle.Bold;
            SetAnchoredRect(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -45), new Vector2(680, 50));

            Text modeText = CreateText(bg.transform, "BackendModeText", "Backend: Detecting...", 13, TextAnchor.MiddleCenter, new Color(0.6f, 0.72f, 0.85f, 1f));
            SetAnchoredRect(modeText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -78), new Vector2(720, 26));
            uiController.backendModeText = modeText;

            // 1) Connection Panel
            GameObject connPanel = CreatePanel(bg.transform, "ConnectionPanel", new Color(0.13f, 0.16f, 0.22f, 0.98f));
            SetAnchoredRect(connPanel.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(460, 360));
            uiController.connectionPanel = connPanel;

            var connLayout = connPanel.AddComponent<VerticalLayoutGroup>();
            connLayout.padding = new RectOffset(32, 32, 28, 28);
            connLayout.spacing = 12;
            connLayout.childControlWidth = true;
            connLayout.childControlHeight = true;
            connLayout.childForceExpandWidth = true;
            connLayout.childForceExpandHeight = false;

            CreateSectionLabel(connPanel.transform, "닉네임 (Nickname)");
            uiController.nicknameInput = CreateInputField(connPanel.transform, "NicknameInput", "Player_101", "닉네임 입력...");

            CreateSectionLabel(connPanel.transform, "서버 IP 주소 (Host IP)");
            uiController.ipInput = CreateInputField(connPanel.transform, "IpInput", "127.0.0.1", "127.0.0.1");

            CreateSectionLabel(connPanel.transform, "포트 번호 (Port)");
            uiController.portInput = CreateInputField(connPanel.transform, "PortInput", "7777", "7777");

            GameObject btnRow = new GameObject("ConnectButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            btnRow.transform.SetParent(connPanel.transform, false);
            btnRow.GetComponent<LayoutElement>().preferredHeight = 46;
            var btnRowHlg = btnRow.GetComponent<HorizontalLayoutGroup>();
            btnRowHlg.spacing = 14;
            btnRowHlg.childControlWidth = true;
            btnRowHlg.childControlHeight = true;
            btnRowHlg.childForceExpandWidth = true;
            btnRowHlg.childForceExpandHeight = true;

            uiController.hostButton = CreateButton(btnRow.transform, "HostButton", "방 만들기 (Host)", new Color(0.18f, 0.52f, 0.88f, 1f), out _);
            uiController.joinButton = CreateButton(btnRow.transform, "JoinButton", "참가하기 (Join)", new Color(0.20f, 0.68f, 0.45f, 1f), out _);

            // 2) Lobby Room Panel
            GameObject roomPanel = CreatePanel(bg.transform, "LobbyRoomPanel", new Color(0.13f, 0.16f, 0.22f, 0.98f));
            SetAnchoredRect(roomPanel.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(580, 420));
            uiController.lobbyRoomPanel = roomPanel;

            var roomLayout = roomPanel.AddComponent<VerticalLayoutGroup>();
            roomLayout.padding = new RectOffset(24, 24, 20, 20);
            roomLayout.spacing = 12;
            roomLayout.childControlWidth = true;
            roomLayout.childControlHeight = true;
            roomLayout.childForceExpandWidth = true;
            roomLayout.childForceExpandHeight = false;

            Text roomHeader = CreateText(roomPanel.transform, "RoomHeaderText", "로비 방 - 127.0.0.1:7777", 18, TextAnchor.MiddleLeft, Color.white);
            roomHeader.fontStyle = FontStyle.Bold;
            roomHeader.gameObject.AddComponent<LayoutElement>().preferredHeight = 30;
            uiController.roomHeaderText = roomHeader;

            GameObject listBox = CreatePanel(roomPanel.transform, "PlayerListContainer", new Color(0.09f, 0.11f, 0.15f, 1f));
            var listLe = listBox.AddComponent<LayoutElement>();
            listLe.flexibleHeight = 1f;
            listLe.minHeight = 220;
            var listVlg = listBox.AddComponent<VerticalLayoutGroup>();
            listVlg.padding = new RectOffset(10, 10, 10, 10);
            listVlg.spacing = 8;
            listVlg.childControlWidth = true;
            listVlg.childControlHeight = false;
            listVlg.childForceExpandWidth = true;
            listVlg.childForceExpandHeight = false;
            uiController.playerListContainer = listBox.transform;

            GameObject actionRow = new GameObject("LobbyActionButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            actionRow.transform.SetParent(roomPanel.transform, false);
            actionRow.GetComponent<LayoutElement>().preferredHeight = 44;
            var actionHlg = actionRow.GetComponent<HorizontalLayoutGroup>();
            actionHlg.spacing = 10;
            actionHlg.childControlWidth = true;
            actionHlg.childControlHeight = true;
            actionHlg.childForceExpandWidth = true;
            actionHlg.childForceExpandHeight = true;

            uiController.readyButton = CreateButton(actionRow.transform, "ReadyButton", "준비 완료", new Color(0.85f, 0.58f, 0.16f, 1f), out Text readyBtnText);
            uiController.readyButtonText = readyBtnText;
            uiController.startGameButton = CreateButton(actionRow.transform, "StartGameButton", "게임 시작 (Host)", new Color(0.18f, 0.65f, 0.42f, 1f), out _);
            uiController.addMockPlayerButton = CreateButton(actionRow.transform, "AddBotButton", "+ 가상 유저", new Color(0.35f, 0.42f, 0.55f, 1f), out _);
            uiController.leaveButton = CreateButton(actionRow.transform, "LeaveButton", "나가기", new Color(0.75f, 0.25f, 0.25f, 1f), out _);

            roomPanel.SetActive(false);

            // Status Bar
            GameObject statusBar = CreatePanel(bg.transform, "StatusBar", new Color(0.06f, 0.08f, 0.11f, 0.95f));
            SetAnchoredRect(statusBar.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0, 20), new Vector2(0, 40));
            Text statusText = CreateText(statusBar.transform, "StatusText", "상태: 대기 중", 14, TextAnchor.MiddleCenter, new Color(0.8f, 0.85f, 0.92f, 1f));
            StretchFull(statusText.rectTransform);
            uiController.statusText = statusText;

            EditorSceneManager.SaveScene(scene, LobbyScenePath);
        }

        private static void CreateGameScene(GameObject playerPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "TestArenaGround";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(3f, 1f, 3f);

            if (Camera.main != null)
            {
                Camera.main.transform.position = new Vector3(0, 8, -10);
                Camera.main.transform.LookAt(Vector3.zero);
            }

            bool hasNgo = FindTypeInAssemblies("Unity.Netcode.NetworkManager") != null;
            if (!hasNgo && playerPrefab != null)
            {
                GameObject localPlayer = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
                localPlayer.transform.position = new Vector3(0, 1, 0);
            }

            CreateEventSystem();

            GameObject canvasObj = CreateCanvas("GameHudCanvas");
            var hud = canvasObj.AddComponent<GameSceneUIController>();

            GameObject topBar = CreatePanel(canvasObj.transform, "TopHudBar", new Color(0.08f, 0.10f, 0.14f, 0.85f));
            SetAnchoredRect(topBar.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0, -28), new Vector2(0, 56));

            Text infoText = CreateText(topBar.transform, "InfoText", "Game Scene 테스트 중 | 이동: WASD", 15, TextAnchor.MiddleLeft, Color.white);
            SetAnchoredRect(infoText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-80, 0), new Vector2(-200, 40));
            infoText.rectTransform.offsetMin = new Vector2(20, -20);
            infoText.rectTransform.offsetMax = new Vector2(-180, 20);
            hud.infoText = infoText;

            Button backBtn = CreateButton(topBar.transform, "ReturnLobbyButton", "로비로 돌아가기", new Color(0.75f, 0.25f, 0.25f, 1f), out _);
            SetAnchoredRect(backBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-95, 0), new Vector2(160, 36));
            hud.returnToLobbyButton = backBtn;

            EditorSceneManager.SaveScene(scene, GameScenePath);
        }

        private static void UpdateBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            AddSceneIfMissing(scenes, LobbyScenePath);
            AddSceneIfMissing(scenes, GameScenePath);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void AddSceneIfMissing(List<EditorBuildSettingsScene> list, string path)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].path == path)
                {
                    list[i].enabled = true;
                    return;
                }
            }
            list.Add(new EditorBuildSettingsScene(path, true));
        }

        private static GameObject CreateCanvas(string name)
        {
            GameObject canvasObj = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;

            return canvasObj;
        }

        private static void CreateEventSystem()
        {
            GameObject es = new GameObject("EventSystem", typeof(EventSystem));
            Type inputSystemUiType = FindTypeInAssemblies("UnityEngine.InputSystem.UI.InputSystemUIInputModule");
#if ENABLE_INPUT_SYSTEM
            if (inputSystemUiType != null)
            {
                es.AddComponent(inputSystemUiType);
                return;
            }
#endif
            es.AddComponent<StandaloneInputModule>();
        }

        private static GameObject CreatePanel(Transform parent, string name, Color color)
        {
            GameObject panel = new GameObject(name, typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);
            panel.GetComponent<Image>().color = color;
            return panel;
        }

        private static Text CreateText(Transform parent, string name, string content, int fontSize, TextAnchor alignment, Color color)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Text));
            obj.transform.SetParent(parent, false);
            var text = obj.GetComponent<Text>();
            text.font = GetDefaultFont();
            text.text = content;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static void CreateSectionLabel(Transform parent, string label)
        {
            Text t = CreateText(parent, "Label_" + label, label, 13, TextAnchor.MiddleLeft, new Color(0.75f, 0.80f, 0.88f, 1f));
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = 20;
        }

        private static InputField CreateInputField(Transform parent, string name, string defaultValue, string placeholderStr)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(InputField), typeof(LayoutElement));
            obj.transform.SetParent(parent, false);
            obj.GetComponent<Image>().color = new Color(0.08f, 0.10f, 0.14f, 1f);
            obj.GetComponent<LayoutElement>().preferredHeight = 38;

            Text placeholder = CreateText(obj.transform, "Placeholder", placeholderStr, 15, TextAnchor.MiddleLeft, new Color(0.45f, 0.50f, 0.58f, 1f));
            StretchFull(placeholder.rectTransform, 12, 12, 4, 4);

            Text text = CreateText(obj.transform, "Text", defaultValue, 15, TextAnchor.MiddleLeft, Color.white);
            text.supportRichText = false;
            StretchFull(text.rectTransform, 12, 12, 4, 4);

            var input = obj.GetComponent<InputField>();
            input.textComponent = text;
            input.placeholder = placeholder;
            input.text = defaultValue;
            return input;
        }

        private static Button CreateButton(Transform parent, string name, string label, Color bgColor, out Text labelText)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            obj.GetComponent<Image>().color = bgColor;

            var btn = obj.GetComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            btn.colors = colors;

            labelText = CreateText(obj.transform, "Text", label, 15, TextAnchor.MiddleCenter, Color.white);
            labelText.fontStyle = FontStyle.Bold;
            StretchFull(labelText.rectTransform);
            return btn;
        }

        private static void StretchFull(RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void SetAnchoredRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
        }

        private static Type FindTypeInAssemblies(string fullTypeName)
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType(fullTypeName);
                if (t != null) return t;
            }
            return null;
        }
    }
}
