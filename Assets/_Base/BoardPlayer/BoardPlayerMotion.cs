using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>Presentation only. The board decides turns and supplies a destination StandPoint.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Animator))]
    public sealed class BoardPlayerMotion : MonoBehaviour
    {
        static readonly int JumpState = Animator.StringToHash("Base Layer.BoardJump");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        const float Takeoff = 6f / 28f;
        const float Landing = 20f / 28f;

        Animator animator;
        SkinnedMeshRenderer skin;
        MaterialPropertyBlock colors;
        Vector3 departure, destination;
        public bool IsJumping { get; private set; }

        void Awake()
        {
            animator = GetComponent<Animator>();
            skin = GetComponentInChildren<SkinnedMeshRenderer>();
        }

        // The two material assets remain the defaults for every other pawn.
        public void SetColors(Color body, Color eyes)
        {
            colors ??= new MaterialPropertyBlock();
            for (int slot = 0; slot < 2; slot++)
            {
                skin.GetPropertyBlock(colors, slot);
                colors.SetColor(BaseColor, slot == 0 ? body : eyes);
                skin.SetPropertyBlock(colors, slot);
            }
        }

        public bool JumpTo(Transform standPoint)
        {
            if (!standPoint || IsJumping || !isActiveAndEnabled || !animator.isActiveAndEnabled)
                return false;

            departure = transform.position;
            destination = standPoint.position;
            IsJumping = true;
            animator.Play(JumpState, 0, 0f);
            return true;
        }

        void LateUpdate()
        {
            if (!IsJumping) return;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.fullPathHash != JumpState || state.normalizedTime >= 1f)
            {
                transform.position = destination;
                IsJumping = false;
                return;
            }

            // The FBX moves the hips vertically. Only the board displacement belongs here.
            float t = Mathf.InverseLerp(Takeoff, Landing, state.normalizedTime);
            transform.position = Vector3.Lerp(departure, destination, t);
        }

        void OnDisable() => IsJumping = false;
    }
}
