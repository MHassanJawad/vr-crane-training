using UnityEngine;

namespace PortCrane
{
    /// <summary>Speaks each new step once. Every line is also on screen as the objective text.</summary>
    public class VoiceGuide : MonoBehaviour
    {
        string current;
        float nextCheck;

        void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.4f;
            string key = Key();
            if (key == null || key == current) return;
            current = key;
            GameBootstrap.Instance.Audio.Speak(key);
        }

        static string Key()
        {
            var L = Level.Current;
            switch (L.tasks.State)
            {
                case TaskState.Briefing: return "briefing";
                case TaskState.PreInspection: return "inspect";
                case TaskState.Ready: return "ready";
                case TaskState.Parking: return "park";
                case TaskState.FinalInspection: return "final";
                case TaskState.Results: return L.tasks.Result != null && L.tasks.Result.passed ? "passed" : "failed";
                case TaskState.CabinOperation:
                    if (L.spreader.Attached == null) return "cabin";
                    return L.spreader.Supported && Placement.CentreError(L.spreader.Attached.body.position,
                        L.Zone(L.tasks.NextTransfer()?.zoneId ?? L.zones[0].id).transform.position) < 2f ? "release" : "carry";
            }
            return null;
        }
    }
}
