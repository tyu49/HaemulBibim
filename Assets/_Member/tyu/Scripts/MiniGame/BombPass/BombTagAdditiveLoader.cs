using System.Collections;
using System.Collections.Generic;
using HaemulBibim.Board;
using HaemulBibim.Tyu.Board;
using HaemulBibim.Tyu.MiniGame.Roulette;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class BombTagAdditiveLoader : NetworkBehaviour
    {
        [Header("폭탄 돌리기 씬 설정 (F3)")]
        [SerializeField] private string bombTagSceneName = "BombTag";
        [SerializeField] private string bombTagScenePath = "Assets/_Member/tyu/BombTag.unity";
        [SerializeField] private bool allowToggleUnloadWithF3 = true;

        [Header("5초 타이머 씬 설정 (F4)")]
        [SerializeField] private string fiveTimerSceneName = "FiveTimer";
        [SerializeField] private string fiveTimerScenePath = "Assets/_Member/tyu/TImer/FiveTimer.unity";
        [SerializeField] private bool allowToggleUnloadWithF4 = true;

        [Header("일시정지할 보드 매니저 (비워두면 자동 탐색)")]
        [SerializeField] private TyuBoardTurnManager boardTurnManager;
        [SerializeField] private BoardTurnManager baseBoardTurnManager;

        [Header("맵 겹침 방지 오프셋")]
        [SerializeField] private Vector3 stageWorldOffset = new Vector3(0f, 0f, 500f);
        [SerializeField] private Vector3 fiveTimerStageWorldOffset = new Vector3(0f, 0f, 1000f);

        [Header("화면 전환 와이프 설정 (왼쪽 → 오른쪽)")]
        [SerializeField] private float wipeCoverDuration = 0.38f;
        [SerializeField] private float wipeHoldDuration = 0.12f;
        [SerializeField] private float wipeRevealDuration = 0.38f;
        [SerializeField] private Color wipeColor = Color.black;

        [Header("랜덤 미니게임 룰렛 설정 (F5)")]
        [SerializeField] private MiniGameRouletteOverlay rouletteOverlay;
        [SerializeField] private List<MiniGameRouletteEntry> rouletteEntries = new List<MiniGameRouletteEntry>
        {
            new MiniGameRouletteEntry { target = MiniGameTarget.BombTag, displayName = "폭탄 돌리기" },
            new MiniGameRouletteEntry { target = MiniGameTarget.FiveTimer, displayName = "5초 타이머" }
        };

        private readonly List<Behaviour> disabledBoardBehaviours = new List<Behaviour>();
        private readonly List<Renderer> disabledBoardRenderers = new List<Renderer>();
        private readonly List<Collider> disabledBoardColliders = new List<Collider>();
        private readonly HashSet<string> offsetAppliedScenePaths = new HashSet<string>();

        private Scene boardScene;
        private Scene loadedMiniGameScene;
        private MiniGameTarget activeMiniGame = MiniGameTarget.None;
        private MiniGameTarget pendingServerTarget = MiniGameTarget.None;
        private bool serverTransitionInProgress;
        private bool localWipeActive;
        private bool localRouletteActive;
        private bool subscribedSceneEvents;
        private bool baseBoardPaused;
        private double baseBoardPausedAtServerTime;
        private Coroutine coverRoutine;
        private bool subscribedUnitySceneLoaded;

        private Canvas wipeCanvas;
        private RectTransform wipePanelRect;
        private Image wipeImage;

        public bool IsBombTagLoaded =>
            activeMiniGame == MiniGameTarget.BombTag && loadedMiniGameScene.IsValid() && loadedMiniGameScene.isLoaded;
        public bool IsFiveTimerLoaded =>
            activeMiniGame == MiniGameTarget.FiveTimer && loadedMiniGameScene.IsValid() && loadedMiniGameScene.isLoaded;
        public bool IsAnyMiniGameLoaded => loadedMiniGameScene.IsValid() && loadedMiniGameScene.isLoaded;
        public bool IsTransitioning => serverTransitionInProgress || localWipeActive || localRouletteActive;

        private void Awake()
        {
            boardScene = gameObject.scene;
            EnsureWipeOverlay();
            ResolveBoardTurnManager();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            ResolveBoardTurnManager();
            SubscribeNetworkSceneEvents();
            SubscribeUnitySceneLoaded();
        }

        public override void OnNetworkDespawn()
        {
            UnsubscribeUnitySceneLoaded();
            UnsubscribeNetworkSceneEvents();
            if (IsServer)
                SetBoardPaused(false);
            base.OnNetworkDespawn();
        }

        public override void OnDestroy()
        {
            UnsubscribeUnitySceneLoaded();
            base.OnDestroy();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (keyboard.f5Key.wasPressedThisFrame)
            {
                TriggerRandomMiniGame();
                return;
            }

            MiniGameTarget requested = MiniGameTarget.None;
            if (keyboard.f3Key.wasPressedThisFrame)
                requested = MiniGameTarget.BombTag;
            else if (keyboard.f4Key.wasPressedThisFrame)
                requested = MiniGameTarget.FiveTimer;

            if (requested == MiniGameTarget.None)
                return;

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                RequestToggleMiniGameRpc((byte)requested);
                return;
            }

            HandleLocalToggle(requested);
        }

        public void TriggerRandomMiniGame()
        {
            if (IsAnyMiniGameLoaded || HasAnyLoadedMiniGameScene() || IsTransitioning)
                return;

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                RequestStartRouletteRpc();
                return;
            }

            StartCoroutine(LocalRouletteAndLoadRoutine());
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestStartRouletteRpc(RpcParams rpc = default)
        {
            if (!IsServer || serverTransitionInProgress || HasAnyLoadedMiniGameScene())
                return;

            MiniGameTarget selected = PickRandomTarget(out int seed);
            if (selected == MiniGameTarget.None)
                return;

            StartCoroutine(ServerRouletteAndOpenRoutine(selected, seed));
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestToggleBombTagRpc(RpcParams rpc = default)
        {
            ProcessServerToggleRequest(MiniGameTarget.BombTag);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestToggleFiveTimerRpc(RpcParams rpc = default)
        {
            ProcessServerToggleRequest(MiniGameTarget.FiveTimer);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestToggleMiniGameRpc(byte targetId, RpcParams rpc = default)
        {
            ProcessServerToggleRequest((MiniGameTarget)targetId);
        }

        private void ProcessServerToggleRequest(MiniGameTarget requested)
        {
            if (!IsServer || serverTransitionInProgress || requested == MiniGameTarget.None)
                return;

            Scene existingTarget = FindLoadedScene(requested);
            bool isTargetLoaded = existingTarget.IsValid() && existingTarget.isLoaded;

            if (isTargetLoaded)
            {
                if (!CanToggleUnload(requested))
                    return;

                StartCoroutine(ServerCloseMiniGameRoutine(requested, existingTarget));
                return;
            }

            // 다른 미니게임이 이미 열려 있으면 상태 충돌을 막기 위해 무시
            MiniGameTarget other = requested == MiniGameTarget.BombTag
                ? MiniGameTarget.FiveTimer
                : MiniGameTarget.BombTag;
            Scene otherLoaded = FindLoadedScene(other);
            if (otherLoaded.IsValid() && otherLoaded.isLoaded)
                return;

            StartCoroutine(ServerOpenMiniGameRoutine(requested));
        }

        private void HandleLocalToggle(MiniGameTarget requested)
        {
            if (localWipeActive || localRouletteActive)
                return;

            Scene existingTarget = FindLoadedScene(requested);
            bool isTargetLoaded = existingTarget.IsValid() && existingTarget.isLoaded;

            if (isTargetLoaded)
            {
                if (CanToggleUnload(requested))
                    StartCoroutine(LocalUnloadMiniGameRoutine(requested, existingTarget));
                return;
            }

            if (IsAnyMiniGameLoaded)
                return;

            StartCoroutine(LocalLoadMiniGameRoutine(requested));
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BeginRouletteRpc(byte targetId, int seed)
        {
            StartCoroutine(PlayLocalRouletteClientRoutine((MiniGameTarget)targetId, seed));
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BeginWipeCoverRpc(bool opening)
        {
            StopCoverRoutineIfRunning();
            coverRoutine = StartCoroutine(PlayCoverOnlyRoutine());
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void CompleteOpenAndRevealRpc(byte targetId)
        {
            StartCoroutine(CompleteOpenAndRevealRoutine((MiniGameTarget)targetId));
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void CompleteCloseAndRevealRpc()
        {
            StartCoroutine(CompleteCloseAndRevealRoutine());
        }

        private IEnumerator ServerRouletteAndOpenRoutine(MiniGameTarget target, int seed)
        {
            serverTransitionInProgress = true;
            pendingServerTarget = target;
            SetBoardPaused(true);

            // 1. 모든 참가자에게 룰렛 팝업 연출 브로드캐스트
            BeginRouletteRpc((byte)target, seed);
            MiniGameRouletteOverlay overlay = EnsureRouletteOverlay();
            yield return new WaitForSecondsRealtime(overlay.TotalEstimatedDuration + 0.05f);

            // 2. 바운스 강조 직후 왼쪽→오른쪽 검은색 와이프 Cover 시작
            BeginWipeCoverRpc(true);
            yield return new WaitForSecondsRealtime(Mathf.Max(0.05f, wipeCoverDuration) + 0.05f);

            // 3. 서버가 NGO SceneManager로 모든 클라이언트에 Additive 로드
            string sceneName = GetSceneName(target);
            SceneEventProgressStatus status = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
            if (status != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"[BombTagAdditiveLoader] 서버 Additive 로드 실패: {sceneName}, status={status}");
                SetBoardPaused(false);
                CompleteCloseAndRevealRpc();
                pendingServerTarget = MiniGameTarget.None;
                serverTransitionInProgress = false;
            }
        }

        private IEnumerator PlayLocalRouletteClientRoutine(MiniGameTarget target, int seed)
        {
            localRouletteActive = true;
            MiniGameRouletteOverlay overlay = EnsureRouletteOverlay();
            yield return overlay.PlayRouletteRoutine(GetActiveRouletteEntries(), target, seed);
            localRouletteActive = false;
        }

        private IEnumerator LocalRouletteAndLoadRoutine()
        {
            MiniGameTarget selected = PickRandomTarget(out int seed);
            if (selected == MiniGameTarget.None)
                yield break;

            localRouletteActive = true;
            SetBoardPaused(true);

            MiniGameRouletteOverlay overlay = EnsureRouletteOverlay();
            yield return overlay.PlayRouletteRoutine(GetActiveRouletteEntries(), selected, seed);

            localRouletteActive = false;
            yield return LocalLoadMiniGameRoutine(selected);
        }

        private IEnumerator ServerOpenMiniGameRoutine(MiniGameTarget target)
        {
            serverTransitionInProgress = true;
            pendingServerTarget = target;
            SetBoardPaused(true);

            // 1. 모든 참가자에게 왼쪽→오른쪽 검은색 와이프 Cover 시작
            BeginWipeCoverRpc(true);
            yield return new WaitForSecondsRealtime(Mathf.Max(0.05f, wipeCoverDuration) + 0.05f);

            // 2. 서버가 NGO SceneManager로 모든 클라이언트에 Additive 로드
            string sceneName = GetSceneName(target);
            SceneEventProgressStatus status = NetworkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
            if (status != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"[BombTagAdditiveLoader] 서버 Additive 로드 실패: {sceneName}, status={status}");
                SetBoardPaused(false);
                CompleteCloseAndRevealRpc();
                pendingServerTarget = MiniGameTarget.None;
                serverTransitionInProgress = false;
            }
        }

        private IEnumerator ServerCloseMiniGameRoutine(MiniGameTarget target, Scene loadedScene)
        {
            serverTransitionInProgress = true;
            pendingServerTarget = target;

            // 1. 모든 참가자에게 왼쪽→오른쪽 검은색 와이프 Cover 시작
            BeginWipeCoverRpc(false);
            yield return new WaitForSecondsRealtime(Mathf.Max(0.05f, wipeCoverDuration) + 0.05f);

            // 2. 서버가 NGO SceneManager로 모든 클라이언트에서 Additive 언로드
            SceneEventProgressStatus status = NetworkManager.SceneManager.UnloadScene(loadedScene);
            if (status != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"[BombTagAdditiveLoader] 서버 Additive 언로드 실패: {loadedScene.name}, status={status}");
                CompleteOpenAndRevealRpc((byte)target);
                pendingServerTarget = MiniGameTarget.None;
                serverTransitionInProgress = false;
            }
        }

        private void HandleNetworkSceneLoadEventCompleted(
            string sceneName,
            LoadSceneMode loadSceneMode,
            List<ulong> clientsCompleted,
            List<ulong> clientsTimedOut)
        {
            if (!IsServer || loadSceneMode != LoadSceneMode.Additive)
                return;

            MiniGameTarget matched = MatchTargetBySceneName(sceneName);
            if (matched == MiniGameTarget.None)
                return;

            CompleteOpenAndRevealRpc((byte)matched);
            pendingServerTarget = MiniGameTarget.None;
            serverTransitionInProgress = false;
        }

        private void HandleNetworkSceneUnloadEventCompleted(
            string sceneName,
            LoadSceneMode loadSceneMode,
            List<ulong> clientsCompleted,
            List<ulong> clientsTimedOut)
        {
            if (!IsServer)
                return;

            MiniGameTarget matched = MatchTargetBySceneName(sceneName);
            if (matched == MiniGameTarget.None && pendingServerTarget == MiniGameTarget.None)
                return;

            CompleteCloseAndRevealRpc();
            SetBoardPaused(false);
            pendingServerTarget = MiniGameTarget.None;
            serverTransitionInProgress = false;
        }

        private IEnumerator PlayCoverOnlyRoutine()
        {
            localWipeActive = true;
            EnsureWipeOverlay();
            yield return AnimateWipeCover(wipeCoverDuration);
            HideRouletteOverlay();
            coverRoutine = null;
        }

        private void StopCoverRoutineIfRunning()
        {
            if (coverRoutine != null)
            {
                StopCoroutine(coverRoutine);
                coverRoutine = null;
            }
        }

        private IEnumerator CompleteOpenAndRevealRoutine(MiniGameTarget target)
        {
            // Cover 코루틴이 늦게 끝나서 화면을 다시 덮는 경쟁 상태를 방지
            StopCoverRoutineIfRunning();
            HideRouletteOverlay();
            EnsureWipeOverlay();

            // 클라이언트 씬 로드 완료 직후 타이밍 차이를 고려해 최대 1.5초 대기
            float waitElapsed = 0f;
            loadedMiniGameScene = FindLoadedScene(target);
            while ((!loadedMiniGameScene.IsValid() || !loadedMiniGameScene.isLoaded) && waitElapsed < 1.5f)
            {
                waitElapsed += Time.unscaledDeltaTime;
                yield return null;
                loadedMiniGameScene = FindLoadedScene(target);
            }

            if (loadedMiniGameScene.IsValid() && loadedMiniGameScene.isLoaded)
            {
                activeMiniGame = target;
                ApplyStageOffsetOnce(loadedMiniGameScene, GetStageOffset(target));
                SuppressOtherScenes(loadedMiniGameScene);
                EnsureMiniGameSceneDevicesEnabled(loadedMiniGameScene);
                SceneManager.SetActiveScene(loadedMiniGameScene);
            }

            yield return null;
            if (wipeHoldDuration > 0f)
                yield return new WaitForSecondsRealtime(wipeHoldDuration);

            // 로드 완료 후 한 번 더 다른 씬 카메라/오디오/이벤트시스템 중복 방지
            if (loadedMiniGameScene.IsValid() && loadedMiniGameScene.isLoaded)
                SuppressOtherScenes(loadedMiniGameScene);

            yield return AnimateWipeReveal(wipeRevealDuration);
            wipeCanvas.enabled = false;
            localWipeActive = false;
        }

        private IEnumerator CompleteCloseAndRevealRoutine()
        {
            StopCoverRoutineIfRunning();
            HideRouletteOverlay();
            EnsureWipeOverlay();
            if (loadedMiniGameScene.IsValid())
                offsetAppliedScenePaths.Remove(loadedMiniGameScene.path);
            loadedMiniGameScene = default;
            activeMiniGame = MiniGameTarget.None;

            RestoreBoardScene();
            if (boardScene.IsValid() && boardScene.isLoaded)
                SceneManager.SetActiveScene(boardScene);

            yield return null;
            if (wipeHoldDuration > 0f)
                yield return new WaitForSecondsRealtime(wipeHoldDuration);

            yield return AnimateWipeReveal(wipeRevealDuration);
            localWipeActive = false;
        }

        private IEnumerator LocalLoadMiniGameRoutine(MiniGameTarget target)
        {
            localWipeActive = true;
            SetBoardPaused(true);
            EnsureWipeOverlay();
            yield return AnimateWipeCover(wipeCoverDuration);
            HideRouletteOverlay();

            string targetScene = ResolveSceneToLoad(target);
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(targetScene, LoadSceneMode.Additive);
            if (loadOp == null)
            {
                Debug.LogError($"[BombTagAdditiveLoader] '{targetScene}' 씬을 Additive로 로드할 수 없습니다.");
                SetBoardPaused(false);
                yield return AnimateWipeReveal(wipeRevealDuration);
                localWipeActive = false;
                yield break;
            }

            while (!loadOp.isDone)
                yield return null;

            yield return CompleteOpenAndRevealRoutine(target);
        }

        private IEnumerator LocalUnloadMiniGameRoutine(MiniGameTarget target, Scene loadedScene)
        {
            localWipeActive = true;
            EnsureWipeOverlay();
            yield return AnimateWipeCover(wipeCoverDuration);

            if (loadedScene.IsValid() && loadedScene.isLoaded)
            {
                offsetAppliedScenePaths.Remove(loadedScene.path);
                AsyncOperation unloadOp = SceneManager.UnloadSceneAsync(loadedScene);
                if (unloadOp != null)
                {
                    while (!unloadOp.isDone)
                        yield return null;
                }
            }

            yield return CompleteCloseAndRevealRoutine();
            SetBoardPaused(false);
        }

        private void SubscribeNetworkSceneEvents()
        {
            if (!IsServer || subscribedSceneEvents || NetworkManager == null || NetworkManager.SceneManager == null)
                return;

            NetworkManager.SceneManager.OnLoadEventCompleted += HandleNetworkSceneLoadEventCompleted;
            NetworkManager.SceneManager.OnUnloadEventCompleted += HandleNetworkSceneUnloadEventCompleted;
            subscribedSceneEvents = true;
        }

        private void UnsubscribeNetworkSceneEvents()
        {
            if (!subscribedSceneEvents || NetworkManager == null || NetworkManager.SceneManager == null)
                return;

            NetworkManager.SceneManager.OnLoadEventCompleted -= HandleNetworkSceneLoadEventCompleted;
            NetworkManager.SceneManager.OnUnloadEventCompleted -= HandleNetworkSceneUnloadEventCompleted;
            subscribedSceneEvents = false;
        }

        private void SubscribeUnitySceneLoaded()
        {
            if (subscribedUnitySceneLoaded)
                return;

            SceneManager.sceneLoaded += HandleLocalSceneLoaded;
            subscribedUnitySceneLoaded = true;
        }

        private void UnsubscribeUnitySceneLoaded()
        {
            if (!subscribedUnitySceneLoaded)
                return;

            SceneManager.sceneLoaded -= HandleLocalSceneLoaded;
            subscribedUnitySceneLoaded = false;
        }

        private void HandleLocalSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Additive || !scene.IsValid() || !scene.isLoaded)
                return;

            MiniGameTarget matched = MatchTargetBySceneName(scene.name);
            if (matched == MiniGameTarget.None)
                matched = MatchTargetBySceneName(scene.path);
            if (matched == MiniGameTarget.None)
                return;

            // Additive 씬이 로드된 즉시 오프셋과 보드 억제를 적용해 중복 경고 및 인트로 카메라 좌표 이탈을 방지
            loadedMiniGameScene = scene;
            activeMiniGame = matched;
            ApplyStageOffsetOnce(scene, GetStageOffset(matched));
            SuppressOtherScenes(scene);
            EnsureMiniGameSceneDevicesEnabled(scene);
            SceneManager.SetActiveScene(scene);
        }

        private void ResolveBoardTurnManager()
        {
            if (boardTurnManager == null)
                boardTurnManager = FindAnyObjectByType<TyuBoardTurnManager>();
            if (baseBoardTurnManager == null)
                baseBoardTurnManager = FindAnyObjectByType<BoardTurnManager>();
        }

        private void SetBoardPaused(bool paused)
        {
            ResolveBoardTurnManager();
            if (boardTurnManager != null)
                boardTurnManager.SetPaused(paused);

            if (baseBoardTurnManager != null && baseBoardTurnManager.IsSpawned && baseBoardTurnManager.IsServer && baseBoardPaused != paused)
            {
                baseBoardPaused = paused;
                if (paused)
                {
                    baseBoardPausedAtServerTime = NetworkManager.ServerTime.Time;
                    baseBoardTurnManager.enabled = false;
                }
                else
                {
                    double pausedDuration = System.Math.Max(0d, NetworkManager.ServerTime.Time - baseBoardPausedAtServerTime);
                    baseBoardTurnManager.Deadline.Value += pausedDuration;
                    baseBoardTurnManager.enabled = true;
                }
            }
        }

        private void ApplyStageOffsetOnce(Scene scene, Vector3 offset)
        {
            if (offset.sqrMagnitude <= 0.0001f)
                return;

            if (!offsetAppliedScenePaths.Add(scene.path))
                return;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root == null)
                    continue;

                if (root.GetComponent<Canvas>() != null || root.GetComponent<EventSystem>() != null)
                    continue;

                root.transform.position += offset;
            }

            Physics.SyncTransforms();
        }

        private void EnsureWipeOverlay()
        {
            if (wipeCanvas != null && wipePanelRect != null && wipeImage != null)
                return;

            GameObject canvasObj = new GameObject("TransitionWipeCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObj.transform.SetParent(transform, false);

            wipeCanvas = canvasObj.GetComponent<Canvas>();
            wipeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            wipeCanvas.sortingOrder = 9999;

            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject panelObj = new GameObject("WipePanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panelObj.transform.SetParent(canvasObj.transform, false);

            wipePanelRect = panelObj.GetComponent<RectTransform>();
            wipePanelRect.anchorMin = new Vector2(0f, 0f);
            wipePanelRect.anchorMax = new Vector2(0f, 1f);
            wipePanelRect.pivot = new Vector2(0f, 0.5f);
            wipePanelRect.offsetMin = Vector2.zero;
            wipePanelRect.offsetMax = Vector2.zero;

            wipeImage = panelObj.GetComponent<Image>();
            wipeImage.color = wipeColor;
            wipeImage.raycastTarget = true;

            wipeCanvas.enabled = false;
        }

        private IEnumerator AnimateWipeCover(float duration)
        {
            wipeCanvas.enabled = true;
            wipeImage.color = wipeColor;

            float elapsed = 0f;
            float safeDuration = Mathf.Max(0.05f, duration);
            while (elapsed < safeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / safeDuration);
                float eased = EaseInOutCubic(t);
                wipePanelRect.anchorMin = new Vector2(0f, 0f);
                wipePanelRect.anchorMax = new Vector2(eased, 1f);
                wipePanelRect.offsetMin = Vector2.zero;
                wipePanelRect.offsetMax = Vector2.zero;
                yield return null;
            }

            wipePanelRect.anchorMin = new Vector2(0f, 0f);
            wipePanelRect.anchorMax = new Vector2(1f, 1f);
            wipePanelRect.offsetMin = Vector2.zero;
            wipePanelRect.offsetMax = Vector2.zero;
        }

        private IEnumerator AnimateWipeReveal(float duration)
        {
            wipeCanvas.enabled = true;
            wipeImage.color = wipeColor;

            float elapsed = 0f;
            float safeDuration = Mathf.Max(0.05f, duration);
            while (elapsed < safeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / safeDuration);
                float eased = EaseInOutCubic(t);
                wipePanelRect.anchorMin = new Vector2(eased, 0f);
                wipePanelRect.anchorMax = new Vector2(1f, 1f);
                wipePanelRect.offsetMin = Vector2.zero;
                wipePanelRect.offsetMax = Vector2.zero;
                yield return null;
            }

            wipePanelRect.anchorMin = new Vector2(1f, 0f);
            wipePanelRect.anchorMax = new Vector2(1f, 1f);
            wipePanelRect.offsetMin = Vector2.zero;
            wipePanelRect.offsetMax = Vector2.zero;
            wipeCanvas.enabled = false;
        }

        private static float EaseInOutCubic(float t)
        {
            return t < 0.5f
                ? 4f * t * t * t
                : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }

        private void SuppressOtherScenes(Scene activeMiniScene)
        {
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                Scene candidate = SceneManager.GetSceneAt(s);
                if (!candidate.IsValid() || !candidate.isLoaded || candidate == activeMiniScene)
                    continue;

                SuppressSceneObjects(candidate);
            }
        }

        private void EnsureMiniGameSceneDevicesEnabled(Scene miniScene)
        {
            if (!miniScene.IsValid() || !miniScene.isLoaded)
                return;

            foreach (GameObject root in miniScene.GetRootGameObjects())
            {
                if (root == null)
                    continue;

                foreach (Camera cam in root.GetComponentsInChildren<Camera>(true))
                {
                    if (!cam.enabled)
                        cam.enabled = true;
                }

                foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true))
                {
                    if (!listener.enabled)
                        listener.enabled = true;
                }
            }
        }

        private void SuppressBoardScene()
        {
            if (!boardScene.IsValid() || !boardScene.isLoaded)
                return;

            SuppressSceneObjects(boardScene);
        }

        private void SuppressSceneObjects(Scene targetScene)
        {
            GameObject[] roots = targetScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root == null || root == gameObject)
                    continue;

                foreach (Camera cam in root.GetComponentsInChildren<Camera>(false))
                    DisableBehaviour(cam);

                foreach (Light light in root.GetComponentsInChildren<Light>(false))
                    DisableBehaviour(light);

                foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(false))
                    DisableBehaviour(listener);

                foreach (EventSystem es in root.GetComponentsInChildren<EventSystem>(false))
                    DisableBehaviour(es);

                foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(false))
                    DisableBehaviour(canvas);

                // 백그라운드 보드 게임의 Space(주사위 굴리기) 입력 및 카메라 제어 컴포넌트 일시 비활성화
                foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(false))
                {
                    if (mb == null || mb == this || mb == boardTurnManager || mb == baseBoardTurnManager)
                        continue;

                    string typeName = mb.GetType().Name;
                    if (typeName == "BoardTurnHud"
                        || typeName == "TyuBoardTurnHud"
                        || typeName == "BoardTurnView"
                        || typeName == "TyuBoardTurnView"
                        || typeName == "BoardFreeCamera"
                        || typeName == "TyuBoardFreeCamera"
                        || typeName == "TurnSceneUIController")
                    {
                        DisableBehaviour(mb);
                    }
                }

                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(false))
                {
                    if (renderer.enabled)
                    {
                        renderer.enabled = false;
                        disabledBoardRenderers.Add(renderer);
                    }
                }

                foreach (Collider col in root.GetComponentsInChildren<Collider>(false))
                {
                    if (col.enabled)
                    {
                        col.enabled = false;
                        disabledBoardColliders.Add(col);
                    }
                }
            }
        }

        private void DisableBehaviour(Behaviour behaviour)
        {
            if (behaviour != null && behaviour.enabled)
            {
                behaviour.enabled = false;
                disabledBoardBehaviours.Add(behaviour);
            }
        }

        private void RestoreBoardScene()
        {
            for (int i = 0; i < disabledBoardBehaviours.Count; i++)
            {
                if (disabledBoardBehaviours[i] != null)
                    disabledBoardBehaviours[i].enabled = true;
            }
            disabledBoardBehaviours.Clear();

            for (int i = 0; i < disabledBoardRenderers.Count; i++)
            {
                if (disabledBoardRenderers[i] != null)
                    disabledBoardRenderers[i].enabled = true;
            }
            disabledBoardRenderers.Clear();

            for (int i = 0; i < disabledBoardColliders.Count; i++)
            {
                if (disabledBoardColliders[i] != null)
                    disabledBoardColliders[i].enabled = true;
            }
            disabledBoardColliders.Clear();
        }

        private bool CanToggleUnload(MiniGameTarget target)
        {
            return target switch
            {
                MiniGameTarget.BombTag => allowToggleUnloadWithF3,
                MiniGameTarget.FiveTimer => allowToggleUnloadWithF4,
                _ => false
            };
        }

        private string GetSceneName(MiniGameTarget target)
        {
            return target switch
            {
                MiniGameTarget.BombTag => !string.IsNullOrEmpty(bombTagSceneName) ? bombTagSceneName : "BombTag",
                MiniGameTarget.FiveTimer => !string.IsNullOrEmpty(fiveTimerSceneName) ? fiveTimerSceneName : "FiveTimer",
                _ => string.Empty
            };
        }

        private string GetScenePath(MiniGameTarget target)
        {
            return target switch
            {
                MiniGameTarget.BombTag => bombTagScenePath,
                MiniGameTarget.FiveTimer => fiveTimerScenePath,
                _ => string.Empty
            };
        }

        private Vector3 GetStageOffset(MiniGameTarget target)
        {
            return target switch
            {
                MiniGameTarget.BombTag => stageWorldOffset,
                MiniGameTarget.FiveTimer => fiveTimerStageWorldOffset,
                _ => Vector3.zero
            };
        }

        private MiniGameTarget MatchTargetBySceneName(string loadedName)
        {
            if (IsSceneMatch(loadedName, bombTagSceneName, bombTagScenePath))
                return MiniGameTarget.BombTag;

            if (IsSceneMatch(loadedName, fiveTimerSceneName, fiveTimerScenePath))
                return MiniGameTarget.FiveTimer;

            return MiniGameTarget.None;
        }

        private static bool IsSceneMatch(string loadedName, string targetName, string targetPath)
        {
            return string.Equals(loadedName, targetName, System.StringComparison.OrdinalIgnoreCase)
                   || string.Equals(loadedName, targetPath, System.StringComparison.OrdinalIgnoreCase);
        }

        private Scene FindLoadedScene(MiniGameTarget target)
        {
            string targetPath = GetScenePath(target);
            if (!string.IsNullOrEmpty(targetPath))
            {
                Scene byPath = SceneManager.GetSceneByPath(targetPath);
                if (byPath.IsValid() && byPath.isLoaded)
                    return byPath;
            }

            string targetName = GetSceneName(target);
            if (!string.IsNullOrEmpty(targetName))
            {
                Scene byName = SceneManager.GetSceneByName(targetName);
                if (byName.IsValid() && byName.isLoaded)
                    return byName;
            }

            return default;
        }

        private MiniGameRouletteOverlay EnsureRouletteOverlay()
        {
            if (rouletteOverlay == null)
                rouletteOverlay = GetComponent<MiniGameRouletteOverlay>();

            if (rouletteOverlay == null)
                rouletteOverlay = gameObject.AddComponent<MiniGameRouletteOverlay>();

            return rouletteOverlay;
        }

        private void HideRouletteOverlay()
        {
            if (rouletteOverlay != null)
                rouletteOverlay.HideImmediate();
            localRouletteActive = false;
        }

        private IReadOnlyList<MiniGameRouletteEntry> GetActiveRouletteEntries()
        {
            if (rouletteEntries == null || rouletteEntries.Count == 0)
            {
                rouletteEntries = new List<MiniGameRouletteEntry>
                {
                    new MiniGameRouletteEntry { target = MiniGameTarget.BombTag, displayName = "폭탄 돌리기" },
                    new MiniGameRouletteEntry { target = MiniGameTarget.FiveTimer, displayName = "5초 타이머" }
                };
            }

            return rouletteEntries;
        }

        private MiniGameTarget PickRandomTarget(out int seed)
        {
            IReadOnlyList<MiniGameRouletteEntry> entries = GetActiveRouletteEntries();
            seed = Random.Range(1, int.MaxValue);
            if (entries.Count == 0)
                return MiniGameTarget.None;

            int index = Random.Range(0, entries.Count);
            return entries[index].target;
        }

        private bool HasAnyLoadedMiniGameScene()
        {
            Scene bombScene = FindLoadedScene(MiniGameTarget.BombTag);
            if (bombScene.IsValid() && bombScene.isLoaded)
                return true;

            Scene timerScene = FindLoadedScene(MiniGameTarget.FiveTimer);
            return timerScene.IsValid() && timerScene.isLoaded;
        }

        private string ResolveSceneToLoad(MiniGameTarget target)
        {
            string targetPath = GetScenePath(target);
            if (!string.IsNullOrEmpty(targetPath) && SceneUtility.GetBuildIndexByScenePath(targetPath) >= 0)
                return targetPath;

            return GetSceneName(target);
        }
    }
}
