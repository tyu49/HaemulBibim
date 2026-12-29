using System;
using System.Collections;
using System.Collections.Generic;
using BoardGameRelayLobby;
using HaemulBibim.Board;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HaemulBibim.Tyu.FinalResult
{
    public enum CyberConcertDanceType
    {
        VictoryRide,
        TakeTheL,
        SixSeven,
        Breakdance,
        Twerk,
        BadChallenge,
        HipThrust,
        Headspin,
        Dolphin,
        KungFuCat,
        SigmaFace,
        PlankGroove
    }

    public enum CyberConcertAudioCue
    {
        BlackoutStart,
        DollyStart,
        LoserSpotlightOn,
        WinnerDrumrollStart,
        WinnerSpotlightBurst,
        DomeFinaleLightsUp,
        PyroBurst,
        PyroFountainSizzle,
        EmoteUiOpened,
        EmoteDancePicked,
        CutsceneStopped
    }

    public sealed class CyberConcertCutsceneController : MonoBehaviour
    {
        // EmoteCatalog.asset 순서와 1:1 일치
        private static readonly string[] DanceStateNames =
        {
            "VictoryRide",
            "TakeTheL",
            "SixSeven",
            "Breakdance",
            "Twerk",
            "BadChallenge",
            "HipThrust",
            "Headspin",
            "Dolphin",
            "KungFuCat",
            "SigmaFace",
            "PlankGroove"
        };

        [Header("필수 참조")]
        [SerializeField] private Camera cutsceneCamera;
        [SerializeField] private CyberConcertStageLayout stageLayout;
        [SerializeField] private Light domeMainLight;
        [SerializeField] private Mesh beamConeMesh;
        [SerializeField] private Material loserBeamMaterial;
        [SerializeField] private Material winnerCenterBeamMaterial;
        [SerializeField] private Material winnerSideBeamMaterial;
        [SerializeField] private EmoteCatalog emoteCatalog;
        [SerializeField] private Sprite emoteRoundedSprite;
        [SerializeField] private CyberConcertEmoteSelectorUI emoteSelectorUi;
        [SerializeField] private CyberConcertActionMenuUI actionMenuUi;
        [SerializeField] private CyberConcertPyrotechnics pyrotechnics;
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        [Header("기존 상시 조명/빛줄기 (컷씬 시작 시 숨김 처리)")]
        [SerializeField] private GameObject[] staticSpotLightsAndBeams;

        [Header("암전 시 밝기 조절 대상 (CombinedStaticVenue 하위)")]
        [SerializeField] private Renderer[] dimmableVenueRenderers;

        [Header("1단계: 스탠드→아레나 바닥 따라 하강 후 패배자 공개 정지 구도")]
        [SerializeField] private bool playOnStart = true;
        [SerializeField] private Vector3 pathStartStandTop = new Vector3(0f, 9.4f, -25.8f);
        [SerializeField] private Vector3 pathControlLowerStand = new Vector3(0f, 4.8f, -20.8f);
        [SerializeField] private Vector3 pathControlArenaEntry = new Vector3(0f, 3.25f, -13.2f);
        [SerializeField] private Vector3 pathFinalStageStop = new Vector3(0f, 3.25f, -3.6f);
        [SerializeField] private Vector3 dollyLookTarget = new Vector3(0f, 2.8f, 10.2f);
        [SerializeField] private float cameraFinalPitchDegrees = -1.5f;
        [SerializeField] private float cameraFov = 54f;
        [SerializeField] private float preDollyDarkHold = 0.65f;
        [SerializeField] private float dollyDuration = 4.2f;
        [SerializeField] private float postDollyPause = 0.55f;

        [Header("2단계: 마지막 1위 발표 하이 앵글 구도 (뒤로 빠지며 내려다봄)")]
        [SerializeField] private Vector3 winnerFinaleCamPos = new Vector3(0f, 7.8f, -5.8f);
        [SerializeField] private float winnerFinaleCamPitch = 20.0f;
        [SerializeField] private float winnerFinaleCamFov = 54f;
        [SerializeField] private float winnerCameraMoveDuration = 1.15f;

        [Header("암전 및 점등 밝기")]
        [SerializeField, Range(0f, 1f)] private float blackoutVenueMultiplier = 0.04f;
        [SerializeField, Range(0f, 1f)] private float blackoutAmbientMultiplier = 0.04f;
        [SerializeField, Range(0f, 1f)] private float blackoutCrowdMultiplier = 0.08f;
        [SerializeField, Range(0f, 1f)] private float blackoutStickMultiplier = 0.14f;
        [SerializeField] private float blackoutMainLightIntensity = 0.02f;
        [SerializeField] private float finaleMainLightIntensity = 0.90f;
        [SerializeField] private float finaleVenueMultiplier = 1.0f;
        [SerializeField] private float winnerDarkSpotHold = 0.65f;

        [Header("순차 스포트라이트 공개 타이밍")]
        [SerializeField] private float loserRevealInterval = 0.95f;
        [SerializeField] private float winnerRevealDelay = 1.45f;
        [SerializeField] private float loserSpotIntensity = 135f;
        [SerializeField] private float winnerSpotIntensity = 195f;

        [Header("춤 및 1등 본인 권한 설정")]
        [SerializeField] private CyberConcertDanceType loserCommonDance = CyberConcertDanceType.SixSeven;
        [SerializeField] private CyberConcertDanceType winnerSelectedDance = CyberConcertDanceType.VictoryRide;
        [SerializeField] private bool isLocalPlayerWinner = true;

        private readonly List<GameObject> runtimeSpotObjects = new List<GameObject>(16);
        private readonly List<Color> originalVenueColors = new List<Color>(16);

        private MaterialPropertyBlock dimBlock;
        private Color originalAmbientSky;
        private Color originalAmbientEquator;
        private Color originalAmbientGround;
        private Color originalFogColor;
        private bool cachedEnvironment;
        private Coroutine activeCutscene;
        private bool winnerRevealed;
        private bool localRematchAgreed;
        private int rematchAgreedCount;
        private int rematchTotalCount;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int CrowdDimGlobalId = Shader.PropertyToID("_CyberDomeCrowdDim");
        private static readonly int StickDimGlobalId = Shader.PropertyToID("_CyberDomeStickDim");

        public CyberConcertDanceType WinnerSelectedDance => winnerSelectedDance;
        public bool IsWinnerRevealed => winnerRevealed;
        public bool IsLocalPlayerWinner => isLocalPlayerWinner;
        public float WinnerRevealDelay => winnerRevealDelay;

        public event Action<int, string> LocalWinnerDancePicked;
        public event Action<CyberConcertAudioCue, int> AudioCueTriggered;
        public event Action<bool> LocalRematchVoteToggled;
        public event Action AllPlayersAgreedRematch;

        private void Awake()
        {
            dimBlock = new MaterialPropertyBlock();
            ResolveReferences();
            CacheOriginalEnvironment();
        }

        private void OnEnable()
        {
            ResolveReferences();
            if (pyrotechnics != null)
            {
                pyrotechnics.PyroBurstTriggered -= HandlePyroBurst;
                pyrotechnics.PyroFountainStarted -= HandlePyroFountain;
                pyrotechnics.PyroBurstTriggered += HandlePyroBurst;
                pyrotechnics.PyroFountainStarted += HandlePyroFountain;
            }
        }

        private void OnDisable()
        {
            if (pyrotechnics != null)
            {
                pyrotechnics.PyroBurstTriggered -= HandlePyroBurst;
                pyrotechnics.PyroFountainStarted -= HandlePyroFountain;
            }
        }

        private void HandlePyroBurst(int index)
        {
            AudioCueTriggered?.Invoke(CyberConcertAudioCue.PyroBurst, index);
        }

        private void HandlePyroFountain()
        {
            AudioCueTriggered?.Invoke(CyberConcertAudioCue.PyroFountainSizzle, 0);
        }

        private void Start()
        {
            if (playOnStart)
                PlayCutscene();
        }

        private void OnDestroy()
        {
            CleanupRuntimeObjects();
            RestoreOriginalEnvironment();
        }

        public void ConfigureWinnerAuthority(ulong winnerClientId)
        {
            NetworkManager nm = NetworkManager.Singleton;
            isLocalPlayerWinner = nm == null || !nm.IsListening || nm.LocalClientId == winnerClientId;
            if (!isLocalPlayerWinner && emoteSelectorUi != null)
                emoteSelectorUi.Hide();
        }

        public void ConfigureWinnerAuthority(bool localIsWinner)
        {
            isLocalPlayerWinner = localIsWinner;
            if (!isLocalPlayerWinner && emoteSelectorUi != null)
                emoteSelectorUi.Hide();
        }

        public void SetRematchVoteState(int agreedCount, int totalCount)
        {
            rematchTotalCount = Mathf.Max(1, totalCount);
            rematchAgreedCount = Mathf.Clamp(agreedCount, 0, rematchTotalCount);
            actionMenuUi?.UpdateRematchCount(rematchAgreedCount, rematchTotalCount, localRematchAgreed);

            if (rematchAgreedCount >= rematchTotalCount)
                AllPlayersAgreedRematch?.Invoke();
        }

        public void PlayCutscene()
        {
            if (activeCutscene != null)
                StopCoroutine(activeCutscene);

            ResolveReferences();
            CacheOriginalEnvironment();
            CleanupRuntimeObjects();
            activeCutscene = StartCoroutine(CutsceneSequenceRoutine());
        }

        public void ApplySyncedWinnerDance(string stateName, int catalogIndex = -1)
        {
            if (catalogIndex >= 0 && catalogIndex < DanceStateNames.Length)
                winnerSelectedDance = (CyberConcertDanceType)catalogIndex;

            if (stageLayout != null && stageLayout.WinnerSlot != null && winnerRevealed)
                PlayStateOnSlot(stageLayout.WinnerSlot, stateName, crossFade: 0.2f);

            if (emoteSelectorUi != null && catalogIndex >= 0)
                emoteSelectorUi.SetSelectedIndex(catalogIndex);
        }

        public void PreviewCameraAtFinalStop()
        {
            ResolveReferences();
            if (cutsceneCamera == null)
                return;

            cutsceneCamera.transform.SetPositionAndRotation(
                pathFinalStageStop,
                Quaternion.Euler(cameraFinalPitchDegrees, 0f, 0f));
            cutsceneCamera.fieldOfView = cameraFov;
        }

        public void PreviewCameraAtWinnerFinale()
        {
            ResolveReferences();
            if (cutsceneCamera == null)
                return;

            cutsceneCamera.transform.SetPositionAndRotation(
                winnerFinaleCamPos,
                Quaternion.Euler(winnerFinaleCamPitch, 0f, 0f));
            cutsceneCamera.fieldOfView = winnerFinaleCamFov;
        }

        private void PickWinnerDanceByIndex(int index, bool notifyEvent)
        {
            string stateName;
            if (emoteCatalog != null && index >= 0 && index < emoteCatalog.Count)
                stateName = emoteCatalog[index].state;
            else
                stateName = DanceStateNames[Mathf.Clamp(index, 0, DanceStateNames.Length - 1)];

            ApplySyncedWinnerDance(stateName, index);
            if (notifyEvent)
            {
                AudioCueTriggered?.Invoke(CyberConcertAudioCue.EmoteDancePicked, index);
                LocalWinnerDancePicked?.Invoke(index, stateName);
            }
        }

        private static Vector3 EvaluateCubicBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float u = 1f - t;
            float tt = t * t;
            float uu = u * u;
            return (uu * u) * p0 + (3f * uu * t) * p1 + (3f * u * tt) * p2 + (tt * t) * p3;
        }

        private Quaternion ComputeCameraRotationAlongPath(Vector3 pos, float t)
        {
            Quaternion lookStage = Quaternion.LookRotation((dollyLookTarget - pos).normalized, Vector3.up);
            Quaternion finalRot = Quaternion.Euler(cameraFinalPitchDegrees, 0f, 0f);
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.60f, 1.0f, t));
            return Quaternion.Slerp(lookStage, finalRot, blend);
        }

        private IEnumerator CutsceneSequenceRoutine()
        {
            winnerRevealed = false;
            if (stageLayout != null)
                stageLayout.ApplyFormation(stageLayout.PlayerCount);

            // 1) 완전 암전 상태 초기화: 무대 불 끄고 돔 전체 어둡게 + 모든 플레이어 숨김
            pyrotechnics?.StopAndClear();
            ApplyBlackoutState();
            SetAllStageParticipantsVisible(false);
            AudioCueTriggered?.Invoke(CyberConcertAudioCue.BlackoutStart, 0);

            if (cutsceneCamera != null)
            {
                cutsceneCamera.fieldOfView = cameraFov;
                cutsceneCamera.transform.SetPositionAndRotation(
                    pathStartStandTop,
                    ComputeCameraRotationAlongPath(pathStartStandTop, 0f));
            }

            if (preDollyDarkHold > 0f)
                yield return new WaitForSeconds(preDollyDarkHold);

            // 2) 2층 스탠드 맨 뒤에서 바닥(스탠드 경사 → 아레나 평지)과 일정 높이 차 유지하며 활강 후 정지
            AudioCueTriggered?.Invoke(CyberConcertAudioCue.DollyStart, 0);
            float elapsed = 0f;
            float dur = Mathf.Max(0.2f, dollyDuration);
            Quaternion finalRot = Quaternion.Euler(cameraFinalPitchDegrees, 0f, 0f);

            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float eased = t * t * t * (t * (6f * t - 15f) + 10f);
                Vector3 pos = EvaluateCubicBezier(pathStartStandTop, pathControlLowerStand, pathControlArenaEntry, pathFinalStageStop, eased);
                Quaternion rot = ComputeCameraRotationAlongPath(pos, eased);

                if (cutsceneCamera != null)
                    cutsceneCamera.transform.SetPositionAndRotation(pos, rot);
                yield return null;
            }

            if (cutsceneCamera != null)
                cutsceneCamera.transform.SetPositionAndRotation(pathFinalStageStop, finalRot);

            if (postDollyPause > 0f)
                yield return new WaitForSeconds(postDollyPause);

            // 3) 돔 어둠을 유지한 채 꼴등부터 2등까지 차례대로 스포트라이트 공개 + 공통 루프 춤
            if (stageLayout != null && stageLayout.LoserSlots != null)
            {
                var activeLosers = new List<Transform>(3);
                for (int i = 0; i < stageLayout.LoserSlots.Length; i++)
                {
                    Transform slot = stageLayout.LoserSlots[i];
                    if (slot != null && slot.gameObject.activeInHierarchy)
                        activeLosers.Add(slot);
                }

                string loserState = DanceStateNames[(int)loserCommonDance];
                int revealStep = 0;
                for (int idx = activeLosers.Count - 1; idx >= 0; idx--)
                {
                    Transform loserSlot = activeLosers[idx];
                    SpawnSpotlightRig(
                        $"LoserRevealSpot_{idx + 2}",
                        origin: loserSlot.position + new Vector3(0f, 9.6f, -3.2f),
                        target: loserSlot.position + Vector3.up * 0.55f,
                        beamScale: new Vector3(0.32f, 0.32f, 1.08f),
                        beamMat: loserBeamMaterial,
                        lightColor: new Color(0.55f, 0.92f, 1.0f),
                        lightIntensity: loserSpotIntensity,
                        spotAngle: 22f);

                    SetSlotVisible(loserSlot, true);
                    PlayStateOnSlot(loserSlot, loserState, crossFade: 0f);
                    AudioCueTriggered?.Invoke(CyberConcertAudioCue.LoserSpotlightOn, revealStep);
                    revealStep++;

                    yield return new WaitForSeconds(Mathf.Max(0.2f, loserRevealInterval));
                }
            }

            // 4) 마지막 1위 발표: 두구두구 드럼롤 후 하이 앵글 이동 + 3개 스포트라이트 공개!
            if (winnerRevealDelay > 0f)
            {
                AudioCueTriggered?.Invoke(CyberConcertAudioCue.WinnerDrumrollStart, 0);
                yield return new WaitForSeconds(winnerRevealDelay);
            }

            if (stageLayout != null && stageLayout.WinnerSlot != null)
            {
                Transform winnerSlot = stageLayout.WinnerSlot;
                Vector3 winnerTarget = winnerSlot.position + Vector3.up * 0.6f;

                // 1등 전용 스포트라이트 3개 (정중앙 골드 1개 + 좌/우 사선 교차 시안 2개)
                SpawnSpotlightRig(
                    "WinnerSpot_Center",
                    origin: winnerSlot.position + new Vector3(0f, 10.6f, -4.4f),
                    target: winnerTarget,
                    beamScale: new Vector3(0.42f, 0.42f, 1.12f),
                    beamMat: winnerCenterBeamMaterial,
                    lightColor: new Color(1.0f, 0.96f, 0.80f),
                    lightIntensity: winnerSpotIntensity,
                    spotAngle: 26f);

                SpawnSpotlightRig(
                    "WinnerSpot_Left",
                    origin: winnerSlot.position + new Vector3(-13.5f, 9.6f, -7.2f),
                    target: winnerTarget,
                    beamScale: new Vector3(0.46f, 0.46f, 1.08f),
                    beamMat: winnerSideBeamMaterial != null ? winnerSideBeamMaterial : loserBeamMaterial,
                    lightColor: new Color(0.35f, 0.95f, 1.0f),
                    lightIntensity: winnerSpotIntensity * 0.72f,
                    spotAngle: 24f);

                SpawnSpotlightRig(
                    "WinnerSpot_Right",
                    origin: winnerSlot.position + new Vector3(13.5f, 9.6f, -7.2f),
                    target: winnerTarget,
                    beamScale: new Vector3(0.46f, 0.46f, 1.08f),
                    beamMat: winnerSideBeamMaterial != null ? winnerSideBeamMaterial : loserBeamMaterial,
                    lightColor: new Color(0.35f, 0.95f, 1.0f),
                    lightIntensity: winnerSpotIntensity * 0.72f,
                    spotAngle: 24f);

                SetSlotVisible(winnerSlot, true);
                PlayStateOnSlot(winnerSlot, DanceStateNames[(int)winnerSelectedDance], crossFade: 0f);
                winnerRevealed = true;
                AudioCueTriggered?.Invoke(CyberConcertAudioCue.WinnerSpotlightBurst, 0);
                pyrotechnics?.TriggerFinalePyro();
            }

            // 1등 공개와 함께 뒤로 빠지며 내려다보는 하이 앵글로 카메라 부드럽게 이동
            StartCoroutine(MoveCameraToWinnerFinaleRoutine());

            // 어둠 속에서 3개 스포트라이트 임팩트를 잠깐 보여준 뒤 돔 전체 점등
            if (winnerDarkSpotHold > 0f)
                yield return new WaitForSeconds(winnerDarkSpotHold);

            AudioCueTriggered?.Invoke(CyberConcertAudioCue.DomeFinaleLightsUp, 0);
            yield return StartCoroutine(FadeVenueLightsRoutine(0.75f));

            // 춤 선택 UI는 1등 본인(해당 플레이어) 화면에서만 표시 (인게임 EmotePanel 스타일)
            if (isLocalPlayerWinner && emoteSelectorUi != null && emoteCatalog != null)
            {
                AudioCueTriggered?.Invoke(CyberConcertAudioCue.EmoteUiOpened, 0);
                emoteSelectorUi.Show(
                    emoteCatalog,
                    emoteRoundedSprite,
                    (int)winnerSelectedDance,
                    (idx, stateName) => PickWinnerDanceByIndex(idx, notifyEvent: true));
            }

            // 우측 하단 나가기 / 다시하기 버튼은 모든 플레이어 화면에 표시
            if (actionMenuUi != null)
            {
                rematchTotalCount = ResolveTotalPlayerCount();
                actionMenuUi.Show(
                    rematchAgreedCount,
                    rematchTotalCount,
                    localRematchAgreed,
                    HandleExitClicked,
                    HandleRematchClicked);
            }

            activeCutscene = null;
        }

        private void HandleRematchClicked()
        {
            localRematchAgreed = !localRematchAgreed;
            rematchTotalCount = ResolveTotalPlayerCount();
            rematchAgreedCount = Mathf.Clamp(rematchAgreedCount + (localRematchAgreed ? 1 : -1), 0, rematchTotalCount);

            actionMenuUi?.UpdateRematchCount(rematchAgreedCount, rematchTotalCount, localRematchAgreed);
            AudioCueTriggered?.Invoke(CyberConcertAudioCue.EmoteDancePicked, 0);
            LocalRematchVoteToggled?.Invoke(localRematchAgreed);

            if (rematchTotalCount > 0 && rematchAgreedCount >= rematchTotalCount)
                AllPlayersAgreedRematch?.Invoke();
        }

        private void HandleExitClicked()
        {
            if (RelaySessionManager.Instance != null)
            {
                RelaySessionManager.Instance.LeaveRoomLocally("결산 화면에서 나갔습니다.");
                return;
            }

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                NetworkManager.Singleton.Shutdown();

            if (!string.IsNullOrEmpty(mainMenuSceneName))
                SceneManager.LoadScene(mainMenuSceneName, LoadSceneMode.Single);
        }

        private int ResolveTotalPlayerCount()
        {
            if (LobbyNetworkState.Instance != null && LobbyNetworkState.Instance.IsSpawned && LobbyNetworkState.Instance.Players.Count > 0)
                return LobbyNetworkState.Instance.Players.Count;

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && NetworkManager.Singleton.ConnectedClientsIds.Count > 0)
                return NetworkManager.Singleton.ConnectedClientsIds.Count;

            return stageLayout != null ? stageLayout.PlayerCount : 4;
        }

        private IEnumerator MoveCameraToWinnerFinaleRoutine()
        {
            if (cutsceneCamera == null)
                yield break;

            Vector3 startPos = cutsceneCamera.transform.position;
            Quaternion startRot = cutsceneCamera.transform.rotation;
            float startFov = cutsceneCamera.fieldOfView;

            Quaternion endRot = Quaternion.Euler(winnerFinaleCamPitch, 0f, 0f);
            float dur = Mathf.Max(0.2f, winnerCameraMoveDuration);
            float elapsed = 0f;

            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float eased = t * t * (3f - 2f * t);
                cutsceneCamera.transform.SetPositionAndRotation(
                    Vector3.Lerp(startPos, winnerFinaleCamPos, eased),
                    Quaternion.Slerp(startRot, endRot, eased));
                cutsceneCamera.fieldOfView = Mathf.Lerp(startFov, winnerFinaleCamFov, eased);
                yield return null;
            }

            cutsceneCamera.transform.SetPositionAndRotation(winnerFinaleCamPos, endRot);
            cutsceneCamera.fieldOfView = winnerFinaleCamFov;
        }

        private void ApplyBlackoutState()
        {
            if (staticSpotLightsAndBeams != null)
            {
                for (int i = 0; i < staticSpotLightsAndBeams.Length; i++)
                {
                    if (staticSpotLightsAndBeams[i] != null)
                        staticSpotLightsAndBeams[i].SetActive(false);
                }
            }

            if (domeMainLight != null)
                domeMainLight.intensity = blackoutMainLightIntensity;

            RenderSettings.ambientSkyColor = originalAmbientSky * blackoutAmbientMultiplier;
            RenderSettings.ambientEquatorColor = originalAmbientEquator * blackoutAmbientMultiplier;
            RenderSettings.ambientGroundColor = originalAmbientGround * blackoutAmbientMultiplier;
            RenderSettings.fogColor = originalFogColor * 0.12f;

            ApplyVenueBrightness(blackoutVenueMultiplier);
            Shader.SetGlobalFloat(CrowdDimGlobalId, Mathf.Clamp(blackoutCrowdMultiplier, 0.02f, 1f));
            Shader.SetGlobalFloat(StickDimGlobalId, Mathf.Clamp(blackoutStickMultiplier, 0.02f, 1f));
        }

        private IEnumerator FadeVenueLightsRoutine(float duration)
        {
            float startLight = domeMainLight != null ? domeMainLight.intensity : blackoutMainLightIntensity;
            float startCrowd = Mathf.Clamp(blackoutCrowdMultiplier, 0.02f, 1f);
            float startStick = Mathf.Clamp(blackoutStickMultiplier, 0.02f, 1f);
            Color startFog = originalFogColor * 0.12f;
            float elapsed = 0f;
            float dur = Mathf.Max(0.05f, duration);

            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float eased = 1f - Mathf.Pow(1f - t, 3f);

                if (domeMainLight != null)
                    domeMainLight.intensity = Mathf.Lerp(startLight, finaleMainLightIntensity, eased);

                float amb = Mathf.Lerp(blackoutAmbientMultiplier, 0.85f, eased);
                RenderSettings.ambientSkyColor = originalAmbientSky * amb;
                RenderSettings.ambientEquatorColor = originalAmbientEquator * amb;
                RenderSettings.ambientGroundColor = originalAmbientGround * amb;
                RenderSettings.fogColor = Color.Lerp(startFog, originalFogColor, eased);

                ApplyVenueBrightness(Mathf.Lerp(blackoutVenueMultiplier, finaleVenueMultiplier, eased));
                Shader.SetGlobalFloat(CrowdDimGlobalId, Mathf.Lerp(startCrowd, 1f, eased));
                Shader.SetGlobalFloat(StickDimGlobalId, Mathf.Lerp(startStick, 1f, eased));
                yield return null;
            }
        }

        private void ApplyVenueBrightness(float multiplier)
        {
            if (dimmableVenueRenderers == null)
                return;

            for (int i = 0; i < dimmableVenueRenderers.Length; i++)
            {
                Renderer r = dimmableVenueRenderers[i];
                if (r == null || i >= originalVenueColors.Count)
                    continue;

                Color baseCol = originalVenueColors[i];
                Color scaled = new Color(baseCol.r * multiplier, baseCol.g * multiplier, baseCol.b * multiplier, baseCol.a);
                r.GetPropertyBlock(dimBlock);
                dimBlock.SetColor(BaseColorId, scaled);
                dimBlock.SetColor(ColorId, scaled);
                r.SetPropertyBlock(dimBlock);
            }
        }

        private void SpawnSpotlightRig(
            string rigName,
            Vector3 origin,
            Vector3 target,
            Vector3 beamScale,
            Material beamMat,
            Color lightColor,
            float lightIntensity,
            float spotAngle)
        {
            var rig = new GameObject(rigName);
            rig.transform.SetParent(transform, true);
            rig.transform.position = origin;
            rig.transform.LookAt(target);
            runtimeSpotObjects.Add(rig);

            var spot = rig.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = lightColor;
            spot.intensity = lightIntensity;
            spot.range = Vector3.Distance(origin, target) + 6f;
            spot.spotAngle = spotAngle;
            spot.innerSpotAngle = spotAngle * 0.55f;
            spot.shadows = LightShadows.None;

            if (beamConeMesh != null && beamMat != null)
            {
                var beamObj = new GameObject("VolumetricBeam");
                beamObj.transform.SetParent(rig.transform, false);
                beamObj.transform.localPosition = Vector3.zero;
                beamObj.transform.localRotation = Quaternion.identity;
                float dist = Vector3.Distance(origin, target);
                beamObj.transform.localScale = new Vector3(beamScale.x, beamScale.y, (dist / 31f) * beamScale.z);

                beamObj.AddComponent<MeshFilter>().sharedMesh = beamConeMesh;
                var mr = beamObj.AddComponent<MeshRenderer>();
                mr.sharedMaterial = beamMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private void SetAllStageParticipantsVisible(bool visible)
        {
            if (stageLayout == null)
                return;

            if (stageLayout.WinnerSlot != null)
                SetSlotVisible(stageLayout.WinnerSlot, visible);

            if (stageLayout.LoserSlots != null)
            {
                for (int i = 0; i < stageLayout.LoserSlots.Length; i++)
                    SetSlotVisible(stageLayout.LoserSlots[i], visible);
            }
        }

        private static void SetSlotVisible(Transform slot, bool visible)
        {
            if (slot == null)
                return;

            Renderer[] renderers = slot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
                renderers[i].enabled = visible;
        }

        private static void PlayStateOnSlot(Transform slot, string stateName, float crossFade)
        {
            if (slot == null || string.IsNullOrEmpty(stateName))
                return;

            Animator anim = slot.GetComponentInChildren<Animator>(true);
            if (anim == null || anim.runtimeAnimatorController == null)
                return;

            anim.enabled = true;
            int hash = Animator.StringToHash(stateName);
            if (!anim.HasState(0, hash))
                return;

            if (crossFade > 0.001f)
                anim.CrossFadeInFixedTime(hash, crossFade, 0, 0f);
            else
                anim.Play(hash, 0, 0f);
        }

        private void ResolveReferences()
        {
            if (cutsceneCamera == null)
                cutsceneCamera = Camera.main;

            if (stageLayout == null)
                stageLayout = FindAnyObjectByType<CyberConcertStageLayout>();

            if (emoteSelectorUi == null)
                emoteSelectorUi = GetComponent<CyberConcertEmoteSelectorUI>();

            if (actionMenuUi == null)
                actionMenuUi = GetComponent<CyberConcertActionMenuUI>();

            if (pyrotechnics == null)
                pyrotechnics = FindAnyObjectByType<CyberConcertPyrotechnics>();

            if (domeMainLight == null)
            {
                foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Include))
                {
                    if (l.type == LightType.Directional)
                    {
                        domeMainLight = l;
                        break;
                    }
                }
            }
        }

        private void CacheOriginalEnvironment()
        {
            if (cachedEnvironment)
                return;

            originalAmbientSky = RenderSettings.ambientSkyColor;
            originalAmbientEquator = RenderSettings.ambientEquatorColor;
            originalAmbientGround = RenderSettings.ambientGroundColor;
            originalFogColor = RenderSettings.fogColor;

            originalVenueColors.Clear();
            if (dimmableVenueRenderers != null)
            {
                for (int i = 0; i < dimmableVenueRenderers.Length; i++)
                {
                    Renderer r = dimmableVenueRenderers[i];
                    Color col = Color.white;
                    if (r != null && r.sharedMaterial != null)
                    {
                        if (r.sharedMaterial.HasProperty(BaseColorId))
                            col = r.sharedMaterial.GetColor(BaseColorId);
                        else if (r.sharedMaterial.HasProperty(ColorId))
                            col = r.sharedMaterial.GetColor(ColorId);
                    }
                    originalVenueColors.Add(col);
                }
            }

            cachedEnvironment = true;
        }

        private void RestoreOriginalEnvironment()
        {
            Shader.SetGlobalFloat(CrowdDimGlobalId, 1f);
            Shader.SetGlobalFloat(StickDimGlobalId, 1f);
            if (!cachedEnvironment)
                return;

            RenderSettings.ambientSkyColor = originalAmbientSky;
            RenderSettings.ambientEquatorColor = originalAmbientEquator;
            RenderSettings.ambientGroundColor = originalAmbientGround;
            RenderSettings.fogColor = originalFogColor;

            if (dimmableVenueRenderers != null)
            {
                for (int i = 0; i < dimmableVenueRenderers.Length; i++)
                {
                    if (dimmableVenueRenderers[i] != null)
                        dimmableVenueRenderers[i].SetPropertyBlock(null);
                }
            }
        }

        private void CleanupRuntimeObjects()
        {
            for (int i = 0; i < runtimeSpotObjects.Count; i++)
            {
                if (runtimeSpotObjects[i] != null)
                    Destroy(runtimeSpotObjects[i]);
            }
            runtimeSpotObjects.Clear();

            if (emoteSelectorUi != null)
                emoteSelectorUi.Hide();

            if (actionMenuUi != null)
                actionMenuUi.Hide();

            localRematchAgreed = false;
            rematchAgreedCount = 0;

            pyrotechnics?.StopAndClear();
            AudioCueTriggered?.Invoke(CyberConcertAudioCue.CutsceneStopped, 0);
        }
    }
}
