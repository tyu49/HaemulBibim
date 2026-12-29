using UnityEngine;

namespace HaemulBibim.Tyu.MiniGame.BombPass
{
    public interface IBombPassTargetFinder
    {
        bool TryFindClosestTarget(BombPassParticipant holder, float radius, out BombPassParticipant closestTarget);
    }

    public sealed class OverlapRadiusTargetFinder : MonoBehaviour, IBombPassTargetFinder
    {
        [SerializeField] private LayerMask participantLayerMask = ~0;

        private readonly Collider[] hitBuffer = new Collider[16];

        public bool TryFindClosestTarget(BombPassParticipant holder, float radius, out BombPassParticipant closestTarget)
        {
            closestTarget = null;
            if (holder == null || radius <= 0f)
                return false;

            Vector3 origin = holder.CenterPosition;
            int hitCount = Physics.OverlapSphereNonAlloc(
                origin,
                radius,
                hitBuffer,
                participantLayerMask,
                QueryTriggerInteraction.Ignore);

            float maxSqrRadius = radius * radius;
            float bestSqrDistance = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = hitBuffer[i];
                if (hit == null)
                    continue;

                BombPassParticipant candidate = hit.GetComponentInParent<BombPassParticipant>();
                if (candidate == null || candidate == holder || !candidate.IsAlive)
                    continue;

                Vector3 candidatePos = candidate.CenterPosition;
                float dx = candidatePos.x - origin.x;
                float dz = candidatePos.z - origin.z;
                float planarSqrDistance = dx * dx + dz * dz;

                if (planarSqrDistance > maxSqrRadius)
                    continue;

                if (planarSqrDistance < bestSqrDistance)
                {
                    bestSqrDistance = planarSqrDistance;
                    closestTarget = candidate;
                }
            }

            return closestTarget != null;
        }
    }
}
