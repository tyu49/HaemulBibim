using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

using HaemulBibim.Board;

namespace HaemulBibim.Tyu.Board
{
    [DefaultExecutionOrder(-50)]
    public sealed class BoardFreeCameraController : MonoBehaviour
    {
        [SerializeField] private BoardTurnManager manager;
        [SerializeField] private BoardFollowCamera followCamera;
        [SerializeField] private BoardPlayerMotion[] pawns = new BoardPlayerMotion[4];

        [Header("UI")]
        [SerializeField] private Button freeModeButton;
        [SerializeField] private Image buttonBackground;
        [SerializeField] private Text buttonLabel;

        [Header("단축키")]
        [SerializeField] private Key toggleKey = Key.F;

        [Header("줌 설정 (기준 거리 배율)")]
        [SerializeField] private float minZoomScale = 0.5f;
        [SerializeField] private float maxZoomScale = 2.0f;
        [SerializeField] private float minDistance = 5f;
        [SerializeField] private float maxDistanceLimit = 90f;
        [SerializeField] private float zoomStepRate = 0.14f;

        [Header("드래그 설정")]
        [SerializeField] private float dragSpeed = 1f;
        [SerializeField] private float dragThresholdPixels = 4f;
        [SerializeField] private float inertiaDamping = 5f;
        [SerializeField] private float maxThrowSpeed = 80f;
        [SerializeField] private float stopSpeedThreshold = 0.05f;

        [Header("복귀 설정")]
        [SerializeField] private float returnDistance = 8f;

        [Header("지형 최소 높이 설정")]
        [SerializeField] private LayerMask groundLayerMask = ~0;
        [SerializeField] private float rayStartHeight = 100f;
        [SerializeField] private float rayMaxDistance = 250f;
        [SerializeField] private float groundFollowSpeed = 12f;

        [Header("버튼 색상 / 문구")]
        [SerializeField] private Color inactiveColor = new Color(0.18f, 0.24f, 0.36f, 0.92f);
        [SerializeField] private Color activeColor = new Color(0.20f, 0.62f, 0.98f, 1f);
        [SerializeField] private Color lockedColor = new Color(0.25f, 0.25f, 0.28f, 0.65f);
        [SerializeField] private string inactiveText = "자유 이동 (F)";
        [SerializeField] private string activeText = "추적 복귀 (F)";

        private Camera targetCamera;
        private Vector3 center;
        private Vector3 panVelocity;
        private float baseCenterY;
        private float baseDistance;
        private float distance;
        private float pitch;
        private bool freeMode;
        private bool pointerDown;
        private bool isDragging;
        private float dragAccumulated;
        private Vector2 lastPointerPos;
        private BoardTurnPhase lastPhase = BoardTurnPhase.Waiting;
        private bool hasLastPhase;

        public bool IsFreeMode => freeMode;

        public bool CanUseFreeMode
        {
            get
            {
                if (manager == null || !manager.IsSpawned) return true;
                BoardTurnPhase phase = manager.Phase.Value;
                if (phase == BoardTurnPhase.TurnEnd || phase == BoardTurnPhase.MapChange)
                    return false;
                if (manager.IsMyTurn && (phase == BoardTurnPhase.Rolling || phase == BoardTurnPhase.Moving))
                    return false;
                return true;
            }
        }

        private void Awake()
        {
            if (followCamera != null) targetCamera = followCamera.GetComponent<Camera>();
            if (freeModeButton != null) freeModeButton.onClick.AddListener(ToggleFreeMode);
            RefreshButtonVisual();
        }

        private void OnEnable()
        {
            if (manager != null) manager.StateChanged += OnTurnStateChanged;
            OnTurnStateChanged();
        }

        private void OnDisable()
        {
            if (manager != null) manager.StateChanged -= OnTurnStateChanged;
        }

        public void ToggleFreeMode()
        {
            if (!CanUseFreeMode) return;

            if (freeMode) ExitFreeMode(true);
            else EnterFreeMode();
        }

        public void EnterFreeMode()
        {
            if (followCamera == null || !CanUseFreeMode) return;

            center = followCamera.Center;
            panVelocity = Vector3.zero;
            baseCenterY = center.y;
            baseDistance = Mathf.Max(minDistance, followCamera.Distance);
            distance = baseDistance;
            pitch = followCamera.Pitch;
            freeMode = true;
            pointerDown = false;
            isDragging = false;
            dragAccumulated = 0f;
            followCamera.Drive(center, distance, pitch);
            RefreshButtonVisual();
        }

        public void ExitFreeMode(bool returnToActivePawn)
        {
            if (!freeMode) return;

            freeMode = false;
            panVelocity = Vector3.zero;
            pointerDown = false;
            isDragging = false;
            dragAccumulated = 0f;

            if (followCamera != null && returnToActivePawn)
            {
                Transform activePawn = FindActivePawn();
                if (activePawn != null) followCamera.Follow(activePawn, returnDistance);
                else followCamera.LookAtPoint(center, baseDistance);
            }

            RefreshButtonVisual();
        }

        private void OnTurnStateChanged()
        {
            SyncPhaseState();
            RefreshButtonVisual();
        }

        private void Update()
        {
            SyncPhaseState();
            if (BoardSettingsMenu.IsOpen)
            {
                pointerDown = isDragging = false;
                panVelocity = Vector3.zero;
                return;
            }

            if (toggleKey != Key.None && Keyboard.current != null && Keyboard.current[toggleKey].wasPressedThisFrame)
                ToggleFreeMode();

            if (!freeMode || followCamera == null) return;

            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            HandleZoom(mouse);
            HandleDrag(mouse);
            ApplyInertia();
            ApplyMinHeight();
        }

        private void SyncPhaseState()
        {
            if (manager == null || !manager.IsSpawned) return;

            BoardTurnPhase phase = manager.Phase.Value;
            bool phaseChanged = !hasLastPhase || phase != lastPhase;
            if (!phaseChanged && !(freeMode && !CanUseFreeMode)) return;

            hasLastPhase = true;
            lastPhase = phase;

            if (freeMode && !CanUseFreeMode)
            {
                ExitFreeMode(true);
                return;
            }

            if (phaseChanged) RefreshButtonVisual();
        }

        private void LateUpdate()
        {
            if (!freeMode || followCamera == null) return;
            followCamera.Drive(center, distance, pitch);
        }

        private void HandleZoom(Mouse mouse)
        {
            if (IsPointerOverUI()) return;

            float scrollY = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) < 0.001f) return;

            float direction = Mathf.Sign(scrollY);
            float minAllowed = Mathf.Max(minDistance, baseDistance * minZoomScale);
            float maxAllowed = Mathf.Min(maxDistanceLimit, baseDistance * maxZoomScale);
            float factor = direction > 0f ? (1f - zoomStepRate) : (1f / (1f - zoomStepRate));
            distance = Mathf.Clamp(distance * factor, minAllowed, maxAllowed);
        }

        private void HandleDrag(Mouse mouse)
        {
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (IsPointerOverUI()) return;
                pointerDown = true;
                isDragging = false;
                dragAccumulated = 0f;
                panVelocity = Vector3.zero;
                lastPointerPos = mouse.position.ReadValue();
                return;
            }

            if (!pointerDown) return;

            if (!mouse.leftButton.isPressed)
            {
                pointerDown = false;
                isDragging = false;
                return;
            }

            Vector2 currentPos = mouse.position.ReadValue();
            Vector2 delta = currentPos - lastPointerPos;
            lastPointerPos = currentPos;

            if (!isDragging)
            {
                dragAccumulated += delta.magnitude;
                if (dragAccumulated < dragThresholdPixels) return;
                isDragging = true;
            }

            if (delta.sqrMagnitude < 0.0001f)
            {
                panVelocity = Vector3.Lerp(panVelocity, Vector3.zero, 1f - Mathf.Exp(-14f * Time.deltaTime));
                return;
            }

            Transform camTransform = targetCamera != null ? targetCamera.transform : followCamera.transform;
            float fov = targetCamera != null ? targetCamera.fieldOfView : 60f;
            float screenHeight = Mathf.Max(1f, Screen.height);
            float worldPerPixel = (2f * distance * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad)) / screenHeight;

            Vector3 right = Vector3.ProjectOnPlane(camTransform.right, Vector3.up).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(camTransform.forward, Vector3.up).normalized;
            Vector3 move = -(right * delta.x + forward * delta.y) * (worldPerPixel * dragSpeed);
            center += move;

            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 instantVelocity = move / dt;
            panVelocity = Vector3.Lerp(panVelocity, instantVelocity, 1f - Mathf.Exp(-18f * dt));
            panVelocity = Vector3.ClampMagnitude(panVelocity, maxThrowSpeed);
        }

        private void ApplyInertia()
        {
            if (isDragging) return;

            if (panVelocity.sqrMagnitude <= stopSpeedThreshold * stopSpeedThreshold)
            {
                panVelocity = Vector3.zero;
                return;
            }

            float dt = Time.deltaTime;
            center += panVelocity * dt;
            panVelocity *= Mathf.Exp(-inertiaDamping * dt);
        }

        private void ApplyMinHeight()
        {
            Vector3 rayOrigin = new Vector3(center.x, center.y + rayStartHeight, center.z);
            float targetCenterY = baseCenterY;

            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, rayMaxDistance, groundLayerMask, QueryTriggerInteraction.Ignore))
            {
                float sinPitch = Mathf.Sin(Mathf.Max(1f, pitch) * Mathf.Deg2Rad);
                float minZoomDistance = Mathf.Max(minDistance, baseDistance * minZoomScale);
                float minCameraY = hit.point.y + minZoomDistance * sinPitch;
                float requiredCenterY = minCameraY - distance * sinPitch;
                targetCenterY = Mathf.Max(baseCenterY, requiredCenterY);
            }

            center.y = Mathf.Lerp(center.y, targetCenterY, 1f - Mathf.Exp(-groundFollowSpeed * Time.deltaTime));
        }

        private Transform FindActivePawn()
        {
            if (manager == null || !manager.IsSpawned || pawns == null) return null;

            ulong activeId = manager.ActiveClientId.Value;
            foreach (BoardTurnPlayer player in manager.Players)
            {
                if (player.ClientId != activeId) continue;
                int slot = player.Slot;
                if (slot >= 0 && slot < pawns.Length && pawns[slot] != null)
                    return pawns[slot].transform;
                break;
            }

            return null;
        }

        private void RefreshButtonVisual()
        {
            bool allowed = CanUseFreeMode;
            if (freeModeButton != null) freeModeButton.interactable = allowed;
            if (buttonLabel != null) buttonLabel.text = freeMode ? activeText : inactiveText;
            if (buttonBackground != null)
                buttonBackground.color = !allowed ? lockedColor : (freeMode ? activeColor : inactiveColor);
        }

        private static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }
    }
}
