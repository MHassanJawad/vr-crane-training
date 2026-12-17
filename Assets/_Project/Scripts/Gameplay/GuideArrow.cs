using UnityEngine;

namespace PortCrane
{
    /// <summary>Bobbing arrow over the current target: always in Level 1, on foot only in Level 2, never in Level 3.</summary>
    public class GuideArrow : MonoBehaviour
    {
        public GameObject visual;

        void LateUpdate()
        {
            var L = Level.Current;
            bool show = L.config.hints == HintMode.Full ||
                        (L.config.hints == HintMode.Limited && L.player.Mode == PlayerMode.OnFoot);
            if (show && L.tasks.State == TaskState.PreInspection)
            {
                var p = L.inspections.Next();
                if (p != null && p.isStandaloneHazard && !p.Reported) show = false; // must be found, not pointed at
            }
            Vector3? target = show ? L.tasks.Target() : null;
            visual.SetActive(target.HasValue);
            if (!target.HasValue) return;
            transform.position = target.Value + Vector3.up * (1f + 0.2f * Mathf.Sin(Time.time * 3f));
            transform.Rotate(0f, 90f * Time.deltaTime, 0f);
        }
    }
}
