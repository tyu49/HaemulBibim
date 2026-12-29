using System;
using HaemulBibim.Board;
using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    [RequireComponent(typeof(CapsuleCollider))]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class BombPassParticipant : MonoBehaviour
    {
        [SerializeField] private Renderer bodyRenderer;
        [SerializeField] private GameObject bombIndicatorObject;
        [SerializeField] private LineRenderer passRangeRing;
        [SerializeField] private Color bombHighlightColor = new Color(0.95f, 0.22f, 0.2f, 1f);
        [SerializeField] private int rangeRingSegments = 48;

        [Header("모델 및 애니메이션")]
        [SerializeField] private Animator animator;
        [SerializeField] private Transform modelRoot;
        [SerializeField] private BoardPlayerMotion lookAvatar;
        [SerializeField] private BombPassDeathEffectPlayer deathEffectPlayer;
        [SerializeField] private float modelTurnSpeed = 720f;
        [SerializeField] private float slapLockDuration = 0.77f;
        [SerializeField] private string runningParameterName = "Running";
        [SerializeField] private string slapParameterName = "Slap";
        [SerializeField] private string slapStateName = "Slap";
        [SerializeField] private bool hideModelUntilConfigured = true;

        [Header("폭탄 피격 넉백 설정")]
        [SerializeField] private float knockbackStunDuration = 0.1f;
        [SerializeField] private float knockbackPhysicsDuration = 0.2f;
        [SerializeField] private float knockbackDistanceSeconds = 1.0f;
        [SerializeField] private float knockbackLinearDamping = 2.0f;
        [SerializeField] private float knockbackSpeedCompensation = 0.85f;
        [SerializeField] private float knockbackUpwardSpeed = 2.6f;

        private Rigidbody body;
        private IBombParticipantInput inputSource;
        private MaterialPropertyBlock propertyBlock;
        private Color baseColor = Color.white;
        private Vector2 arenaHalfExtents = new Vector2(8.5f, 8.5f);
        private bool useRectBoundsClamp = true;
        private Vector3 spawnPosition;
        private Vector3 slideVelocity;
        private float moveSpeed = 6.5f;
        private float passRadius = 3f;
        private float fixedY = 1f;
        private float floorY;
        private float stunRemaining;
        private float slapRemaining;
        private float physicsFreeRemaining;
        private bool isPhysicsFree;
        private bool isMoving;
        private bool isRemoteControlled;
        private bool hasRemoteTarget;
        private bool remoteIsRunning;
        private bool isModelVisible = true;
        private Vector3 remoteTargetPosition;
        private float remoteTargetYaw;
        private int runningParamHash;
        private int slapParamHash;
        private int slapStateHash;
        private Color customEyeColor = new Color(0.16f, 0.17f, 0.24f, 1f);
        private bool hasCustomLook;

        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropertyId = Shader.PropertyToID("_Color");

        public int ParticipantId { get; private set; }
        public string DisplayName { get; private set; }
        public Color BodyColor => baseColor;
        public bool IsAlive { get; private set; }
        public bool HasBomb { get; private set; }
        public bool IsStunned => stunRemaining > 0f;
        public bool IsSlapping => slapRemaining > 0f || IsAnimatorInSlapState();
        public bool IsPhysicsFree => isPhysicsFree;
        public bool IsMoving => isMoving;
        public bool IsRemoteControlled => isRemoteControlled;
        public float ModelYaw => modelRoot != null ? modelRoot.eulerAngles.y : transform.eulerAngles.y;
        public Vector3 CenterPosition => transform.position;

        public float GetGroundedY()
        {
            CapsuleCollider capsule = GetComponent<CapsuleCollider>();
            if (capsule == null)
                return transform.position.y;

            float halfHeight = Mathf.Max(capsule.height * 0.5f, capsule.radius);
            return (halfHeight - capsule.center.y) * transform.lossyScale.y;
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            inputSource = GetComponent<IBombParticipantInput>();
            propertyBlock = new MaterialPropertyBlock();

            if (bodyRenderer == null)
                bodyRenderer = GetComponentInChildren<Renderer>(true);

            if (animator == null)
                animator = GetComponentInChildren<Animator>(true);

            if (modelRoot == null && animator != null)
                modelRoot = animator.transform;

            if (lookAvatar == null)
                lookAvatar = GetComponentInChildren<BoardPlayerMotion>(true);

            if (deathEffectPlayer == null)
                deathEffectPlayer = GetComponent<BombPassDeathEffectPlayer>();

            runningParamHash = Animator.StringToHash(runningParameterName);
            slapParamHash = Animator.StringToHash(slapParameterName);
            slapStateHash = Animator.StringToHash(slapStateName);

            ConfigureGroundedPhysicsBody();

            // 커스터마이징 색상이 적용되기 전에 기본 흰색 모델이 보이지 않도록 숨김
            if (hideModelUntilConfigured)
                SetModelVisible(false);
        }

        private void Update()
        {
            if (slapRemaining > 0f)
            {
                slapRemaining = Mathf.Max(0f, slapRemaining - Time.deltaTime);
            }

            if (isRemoteControlled && hasRemoteTarget && IsAlive && !isPhysicsFree)
            {
                float posBlend = 1f - Mathf.Exp(-18f * Time.deltaTime);
                Vector3 nextPos = Vector3.Lerp(transform.position, remoteTargetPosition, posBlend);
                transform.position = nextPos;
                if (body != null)
                    body.position = nextPos;

                if (modelRoot != null)
                {
                    Quaternion targetRot = Quaternion.Euler(0f, remoteTargetYaw, 0f);
                    modelRoot.rotation = Quaternion.RotateTowards(modelRoot.rotation, targetRot, modelTurnSpeed * 1.4f * Time.deltaTime);
                }

                isMoving = remoteIsRunning;
            }

            UpdateAnimatorState();
        }

        private void LateUpdate()
        {
            KeepPassRangeRingLevel();
        }

        public void Configure(
            int participantId,
            string displayName,
            Color color,
            Vector3 initialPosition,
            Vector2 arenaBoundsHalfExtents,
            float participantMoveSpeed,
            float bombPassRadius,
            bool clampToRectBounds = true,
            bool showModelAfterReset = true)
        {
            ParticipantId = participantId;
            DisplayName = displayName;
            baseColor = color;
            spawnPosition = initialPosition;
            fixedY = initialPosition.y;
            floorY = initialPosition.y - GetGroundedY();
            arenaHalfExtents = arenaBoundsHalfExtents;
            useRectBoundsClamp = clampToRectBounds;
            moveSpeed = participantMoveSpeed;
            passRadius = bombPassRadius;

            if (inputSource == null)
                inputSource = GetComponent<IBombParticipantInput>();

            UpdatePassRangeRingGeometry();
            ResetForMatch(showModelAfterReset);
        }

        public void ResetForMatch()
        {
            ResetForMatch(!hideModelUntilConfigured || hasCustomLook);
        }

        public void ResetForMatch(bool showModel)
        {
            gameObject.SetActive(true);
            IsAlive = true;
            HasBomb = false;
            stunRemaining = 0f;
            slapRemaining = 0f;
            physicsFreeRemaining = 0f;
            isPhysicsFree = false;
            isMoving = false;
            hasRemoteTarget = false;
            remoteIsRunning = false;
            slideVelocity = Vector3.zero;

            deathEffectPlayer?.StopAndReset();

            ConfigureGroundedPhysicsBody();

            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.position = spawnPosition;
                body.rotation = Quaternion.identity;
            }

            transform.position = spawnPosition;
            transform.rotation = Quaternion.identity;
            remoteTargetPosition = spawnPosition;
            remoteTargetYaw = 0f;
            if (modelRoot != null && modelRoot != transform)
                modelRoot.localRotation = Quaternion.identity;

            inputSource?.ClearBufferedInput();
            UpdateAnimatorState();
            RefreshVisuals();
            SetModelVisible(showModel);
        }

        public void SetControlMode(bool remoteControlled)
        {
            isRemoteControlled = remoteControlled;
            hasRemoteTarget = false;
            remoteIsRunning = false;
        }

        public void ApplyRemoteState(Vector3 position, float yawDegrees, bool running)
        {
            remoteTargetPosition = position;
            remoteTargetYaw = yawDegrees;
            remoteIsRunning = running;

            if (!hasRemoteTarget)
            {
                hasRemoteTarget = true;
                transform.position = position;
                if (body != null)
                    body.position = position;
                if (modelRoot != null)
                    modelRoot.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            }
        }

        public void ApplyPlayerLook(PlayerLook look)
        {
            if (lookAvatar == null)
                lookAvatar = GetComponentInChildren<BoardPlayerMotion>(true);

            if (deathEffectPlayer == null)
                deathEffectPlayer = GetComponent<BombPassDeathEffectPlayer>();

            PlayerLookCatalog catalog = PlayerLookCatalog.Instance;
            if (lookAvatar == null || catalog == null)
                return;

            PlayerLook validated = catalog.Validate(look);
            baseColor = catalog.Bodies[validated.Body];
            customEyeColor = catalog.Eyes[validated.Eyes];
            hasCustomLook = true;

            bool prevActive = lookAvatar.gameObject.activeSelf;
            if (!prevActive)
                lookAvatar.gameObject.SetActive(true);

            PlayerLookView.Apply(lookAvatar, validated);
            RefreshVisuals();
            SetModelVisible(IsAlive);
        }

        public void SetModelVisible(bool visible)
        {
            isModelVisible = visible;
            if (modelRoot != null && modelRoot != transform)
            {
                if (modelRoot.gameObject.activeSelf != visible)
                    modelRoot.gameObject.SetActive(visible);
            }
            else if (bodyRenderer != null)
            {
                bodyRenderer.enabled = visible;
            }
        }

        public void SetBombHeld(bool held)
        {
            HasBomb = held;
            RefreshVisuals();
        }

        public void SetEliminated()
        {
            deathEffectPlayer?.StopAndReset();
            IsAlive = false;
            HasBomb = false;
            stunRemaining = 0f;
            slapRemaining = 0f;
            physicsFreeRemaining = 0f;
            isPhysicsFree = false;
            isMoving = false;
            slideVelocity = Vector3.zero;
            inputSource?.ClearBufferedInput();
            UpdateAnimatorState();
            RefreshVisuals();
            gameObject.SetActive(false);
        }

        public float SetEliminatedWithEffect(BombPassDeathEffectType effectType, Action onCompleted = null, Transform lastPasserTransform = null)
        {
            IsAlive = false;
            HasBomb = false;
            stunRemaining = 0f;
            slapRemaining = 0f;
            physicsFreeRemaining = 0f;
            isPhysicsFree = false;
            isMoving = false;
            slideVelocity = Vector3.zero;
            inputSource?.ClearBufferedInput();
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            UpdateAnimatorState();
            RefreshVisuals();
            SetModelVisible(true);

            if (deathEffectPlayer == null)
                deathEffectPlayer = gameObject.AddComponent<BombPassDeathEffectPlayer>();

            float duration = deathEffectPlayer.GetDuration(effectType);
            deathEffectPlayer.Play(effectType, baseColor, customEyeColor, () =>
            {
                gameObject.SetActive(false);
                onCompleted?.Invoke();
            }, lastPasserTransform);
            return duration;
        }

        public void ApplyBombReceivedKnockback(Vector3 awayDirection)
        {
            if (!IsAlive || body == null)
                return;

            Vector3 dir = awayDirection;
            dir.y = 0f;
            if (dir.sqrMagnitude <= 0.0001f)
                dir = Vector3.forward;
            else
                dir.Normalize();

            stunRemaining = Mathf.Max(0f, knockbackStunDuration);
            physicsFreeRemaining = Mathf.Max(0f, knockbackPhysicsDuration);
            isPhysicsFree = physicsFreeRemaining > 0f;
            slideVelocity = Vector3.zero;
            inputSource?.ClearBufferedInput();

            float damping = Mathf.Max(0.1f, knockbackLinearDamping);
            float targetDistance = moveSpeed * Mathf.Max(0f, knockbackDistanceSeconds);
            float horizontalSpeed = targetDistance * damping * Mathf.Max(0.1f, knockbackSpeedCompensation);

            if (isPhysicsFree)
            {
                // 지정 시간 동안 회전을 고정한 채 반대 방향으로 날아가도록 전환
                body.constraints = RigidbodyConstraints.FreezeRotation;
                body.useGravity = true;
                body.linearDamping = damping;
                body.angularVelocity = Vector3.zero;
                body.linearVelocity = dir * horizontalSpeed + Vector3.up * knockbackUpwardSpeed;
            }
            else
            {
                slideVelocity = dir * horizontalSpeed;
            }
        }

        public void TriggerSlap()
        {
            if (!IsAlive || IsSlapping)
                return;

            slapRemaining = Mathf.Max(0.1f, slapLockDuration);
            if (animator != null)
            {
                animator.ResetTrigger(slapParamHash);
                animator.SetTrigger(slapParamHash);
            }
        }

        public bool ConsumePassRequest()
        {
            if (!IsAlive || inputSource == null)
                return false;

            if (stunRemaining > 0f || IsSlapping)
            {
                inputSource.ClearBufferedInput();
                return false;
            }

            return inputSource.ConsumePassPressed();
        }

        public void ClearInputBuffer()
        {
            inputSource?.ClearBufferedInput();
        }

        public void BindInputSource(IBombParticipantInput newInputSource)
        {
            inputSource = newInputSource;
            inputSource?.ClearBufferedInput();
        }

        public void SetBaseColorAndShow(Color color)
        {
            baseColor = color;
            RefreshVisuals();
            SetModelVisible(IsAlive);
        }

        public void TickMovement(float fixedDeltaTime)
        {
            if (!IsAlive || body == null)
                return;

            if (stunRemaining > 0f)
            {
                stunRemaining = Mathf.Max(0f, stunRemaining - fixedDeltaTime);
                inputSource?.ClearBufferedInput();
            }

            if (isPhysicsFree)
            {
                isMoving = false;
                physicsFreeRemaining = Mathf.Max(0f, physicsFreeRemaining - fixedDeltaTime);
                ClampKnockbackInsideArena();

                if (physicsFreeRemaining <= 0f)
                {
                    RestoreGroundedPhysics(preserveHorizontalSlide: true);
                }
                else
                {
                    return;
                }
            }

            if (stunRemaining > 0f)
            {
                isMoving = false;
                TickResidualSlide(fixedDeltaTime);
                return;
            }

            if (isRemoteControlled)
                return;

            Vector2 move = inputSource != null ? inputSource.GetMoveInput() : Vector2.zero;
            if (move.sqrMagnitude > 0.0001f)
            {
                isMoving = true;
                slideVelocity = Vector3.zero;
                Vector3 moveDir = new Vector3(move.x, 0f, move.y);
                RotateModelToward(moveDir, fixedDeltaTime);
                MoveClampedOnPlane(moveDir * (moveSpeed * fixedDeltaTime));
                return;
            }

            isMoving = false;
            if (slideVelocity.sqrMagnitude > 0.0025f)
            {
                TickResidualSlide(fixedDeltaTime);
                return;
            }

            slideVelocity = Vector3.zero;
            body.linearVelocity = Vector3.zero;
        }

        private void RotateModelToward(Vector3 worldDirection, float deltaTime)
        {
            if (modelRoot == null || worldDirection.sqrMagnitude <= 0.0001f)
                return;

            Quaternion targetRotation = Quaternion.LookRotation(worldDirection.normalized, Vector3.up);
            modelRoot.rotation = Quaternion.RotateTowards(modelRoot.rotation, targetRotation, modelTurnSpeed * deltaTime);
        }

        private void UpdateAnimatorState()
        {
            if (animator == null || !animator.isActiveAndEnabled)
                return;

            animator.SetBool(runningParamHash, IsAlive && isMoving && !isPhysicsFree && stunRemaining <= 0f);
        }

        private bool IsAnimatorInSlapState()
        {
            if (animator == null || !animator.isActiveAndEnabled)
                return false;

            if (animator.IsInTransition(0))
                return animator.GetNextAnimatorStateInfo(0).shortNameHash == slapStateHash;

            return animator.GetCurrentAnimatorStateInfo(0).shortNameHash == slapStateHash;
        }

        private void TickResidualSlide(float fixedDeltaTime)
        {
            if (slideVelocity.sqrMagnitude <= 0.0025f)
            {
                slideVelocity = Vector3.zero;
                body.linearVelocity = Vector3.zero;
                return;
            }

            float damping = Mathf.Max(0.1f, knockbackLinearDamping);
            MoveClampedOnPlane(slideVelocity * fixedDeltaTime);
            slideVelocity *= Mathf.Exp(-damping * fixedDeltaTime);
        }

        private void MoveClampedOnPlane(Vector3 delta)
        {
            Vector3 nextPos = body.position + delta;
            if (useRectBoundsClamp)
            {
                nextPos.x = Mathf.Clamp(nextPos.x, -arenaHalfExtents.x, arenaHalfExtents.x);
                nextPos.z = Mathf.Clamp(nextPos.z, -arenaHalfExtents.y, arenaHalfExtents.y);
            }
            nextPos.y = fixedY;
            body.MovePosition(nextPos);
        }

        private void RestoreGroundedPhysics(bool preserveHorizontalSlide)
        {
            Vector3 currentVel = body.linearVelocity;
            slideVelocity = preserveHorizontalSlide
                ? new Vector3(currentVel.x, 0f, currentVel.z)
                : Vector3.zero;

            isPhysicsFree = false;
            physicsFreeRemaining = 0f;
            ConfigureGroundedPhysicsBody();

            Vector3 uprightPos = body.position;
            if (useRectBoundsClamp)
            {
                uprightPos.x = Mathf.Clamp(uprightPos.x, -arenaHalfExtents.x, arenaHalfExtents.x);
                uprightPos.z = Mathf.Clamp(uprightPos.z, -arenaHalfExtents.y, arenaHalfExtents.y);
            }
            uprightPos.y = fixedY;

            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = uprightPos;
            body.rotation = Quaternion.identity;
            transform.position = uprightPos;
            transform.rotation = Quaternion.identity;
        }

        private void ClampKnockbackInsideArena()
        {
            Vector3 pos = body.position;
            Vector3 vel = body.linearVelocity;
            bool clamped = false;

            if (useRectBoundsClamp)
            {
                if (pos.x < -arenaHalfExtents.x)
                {
                    pos.x = -arenaHalfExtents.x;
                    if (vel.x < 0f) vel.x = -vel.x * 0.25f;
                    clamped = true;
                }
                else if (pos.x > arenaHalfExtents.x)
                {
                    pos.x = arenaHalfExtents.x;
                    if (vel.x > 0f) vel.x = -vel.x * 0.25f;
                    clamped = true;
                }

                if (pos.z < -arenaHalfExtents.y)
                {
                    pos.z = -arenaHalfExtents.y;
                    if (vel.z < 0f) vel.z = -vel.z * 0.25f;
                    clamped = true;
                }
                else if (pos.z > arenaHalfExtents.y)
                {
                    pos.z = arenaHalfExtents.y;
                    if (vel.z > 0f) vel.z = -vel.z * 0.25f;
                    clamped = true;
                }
            }

            if (pos.y < fixedY)
            {
                pos.y = fixedY;
                if (vel.y < 0f) vel.y = 0f;
                clamped = true;
            }

            if (clamped)
            {
                body.position = pos;
                body.linearVelocity = vel;
            }
        }

        private void ConfigureGroundedPhysicsBody()
        {
            if (body == null)
                return;

            body.useGravity = false;
            body.isKinematic = false;
            body.linearDamping = 0f;
            body.angularDamping = 0.05f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            body.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
        }

        private void RefreshVisuals()
        {
            if (bodyRenderer != null)
            {
                if (propertyBlock == null)
                    propertyBlock = new MaterialPropertyBlock();

                // 폭탄 보유 여부와 무관하게 원래 커스터마이징 색상 유지
                bodyRenderer.GetPropertyBlock(propertyBlock, 0);
                propertyBlock.SetColor(BaseColorPropertyId, baseColor);
                propertyBlock.SetColor(ColorPropertyId, baseColor);
                bodyRenderer.SetPropertyBlock(propertyBlock, 0);

                if (hasCustomLook && bodyRenderer is SkinnedMeshRenderer smr && smr.sharedMaterials.Length > 1)
                {
                    bodyRenderer.GetPropertyBlock(propertyBlock, 1);
                    propertyBlock.SetColor(BaseColorPropertyId, customEyeColor);
                    propertyBlock.SetColor(ColorPropertyId, customEyeColor);
                    bodyRenderer.SetPropertyBlock(propertyBlock, 1);
                }
            }

            if (bombIndicatorObject != null)
            {
                bombIndicatorObject.SetActive(false);
            }

            if (passRangeRing != null)
            {
                passRangeRing.enabled = IsAlive && HasBomb;
            }
        }

        private void UpdatePassRangeRingGeometry()
        {
            if (passRangeRing == null)
                return;

            int segments = Mathf.Max(16, rangeRingSegments);
            passRangeRing.useWorldSpace = false;
            passRangeRing.loop = true;
            passRangeRing.positionCount = segments;

            float scaleX = Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.x));
            float scaleZ = Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.z));
            float localRadiusX = passRadius / scaleX;
            float localRadiusZ = passRadius / scaleZ;

            float step = Mathf.PI * 2f / segments;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * step;
                float x = Mathf.Cos(angle) * localRadiusX;
                float z = Mathf.Sin(angle) * localRadiusZ;
                passRangeRing.SetPosition(i, new Vector3(x, 0f, z));
            }
        }

        private void KeepPassRangeRingLevel()
        {
            if (passRangeRing == null || !passRangeRing.enabled)
                return;

            Transform ringTransform = passRangeRing.transform;
            Vector3 worldPos = transform.position;
            worldPos.y = floorY + 0.05f;
            ringTransform.position = worldPos;
            ringTransform.rotation = Quaternion.identity;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = HasBomb ? new Color(1f, 0.35f, 0.2f, 0.85f) : new Color(0.2f, 0.8f, 1f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, passRadius);
        }
    }
}
