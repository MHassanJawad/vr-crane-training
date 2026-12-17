using UnityEngine;

namespace PortCrane
{
    public static class TeleportRules
    {
        static readonly Collider[] overlap = new Collider[1];
        static RestrictedZone[] zones;
        static Level owner;

        /// <summary>Flat walkable ground, room to stand, and not inside a restricted area.</summary>
        public static bool IsValid(RaycastHit hit) =>
            hit.collider.gameObject.layer == Layers.Ground && hit.normal.y > 0.9f && IsClear(hit.point);

        public static bool IsClear(Vector3 p)
        {
            if (owner != Level.Current || zones == null)
            {
                owner = Level.Current;
                zones = Object.FindObjectsByType<RestrictedZone>(FindObjectsSortMode.None);
            }
            foreach (var z in zones)
                if (z != null && z.Contains(p)) return false;
            const int solid = (1 << Layers.Obstacle) | (1 << Layers.Load) | (1 << Layers.Crane);
            return Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.4f, p + Vector3.up * 1.6f, 0.3f, overlap, solid, QueryTriggerInteraction.Ignore) == 0;
        }
    }
}
