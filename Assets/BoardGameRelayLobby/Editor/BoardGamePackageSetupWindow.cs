#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BoardGameRelayLobby.Editor
{
    /// <summary>
    /// 패키지 임포트 직후 Unity 6.7.1 LTS 환경에 맞춰
    /// NetworkManager, UnityTransport(Relay), NetworkPrefabs, MainMenu/Lobby/GameScene UI,
    /// EditorBuildSettings를 단 한 번의 클릭으로 자동 구축하는 에디터 툴입니다.
    /// </summary>
    [InitializeOnLoad]
    public class BoardGamePackageSetupWindow : EditorWindow
    {
        private const string RootFolder = "Assets/BoardGameRelayLobby";
        private const string PrefabsFolder = RootFolder + "/Prefabs";
        private const string ScenesFolder = RootFolder + "/Scenes";
        private const string PrefabListAssetPath = PrefabsFolder + "/BoardGameNetworkPrefabs.asset";
        private const string RoundedSpritePath = RootFolder + "/Sprites/UI_RoundedRect.png";
        private const string AutoOpenSessionKey = "BoardGameRelayLobby.SetupAutoOpened";

        static BoardGamePackageSetupWindow()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode)
                    return;

                if (!SessionState.GetBool(AutoOpenSessionKey, false) && !File.Exists(PrefabListAssetPath))
                {
                    SessionState.SetBool(AutoOpenSessionKey, true);
                    ShowWindow();
                }
            };
        }

        [MenuItem("Tools/BoardGame Lobby/Setup Window (초기 세팅)", priority = 1)]
        public static void ShowWindow()
        {
            var window = GetWindow<BoardGamePackageSetupWindow>("BoardGame Lobby Setup");
            window.minSize = new Vector2(480f, 390f);
            window.Show();
        }

        [MenuItem("Tools/BoardGame Lobby/1클릭 씬 · UI · 프리팹 자동 생성", priority = 2)]
        public static void RunOneClickSetupMenu()
        {
            BuildAllAssetsAndScenes();
        }

        private void OnGUI()
        {
            GUILayout.Space(10);
            EditorGUILayout.LabelField("Unity Relay 보드게임 로비 패키지 — 초기 세팅", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "문서 사양(Unity 6.7.1 LTS / Host-Client / Relay 6자리 코드 / 이탈 시 전원 메인 메뉴 복귀)에 맞춰 " +
                "MainMenu, Lobby, GameScene의 편집 가능한 UI Canvas, NetworkManager(Relay Transport), 프리팹, Build Settings를 자동 구성합니다.",
                MessageType.Info);

            GUILayout.Space(8);
            bool hasCloudLink = !string.IsNullOrEmpty(Application.cloudProjectId);
            EditorGUILayout.LabelField("사전 점검", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("• NGO & Multiplayer Services 컴파일 상태: 정상 (OK)");
            EditorGUILayout.LabelField(hasCloudLink
                ? $"• Unity Cloud 프로젝트 연결: 연결됨 ({Application.cloudProjectId})"
                : "• Unity Cloud 프로젝트 연결: 미연결 (Edit > Project Settings > Services에서 연결 필요)");

            bool isBaked = File.Exists(PrefabListAssetPath);
            EditorGUILayout.LabelField(isBaked
                ? "• 씬 / UI / 프리팹 구성 상태: 구성 완료"
                : "• 씬 / UI / 프리팹 구성 상태: 아직 실행 전");

            GUILayout.Space(14);
            GUI.backgroundColor = new Color(0.2f, 0.75f, 0.45f);
            if (GUILayout.Button("1클릭 씬 · UI · NetworkManager · Build Settings 자동 구성", GUILayout.Height(42)))
            {
                BuildAllAssetsAndScenes();
            }
            GUI.backgroundColor = Color.white;

            GUILayout.Space(10);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("MainMenu 씬 열기", GUILayout.Height(28)))
                OpenSceneIfExists(ScenesFolder + "/MainMenu.unity");
            if (GUILayout.Button("Lobby 씬 열기", GUILayout.Height(28)))
                OpenSceneIfExists(ScenesFolder + "/Lobby.unity");
            if (GUILayout.Button("GameScene 씬 열기", GUILayout.Height(28)))
                OpenSceneIfExists(ScenesFolder + "/GameScene.unity");
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(10);
            if (!hasCloudLink)
            {
                if (GUILayout.Button("Project Settings > Services 열기 (Relay 활성화)", GUILayout.Height(26)))
                {
                    SettingsService.OpenProjectSettings("Project/Services");
                }
            }
        }

        private static void OpenSceneIfExists(string path)
        {
            if (File.Exists(path))
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            }
            else
            {
                EditorUtility.DisplayDialog("안내", $"씬 파일이 없습니다: {path}\n먼저 자동 구성을 실행해 주세요.", "확인");
            }
        }

        public static void BuildAllAssetsAndScenes()
        {
            BuildAllAssetsAndScenes(true);
        }

        public static void BuildAllAssetsAndScenes(bool showCompletionDialog)
        {
            if (showCompletionDialog && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            EnsureFolder(PrefabsFolder);
            EnsureFolder(ScenesFolder);

            Sprite roundedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedSpritePath);
            Font font = BoardGameUITheme.GetSerializableBuiltinFont();

            // 1. Network Prefabs 및 NetworkPrefabsList 생성
            GameObject playerPrefab = CreateOrUpdateNetworkPrefab<BoardGamePlayerController>(
                PrefabsFolder + "/BoardGamePlayer.prefab", "BoardGamePlayer");
            GameObject lobbyStatePrefab = CreateOrUpdateNetworkPrefab<LobbyNetworkState>(
                PrefabsFolder + "/LobbyNetworkState.prefab", "LobbyNetworkState");
            GameObject gameSamplePrefab = CreateOrUpdateNetworkPrefab<BoardGameSampleController>(
                PrefabsFolder + "/BoardGameSampleController.prefab", "BoardGameSampleController");

            NetworkPrefabsList prefabsList = CreateOrUpdatePrefabsList(playerPrefab, lobbyStatePrefab, gameSamplePrefab);

            // 2. 3개 씬(MainMenu, Lobby, GameScene) 생성 및 UI 바인딩
            string mainPath = ScenesFolder + "/MainMenu.unity";
            string lobbyPath = ScenesFolder + "/Lobby.unity";
            string gamePath = ScenesFolder + "/GameScene.unity";

            BuildMainMenuScene(mainPath, roundedSprite, font, playerPrefab, lobbyStatePrefab, gameSamplePrefab, prefabsList);
            BuildLobbyScene(lobbyPath, roundedSprite, font);
            BuildGameScene(gamePath, roundedSprite, font);

            // 3. EditorBuildSettings에 씬 자동 등록
            RegisterScenesInBuildSettings(mainPath, lobbyPath, gamePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 4. 완료 후 MainMenu 씬 열기
            EditorSceneManager.OpenScene(mainPath, OpenSceneMode.Single);

            if (showCompletionDialog)
            {
                EditorUtility.DisplayDialog(
                    "초기 세팅 완료",
                    "MainMenu, Lobby, GameScene의 UI와 NetworkManager(Relay), NetworkPrefabs, Build Settings가 모두 구성되었습니다!\n\n" +
                    "다음 단계:\n" +
                    "1. Edit > Project Settings > Services에서 Unity Cloud 프로젝트 연결\n" +
                    "2. Unity Dashboard에서 Authentication & Relay 활성화\n" +
                    "3. MainMenu 씬에서 Play 또는 MPPM(Multiplayer Play Mode)으로 바로 테스트!",
                    "확인");
            }
        }

        private static GameObject CreateOrUpdateNetworkPrefab<T>(string assetPath, string goName) where T : NetworkBehaviour
        {
            GameObject temp = new GameObject(goName);
            temp.AddComponent<NetworkObject>();
            temp.AddComponent<T>();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, assetPath);
            DestroyImmediate(temp);
            return saved;
        }

        private static NetworkPrefabsList CreateOrUpdatePrefabsList(
            GameObject playerPrefab,
            GameObject lobbyStatePrefab,
            GameObject gameSamplePrefab)
        {
            NetworkPrefabsList list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(PrefabListAssetPath);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(list, PrefabListAssetPath);
            }

            AddPrefabIfMissing(list, playerPrefab);
            AddPrefabIfMissing(list, lobbyStatePrefab);
            AddPrefabIfMissing(list, gameSamplePrefab);

            EditorUtility.SetDirty(list);
            return list;
        }

        private static void AddPrefabIfMissing(NetworkPrefabsList list, GameObject prefab)
        {
            if (prefab == null || list.Contains(prefab))
                return;

            list.Add(new NetworkPrefab { Prefab = prefab });
        }

        private static void BuildMainMenuScene(
            string scenePath,
            Sprite roundedSprite,
            Font font,
            GameObject playerPrefab,
            GameObject lobbyStatePrefab,
            GameObject gameSamplePrefab,
            NetworkPrefabsList prefabsList)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera(BoardGameUITheme.BgDark);
            CreateEventSystem();

            // NetworkManager + UnityTransport (Relay) + RelaySessionManager
            GameObject nmGo = new GameObject("NetworkManager");
            NetworkManager nm = nmGo.AddComponent<NetworkManager>();
            UnityTransport transport = nmGo.AddComponent<UnityTransport>();
            RelaySessionManager sessionMgr = nmGo.AddComponent<RelaySessionManager>();

            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                EnableSceneManagement = true,
                ConnectionApproval = true,
                PlayerPrefab = playerPrefab
            };

            if (nm.NetworkConfig.Prefabs != null)
            {
                nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
                nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabsList);
            }

            // Inspector Protocol Type을 Relay Unity Transport로 지정
            var transportSO = new SerializedObject(transport);
            var protocolProp = transportSO.FindProperty("m_ProtocolType");
            if (protocolProp != null)
            {
                protocolProp.intValue = (int)UnityTransport.ProtocolType.RelayUnityTransport;
                transportSO.ApplyModifiedPropertiesWithoutUndo();
            }

            sessionMgr.lobbyNetworkStatePrefab = lobbyStatePrefab;
            sessionMgr.boardGameSampleControllerPrefab = gameSamplePrefab;

            // MainMenu Canvas
            Canvas canvas = CreateCanvas("MainMenuCanvas");
            MainMenuUIController ctrl = canvas.gameObject.AddComponent<MainMenuUIController>();

            Image fullBg = BoardGameUITheme.CreatePanel("Background", canvas.transform, BoardGameUITheme.BgDark);
            BoardGameUITheme.StretchFill(fullBg.rectTransform);

            // 중앙 컨테이너 (1160 x 780)
            RectTransform container = BoardGameUITheme.CreateRect("Container", canvas.transform);
            container.anchorMin = new Vector2(0.5f, 0.5f);
            container.anchorMax = new Vector2(0.5f, 0.5f);
            container.sizeDelta = new Vector2(1160f, 800f);

            // 타이틀
            Text title = BoardGameUITheme.CreateText(
                "TitleText", container, "MULTIPLAYER BOARD GAME", 44, BoardGameUITheme.TextPrimary,
                TextAnchor.MiddleCenter, FontStyle.Bold, font);
            SetAnchoredRect(title.rectTransform, 0f, 340f, 1000f, 64f);

            Text subtitle = BoardGameUITheme.CreateText(
                "SubtitleText", container, "Unity Relay 6자리 참여 코드 기반 Host-Client 멀티플레이 로비", 20,
                BoardGameUITheme.TextMuted, TextAnchor.MiddleCenter, FontStyle.Normal, font);
            SetAnchoredRect(subtitle.rectTransform, 0f, 290f, 1000f, 36f);

            // UGS 상태 바
            Image statusBar = BoardGameUITheme.CreatePanel("AuthStatusBar", container, BoardGameUITheme.CardSurface, roundedSprite);
            SetAnchoredRect(statusBar.rectTransform, 0f, 224f, 1080f, 58f);

            ctrl.authStatusText = BoardGameUITheme.CreateText(
                "AuthStatusText", statusBar.transform, "UGS 로그인 준비 중...", 20, BoardGameUITheme.AccentAmber,
                TextAnchor.MiddleLeft, FontStyle.Bold, font);
            ctrl.authStatusText.rectTransform.anchorMin = new Vector2(0f, 0f);
            ctrl.authStatusText.rectTransform.anchorMax = new Vector2(1f, 1f);
            ctrl.authStatusText.rectTransform.offsetMin = new Vector2(24f, 0f);
            ctrl.authStatusText.rectTransform.offsetMax = new Vector2(-180f, 0f);

            ctrl.retryAuthButton = BoardGameUITheme.CreateButton(
                "RetryAuthButton", statusBar.transform, "재시도", BoardGameUITheme.MutedSlate, 18, roundedSprite, font);
            ctrl.retryAuthButton.GetComponent<RectTransform>().anchorMin = new Vector2(1f, 0.5f);
            ctrl.retryAuthButton.GetComponent<RectTransform>().anchorMax = new Vector2(1f, 0.5f);
            ctrl.retryAuthButton.GetComponent<RectTransform>().pivot = new Vector2(1f, 0.5f);
            ctrl.retryAuthButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(-16f, 0f);
            ctrl.retryAuthButton.GetComponent<RectTransform>().sizeDelta = new Vector2(120f, 38f);
            ctrl.retryAuthButton.gameObject.SetActive(false);

            // 닉네임 카드
            Image profileCard = BoardGameUITheme.CreatePanel("ProfileCard", container, BoardGameUITheme.CardSurface, roundedSprite);
            SetAnchoredRect(profileCard.rectTransform, 0f, 134f, 1080f, 88f);

            Text nickLabel = BoardGameUITheme.CreateText(
                "NicknameLabel", profileCard.transform, "플레이어 닉네임", 22, BoardGameUITheme.TextPrimary,
                TextAnchor.MiddleLeft, FontStyle.Bold, font);
            SetAnchoredRect(nickLabel.rectTransform, -390f, 0f, 240f, 44f);

            ctrl.nicknameInput = BoardGameUITheme.CreateInputField(
                "NicknameInput", profileCard.transform, "닉네임 입력 (최대 12자)", 22, 12, roundedSprite, font);
            SetAnchoredRect(ctrl.nicknameInput.GetComponent<RectTransform>(), 110f, 0f, 760f, 52f);

            // 좌측 카드: 방 만들기 (Host)
            Image hostCard = BoardGameUITheme.CreatePanel("HostCard", container, BoardGameUITheme.CardSurface, roundedSprite);
            SetAnchoredRect(hostCard.rectTransform, -276f, -108f, 528f, 344f);

            Text hostTitle = BoardGameUITheme.CreateText(
                "HostTitle", hostCard.transform, "새 방 만들기 (Host)", 28, BoardGameUITheme.TextPrimary,
                TextAnchor.MiddleLeft, FontStyle.Bold, font);
            SetAnchoredRect(hostTitle.rectTransform, 0f, 124f, 464f, 44f);

            Text hostDesc = BoardGameUITheme.CreateText(
                "HostDesc", hostCard.transform, "호스트가 서버 역할을 겸하며 6자리 Relay 참여 코드를 발급합니다.", 18,
                BoardGameUITheme.TextMuted, TextAnchor.UpperLeft, FontStyle.Normal, font);
            SetAnchoredRect(hostDesc.rectTransform, 0f, 68f, 464f, 54f);

            Text maxLabel = BoardGameUITheme.CreateText(
                "MaxPlayersLabel", hostCard.transform, "최대 인원 선택", 19, BoardGameUITheme.TextPrimary,
                TextAnchor.MiddleLeft, FontStyle.Bold, font);
            SetAnchoredRect(maxLabel.rectTransform, 0f, 8f, 464f, 32f);

            ctrl.maxPlayers2Button = BoardGameUITheme.CreateButton("Max2Btn", hostCard.transform, "2인", BoardGameUITheme.SlotSurface, 20, roundedSprite, font);
            SetAnchoredRect(ctrl.maxPlayers2Button.GetComponent<RectTransform>(), -158f, -42f, 144f, 50f);

            ctrl.maxPlayers3Button = BoardGameUITheme.CreateButton("Max3Btn", hostCard.transform, "3인", BoardGameUITheme.SlotSurface, 20, roundedSprite, font);
            SetAnchoredRect(ctrl.maxPlayers3Button.GetComponent<RectTransform>(), 0f, -42f, 144f, 50f);

            ctrl.maxPlayers4Button = BoardGameUITheme.CreateButton("Max4Btn", hostCard.transform, "4인", BoardGameUITheme.PrimaryIndigo, 20, roundedSprite, font);
            SetAnchoredRect(ctrl.maxPlayers4Button.GetComponent<RectTransform>(), 158f, -42f, 144f, 50f);

            ctrl.createRoomButton = BoardGameUITheme.CreateButton(
                "CreateRoomButton", hostCard.transform, "방 만들기 (코드 발급)", BoardGameUITheme.AccentGreen, 24, roundedSprite, font);
            SetAnchoredRect(ctrl.createRoomButton.GetComponent<RectTransform>(), 0f, -122f, 464f, 62f);

            // 우측 카드: 코드로 참가 (Client)
            Image joinCard = BoardGameUITheme.CreatePanel("JoinCard", container, BoardGameUITheme.CardSurface, roundedSprite);
            SetAnchoredRect(joinCard.rectTransform, 276f, -108f, 528f, 344f);

            Text joinTitle = BoardGameUITheme.CreateText(
                "JoinTitle", joinCard.transform, "코드로 방 참가 (Client)", 28, BoardGameUITheme.TextPrimary,
                TextAnchor.MiddleLeft, FontStyle.Bold, font);
            SetAnchoredRect(joinTitle.rectTransform, 0f, 124f, 464f, 44f);

            Text joinDesc = BoardGameUITheme.CreateText(
                "JoinDesc", joinCard.transform, "방장에게 전달받은 6자리 Relay Join Code를 직접 입력해 입장합니다.", 18,
                BoardGameUITheme.TextMuted, TextAnchor.UpperLeft, FontStyle.Normal, font);
            SetAnchoredRect(joinDesc.rectTransform, 0f, 68f, 464f, 54f);

            Text codeLabel = BoardGameUITheme.CreateText(
                "JoinCodeLabel", joinCard.transform, "6자리 참여 코드", 19, BoardGameUITheme.TextPrimary,
                TextAnchor.MiddleLeft, FontStyle.Bold, font);
            SetAnchoredRect(codeLabel.rectTransform, 0f, 8f, 464f, 32f);

            ctrl.joinCodeInput = BoardGameUITheme.CreateInputField(
                "JoinCodeInput", joinCard.transform, "예: A1B2C3", 28, 6, roundedSprite, font);
            ctrl.joinCodeInput.contentType = InputField.ContentType.Alphanumeric;
            ctrl.joinCodeInput.textComponent.alignment = TextAnchor.MiddleCenter;
            ctrl.joinCodeInput.textComponent.fontStyle = FontStyle.Bold;
            ((Text)ctrl.joinCodeInput.placeholder).alignment = TextAnchor.MiddleCenter;
            SetAnchoredRect(ctrl.joinCodeInput.GetComponent<RectTransform>(), 0f, -42f, 464f, 56f);

            ctrl.joinRoomButton = BoardGameUITheme.CreateButton(
                "JoinRoomButton", joinCard.transform, "방 참가하기", BoardGameUITheme.PrimaryBlue, 24, roundedSprite, font);
            SetAnchoredRect(ctrl.joinRoomButton.GetComponent<RectTransform>(), 0f, -122f, 464f, 62f);

            // 하단 상태 피드백
            ctrl.actionFeedbackText = BoardGameUITheme.CreateText(
                "ActionFeedbackText", container, "방 만들기 또는 6자리 참여 코드를 입력해 시작하세요.", 20,
                BoardGameUITheme.TextMuted, TextAnchor.MiddleCenter, FontStyle.Normal, font);
            SetAnchoredRect(ctrl.actionFeedbackText.rectTransform, 0f, -330f, 1080f, 46f);

            // 이탈 사유 알림 모달
            Image modalOverlay = BoardGameUITheme.CreatePanel("DisconnectNoticeModal", canvas.transform, BoardGameUITheme.OverlayDim);
            BoardGameUITheme.StretchFill(modalOverlay.rectTransform);
            ctrl.noticeModalRoot = modalOverlay.gameObject;

            Image modalBox = BoardGameUITheme.CreatePanel("ModalCard", modalOverlay.transform, BoardGameUITheme.CardSurface, roundedSprite);
            SetAnchoredRect(modalBox.rectTransform, 0f, 0f, 620f, 290f);

            Text modalTitle = BoardGameUITheme.CreateText(
                "ModalTitle", modalBox.transform, "세션 종료 안내", 28, BoardGameUITheme.AccentAmber,
                TextAnchor.MiddleCenter, FontStyle.Bold, font);
            SetAnchoredRect(modalTitle.rectTransform, 0f, 96f, 540f, 44f);

            ctrl.noticeModalBodyText = BoardGameUITheme.CreateText(
                "ModalBody", modalBox.transform, "플레이어 이탈로 인해 게임이 중지되고 메인 메뉴로 돌아왔습니다.", 21,
                BoardGameUITheme.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Normal, font);
            SetAnchoredRect(ctrl.noticeModalBodyText.rectTransform, 0f, 10f, 540f, 96f);

            ctrl.noticeModalCloseButton = BoardGameUITheme.CreateButton(
                "ModalCloseButton", modalBox.transform, "확인", BoardGameUITheme.PrimaryBlue, 22, roundedSprite, font);
            SetAnchoredRect(ctrl.noticeModalCloseButton.GetComponent<RectTransform>(), 0f, -92f, 220f, 54f);

            modalOverlay.gameObject.SetActive(false);

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static void BuildLobbyScene(string scenePath, Sprite roundedSprite, Font font)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera(BoardGameUITheme.BgDark);
            CreateEventSystem();

            Canvas canvas = CreateCanvas("LobbyCanvas");
            LobbyUIController ctrl = canvas.gameObject.AddComponent<LobbyUIController>();

            Image fullBg = BoardGameUITheme.CreatePanel("Background", canvas.transform, BoardGameUITheme.BgDark);
            BoardGameUITheme.StretchFill(fullBg.rectTransform);

            RectTransform container = BoardGameUITheme.CreateRect("Container", canvas.transform);
            container.anchorMin = new Vector2(0.5f, 0.5f);
            container.anchorMax = new Vector2(0.5f, 0.5f);
            container.sizeDelta = new Vector2(1240f, 880f);

            // 상단 바: 참여 코드 + 복사 + 인원 + 역할
            Image topBar = BoardGameUITheme.CreatePanel("TopBar", container, BoardGameUITheme.CardSurface, roundedSprite);
            SetAnchoredRect(topBar.rectTransform, 0f, 355f, 1200f, 124f);

            Text lobbyTitle = BoardGameUITheme.CreateText(
                "LobbyTitle", topBar.transform, "게임 대기실 (Lobby)", 32, BoardGameUITheme.TextPrimary,
                TextAnchor.MiddleLeft, FontStyle.Bold, font);
            SetAnchoredRect(lobbyTitle.rectTransform, -370f, 22f, 400f, 44f);

            ctrl.roomRoleInfoText = BoardGameUITheme.CreateText(
                "RoleInfoText", topBar.transform, "내 역할 확인 중...", 19, BoardGameUITheme.TextMuted,
                TextAnchor.MiddleLeft, FontStyle.Normal, font);
            SetAnchoredRect(ctrl.roomRoleInfoText.rectTransform, -370f, -24f, 460f, 34f);

            // 6자리 코드 박스
            Image codeBox = BoardGameUITheme.CreatePanel("JoinCodeBox", topBar.transform, BoardGameUITheme.InputSurface, roundedSprite);
            SetAnchoredRect(codeBox.rectTransform, 140f, 8f, 360f, 76f);

            Text codeTitle = BoardGameUITheme.CreateText(
                "CodeCaption", codeBox.transform, "참여 코드", 15, BoardGameUITheme.TextMuted,
                TextAnchor.MiddleLeft, FontStyle.Bold, font);
            SetAnchoredRect(codeTitle.rectTransform, -110f, 0f, 96f, 40f);

            ctrl.joinCodeValueText = BoardGameUITheme.CreateText(
                "JoinCodeValue", codeBox.transform, "------", 34, BoardGameUITheme.AccentAmber,
                TextAnchor.MiddleCenter, FontStyle.Bold, font);
            SetAnchoredRect(ctrl.joinCodeValueText.rectTransform, -8f, 0f, 160f, 54f);

            ctrl.copyCodeButton = BoardGameUITheme.CreateButton(
                "CopyCodeButton", codeBox.transform, "복사", BoardGameUITheme.PrimaryBlue, 18, roundedSprite, font);
            SetAnchoredRect(ctrl.copyCodeButton.GetComponent<RectTransform>(), 122f, 0f, 84f, 46f);

            ctrl.copyFeedbackText = BoardGameUITheme.CreateText(
                "CopyFeedbackText", topBar.transform, string.Empty, 15, BoardGameUITheme.AccentGreen,
                TextAnchor.MiddleCenter, FontStyle.Normal, font);
            SetAnchoredRect(ctrl.copyFeedbackText.rectTransform, 140f, -44f, 360f, 24f);

            ctrl.playerCountText = BoardGameUITheme.CreateText(
                "PlayerCountText", topBar.transform, "참가 인원 0 / 4", 24, BoardGameUITheme.TextPrimary,
                TextAnchor.MiddleRight, FontStyle.Bold, font);
            SetAnchoredRect(ctrl.playerCountText.rectTransform, 455f, 0f, 240f, 48f);

            // 중앙: 참가자 목록 카드 4개 (2x2 그리드)
            Image rosterCard = BoardGameUITheme.CreatePanel("RosterPanel", container, BoardGameUITheme.CardSurface, roundedSprite);
            SetAnchoredRect(rosterCard.rectTransform, 0f, 24f, 1200f, 486f);

            Text rosterHeader = BoardGameUITheme.CreateText(
                "RosterHeader", rosterCard.transform, "참가자 목록 (로비에서는 참가자 이탈 시 방이 유지되며, 방장 이탈 시에만 종료됩니다)", 20,
                BoardGameUITheme.TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal, font);
            SetAnchoredRect(rosterHeader.rectTransform, 0f, 206f, 1136f, 36f);

            ctrl.playerSlots = new LobbyUIController.PlayerSlotView[4];
            Vector2[] slotPositions =
            {
                new Vector2(-286f, 68f),
                new Vector2(286f, 68f),
                new Vector2(-286f, -118f),
                new Vector2(286f, -118f)
            };

            for (int i = 0; i < 4; i++)
            {
                Image slotCard = BoardGameUITheme.CreatePanel($"PlayerSlot_{i + 1}", rosterCard.transform, BoardGameUITheme.SlotSurface, roundedSprite);
                SetAnchoredRect(slotCard.rectTransform, slotPositions[i].x, slotPositions[i].y, 550f, 162f);

                Text slotNum = BoardGameUITheme.CreateText(
                    "SlotNumber", slotCard.transform, $"SLOT {i + 1}", 16, BoardGameUITheme.TextMuted,
                    TextAnchor.MiddleLeft, FontStyle.Bold, font);
                SetAnchoredRect(slotNum.rectTransform, -190f, 48f, 120f, 28f);

                Text roleBadge = BoardGameUITheme.CreateText(
                    "RoleBadge", slotCard.transform, "-", 18, BoardGameUITheme.AccentAmber,
                    TextAnchor.MiddleRight, FontStyle.Bold, font);
                SetAnchoredRect(roleBadge.rectTransform, 175f, 48f, 150f, 28f);

                Text nameText = BoardGameUITheme.CreateText(
                    "PlayerName", slotCard.transform, "참가자를 기다리는 중...", 28, BoardGameUITheme.TextPrimary,
                    TextAnchor.MiddleLeft, FontStyle.Bold, font);
                SetAnchoredRect(nameText.rectTransform, -20f, -2f, 460f, 46f);

                Image readyBg = BoardGameUITheme.CreatePanel("ReadyBadge", slotCard.transform, BoardGameUITheme.MutedSlate, roundedSprite);
                SetAnchoredRect(readyBg.rectTransform, 172f, -46f, 156f, 38f);

                Text readyTxt = BoardGameUITheme.CreateText(
                    "ReadyBadgeText", readyBg.transform, "빈 슬롯", 18, BoardGameUITheme.TextPrimary,
                    TextAnchor.MiddleCenter, FontStyle.Bold, font);
                BoardGameUITheme.StretchFill(readyTxt.rectTransform);

                ctrl.playerSlots[i] = new LobbyUIController.PlayerSlotView
                {
                    root = slotCard.gameObject,
                    cardBackground = slotCard,
                    slotNumberText = slotNum,
                    playerNameText = nameText,
                    roleBadgeText = roleBadge,
                    readyBadgeBackground = readyBg,
                    readyBadgeText = readyTxt
                };
            }

            // 하단 액션 바
            Image bottomBar = BoardGameUITheme.CreatePanel("BottomBar", container, BoardGameUITheme.CardSurface, roundedSprite);
            SetAnchoredRect(bottomBar.rectTransform, 0f, -326f, 1200f, 166f);

            ctrl.startRequirementText = BoardGameUITheme.CreateText(
                "StartRequirementText", bottomBar.transform, "모든 플레이어가 준비 완료 상태여야 게임을 시작할 수 있습니다.", 20,
                BoardGameUITheme.TextMuted, TextAnchor.MiddleLeft, FontStyle.Normal, font);
            SetAnchoredRect(ctrl.startRequirementText.rectTransform, -140f, 44f, 840f, 36f);

            ctrl.allowSoloTestToggle = BoardGameUITheme.CreateCheckboxToggle(
                "AllowSoloTestToggle", bottomBar.transform, "1인 단독 테스트 허용 (방장)", 18, roundedSprite, font);
            SetAnchoredRect(ctrl.allowSoloTestToggle.GetComponent<RectTransform>(), 420f, 44f, 290f, 34f);

            ctrl.leaveRoomButton = BoardGameUITheme.CreateButton(
                "LeaveRoomButton", bottomBar.transform, "방 나가기", BoardGameUITheme.DangerRed, 22, roundedSprite, font);
            SetAnchoredRect(ctrl.leaveRoomButton.GetComponent<RectTransform>(), -445f, -28f, 230f, 64f);

            ctrl.readyToggleButton = BoardGameUITheme.CreateButton(
                "ReadyToggleButton", bottomBar.transform, "준비 완료", BoardGameUITheme.PrimaryBlue, 24, roundedSprite, font);
            ctrl.readyToggleButtonLabel = ctrl.readyToggleButton.GetComponentInChildren<Text>();
            SetAnchoredRect(ctrl.readyToggleButton.GetComponent<RectTransform>(), 80f, -28f, 290f, 64f);

            ctrl.startGameButton = BoardGameUITheme.CreateButton(
                "StartGameButton", bottomBar.transform, "게임 시작 (방장)", BoardGameUITheme.AccentGreen, 24, roundedSprite, font);
            SetAnchoredRect(ctrl.startGameButton.GetComponent<RectTransform>(), 415f, -28f, 290f, 64f);

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static void BuildGameScene(string scenePath, Sprite roundedSprite, Font font)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera(BoardGameUITheme.BgDark);
            CreateEventSystem();

            Canvas canvas = CreateCanvas("GameSceneCanvas");
            GameSceneUIController ctrl = canvas.gameObject.AddComponent<GameSceneUIController>();

            Image fullBg = BoardGameUITheme.CreatePanel("Background", canvas.transform, BoardGameUITheme.BgDark);
            BoardGameUITheme.StretchFill(fullBg.rectTransform);

            Image card = BoardGameUITheme.CreatePanel("GameBoardPanel", canvas.transform, BoardGameUITheme.CardSurface, roundedSprite);
            SetAnchoredRect(card.rectTransform, 0f, 0f, 1080f, 700f);

            Text header = BoardGameUITheme.CreateText(
                "Header", card.transform, "보드게임 씬 (Server-Authoritative 테스트 템플릿)", 32,
                BoardGameUITheme.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold, font);
            SetAnchoredRect(header.rectTransform, 0f, 290f, 980f, 50f);

            ctrl.turnBannerText = BoardGameUITheme.CreateText(
                "TurnBanner", card.transform, "현재 턴 동기화 중...", 28, BoardGameUITheme.AccentAmber,
                TextAnchor.MiddleCenter, FontStyle.Bold, font);
            SetAnchoredRect(ctrl.turnBannerText.rectTransform, 0f, 214f, 980f, 44f);

            // 좌측: 참가자 턴 순서
            Image rosterBox = BoardGameUITheme.CreatePanel("RosterBox", card.transform, BoardGameUITheme.SlotSurface, roundedSprite);
            SetAnchoredRect(rosterBox.rectTransform, -260f, -10f, 440f, 330f);

            Text rosterTitle = BoardGameUITheme.CreateText(
                "RosterTitle", rosterBox.transform, "플레이어 턴 순서", 22, BoardGameUITheme.TextMuted,
                TextAnchor.MiddleLeft, FontStyle.Bold, font);
            SetAnchoredRect(rosterTitle.rectTransform, 0f, 128f, 380f, 34f);

            ctrl.rosterText = BoardGameUITheme.CreateText(
                "RosterText", rosterBox.transform, "-", 23, BoardGameUITheme.TextPrimary,
                TextAnchor.UpperLeft, FontStyle.Normal, font);
            SetAnchoredRect(ctrl.rosterText.rectTransform, 0f, -20f, 380f, 230f);

            // 우측: 서버 권한 주사위 테스트 영역
            Image actionBox = BoardGameUITheme.CreatePanel("DiceActionBox", card.transform, BoardGameUITheme.SlotSurface, roundedSprite);
            SetAnchoredRect(actionBox.rectTransform, 240f, -10f, 480f, 330f);

            ctrl.diceValueText = BoardGameUITheme.CreateText(
                "DiceValueText", actionBox.transform, "주사위 대기 중", 36, BoardGameUITheme.TextPrimary,
                TextAnchor.MiddleCenter, FontStyle.Bold, font);
            SetAnchoredRect(ctrl.diceValueText.rectTransform, 0f, 90f, 420f, 60f);

            ctrl.actionLogText = BoardGameUITheme.CreateText(
                "ActionLogText", actionBox.transform, "호스트와 참가자 모두 동일한 ServerRpc로 주사위를 요청합니다.", 19,
                BoardGameUITheme.TextMuted, TextAnchor.MiddleCenter, FontStyle.Normal, font);
            SetAnchoredRect(ctrl.actionLogText.rectTransform, 0f, 2f, 420f, 80f);

            ctrl.rollDiceButton = BoardGameUITheme.CreateButton(
                "RollDiceButton", actionBox.transform, "주사위 굴리기 (ServerRpc)", BoardGameUITheme.AccentGreen, 22, roundedSprite, font);
            SetAnchoredRect(ctrl.rollDiceButton.GetComponent<RectTransform>(), 0f, -104f, 360f, 64f);

            // 하단 나가기 버튼
            ctrl.abortToMenuButton = BoardGameUITheme.CreateButton(
                "AbortToMenuButton", card.transform, "게임 중단 및 메인 메뉴로 (전원 복귀 테스트)", BoardGameUITheme.DangerRed, 21, roundedSprite, font);
            SetAnchoredRect(ctrl.abortToMenuButton.GetComponent<RectTransform>(), 0f, -264f, 520f, 58f);

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static Canvas CreateCanvas(string name)
        {
            GameObject go = new GameObject(name);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();
            go.AddComponent<BoardGameFontApplier>();
            return canvas;
        }

        private static void CreateCamera(Color bgColor)
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bgColor;
            cam.orthographic = true;
            camGo.AddComponent<AudioListener>();
        }

        private static void CreateEventSystem()
        {
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            esGo.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            esGo.AddComponent<StandaloneInputModule>();
#endif
        }

        private static void SetAnchoredRect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void RegisterScenesInBuildSettings(params string[] scenePaths)
        {
            var scenes = new List<EditorBuildSettingsScene>();
            foreach (string path in scenePaths)
            {
                scenes.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath))
                return;

            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
#endif
