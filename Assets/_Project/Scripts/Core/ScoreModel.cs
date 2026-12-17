using System.Collections.Generic;
using UnityEngine;

namespace PortCrane
{
    /// <summary>Pure scoring rules. Events repeat only after a cooldown, so a sustained contact is one penalty.</summary>
    public class ScoreModel
    {
        public const float Cooldown = 3f;
        readonly Dictionary<string, float> last = new Dictionary<string, float>();
        readonly Dictionary<ScoreEvent, int> counts = new Dictionary<ScoreEvent, int>();
        readonly List<float> errors = new List<float>();
        float errorRatioSum;

        public IReadOnlyList<float> PlacementErrors => errors;

        public static int Penalty(ScoreEvent e) => e == ScoreEvent.Swing ? 5 : 10;

        public bool Report(ScoreEvent e, string key, float time)
        {
            string k = e + ":" + key;
            bool repeat = last.TryGetValue(k, out float t) && time - t < Cooldown;
            last[k] = time; // refreshing the stamp keeps a continuous contact from re-charging
            if (repeat) return false;
            counts[e] = Count(e) + 1;
            return true;
        }

        public int Count(ScoreEvent e) => counts.TryGetValue(e, out int n) ? n : 0;

        public void AddPlacement(float error, float tolerance)
        {
            errors.Add(error);
            errorRatioSum += Mathf.Clamp01(error / tolerance);
        }

        /// <summary>0..15, averaged over the attempt's transfers so a four-transfer level is not four times harsher.</summary>
        public int PlacementPenalty => errors.Count == 0 ? 0 : Mathf.RoundToInt(15f * errorRatioSum / errors.Count);

        public int Score
        {
            get
            {
                int s = 100 - PlacementPenalty;
                foreach (var kv in counts) s -= kv.Value * Penalty(kv.Key);
                return Mathf.Clamp(s, 0, 100);
            }
        }

        public ResultData Build(LevelConfig c, bool complete, float time, float maxSwing, int inspections, int hazards)
        {
            var r = new ResultData
            {
                level = c.levelIndex, score = Score, complete = complete, passed = complete && Score >= c.passScore,
                timeSeconds = time, maxSwing = maxSwing, collisions = Count(ScoreEvent.Collision),
                swingEvents = Count(ScoreEvent.Swing), unsafeReleases = Count(ScoreEvent.UnsafeRelease),
                missedInspections = Count(ScoreEvent.MissedInspection), restrictedEntries = Count(ScoreEvent.RestrictedZone),
                inspectionsDone = inspections, hazardsReported = hazards, placementPenalty = PlacementPenalty
            };
            r.placementErrors.AddRange(errors);
            if (r.collisions > 0) r.feedback.Add("Practise travel: raise the load clear of obstacles and slow down before contact.");
            if (r.swingEvents > 0) r.feedback.Add("Practise swing control: ease off the lever early and follow the load to settle it.");
            if (r.unsafeReleases > 0) r.feedback.Add("Release only when the load rests on the ground and the cables go slack.");
            if (r.missedInspections > 0) r.feedback.Add("Complete and answer every inspection correctly before operating.");
            if (r.restrictedEntries > 0) r.feedback.Add("Plan a route around the red restricted areas, on foot and with the load.");
            if (r.placementPenalty > 5) r.feedback.Add("Practise placement: wait for the swing to settle, then lower on the centre mark.");
            if (r.feedback.Count == 0) r.feedback.Add("Clean run. Keep the same pace and checks.");
            return r;
        }
    }
}
