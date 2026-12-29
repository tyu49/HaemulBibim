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

        public FixedSpacingHorizontalLayout(float fixedSpacing)
        {
            spacing = Mathf.Max(0.5f, fixedSpacing);
        }

        public Vector3 CalculatePosition(int slotIndex, int activeCount, Vector3 origin)
        {
            if (activeCount <= 1)
                return origin;

            float centeredOffset = (slotIndex - (activeCount - 1) * 0.5f) * spacing;
            return new Vector3(origin.x + centeredOffset, origin.y, origin.z);
        }
    }
}
