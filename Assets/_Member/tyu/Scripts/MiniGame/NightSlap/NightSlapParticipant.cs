using System.Collections.Generic;
using HaemulBibim.Board;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HaemulBibim.Tyu.MiniGame.NightSlap
{
    [RequireComponent(typeof(CapsuleCollider))]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class NightSlapParticipant : MonoBehaviour
    {
        [Header("모델 및 애니메이션")]
        [SerializeField] private Animator animator;
        [SerializeField] private Transform modelRoot;
        [SerializeField] private BoardPlayerMotion lookAvatar;
        [SerializeField] private float moveSpeed = 4.8f;
        [SerializeField] private float turnSpeed = 720f;
        [SerializeField] private float slapLockDuration = 0.75f;
        [SerializeField, Range(0f, 1f)] private float hitWindowStartNormalized = 0.16f;
        [SerializeField, Range(0f, 1f)] private float hitWindowEndNormalized = 0.70f;
        [SerializeField] private string runningParameterName = "Running";
        [SerializeField] private string slapParameterName = "Slap";

        [Header("손 슬리퍼")]
        [SerializeField] private Transform slipperMount;
        [SerializeField] private Renderer[] slipperSoleRenderers;
        [SerializeField] private Renderer[] slipperStrapRenderers;

        [Header("공격 번쩍임 및 피격 스포트라이트")]
        [SerializeField] private Light localVisionLight;
        [SerializeField] private float slapFlashDuration = 0.28f;
        [SerializeField] private float slapFlashPeakIntensity = 18f;
        [SerializeField] private float slapFlashRange = 4.6f;
        [SerializeField] private float slapFlashLightHeight = 1.45f;
        [SerializeField] private float impactLightDuration = 1.25f;
        [SerializeField] private float impactLightPeakIntensity = 24f;
        [SerializeField] private float impactLightRange = 7.5f;

        [Header("피격 로켓 핀볼 및 폭발 연출")]
        [SerializeField] private ParticleSystem rocketSmokeParticles;
        [SerializeField] private ParticleSystem rocketExplosionParticles;
        [SerializeField] private Vector2 roomBounceHalfExtents = new Vector2(3.55f, 3.55f);
        [SerializeField] private float rocketPinballSpeed = 72f;
        [SerializeField] private float rocketBounceSpeedMultiplier = 1.02f;
        [SerializeField] private int maxWallBounces = 10;
        [SerializeField] private float explodeDelayAfterFinalBounce = 0.14f;
        [SerializeField] private float rocketFlightHeight = 0.85f;
        [SerializeField] private float rocketSpinSpeed = 960f;
        [SerializeField] private float rocketMaxFlightDuration = 3.5f;

        private Rigidbody body;
        private CapsuleCollider bodyCollider;
        private MaterialPropertyBlock propertyBlock;
        private int runningParamHash;
        private int slapParamHash;

        private Color bodyColor = Color.white;
        private float slapRemaining;
        private float slapElapsed;
        private Vector3 prevSlipperWorldPos;
        private bool hasPrevSlipperPos;
        private float flashRemaining;
        private float flashTotalDuration;
        private float impactLightRemaining;
        private float impactLightTotalDuration;
        private bool isLocalControlled;
        private bool isRemoteControlled;
        private bool isMoving;
        private bool isKnockedOut;
        private bool isRocketFlying;
        private bool isExploded;
        private Vector3 rocketVelocity;
        private Vector3 rocketSpinAxis;
        private float rocketElapsed;
        private int wallBounceCount;
        private float postFinalBounceElapsed;

        public event System.Action WallBounced;
        public event System.Action Exploded;
        private bool hasRemoteTarget;
        private Vector3 remoteTargetPosition;
        private float remoteTargetYaw;
        private bool remoteIsRunning;
        private Vector2 bufferedMoveInput;
        private bool canMoveNow = true;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        public int SlotId { get; private set; }
        public string DisplayName { get; private set; }
        public Color BodyColor => bodyColor;
        public bool IsLocalControlled => isLocalControlled;
        public bool IsMoving => isMoving;
        public bool IsSlapping => slapRemaining > 0f;
        public bool IsSlipperHitActive
        {
            get
            {
                if (isKnockedOut || slapRemaining <= 0f || slapLockDuration <= 0.01f)
                    return false;

                float normalized = slapElapsed / slapLockDuration;
                return normalized >= hitWindowStartNormalized && normalized <= hitWindowEndNormalized;
            }
        }
        public Vector3 SlipperWorldPosition => slipperMount != null
            ? slipperMount.position
            : transform.position + FacingDirection * 0.6f + Vector3.up * 0.7f;
        public Vector3 PreviousSlipperWorldPosition => hasPrevSlipperPos ? prevSlipperWorldPos : SlipperWorldPosition;
        public bool IsFlashing => flashRemaining > 0f;
        public bool IsImpactLit => impactLightRemaining > 0f || isRocketFlying;
        public bool IsKnockedOut => isKnockedOut;
        public bool IsRocketFlying => isRocketFlying;
        public bool IsExploded => isExploded;
        public CapsuleCollider BodyCollider => bodyCollider;
        public Vector3 FacingDirection => modelRoot != null ? modelRoot.forward : transform.forward;
        public float ModelYaw => modelRoot != null ? modelRoot.eulerAngles.y : transform.eulerAngles.y;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            bodyCollider = GetComponent<CapsuleCollider>();
            propertyBlock = new MaterialPropertyBlock();

            if (animator == null)
                animator = GetComponentInChildren<Animator>(true);
            if (modelRoot == null && animator != null)
                modelRoot = animator.transform;
            if (lookAvatar == null)
                lookAvatar = GetComponentInChildren<BoardPlayerMotion>(true);

            runningParamHash = Animator.StringToHash(runningParameterName);
            slapParamHash = Animator.StringToHash(slapParameterName);

            ConfigurePhysicsBody();
        }

        private void ConfigurePhysicsBody()
        {
            if (body == null) return;
            body.useGravity = false;
            body.isKinematic = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            body.constraints = RigidbodyConstraints.FreezePositionY |
                               RigidbodyConstraints.FreezeRotationX |
                               RigidbodyConstraints.FreezeRotationY |
                               RigidbodyConstraints.FreezeRotationZ;
        }

        public void Configure(
            int slotId,
            string displayName,
            Color fallbackColor,
            Vector3 spawnPos,
            Quaternion spawnRot,
            bool localControlled,
            bool remoteControlled,
            bool hasCustomLook,
            PlayerLook look)
        {
            SlotId = slotId;
            DisplayName = displayName;
            isLocalControlled = localControlled;
            isRemoteControlled = remoteControlled;
            slapRemaining = 0f;
            slapElapsed = 0f;
            hasPrevSlipperPos = false;
            flashRemaining = 0f;
            flashTotalDuration = 0f;
            impactLightRemaining = 0f;
            impactLightTotalDuration = 0f;
            isMoving = false;
            isKnockedOut = false;
            isRocketFlying = false;
            isExploded = false;
            rocketElapsed = 0f;
            wallBounceCount = 0;
            postFinalBounceElapsed = 0f;
            hasRemoteTarget = false;
            remoteIsRunning = false;
            bufferedMoveInput = Vector2.zero;

            gameObject.SetActive(true);
            if (modelRoot != null)
                modelRoot.gameObject.SetActive(true);
            if (bodyCollider != null)
                bodyCollider.enabled = true;
            ConfigurePhysicsBody();
            if (rocketSmokeParticles != null)
                rocketSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (rocketExplosionParticles != null)
                rocketExplosionParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            transform.position = spawnPos;
            transform.rotation = Quaternion.identity;
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.position = spawnPos;
            }
            if (modelRoot != null && modelRoot != transform)
                modelRoot.rotation = spawnRot;

            if (hasCustomLook && lookAvatar != null && PlayerLookCatalog.Instance != null)
            {
                PlayerLook validated = PlayerLookCatalog.Instance.Validate(look);
                bodyColor = PlayerLookCatalog.Instance.Bodies[validated.Body];
                PlayerLookView.Apply(lookAvatar, validated);
            }
            else
            {
                bodyColor = fallbackColor;
                ApplyFallbackBodyColor(fallbackColor);
            }

            ApplySlipperColor(bodyColor);

            if (localVisionLight != null)
                localVisionLight.enabled = false;
        }

        public void SetActionAllowed(bool allowed)
        {
            canMoveNow = allowed && !isKnockedOut;
            if (!canMoveNow)
            {
                bufferedMoveInput = Vector2.zero;
                isMoving = false;
                if (body != null)
                    body.linearVelocity = Vector3.zero;
            }
        }

        public void SetLocalVisionLight(bool active)
        {
            if (impactLightRemaining > 0f)
                return;

            if (!active)
                flashRemaining = 0f;

            if (localVisionLight != null)
                localVisionLight.enabled = active && isLocalControlled && !isKnockedOut;
        }

        public void TriggerSlapFlash()
        {
            if (localVisionLight == null || isKnockedOut)
                return;

            flashTotalDuration = Mathf.Max(0.05f, slapFlashDuration);
            flashRemaining = flashTotalDuration;
            localVisionLight.transform.localPosition = new Vector3(0f, slapFlashLightHeight, 0f);
            localVisionLight.color = Color.Lerp(Color.white, bodyColor, 0.25f);
            localVisionLight.range = slapFlashRange;
            localVisionLight.intensity = slapFlashPeakIntensity;
            localVisionLight.enabled = true;
        }

        public void TriggerImpactSpotlight()
        {
            if (localVisionLight == null)
                return;

            flashRemaining = 0f;
            impactLightTotalDuration = Mathf.Max(0.2f, impactLightDuration);
            impactLightRemaining = impactLightTotalDuration;
            localVisionLight.transform.localPosition = new Vector3(0f, slapFlashLightHeight, 0f);
            localVisionLight.color = new Color(1f, 0.96f, 0.88f);
            localVisionLight.range = impactLightRange;
            localVisionLight.intensity = impactLightPeakIntensity;
            localVisionLight.enabled = true;
        }

        public void KnockOut(Vector3 launchDirection)
        {
            if (isKnockedOut)
                return;

            isKnockedOut = true;
            canMoveNow = false;
            slapRemaining = 0f;
            slapElapsed = 0f;
            hasPrevSlipperPos = false;
            flashRemaining = 0f;
            bufferedMoveInput = Vector2.zero;
            isMoving = false;

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }

            if (animator != null)
            {
                animator.SetBool(runningParamHash, false);
                animator.ResetTrigger(slapParamHash);
                animator.CrossFadeInFixedTime("Collapse", 0.05f, 0, 0f);
            }

            TriggerImpactSpotlight();

            // 죽인 사람의 반대 방향으로 빠르게 발사해 방 벽에 3번 튕기고 폭발
            Vector3 flatDir = launchDirection;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude < 0.001f)
                flatDir = -FacingDirection;
            flatDir.Normalize();

            rocketVelocity = flatDir * rocketPinballSpeed;
            rocketSpinAxis = Vector3.Cross(Vector3.up, flatDir).normalized;
            if (rocketSpinAxis.sqrMagnitude < 0.001f)
                rocketSpinAxis = Vector3.right;

            rocketElapsed = 0f;
            wallBounceCount = 0;
            postFinalBounceElapsed = 0f;
            isExploded = false;
            isRocketFlying = true;

            if (rocketSmokeParticles != null)
            {
                rocketSmokeParticles.Clear(true);
                rocketSmokeParticles.Play(true);
            }
        }

        public bool ConsumeLocalAttackInput()
        {
            if (!isLocalControlled || isKnockedOut || !canMoveNow || IsSlapping)
                return false;

            return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
        }

        public void PlayEmote(string stateName)
        {
            if (isKnockedOut || animator == null || string.IsNullOrEmpty(stateName))
                return;

            isMoving = false;
            animator.SetBool(runningParamHash, false);
            animator.CrossFadeInFixedTime(stateName, 0.1f, 0, 0f);
        }

        public void StopEmote()
        {
            if (isKnockedOut || animator == null)
                return;

            animator.CrossFadeInFixedTime("Idle", 0.08f, 0, 0f);
        }

        public void PlaySlap()
        {
            if (isKnockedOut)
                return;

            slapRemaining = slapLockDuration;
            slapElapsed = 0f;
            hasPrevSlipperPos = false;
            isMoving = false;
            if (body != null)
                body.linearVelocity = Vector3.zero;

            if (animator != null)
            {
                animator.SetBool(runningParamHash, false);
                animator.ResetTrigger(slapParamHash);
                animator.SetTrigger(slapParamHash);
            }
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

        public void RecordSlipperPosition()
        {
            prevSlipperWorldPos = SlipperWorldPosition;
            hasPrevSlipperPos = true;
        }

        private void Update()
        {
            if (slapRemaining > 0f)
            {
                slapElapsed += Time.deltaTime;
                slapRemaining = Mathf.Max(0f, slapRemaining - Time.deltaTime);
                if (slapRemaining <= 0f)
                    hasPrevSlipperPos = false;
            }

            if (isRocketFlying)
            {
                // 날아다니는 동안 임팩트 조명을 밝게 유지
                if (localVisionLight != null)
                {
                    localVisionLight.enabled = true;
                    localVisionLight.intensity = impactLightPeakIntensity;
                }
            }
            else if (impactLightRemaining > 0f)
            {
                impactLightRemaining = Mathf.Max(0f, impactLightRemaining - Time.unscaledDeltaTime);
                if (localVisionLight != null)
                {
                    if (impactLightRemaining <= 0f)
                    {
                        localVisionLight.intensity = 0f;
                        localVisionLight.enabled = false;
                    }
                    else
                    {
                        float t = impactLightRemaining / Mathf.Max(0.01f, impactLightTotalDuration);
                        localVisionLight.intensity = impactLightPeakIntensity * t;
                    }
                }
            }
            else if (flashRemaining > 0f)
            {
                flashRemaining = Mathf.Max(0f, flashRemaining - Time.unscaledDeltaTime);
                if (localVisionLight != null)
                {
                    if (flashRemaining <= 0f)
                    {
                        localVisionLight.intensity = 0f;
                        localVisionLight.enabled = false;
                    }
                    else
                    {
                        float t = flashRemaining / Mathf.Max(0.01f, flashTotalDuration);
                        localVisionLight.intensity = slapFlashPeakIntensity * (t * t);
                    }
                }
            }

            if (isRocketFlying)
            {
                UpdateRocketFlight(Time.deltaTime);
                return;
            }

            if (isLocalControlled)
            {
                if (!isKnockedOut && canMoveNow && !IsSlapping)
                    bufferedMoveInput = ReadMoveInput();
                else
                    bufferedMoveInput = Vector2.zero;
            }
            else if (isRemoteControlled && hasRemoteTarget && !isKnockedOut)
            {
                float blend = 1f - Mathf.Exp(-18f * Time.deltaTime);
                Vector3 nextPos = Vector3.Lerp(transform.position, remoteTargetPosition, blend);
                transform.position = nextPos;
                if (body != null)
                    body.position = nextPos;

                if (modelRoot != null)
                {
                    Quaternion targetRot = Quaternion.Euler(0f, remoteTargetYaw, 0f);
                    modelRoot.rotation = Quaternion.RotateTowards(modelRoot.rotation, targetRot, turnSpeed * 1.4f * Time.deltaTime);
                }

                isMoving = remoteIsRunning;
            }

            if (animator != null && !isKnockedOut)
                animator.SetBool(runningParamHash, isMoving && !IsSlapping);
        }

        private void UpdateRocketFlight(float dt)
        {
            rocketElapsed += dt;

            Vector3 pos = transform.position + rocketVelocity * dt;
            pos.y = Mathf.MoveTowards(pos.y, rocketFlightHeight, 8f * dt);

            bool bounced = false;
            if (pos.x <= -roomBounceHalfExtents.x)
            {
                pos.x = -roomBounceHalfExtents.x;
                rocketVelocity.x = Mathf.Abs(rocketVelocity.x);
                bounced = true;
            }
            else if (pos.x >= roomBounceHalfExtents.x)
            {
                pos.x = roomBounceHalfExtents.x;
                rocketVelocity.x = -Mathf.Abs(rocketVelocity.x);
                bounced = true;
            }

            if (pos.z <= -roomBounceHalfExtents.y)
            {
                pos.z = -roomBounceHalfExtents.y;
                rocketVelocity.z = Mathf.Abs(rocketVelocity.z);
                bounced = true;
            }
            else if (pos.z >= roomBounceHalfExtents.y)
            {
                pos.z = roomBounceHalfExtents.y;
                rocketVelocity.z = -Mathf.Abs(rocketVelocity.z);
                bounced = true;
            }

            transform.position = pos;

            if (bounced)
            {
                wallBounceCount++;
                // 반사 시 살짝 각도를 틀고 가속해 역동적으로 튕기게 한다.
                float jitter = ((wallBounceCount % 2 == 0) ? 1f : -1f) * 14f;
                rocketVelocity = Quaternion.Euler(0f, jitter, 0f) * rocketVelocity * rocketBounceSpeedMultiplier;
                Vector3 flat = new Vector3(rocketVelocity.x, 0f, rocketVelocity.z).normalized;
                rocketSpinAxis = Vector3.Cross(Vector3.up, flat).normalized;

                if (rocketSmokeParticles != null)
                    rocketSmokeParticles.Emit(10);

                WallBounced?.Invoke();
            }

            if (modelRoot != null)
                modelRoot.Rotate(rocketSpinAxis, rocketSpinSpeed * dt, Space.World);

            if (wallBounceCount >= maxWallBounces)
            {
                postFinalBounceElapsed += dt;
                if (postFinalBounceElapsed >= explodeDelayAfterFinalBounce)
                {
                    Explode();
                    return;
                }
            }

            if (rocketElapsed >= rocketMaxFlightDuration)
                Explode();
        }

        private void Explode()
        {
            if (isExploded)
                return;

            isExploded = true;
            isRocketFlying = false;

            if (rocketSmokeParticles != null)
                rocketSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);

            if (modelRoot != null)
                modelRoot.gameObject.SetActive(false);

            if (rocketExplosionParticles != null)
            {
                rocketExplosionParticles.Clear(true);
                rocketExplosionParticles.Play(true);
            }

            // 폭발 순간 주황빛으로 강하게 번쩍인 뒤 빠르게 페이드 아웃
            if (localVisionLight != null)
            {
                localVisionLight.color = new Color(1f, 0.72f, 0.35f);
                localVisionLight.range = impactLightRange * 1.15f;
                localVisionLight.intensity = impactLightPeakIntensity * 1.35f;
                localVisionLight.enabled = true;
            }
            impactLightTotalDuration = 0.48f;
            impactLightRemaining = 0.48f;

            Exploded?.Invoke();
        }

        private void FixedUpdate()
        {
            if (!isLocalControlled || body == null || isKnockedOut)
                return;

            if (isKnockedOut || !canMoveNow || IsSlapping || bufferedMoveInput.sqrMagnitude < 0.001f)
            {
                body.linearVelocity = Vector3.zero;
                isMoving = false;
                return;
            }

            Vector3 dir = new Vector3(bufferedMoveInput.x, 0f, bufferedMoveInput.y);
            if (dir.sqrMagnitude > 1f)
                dir.Normalize();

            body.linearVelocity = dir * moveSpeed;
            isMoving = true;

            if (modelRoot != null)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                modelRoot.rotation = Quaternion.RotateTowards(modelRoot.rotation, targetRot, turnSpeed * Time.fixedDeltaTime);
            }
        }

        private static Vector2 ReadMoveInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return Vector2.zero;

            float x = 0f;
            float y = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
            return new Vector2(x, y);
        }

        private void ApplyFallbackBodyColor(Color color)
        {
            if (lookAvatar == null) return;
            foreach (Renderer r in lookAvatar.GetComponentsInChildren<Renderer>(true))
            {
                if (slipperMount != null && r.transform.IsChildOf(slipperMount))
                    continue;
                if (r.gameObject.name.Contains("Eye"))
                    continue;

                r.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(BaseColorId, color);
                propertyBlock.SetColor(ColorId, color);
                r.SetPropertyBlock(propertyBlock);
            }
        }

        private void ApplySlipperColor(Color color)
        {
            Color soleColor = Color.Lerp(color, Color.white, 0.28f);
            Color strapColor = Color.Lerp(color, Color.black, 0.15f);

            if (slipperSoleRenderers != null)
            {
                foreach (Renderer r in slipperSoleRenderers)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(propertyBlock);
                    propertyBlock.SetColor(BaseColorId, soleColor);
                    propertyBlock.SetColor(ColorId, soleColor);
                    r.SetPropertyBlock(propertyBlock);
                }
            }

            if (slipperStrapRenderers != null)
            {
                foreach (Renderer r in slipperStrapRenderers)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(propertyBlock);
                    propertyBlock.SetColor(BaseColorId, strapColor);
                    propertyBlock.SetColor(ColorId, strapColor);
                    r.SetPropertyBlock(propertyBlock);
                }
            }
        }
    }
}
