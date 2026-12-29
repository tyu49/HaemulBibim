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

        private Rigidbody body;
        private IBombParticipantInput inputSource;
        private MaterialPropertyBlock propertyBlock;
        private Color baseColor = Color.white;
        private Vector2 arenaHalfExtents = new Vector2(8.5f, 8.5f);
        private Vector3 spawnPosition;
        private float moveSpeed = 6.5f;
        private float passRadius = 3f;
        private float fixedY = 1f;

        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropertyId = Shader.PropertyToID("_Color");

        public int ParticipantId { get; private set; }
        public string DisplayName { get; private set; }
        public bool IsAlive { get; private set; }
        public bool HasBomb { get; private set; }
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

            ConfigurePhysicsBody();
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

            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.position = spawnPosition;
            }

            transform.position = spawnPosition;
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
            inputSource?.ClearBufferedInput();
            RefreshVisuals();
            gameObject.SetActive(false);
        }

        public bool ConsumePassRequest()
        {
            if (!IsAlive || inputSource == null)
                return false;

            return inputSource.ConsumePassPressed();
        }

        public void ClearInputBuffer()
        {
            inputSource?.ClearBufferedInput();
        }

        public void TickMovement(float fixedDeltaTime)
        {
            if (!IsAlive || inputSource == null || body == null)
                return;

            Vector2 move = inputSource.GetMoveInput();
            if (move.sqrMagnitude <= 0.0001f)
            {
                body.linearVelocity = Vector3.zero;
                return;
            }

            Vector3 delta = new Vector3(move.x, 0f, move.y) * (moveSpeed * fixedDeltaTime);
            Vector3 nextPos = body.position + delta;
            nextPos.x = Mathf.Clamp(nextPos.x, -arenaHalfExtents.x, arenaHalfExtents.x);
            nextPos.y = fixedY;
            nextPos.z = Mathf.Clamp(nextPos.z, -arenaHalfExtents.y, arenaHalfExtents.y);

            body.MovePosition(nextPos);
        }

        private void ConfigurePhysicsBody()
        {
            if (body == null)
                return;

            body.useGravity = false;
            body.isKinematic = false;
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
                passRangeRing.SetPosition(i, new Vector3(x, -0.92f, z));
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = HasBomb ? new Color(1f, 0.35f, 0.2f, 0.85f) : new Color(0.2f, 0.8f, 1f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, passRadius);
        }
    }
}
