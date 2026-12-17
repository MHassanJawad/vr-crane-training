using UnityEngine;

namespace PortCrane
{
    /// <summary>Scene-side wrapper over <see cref="ScoreModel"/>: feeds telemetry in and announces penalties.</summary>
    public class ScoreManager : MonoBehaviour
    {
        public ScoreModel Model { get; } = new ScoreModel();
        public float MaxSwing { get; private set; }

        SwingGate gate;

        static Level L => Level.Current;

        public bool Report(ScoreEvent e, string key, string message)
        {
            if (L.tasks.State == TaskState.Results || !Model.Report(e, key, Time.time)) return false;
            L.ui.Toast((message != null ? message + " " : "") + "-" + ScoreModel.Penalty(e), ToastKind.Warning);
            return true;
        }

        public void AddPlacement(float error) => Model.AddPlacement(error, L.config.placementTolerance);

        void FixedUpdate()
        {
            if (L.player.Mode != PlayerMode.InCabin) return;
            float swing = L.crane.SwingAngle;
            MaxSwing = Mathf.Max(MaxSwing, swing);
            if (gate.Step(swing, L.config.swingWarning))
                Report(ScoreEvent.Swing, "swing", $"Excessive swing ({swing:0}°). Slow down.");
        }
    }
}
