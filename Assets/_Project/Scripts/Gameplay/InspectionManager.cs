using System;
using System.Text;
using UnityEngine;

namespace PortCrane
{
    public class InspectionManager : MonoBehaviour
    {
        public InspectionPoint[] points;
        public event Action Changed;

        public int Required { get; private set; }
        public int Inspected { get; private set; }
        public int HazardsReported { get; private set; }
        public bool Ready { get; private set; }

        void Awake() => Recount();

        public void NotifyChanged()
        {
            Recount();
            Changed?.Invoke();
        }

        void Recount()
        {
            Required = Inspected = HazardsReported = 0;
            Ready = true;
            foreach (var p in points)
            {
                if (!p.isStandaloneHazard)
                {
                    Required++;
                    if (p.Inspected) Inspected++;
                }
                if (p.Reported) HazardsReported++;
                if (!p.Done) Ready = false;
            }
        }

        public InspectionPoint Next() => Array.Find(points, p => !p.Done);

        public string BlockingReason()
        {
            var p = Next();
            if (p == null) return null;
            if (p.Reported) return "Resolve the reported hazard first: " + p.title + ".";
            return p.isStandaloneHazard ? "Find and report the safety hazard in the yard first." : "Inspect first: " + p.title + ".";
        }

        public string Checklist()
        {
            var s = new StringBuilder();
            foreach (var p in points)
            {
                // A stand-alone hazard the trainee has not found yet is hinted at, not named.
                string name = p.isStandaloneHazard && !p.Reported ? "Find the safety hazard in the yard" : p.title;
                s.AppendLine(p.Done ? "<color=#5BD68A>[x]</color> " + name :
                    p.Reported ? "<color=#FFB84D>[!]</color> " + name + " - resolve hazard" : "[  ] " + name);
            }
            return s.ToString();
        }
    }
}
