using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.FiveSecondTimer
{
    public interface IParticipantLayoutStrategy
    {
        Vector3 CalculatePosition(int slotIndex, int activeCount, Vector3 origin);
    }

    public sealed class FixedSpacingHorizontalLayout : IParticipantLayoutStrategy
    {
        private readonly float spacing;
        private readonly Vector3 axis;

        public FixedSpacingHorizontalLayout(float fixedSpacing)
            : this(fixedSpacing, Vector3.right)
        {
        }

        public FixedSpacingHorizontalLayout(float fixedSpacing, Vector3 horizontalAxis)
        {
            spacing = Mathf.Max(0.5f, fixedSpacing);
            axis = horizontalAxis.sqrMagnitude > 0.0001f ? horizontalAxis.normalized : Vector3.right;
        }

        public Vector3 CalculatePosition(int slotIndex, int activeCount, Vector3 origin)
        {
            if (activeCount <= 1)
                return origin;

            float centeredOffset = (slotIndex - (activeCount - 1) * 0.5f) * spacing;
            return origin + axis * centeredOffset;
        }
    }
}
