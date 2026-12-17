using UnityEngine;

namespace PortCrane
{
    /// <summary>One of the three pre-lift inspections, or a stand-alone hazard found in the yard.</summary>
    public class InspectionPoint : Interactable
    {
        public string title;
        [TextArea] public string observation;
        public bool isStandaloneHazard, hasHazard;
        [TextArea] public string hazardObservation, resolution;
        public string resolveLabel;
        public GameObject hazardObject;
        public Renderer lamp;
        public Material lampTodo, lampHazard, lampDone;

        public bool Inspected { get; private set; }
        public bool Reported { get; private set; }
        public bool Resolved { get; private set; }
        public bool Done => Inspected && (!hasHazard || Resolved);

        public override string Prompt => Done ? title + " - checked" : (isStandaloneHazard ? "Examine: " : "Inspect: ") + title;
        public override bool Available => Level.Current.tasks.State != TaskState.Briefing;

        static Level L => Level.Current;

        protected override void Start()
        {
            base.Start();
            lamp.sharedMaterial = lampTodo;
        }

        protected override void OnUse() => ShowPanel();

        void ShowPanel()
        {
            if (Done)
                L.ui.Show(title, "Checked. No open issues.", new UIController.Btn("Close", L.ui.Close));
            else if (Reported)
                L.ui.Show("Hazard reported", resolution,
                    new UIController.Btn(resolveLabel, () => { L.ui.Close(); Resolve(); }),
                    new UIController.Btn("Not yet", L.ui.Close));
            else
                L.ui.Show(isStandaloneHazard ? title : "Inspect: " + title,
                    (hasHazard ? hazardObservation : observation) + "\n\n<color=#9FB3C8>Is it safe to lift?</color>",
                    new UIController.Btn("Condition OK", () => { L.ui.Close(); MarkOk(); }),
                    new UIController.Btn("Report hazard", () => { L.ui.Close(); Report(); }),
                    new UIController.Btn("Close", L.ui.Close));
        }

        public void MarkOk()
        {
            if (Inspected) return;
            if (hasHazard)
            {
                L.score.Report(ScoreEvent.MissedInspection, title, "That is a hazard. Look again and report it.");
                return;
            }
            Inspected = true;
            Changed(title + " checked.", ToastKind.Success);
        }

        public void Report()
        {
            if (Reported || Inspected) return;
            if (!hasHazard)
            {
                L.ui.Toast("No hazard here. Look again.", ToastKind.Info);
                return;
            }
            Inspected = Reported = true;
            Changed("Hazard reported. Now resolve it.", ToastKind.Warning);
            ShowPanel();
        }

        public void Resolve()
        {
            if (!Reported || Resolved) return;
            Resolved = true;
            if (hazardObject != null) hazardObject.SetActive(false);
            Changed(title + ": hazard resolved.", ToastKind.Success);
        }

        void Changed(string message, ToastKind kind)
        {
            lamp.sharedMaterial = Done ? lampDone : lampHazard;
            L.ui.Toast(message, kind);
            L.inspections.NotifyChanged();
        }
    }
}
