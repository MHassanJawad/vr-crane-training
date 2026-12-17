namespace PortCrane
{
    /// <summary>The sign-off board. Reachable only on foot, after the crane is parked.</summary>
    public class FinalCheckPoint : Interactable
    {
        static Level L => Level.Current;

        public override string Prompt => L.tasks.State == TaskState.FinalInspection ? "Final area check" : "Final check board";

        protected override void OnUse()
        {
            if (L.tasks.State != TaskState.FinalInspection)
            {
                L.ui.Toast("Sign off here once every container is delivered and the crane is parked.", ToastKind.Info);
                return;
            }
            L.ui.Show("Final area check",
                "Crane parked and stationary.\nSpreader empty.\nAll containers inside their marked zones.\nWalkways clear.",
                new UIController.Btn("Confirm and finish", () => { L.ui.Close(); L.tasks.CompleteFinalInspection(); }),
                new UIController.Btn("Keep looking", L.ui.Close));
        }
    }
}
