using UnityEngine;

namespace PortCrane
{
    /// <summary>A red marked area. Walking in, or carrying a load over it, costs points but never blocks recovery.</summary>
    public class RestrictedZone : MonoBehaviour
    {
        public Vector2 size = new Vector2(6, 6);
        bool playerInside, loadInside;

        public bool Contains(Vector3 world)
        {
            Vector3 p = transform.InverseTransformPoint(world);
            return Mathf.Abs(p.x) < size.x * 0.5f && Mathf.Abs(p.z) < size.y * 0.5f;
        }

        void FixedUpdate()
        {
            var L = Level.Current;
            if (L.tasks.State == TaskState.Briefing) return;

            bool inside = L.player.Mode == PlayerMode.OnFoot && Contains(L.player.Rig.Cam.transform.position);
            if (inside && !playerInside) L.score.Report(ScoreEvent.RestrictedZone, name, "Restricted area! Step out.");
            playerInside = inside;

            var load = L.spreader.Attached;
            bool over = load != null && !load.IsSupported() && Contains(load.body.position);
            if (over && !loadInside) L.score.Report(ScoreEvent.RestrictedZone, name + "/load", "Load over a restricted area!");
            loadInside = over;
        }
    }
}
