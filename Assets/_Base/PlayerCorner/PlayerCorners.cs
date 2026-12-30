using System.Collections.Generic;
using HaemulBibim.Tyu.Board;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 네 모서리의 플레이어 UI. 1번 왼쪽 위, 2번 오른쪽 위, 3번 왼쪽 아래, 4번 오른쪽 아래.
    /// 얼굴은 보드 위의 진짜 말을 따로 찍은 화면이라 이모트, 점프, 모자, 옷이 그대로 보인다.
    /// 말의 그 프레임 자세가 다 정해진 뒤에 찍도록 다른 LateUpdate보다 늦게 실행한다.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public sealed class PlayerCorners : MonoBehaviour
    {
        private const string PortraitLayer = "PlayerPortrait";
        private const string HeadBone = "Head";
        // 말의 크기가 1일 때 기준(m)
        private static readonly Vector2 FrameCenter = new Vector2(0f, 0.74f);
        private const float HeadHeight = 0.73f, CameraDistance = 4f;
        // 머리가 이만큼까지는 화면 안에서 움직이게 두고, 넘으면 카메라가 따라간다.
        private static readonly Vector2 Slack = new Vector2(0.12f, 0.1f);

        [Header("턴 진행 (씬에 있는 쪽 하나만 연결한다)")]
        [SerializeField] private TyuBoardTurnManager manager;
        [SerializeField] private BoardTurnManager mapManager;

        [SerializeField] private BoardPlayerStatus status;
        [Tooltip("턴 진행 화면의 Pawns와 같은 순서")]
        [SerializeField] private BoardPlayerMotion[] pawns = new BoardPlayerMotion[4];
        [Tooltip("얼굴을 찍는 동안만 끄는 씬의 햇빛. 대신 전용 조명을 써서 밤 맵에서도 얼굴이 밝다.")]
        [SerializeField] private Light sun;
        [SerializeField] private PlayerCorner[] corners = new PlayerCorner[4];

        [Header("얼굴 화면")]
        [SerializeField] private Vector2Int portraitPixels = new Vector2Int(528, 456);
        [SerializeField, Range(5f, 40f)] private float fieldOfView = 16f;

        private readonly bool[] seated = new bool[4];
        private readonly ulong[] clientIds = new ulong[4];
        private readonly Transform[] heads = new Transform[4];
        private readonly Vector2[] follow = new Vector2[4], followSpeed = new Vector2[4];
        private readonly RenderTexture[] textures = new RenderTexture[4];
        private readonly List<Renderer> renderers = new List<Renderer>();
        private readonly List<int> layers = new List<int>();
        private Camera portraitCamera;
        private Light portraitLight;
        private int portraitLayer;

        private bool Online => mapManager != null ? mapManager.IsSpawned : manager.IsSpawned;
        private bool Waiting => mapManager != null
            ? mapManager.Phase.Value == BoardTurnPhase.Waiting
            : manager.Phase.Value == TyuBoardTurnPhase.Waiting;
        private ulong ActiveClientId => mapManager != null ? mapManager.ActiveClientId.Value : manager.ActiveClientId.Value;
        private ulong LocalClientId => mapManager != null ? mapManager.NetworkManager.LocalClientId : manager.NetworkManager.LocalClientId;
        private Color[] Colors => mapManager != null ? BoardTurnView.PlayerColors : TyuBoardTurnView.PlayerColors;

        /// <summary>그 자리 플레이어의 얼굴 화면</summary>
        public Texture PortraitOf(int slot) => textures[slot];
        /// <summary>그 자리의 돈 표시. 모서리가 커지고 작아질 때 같이 움직인다.</summary>
        public RectTransform MoneyOf(int slot) => corners[slot].MoneyRoot;

        private void Awake()
        {
            portraitLayer = LayerMask.NameToLayer(PortraitLayer);

            var holder = new GameObject("PortraitCamera");
            holder.transform.SetParent(transform, false);
            portraitCamera = holder.AddComponent<Camera>();
            portraitCamera.enabled = false; // 필요할 때 직접 찍는다.
            portraitCamera.cullingMask = 1 << portraitLayer;
            portraitCamera.clearFlags = CameraClearFlags.SolidColor;
            portraitCamera.backgroundColor = Color.clear;
            portraitCamera.fieldOfView = fieldOfView;
            portraitCamera.nearClipPlane = 0.5f;
            portraitCamera.farClipPlane = 12f;
            portraitCamera.allowHDR = false; // HDR 버퍼에는 투명도가 없다.
            portraitCamera.useOcclusionCulling = false;
            UniversalAdditionalCameraData data = portraitCamera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;

            portraitLight = new GameObject("PortraitLight").AddComponent<Light>();
            portraitLight.transform.SetParent(holder.transform, false);
            portraitLight.transform.localRotation = Quaternion.Euler(32f, 28f, 0f);
            portraitLight.type = LightType.Directional;
            portraitLight.color = new Color(1f, 0.97f, 0.92f);
            portraitLight.intensity = 1.15f;
            portraitLight.cullingMask = 1 << portraitLayer;
            portraitLight.enabled = false;

            for (int slot = 0; slot < corners.Length; slot++)
            {
                textures[slot] = new RenderTexture(portraitPixels.x, portraitPixels.y, 24, RenderTextureFormat.ARGB32)
                    { name = $"Portrait_{slot + 1}", antiAliasing = 4 };
                corners[slot].Portrait.texture = textures[slot];
                heads[slot] = FindHead(pawns[slot].transform);
            }

            if (mapManager != null) gameObject.AddComponent<BoardSpeechPanel>().Bind(mapManager, corners);
        }

        private void OnDestroy()
        {
            foreach (RenderTexture texture in textures)
            {
                if (texture == null) continue;
                texture.Release();
                Destroy(texture);
            }
        }

        private void OnEnable()
        {
            if (mapManager != null) mapManager.StateChanged += Refresh;
            else manager.StateChanged += Refresh;
            status.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (mapManager != null) mapManager.StateChanged -= Refresh;
            else manager.StateChanged -= Refresh;
            status.Changed -= Refresh;
        }

        private static Transform FindHead(Transform pawn)
        {
            foreach (Transform bone in pawn.GetComponentsInChildren<Transform>(true))
                if (bone.name == HeadBone) return bone;
            return pawn;
        }

        // ---------- 이름, 돈, 스탯 ----------

        private void Refresh()
        {
            System.Array.Clear(seated, 0, seated.Length);
            if (Online)
            {
                if (mapManager != null)
                    foreach (BoardTurnPlayer player in mapManager.Players) Seat(player.Slot, player.ClientId, player.Name);
                else
                    foreach (TyuBoardTurnPlayer player in manager.Players) Seat(player.Slot, player.ClientId, player.Name);
            }

            for (int slot = 0; slot < corners.Length; slot++) corners[slot].gameObject.SetActive(seated[slot]);
        }

        private void Seat(int slot, ulong clientId, FixedString64Bytes playerName)
        {
            seated[slot] = true;
            clientIds[slot] = clientId;
            bool isMe = clientId == LocalClientId;
            corners[slot].SetPlayer(playerName.ToString(), isMe);
            corners[slot].SetMoney(status.GetMoney(clientId));
            if (isMe) corners[slot].SetStats(status.MyStats);
            if (status.UseCareers) corners[slot].SetCareer(status.ProfileOf(clientId), isMe);
        }

        // ---------- 얼굴 ----------

        private void LateUpdate()
        {
            for (int slot = 0; slot < corners.Length; slot++)
            {
                if (!seated[slot]) continue;

                bool active = !Waiting && clientIds[slot] == ActiveClientId;
                corners[slot].SetTurn(Colors[slot], active, !active && !Waiting);
                TakePortrait(slot);
            }
        }

        private void TakePortrait(int slot)
        {
            Transform pawn = pawns[slot].transform;
            float scale = pawn.lossyScale.y;
            // 게임이 시작되기 전에는 말이 크기 0으로 숨어 있다.
            bool visible = pawn.gameObject.activeInHierarchy && scale > 0.05f;
            corners[slot].Portrait.enabled = visible;
            if (!visible) return;

            Vector3 head = Quaternion.Inverse(pawn.rotation) * (heads[slot].position - pawn.position) / scale;
            var drift = new Vector2(Beyond(head.x, Slack.x), Beyond(head.y - HeadHeight, Slack.y));
            follow[slot] = Vector2.SmoothDamp(follow[slot], drift, ref followSpeed[slot], 0.07f);

            Vector3 focus = pawn.position + pawn.rotation * ((Vector3)(FrameCenter + follow[slot]) * scale);
            Quaternion facing = pawn.rotation * Quaternion.Euler(4f, 180f, 0f);
            Transform view = portraitCamera.transform;
            view.SetPositionAndRotation(focus - facing * Vector3.forward * (CameraDistance * scale), facing);

            // 씬 조명은 맵마다 달라지므로 찍는 순간에만 전용 조명으로 바꾼다.
            bool sunOn = sun.enabled, fog = RenderSettings.fog;
            sun.enabled = false;
            portraitLight.enabled = true;
            RenderSettings.fog = false;
            MoveToPortraitLayer(pawn);

            portraitCamera.targetTexture = textures[slot];
            portraitCamera.Render();

            for (int i = 0; i < renderers.Count; i++) renderers[i].gameObject.layer = layers[i];
            RenderSettings.fog = fog;
            portraitLight.enabled = false;
            sun.enabled = sunOn;
        }

        /// <summary>같은 칸에 선 다른 말이나 건물이 끼어들지 않게, 찍는 순간에만 이 말을 전용 레이어로 옮긴다.</summary>
        private void MoveToPortraitLayer(Transform pawn)
        {
            pawn.GetComponentsInChildren(renderers);
            layers.Clear();
            foreach (Renderer part in renderers)
            {
                layers.Add(part.gameObject.layer);
                part.gameObject.layer = portraitLayer;
            }
        }

        private static float Beyond(float value, float slack) => value - Mathf.Clamp(value, -slack, slack);
    }
}
