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
        private Vector3 spawnPosition;
        private Vector3 slideVelocity;
        private float moveSpeed = 6.5f;
        private float passRadius = 3f;
        private float fixedY = 1f;
        private float stunRemaining;
        private float physicsFreeRemaining;
        private bool isPhysicsFree;

        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropertyId = Shader.PropertyToID("_Color");

        public int ParticipantId { get; private set; }
        public string DisplayName { get; private set; }
        public bool IsAlive { get; private set; }
        public bool HasBomb { get; private set; }
        public bool IsStunned => stunRemaining > 0f;
        public bool IsPhysicsFree => isPhysicsFree;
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
                bodyRenderer = GetComponent<Renderer>();

            ConfigureGroundedPhysicsBody();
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
            float bombPassRadius)
        {
            ParticipantId = participantId;
            DisplayName = displayName;
            baseColor = color;
            spawnPosition = initialPosition;
            fixedY = initialPosition.y;
            arenaHalfExtents = arenaBoundsHalfExtents;
            moveSpeed = participantMoveSpeed;
            passRadius = bombPassRadius;

            if (inputSource == null)
                inputSource = GetComponent<IBombParticipantInput>();

            UpdatePassRangeRingGeometry();
            ResetForMatch();
        }

        public void ResetForMatch()
        {
            gameObject.SetActive(true);
            IsAlive = true;
            HasBomb = false;
            stunRemaining = 0f;
            physicsFreeRemaining = 0f;
            isPhysicsFree = false;
            slideVelocity = Vector3.zero;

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
            inputSource?.ClearBufferedInput();
            RefreshVisuals();
        }

        public void SetBombHeld(bool held)
        {
            HasBomb = held;
            RefreshVisuals();
        }

        public void SetEliminated()
        {
            IsAlive = false;
            HasBomb = false;
            stunRemaining = 0f;
            physicsFreeRemaining = 0f;
            isPhysicsFree = false;
            slideVelocity = Vector3.zero;
            inputSource?.ClearBufferedInput();
            RefreshVisuals();
            gameObject.SetActive(false);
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

        public bool ConsumePassRequest()
        {
            if (!IsAlive || inputSource == null)
                return false;

            if (stunRemaining > 0f)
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
                TickResidualSlide(fixedDeltaTime);
                return;
            }

            Vector2 move = inputSource != null ? inputSource.GetMoveInput() : Vector2.zero;
            if (move.sqrMagnitude > 0.0001f)
            {
                slideVelocity = Vector3.zero;
                Vector3 delta = new Vector3(move.x, 0f, move.y) * (moveSpeed * fixedDeltaTime);
                MoveClampedOnPlane(delta);
                return;
            }

            if (slideVelocity.sqrMagnitude > 0.0025f)
            {
                TickResidualSlide(fixedDeltaTime);
                return;
            }

            slideVelocity = Vector3.zero;
            body.linearVelocity = Vector3.zero;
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
            nextPos.x = Mathf.Clamp(nextPos.x, -arenaHalfExtents.x, arenaHalfExtents.x);
            nextPos.y = fixedY;
            nextPos.z = Mathf.Clamp(nextPos.z, -arenaHalfExtents.y, arenaHalfExtents.y);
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
            uprightPos.x = Mathf.Clamp(uprightPos.x, -arenaHalfExtents.x, arenaHalfExtents.x);
            uprightPos.y = fixedY;
            uprightPos.z = Mathf.Clamp(uprightPos.z, -arenaHalfExtents.y, arenaHalfExtents.y);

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

            if (pos.y < 0.25f)
            {
                pos.y = 0.25f;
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

                Color targetColor = HasBomb ? bombHighlightColor : baseColor;
                bodyRenderer.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(BaseColorPropertyId, targetColor);
                propertyBlock.SetColor(ColorPropertyId, targetColor);
                bodyRenderer.SetPropertyBlock(propertyBlock);
            }

            if (bombIndicatorObject != null)
            {
                bombIndicatorObject.SetActive(IsAlive && HasBomb);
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
            worldPos.y = 0.05f;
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
