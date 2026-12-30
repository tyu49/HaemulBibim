using System.Collections;
using System.Collections.Generic;
using BoardGameRelayLobby;
using HaemulBibim.Board;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.NightSlap
{
    public sealed class NightSlapGameController : MonoBehaviour, ISceneMiniGame
    {
        [Header("규칙 설정")]
        [SerializeField] private NightSlapConfig config = new NightSlapConfig
        {
            MaxLightTurns = 5,
            LightsOnDuration = 2.5f,
            LightsOffDuration = 4.5f,
            MaxAttacksPerLightsOffTurn = 1,
            DeathmatchAttackCooldown = 0.7f
        };
        [SerializeField, Range(NightSlapMatchRules.MinPlayers, NightSlapMatchRules.MaxPlayers)]
        private int offlineTestPlayerCount = NightSlapMatchRules.MaxPlayers;

        [Header("슬리퍼 피격 판정")]
        [SerializeField] private float slipperHitRadius = 0.30f;
        [SerializeField] private float finishDelaySeconds = 3f;

        [Header("조명 및 컷신")]
        [SerializeField] private GameObject roomLightsRoot;
        [SerializeField] private Light nightAmbientLight;
        [SerializeField] private float lightsOnAmbientIntensity = 0.25f;
        [SerializeField] private float lightsOffAmbientIntensity = 0f;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private NightSlapImpactCamera impactCamera;
        [SerializeField] private NightSlapIntro introCutscene;
        [SerializeField] private Transform arenaRoot;

        [Header("참가자 및 스폰")]
        [SerializeField] private EmoteCatalog emoteCatalog;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private NightSlapParticipant[] participantSlots = new NightSlapParticipant[NightSlapMatchRules.MaxPlayers];
        [SerializeField] private NightSlapNetworkSync networkSync;

        private static readonly Color[] SlotColors =
        {
            new Color(0.22f, 0.62f, 0.98f, 1f),
            new Color(0.95f, 0.42f, 0.34f, 1f),
            new Color(0.25f, 0.80f, 0.48f, 1f),
            new Color(0.95f, 0.74f, 0.20f, 1f)
        };

        private readonly List<NightSlapParticipant> activeParticipants = new List<NightSlapParticipant>(NightSlapMatchRules.MaxPlayers);
        private readonly Dictionary<int, NightSlapParticipant> participantBySlot = new Dictionary<int, NightSlapParticipant>(NightSlapMatchRules.MaxPlayers);

        private NightSlapMatchRules rules;
        private ulong[] finalClientIds;
        private int[] finalRanks;
        private bool isMatchFinished;
        private bool pendingFinish;
        private bool isPlayingIntro;
        private float finishDelayRemaining;
        private int savedCameraCullingMask = ~0;
        private Color savedCameraBackgroundColor = Color.black;
        private UnityEngine.Rendering.AmbientMode savedAmbientMode;
        private UnityEngine.Rendering.SphericalHarmonicsL2 savedAmbientProbe;
        private float savedAmbientIntensity = 1f;
        private float savedReflectionIntensity = 1f;
        private Color savedAmbientLight = Color.gray;
        private Color savedAmbientSkyColor = Color.gray;
        private Color savedAmbientEquatorColor = Color.gray;
        private Color savedAmbientGroundColor = Color.gray;
        private bool cameraStateSaved;
        private readonly List<Renderer> emissivePropRenderers = new List<Renderer>();
        private MaterialPropertyBlock blackoutPropertyBlock;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private bool IsNetworkMode => networkSync != null && networkSync.IsNetworkActive;
        private bool IsNetworkServer => IsNetworkMode && networkSync.IsServer;
        private bool IsNetworkClientOnly => IsNetworkMode && !networkSync.IsServer;

        public NightSlapPhase CurrentPhase => IsNetworkMode
            ? (NightSlapPhase)networkSync.NetPhase.Value
            : (rules != null ? rules.Phase : NightSlapPhase.Idle);

        private void Awake()
        {
            if (networkSync == null)
                networkSync = GetComponent<NightSlapNetworkSync>();

            if (targetCamera == null)
                targetCamera = Camera.main;

            if (impactCamera == null)
                impactCamera = GetComponent<NightSlapImpactCamera>();

            blackoutPropertyBlock = new MaterialPropertyBlock();
            CollectEmissiveProps();
            CacheCameraState();
        }

        private void CollectEmissiveProps()
        {
            emissivePropRenderers.Clear();
            GameObject props = GameObject.Find("Map/Props");
            if (props == null) return;
            foreach (Renderer r in props.GetComponentsInChildren<Renderer>(true))
            {
                if (r.sharedMaterial != null && r.sharedMaterial.IsKeywordEnabled("_EMISSION"))
                    emissivePropRenderers.Add(r);
            }
        }

        private void SetEmissivePropsBlackout(bool blackout)
        {
            for (int i = 0; i < emissivePropRenderers.Count; i++)
            {
                Renderer r = emissivePropRenderers[i];
                if (r == null) continue;
                if (blackout)
                {
                    r.GetPropertyBlock(blackoutPropertyBlock);
                    blackoutPropertyBlock.SetColor(EmissionColorId, Color.black);
                    r.SetPropertyBlock(blackoutPropertyBlock);
                }
                else
                {
                    r.SetPropertyBlock(null);
                }
            }
        }

        private void OnDestroy()
        {
            RestoreCameraVisibility();
        }

        private void CacheCameraState()
        {
            if (targetCamera == null || cameraStateSaved)
                return;

            savedCameraCullingMask = targetCamera.cullingMask;
            savedCameraBackgroundColor = targetCamera.backgroundColor;
            savedAmbientMode = RenderSettings.ambientMode;
            savedAmbientProbe = RenderSettings.ambientProbe;
            savedAmbientIntensity = RenderSettings.ambientIntensity;
            savedReflectionIntensity = RenderSettings.reflectionIntensity;
            savedAmbientLight = RenderSettings.ambientLight;
            savedAmbientSkyColor = RenderSettings.ambientSkyColor;
            savedAmbientEquatorColor = RenderSettings.ambientEquatorColor;
            savedAmbientGroundColor = RenderSettings.ambientGroundColor;
            cameraStateSaved = true;
        }

        private void RestoreCameraVisibility()
        {
            if (targetCamera == null || !cameraStateSaved)
                return;

            targetCamera.cullingMask = savedCameraCullingMask;
            targetCamera.backgroundColor = savedCameraBackgroundColor;
            RenderSettings.ambientMode = savedAmbientMode;
            RenderSettings.ambientProbe = savedAmbientProbe;
            RenderSettings.ambientIntensity = savedAmbientIntensity;
            RenderSettings.reflectionIntensity = savedReflectionIntensity;
            RenderSettings.ambientLight = savedAmbientLight;
            RenderSettings.ambientSkyColor = savedAmbientSkyColor;
            RenderSettings.ambientEquatorColor = savedAmbientEquatorColor;
            RenderSettings.ambientGroundColor = savedAmbientGroundColor;
            SetEmissivePropsBlackout(false);
        }

        public void BindNetworkSync(NightSlapNetworkSync sync)
        {
            networkSync = sync;
        }

        private void Start()
        {
            if (IsNetworkClientOnly)
                return;

            StartMatchFromCurrentSource();
        }

        public void StartMatchFromCurrentSource()
        {
            if (IsNetworkMode)
            {
                if (!IsNetworkServer)
                    return;

                CollectNetworkPlayers(out List<ulong> clientIds, out List<string> names, out List<PlayerLook> looks);
                while (clientIds.Count < NightSlapMatchRules.MinPlayers)
                {
                    int idx = clientIds.Count;
                    clientIds.Add(ulong.MaxValue - (ulong)idx);
                    names.Add($"더미 {idx}");
                    looks.Add(new PlayerLook { Body = (byte)idx });
                }

                StartServerNetworkMatch(clientIds, names, looks);
                return;
            }

            StartOfflineTwoPlayerMatch();
        }

        private void StartServerNetworkMatch(List<ulong> clientIds, List<string> names, List<PlayerLook> looks)
        {
            isMatchFinished = false;
            pendingFinish = false;
            finishDelayRemaining = 0f;
            finalClientIds = null;
            finalRanks = null;

            rules = new NightSlapMatchRules(config);
            networkSync.BeginServerMatch(clientIds, names, looks);
            networkSync.PushServerState(NightSlapPhase.Idle, 1, 0f);
            ApplyPhaseVisuals(NightSlapPhase.Idle);

            StartCoroutine(PlayIntroThenStartMatch(clientIds.Count, isNetwork: true));
        }

        private void StartOfflineTwoPlayerMatch()
        {
            isMatchFinished = false;
            pendingFinish = false;
            finishDelayRemaining = 0f;
            finalClientIds = null;
            finalRanks = null;

            int count = Mathf.Clamp(offlineTestPlayerCount, NightSlapMatchRules.MinPlayers, NightSlapMatchRules.MaxPlayers);
            rules = new NightSlapMatchRules(config);

            var names = new List<string>(count);
            var looks = new List<PlayerLook>(count);
            for (int i = 0; i < count; i++)
            {
                names.Add(i == 0 ? "플레이어 1" : $"더미 {i}");
                looks.Add(i == 0 ? PlayerLook.LoadMine() : new PlayerLook { Body = (byte)i });
            }

            ConfigureParticipants(count, names, looks, localSlotId: 0, isNetwork: false);
            ApplyPhaseVisuals(NightSlapPhase.Idle);

            StartCoroutine(PlayIntroThenStartMatch(count, isNetwork: false));
        }

        private IEnumerator PlayIntroThenStartMatch(int playerCount, bool isNetwork)
        {
            isPlayingIntro = true;

            if (introCutscene != null && targetCamera != null)
            {
                Transform arena = arenaRoot != null ? arenaRoot : transform;
                Transform localSeat = GetLocalParticipantTransform(arena);
                yield return introCutscene.Play(targetCamera, arena, localSeat, activeParticipants);
            }

            isPlayingIntro = false;
            rules.StartMatch(playerCount);

            if (isNetwork)
            {
                networkSync.PushServerState(rules.Phase, rules.CurrentTurn, rules.PhaseRemainingTime);
                ApplyPhaseVisuals(rules.Phase);
                TriggerRandomEmotesOnServer();
            }
            else
            {
                ApplyPhaseVisuals(rules.Phase);
                TriggerRandomEmotesLocal();
                Debug.Log($"[NightSlap] 에디터 단독 {playerCount}인 테스트 시작 (로컬 1 + 더미 {playerCount - 1} / 턴당 공격 {Mathf.Max(1, config.MaxAttacksPerLightsOffTurn)}회)");
            }
        }

        public void SetupParticipantsFromNetwork(int count, IReadOnlyList<string> names, IReadOnlyList<PlayerLook> looks, int localSlotId)
        {
            ConfigureParticipants(count, names, looks, localSlotId, isNetwork: true);
            ApplyPhaseVisuals(CurrentPhase);

            // 클라이언트 전용은 서버와 동시에 컷신을 재생한다.
            if (IsNetworkClientOnly && introCutscene != null && targetCamera != null && !isPlayingIntro)
                StartCoroutine(PlayClientIntroOnly());
        }

        private IEnumerator PlayClientIntroOnly()
        {
            isPlayingIntro = true;
            if (introCutscene != null && targetCamera != null)
            {
                Transform arena = arenaRoot != null ? arenaRoot : transform;
                Transform localSeat = GetLocalParticipantTransform(arena);
                yield return introCutscene.Play(targetCamera, arena, localSeat, activeParticipants);
            }
            isPlayingIntro = false;
        }

        private Transform GetLocalParticipantTransform(Transform fallback)
        {
            for (int i = 0; i < activeParticipants.Count; i++)
            {
                if (activeParticipants[i] != null && activeParticipants[i].IsLocalControlled)
                    return activeParticipants[i].transform;
            }
            return activeParticipants.Count > 0 && activeParticipants[0] != null
                ? activeParticipants[0].transform
                : fallback;
        }

        private void ConfigureParticipants(int count, IReadOnlyList<string> names, IReadOnlyList<PlayerLook> looks, int localSlotId, bool isNetwork)
        {
            activeParticipants.Clear();
            participantBySlot.Clear();

            for (int i = 0; i < participantSlots.Length; i++)
            {
                NightSlapParticipant slot = participantSlots[i];
                if (slot == null) continue;

                if (i >= count)
                {
                    slot.gameObject.SetActive(false);
                    continue;
                }

                Vector3 spawnPos = spawnPoints != null && i < spawnPoints.Length && spawnPoints[i] != null
                    ? spawnPoints[i].position
                    : new Vector3(-1.8f + i * 1.2f, 0f, 0f);
                Quaternion spawnRot = spawnPoints != null && i < spawnPoints.Length && spawnPoints[i] != null
                    ? spawnPoints[i].rotation
                    : Quaternion.identity;

                bool isLocal = isNetwork ? (i == localSlotId) : (i == 0);
                bool isRemote = isNetwork && !isLocal;
                bool hasCustomLook = looks != null && i < looks.Count && PlayerLookCatalog.Instance != null;
                PlayerLook look = hasCustomLook ? looks[i] : default;

                slot.Configure(
                    i,
                    names != null && i < names.Count ? names[i] : $"플레이어 {i + 1}",
                    SlotColors[i % SlotColors.Length],
                    spawnPos,
                    spawnRot,
                    isLocal,
                    isRemote,
                    hasCustomLook,
                    look);

                activeParticipants.Add(slot);
                participantBySlot[i] = slot;
            }

            // 플레이어끼리의 물리 충돌 제거 (벽·가구 충돌은 유지)
            for (int i = 0; i < activeParticipants.Count; i++)
            {
                CapsuleCollider colA = activeParticipants[i].BodyCollider;
                if (colA == null) continue;
                for (int j = i + 1; j < activeParticipants.Count; j++)
                {
                    CapsuleCollider colB = activeParticipants[j].BodyCollider;
                    if (colB != null)
                        Physics.IgnoreCollision(colA, colB, true);
                }
            }
        }

        public NightSlapParticipant GetParticipant(int slotId)
        {
            return participantBySlot.TryGetValue(slotId, out NightSlapParticipant p) ? p : null;
        }

        private void Update()
        {
            if (isPlayingIntro)
                return;

            if (IsNetworkMode)
            {
                UpdateNetworkMode();
                return;
            }

            if (rules == null)
                return;

            NightSlapTickResult tick = rules.Tick(Time.deltaTime);
            if (tick.PhaseChanged)
            {
                ApplyPhaseVisuals(tick.CurrentPhase);
                if (tick.CurrentPhase == NightSlapPhase.LightsOn)
                    TriggerRandomEmotesLocal();
            }

            NightSlapParticipant local = GetParticipant(0);
            if (local != null && local.ConsumeLocalAttackInput())
            {
                if (rules.TryConsumeAttack(0))
                    PlaySlapVisual(0);
            }

            UpdateBlackoutCameraMask();
        }

        private void LateUpdate()
        {
            if (rules == null || pendingFinish)
                return;

            bool isNetwork = IsNetworkMode;
            if (isNetwork && !IsNetworkServer)
                return;

            for (int i = 0; i < activeParticipants.Count; i++)
            {
                NightSlapParticipant attacker = activeParticipants[i];
                if (attacker == null || !attacker.IsSlipperHitActive)
                    continue;

                EvaluateSlipperContact(attacker, isNetwork);
                attacker.RecordSlipperPosition();
            }
        }

        private void UpdateNetworkMode()
        {
            if (IsNetworkServer && rules != null)
            {
                if (pendingFinish)
                {
                    finishDelayRemaining -= Time.deltaTime;
                    if (finishDelayRemaining <= 0f)
                        FinalizeServerMatch();
                }
                else
                {
                    NightSlapTickResult tick = rules.Tick(Time.deltaTime);
                    networkSync.PushServerState(rules.Phase, rules.CurrentTurn, rules.PhaseRemainingTime);
                    if (tick.PhaseChanged)
                    {
                        ApplyPhaseVisuals(tick.CurrentPhase);
                        if (tick.CurrentPhase == NightSlapPhase.LightsOn)
                            TriggerRandomEmotesOnServer();
                    }
                }
            }

            int localSlot = networkSync.LocalSlotId;
            NightSlapParticipant local = GetParticipant(localSlot);
            if (local != null && !local.IsKnockedOut)
            {
                networkSync.SubmitLocalMovement(localSlot, local.transform.position, local.ModelYaw, local.IsMoving);

                if (local.ConsumeLocalAttackInput())
                    networkSync.RequestSlap(localSlot);
            }

            UpdateBlackoutCameraMask();
        }

        public bool TryExecuteSlapOnServer(int slotId)
        {
            if (rules == null || pendingFinish || !rules.TryConsumeAttack(slotId))
                return false;

            return true;
        }

        private void EvaluateSlipperContact(NightSlapParticipant attacker, bool isNetwork)
        {
            Vector3 currPos = attacker.SlipperWorldPosition;
            Vector3 prevPos = attacker.PreviousSlipperWorldPosition;
            Vector3 midPos = (prevPos + currPos) * 0.5f;
            float hitRadiusSqr = slipperHitRadius * slipperHitRadius;

            for (int i = 0; i < activeParticipants.Count; i++)
            {
                NightSlapParticipant target = activeParticipants[i];
                if (target == null || target.SlotId == attacker.SlotId || target.IsKnockedOut)
                    continue;

                CapsuleCollider targetCol = target.BodyCollider;
                if (targetCol == null)
                    continue;

                bool hit = IsPointNearCollider(targetCol, currPos, hitRadiusSqr)
                    || IsPointNearCollider(targetCol, midPos, hitRadiusSqr)
                    || IsPointNearCollider(targetCol, prevPos, hitRadiusSqr);

                if (!hit)
                    continue;

                if (!rules.RecordKnockOut(target.SlotId))
                    continue;

                Vector3 launchDir = target.transform.position - attacker.transform.position;
                launchDir.y = 0f;
                if (launchDir.sqrMagnitude < 0.001f)
                    launchDir = attacker.FacingDirection;
                launchDir.Normalize();

                if (isNetwork)
                    networkSync.NotifyKnockedOut(attacker.SlotId, target.SlotId, launchDir);
                else
                    ApplyKnockOutVisual(attacker.SlotId, target.SlotId, launchDir);

                Debug.Log($"[NightSlap] {attacker.DisplayName}의 슬리퍼 -> {target.DisplayName} 충돌 피격! 로켓 발사");
            }

            if (isNetwork && !pendingFinish && rules.AliveCount <= 1)
            {
                pendingFinish = true;
                finishDelayRemaining = finishDelaySeconds;
            }
        }

        private static bool IsPointNearCollider(Collider col, Vector3 point, float radiusSqr)
        {
            Vector3 closest = col.ClosestPoint(point);
            return (closest - point).sqrMagnitude <= radiusSqr;
        }

        private void FinalizeServerMatch()
        {
            if (isMatchFinished || rules == null)
                return;

            rules.ForceEnd();
            int[] ranks = rules.BuildRanks();
            finalClientIds = new ulong[ranks.Length];
            finalRanks = ranks;
            for (int i = 0; i < ranks.Length; i++)
                finalClientIds[i] = networkSync.ClientOf(i);

            isMatchFinished = true;
            pendingFinish = false;
            networkSync.PushServerState(rules.Phase, rules.CurrentTurn, 0f);
            ApplyPhaseVisuals(rules.Phase);
        }

        public void ApplyKnockOutVisual(int attackerSlotId, int targetSlotId, Vector3 launchDirection)
        {
            NightSlapParticipant attacker = GetParticipant(attackerSlotId);
            NightSlapParticipant target = GetParticipant(targetSlotId);
            if (target == null)
                return;

            target.KnockOut(launchDirection);
            if (impactCamera != null)
                impactCamera.PlayImpact(attacker != null ? attacker.transform : null, target, launchDirection);
            UpdateBlackoutCameraMask();
        }

        public void PlaySlapVisual(int slotId)
        {
            NightSlapParticipant participant = GetParticipant(slotId);
            if (participant == null || participant.IsKnockedOut)
                return;

            participant.PlaySlap();
            if (CurrentPhase == NightSlapPhase.LightsOff)
            {
                participant.TriggerSlapFlash();
                UpdateBlackoutCameraMask();
            }
        }

        private void UpdateBlackoutCameraMask()
        {
            if (targetCamera == null || !cameraStateSaved)
                return;

            if (CurrentPhase != NightSlapPhase.LightsOff)
                return;

            bool anyVisibleLight = impactCamera != null && impactCamera.IsPlaying;
            if (!anyVisibleLight)
            {
                for (int i = 0; i < activeParticipants.Count; i++)
                {
                    if (activeParticipants[i].IsFlashing || activeParticipants[i].IsImpactLit)
                    {
                        anyVisibleLight = true;
                        break;
                    }
                }
            }

            targetCamera.cullingMask = anyVisibleLight ? savedCameraCullingMask : 0;
        }

        public void ApplyPhaseVisuals(NightSlapPhase phase)
        {
            bool lightsOn = phase == NightSlapPhase.LightsOn || phase == NightSlapPhase.Deathmatch || phase == NightSlapPhase.Idle;
            bool canAct = phase == NightSlapPhase.LightsOff || phase == NightSlapPhase.Deathmatch;
            bool blackout = phase == NightSlapPhase.LightsOff;

            if (roomLightsRoot != null)
                roomLightsRoot.SetActive(lightsOn);

            if (nightAmbientLight != null)
            {
                nightAmbientLight.enabled = lightsOn;
                nightAmbientLight.intensity = lightsOn ? lightsOnAmbientIntensity : lightsOffAmbientIntensity;
            }

            if (targetCamera == null)
                targetCamera = Camera.main;

            CacheCameraState();
            if (targetCamera != null)
            {
                targetCamera.cullingMask = blackout ? 0 : savedCameraCullingMask;
                targetCamera.backgroundColor = blackout ? Color.black : savedCameraBackgroundColor;
            }

            if (cameraStateSaved)
            {
                if (blackout)
                {
                    RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                    RenderSettings.ambientLight = Color.black;
                    RenderSettings.ambientSkyColor = Color.black;
                    RenderSettings.ambientEquatorColor = Color.black;
                    RenderSettings.ambientGroundColor = Color.black;
                    RenderSettings.ambientIntensity = 0f;
                    RenderSettings.reflectionIntensity = 0f;
                    RenderSettings.ambientProbe = new UnityEngine.Rendering.SphericalHarmonicsL2();
                }
                else
                {
                    RenderSettings.ambientMode = savedAmbientMode;
                    RenderSettings.ambientLight = savedAmbientLight;
                    RenderSettings.ambientSkyColor = savedAmbientSkyColor;
                    RenderSettings.ambientEquatorColor = savedAmbientEquatorColor;
                    RenderSettings.ambientGroundColor = savedAmbientGroundColor;
                    RenderSettings.ambientIntensity = savedAmbientIntensity;
                    RenderSettings.reflectionIntensity = savedReflectionIntensity;
                    RenderSettings.ambientProbe = savedAmbientProbe;
                }
            }

            SetEmissivePropsBlackout(blackout);

            foreach (NightSlapParticipant p in activeParticipants)
            {
                p.SetActionAllowed(canAct);
                p.SetLocalVisionLight(false);
                if (phase != NightSlapPhase.LightsOn)
                    p.StopEmote();
            }

            Debug.Log($"[NightSlap] 페이즈 전환 -> {phase} (턴 {(rules != null ? rules.CurrentTurn : networkSync != null ? networkSync.NetCurrentTurn.Value : 1)})");
        }

        private void TriggerRandomEmotesOnServer()
        {
            byte[] picked = PickRandomEmoteIndices();
            if (picked != null)
                networkSync.BroadcastEmotes(picked);
        }

        private void TriggerRandomEmotesLocal()
        {
            byte[] picked = PickRandomEmoteIndices();
            if (picked != null)
                ApplyEmotes(picked);
        }

        private byte[] PickRandomEmoteIndices()
        {
            if (emoteCatalog == null || emoteCatalog.Count == 0 || activeParticipants.Count == 0)
                return null;

            byte[] indices = new byte[activeParticipants.Count];
            for (int i = 0; i < indices.Length; i++)
                indices[i] = (byte)Random.Range(0, emoteCatalog.Count);

            return indices;
        }

        public void ApplyEmotes(byte[] emoteIndices)
        {
            if (emoteCatalog == null || emoteIndices == null)
                return;

            for (int i = 0; i < emoteIndices.Length && i < activeParticipants.Count; i++)
            {
                byte idx = emoteIndices[i];
                if (idx < emoteCatalog.Count)
                    activeParticipants[i].PlayEmote(emoteCatalog[idx].state);
            }
        }

        public bool TryGetRanks(out ulong[] clientIds, out int[] ranks)
        {
            if (!isMatchFinished || finalClientIds == null || finalRanks == null)
            {
                clientIds = null;
                ranks = null;
                return false;
            }

            clientIds = finalClientIds;
            ranks = finalRanks;
            return true;
        }

        private static void CollectNetworkPlayers(out List<ulong> clientIds, out List<string> names, out List<PlayerLook> looks)
        {
            clientIds = new List<ulong>(NightSlapMatchRules.MaxPlayers);
            names = new List<string>(NightSlapMatchRules.MaxPlayers);
            looks = new List<PlayerLook>(NightSlapMatchRules.MaxPlayers);

            LobbyNetworkState lobby = LobbyNetworkState.Instance;
            if (lobby != null && lobby.IsSpawned && lobby.Players != null && lobby.Players.Count > 0)
            {
                for (int i = 0; i < lobby.Players.Count && clientIds.Count < NightSlapMatchRules.MaxPlayers; i++)
                {
                    LobbyPlayerState p = lobby.Players[i];
                    clientIds.Add(p.ClientId);
                    names.Add(p.PlayerName.Length > 0 ? p.PlayerName.ToString() : $"플레이어 {i + 1}");
                    looks.Add(p.Look);
                }
                return;
            }

            if (NetworkManager.Singleton != null)
            {
                int index = 0;
                foreach (ulong id in NetworkManager.Singleton.ConnectedClientsIds)
                {
                    if (clientIds.Count >= NightSlapMatchRules.MaxPlayers) break;
                    clientIds.Add(id);
                    names.Add($"플레이어 {index + 1}");
                    looks.Add(new PlayerLook { Body = (byte)index });
                    index++;
                }
            }
        }
    }
}
