using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    public sealed class FiveSecondTimerParticipantView : MonoBehaviour
    {
        [SerializeField] private Renderer bodyRenderer;
        [SerializeField] private Renderer pedestalRenderer;
        [SerializeField] private Renderer indicatorRenderer;
        [SerializeField] private Transform indicatorTransform;
        [SerializeField] private Vector3 overheadOffset = new Vector3(0f, 2.2f, 0f);
        [SerializeField] private float positionLerpSpeed = 12f;

        [Header("상태 색상")]
        [SerializeField] private Color idleIndicatorColor = new Color(0.35f, 0.39f, 0.48f, 1f);
        [SerializeField] private Color readyIndicatorColor = new Color(0.24f, 0.85f, 0.49f, 1f);
        [SerializeField] private Color playingIndicatorColor = new Color(0.98f, 0.78f, 0.22f, 1f);
        [SerializeField] private Color submittedIndicatorColor = new Color(0.30f, 0.76f, 1.00f, 1f);
        [SerializeField] private Color timedOutIndicatorColor = new Color(0.92f, 0.32f, 0.32f, 1f);

        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropertyId = Shader.PropertyToID("_Color");

        private MaterialPropertyBlock propertyBlock;
        private Vector3 targetPosition;
        private bool hasTargetPosition;
        private bool isPulsing;
        private Vector3 indicatorBaseLocalPosition;

        public Vector3 OverheadWorldPosition => transform.position + overheadOffset;

        private void Awake()
        {
            propertyBlock = new MaterialPropertyBlock();
            if (indicatorTransform != null)
                indicatorBaseLocalPosition = indicatorTransform.localPosition;
        }

        private void Update()
        {
            if (hasTargetPosition)
            {
                float t = 1f - Mathf.Exp(-positionLerpSpeed * Time.deltaTime);
                transform.position = Vector3.Lerp(transform.position, targetPosition, t);
            }

            if (indicatorTransform != null)
            {
                float bob = isPulsing ? Mathf.Sin(Time.time * 6f) * 0.08f : 0f;
                indicatorTransform.localPosition = indicatorBaseLocalPosition + new Vector3(0f, bob, 0f);
            }
        }

        public void SetTargetPosition(Vector3 worldPosition, bool immediate)
        {
            targetPosition = worldPosition;
            hasTargetPosition = true;
            if (immediate)
                transform.position = worldPosition;
        }

        public void ApplyVisualState(Color slotColor, FiveSecondTimerPhase phase, FiveSecondTimerPlayerState state)
        {
            ApplyColor(bodyRenderer, slotColor);

            Color pedestalColor = Color.Lerp(slotColor, new Color(0.12f, 0.14f, 0.20f, 1f), 0.55f);
            ApplyColor(pedestalRenderer, pedestalColor);

            Color lampColor = idleIndicatorColor;
            isPulsing = false;

            switch (phase)
            {
                case FiveSecondTimerPhase.WaitingPlayers:
                    lampColor = idleIndicatorColor;
                    break;
                case FiveSecondTimerPhase.WaitingReady:
                    lampColor = state.IsReady ? readyIndicatorColor : idleIndicatorColor;
                    isPulsing = state.IsReady;
                    break;
                case FiveSecondTimerPhase.Countdown:
                    lampColor = readyIndicatorColor;
                    isPulsing = true;
                    break;
                case FiveSecondTimerPhase.Playing:
                    lampColor = state.HasSubmitted ? submittedIndicatorColor : playingIndicatorColor;
                    isPulsing = !state.HasSubmitted;
                    break;
                case FiveSecondTimerPhase.Ended:
                    lampColor = state.HasSubmitted ? submittedIndicatorColor : (state.IsTimedOut ? timedOutIndicatorColor : idleIndicatorColor);
                    break;
            }

            ApplyColor(indicatorRenderer, lampColor);
        }

        private void ApplyColor(Renderer targetRenderer, Color color)
        {
            if (targetRenderer == null)
                return;

            if (propertyBlock == null)
                propertyBlock = new MaterialPropertyBlock();

            targetRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(BaseColorPropertyId, color);
            propertyBlock.SetColor(ColorPropertyId, color);
            targetRenderer.SetPropertyBlock(propertyBlock);
        }
    }
}
