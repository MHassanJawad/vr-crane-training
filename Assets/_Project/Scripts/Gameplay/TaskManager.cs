using System;
using System.Collections;
using UnityEngine;

namespace PortCrane
{
    /// <summary>The one authoritative objective state. Score can never move it forward; only completed work can.</summary>
    public class TaskManager : MonoBehaviour
    {
        public FinalCheckPoint finalCheck;

        public TaskState State { get; private set; } = TaskState.Briefing;
        public int TransfersDone { get; private set; }
        public int TransfersTotal => L.config.transfers.Length;
        public float Elapsed { get; private set; }
        public ResultData Result { get; private set; }

        public event Action<TaskState> StateChanged;

        static Level L => Level.Current;

        void Start()
        {
            L.inspections.Changed += Refresh;
            L.player.ModeChanged += OnModeChanged;
            L.spreader.LockChanged += OnLockChanged;
            L.ui.ShowBriefing();
        }

        void Update()
        {
            // Scaled time, so pauses never count.
            if (State != TaskState.Briefing && State != TaskState.Results) Elapsed += Time.deltaTime;
        }

        public void Begin()
        {
            if (State == TaskState.Briefing) Set(TaskState.PreInspection);
        }

        void OnModeChanged(PlayerMode m)
        {
            if (m == PlayerMode.OnFoot || m == PlayerMode.InCabin) Refresh();
        }

        void Refresh()
        {
            if (State == TaskState.Briefing || State == TaskState.Results) return;
            bool cabin = L.player.Mode == PlayerMode.InCabin;
            if (TransfersDone >= TransfersTotal) Set(cabin ? TaskState.Parking : TaskState.FinalInspection);
            else if (!L.inspections.Ready) Set(TaskState.PreInspection);
            else Set(cabin ? TaskState.CabinOperation : TaskState.Ready);
        }

        void Set(TaskState s)
        {
            if (State == s) return;
            State = s;
            StateChanged?.Invoke(s);
        }

        public void OnTransferCompleted(LandingZone zone, CargoContainer cargo, float error)
        {
            TransfersDone++;
            L.score.AddPlacement(error);
            L.ui.Toast($"Container {cargo.id} delivered, {error:0.00} m from centre ({TransfersDone}/{TransfersTotal}).", ToastKind.Success);
            Refresh();
        }

        void OnLockChanged(CargoContainer c, bool locked)
        {
            if (!locked) StartCoroutine(ExplainPlacement(c));
        }

        IEnumerator ExplainPlacement(CargoContainer c)
        {
            yield return new WaitForSeconds(1.6f);
            if (c.Credited || c.AttachedToSpreader) yield break;
            foreach (var z in L.zones)
            {
                float d = Placement.CentreError(c.transform.position, z.transform.position);
                if (d > 2.5f) continue;
                L.ui.Toast(z.cargoId != c.id ? $"Wrong zone: {z.id} is for container {z.cargoId}. Lock on and move it."
                    : $"{d:0.00} m off centre (limit {L.config.placementTolerance:0.00} m). Lock on and correct it.", ToastKind.Warning);
                yield break;
            }
            L.ui.Toast($"Container {c.id} is not in its zone yet. Lock on and continue.", ToastKind.Info);
        }

        public void CompleteFinalInspection()
        {
            if (State != TaskState.FinalInspection) return;
            Result = L.score.Model.Build(L.config, true, Elapsed, L.score.MaxSwing, L.inspections.Inspected, L.inspections.HazardsReported);
            GameBootstrap.Instance.Progress.RecordResult(Result);
            Set(TaskState.Results);
            L.ui.ShowResults(Result);
        }

        /// <summary>The assignment to work on now: the attached container's, otherwise the first one still open.</summary>
        public LevelConfig.Transfer? NextTransfer()
        {
            foreach (var t in L.config.transfers)
                if (!L.Zone(t.zoneId).Filled && (L.spreader.Attached == null || L.spreader.Attached.id == t.cargoId)) return t;
            return null;
        }

        public string ObjectiveText()
        {
            switch (State)
            {
                case TaskState.Briefing: return "Read the briefing.";
                case TaskState.PreInspection:
                    return L.player.Mode == PlayerMode.InCabin ? "Inspections are incomplete. Exit the cabin and finish them."
                        : $"Inspect the site on foot ({L.inspections.Inspected}/{L.inspections.Required}).";
                case TaskState.Ready: return "Site is safe. Go to the crane access post and enter the cabin.";
                case TaskState.Parking: return L.crane.InPark ? "Crane is parked. Stop and exit the cabin." : "All delivered. Drive back to the park area, then exit.";
                case TaskState.FinalInspection: return "Walk to the final check board and sign off.";
                case TaskState.Results: return "Attempt complete.";
            }
            var t = NextTransfer();
            if (t == null) return "";
            if (L.spreader.Attached == null)
                return $"Move over container {t.Value.cargoId}, lower the spreader onto it, then lock.";
            return L.spreader.Supported ? $"Container {t.Value.cargoId} is down. If it is inside zone {t.Value.zoneId}, release it."
                : $"Carry container {t.Value.cargoId} to zone {t.Value.zoneId} and lower it.";
        }

        /// <summary>World position the guidance arrow should point at, if any.</summary>
        public Vector3? Target()
        {
            switch (State)
            {
                case TaskState.PreInspection:
                    if (L.player.Mode != PlayerMode.OnFoot) return null;
                    var p = L.inspections.Next();
                    return p != null ? p.transform.position + Vector3.up * 1.2f : (Vector3?)null;
                case TaskState.Ready: return L.player.access.transform.position + Vector3.up * 1.2f;
                case TaskState.FinalInspection: return finalCheck.transform.position + Vector3.up * 1.2f;
                case TaskState.CabinOperation:
                    var t = NextTransfer();
                    if (t == null) return null;
                    return L.spreader.Attached == null ? L.Cargo(t.Value.cargoId).AttachPoint + Vector3.up * 0.6f
                        : L.Zone(t.Value.zoneId).transform.position + Vector3.up * 0.6f;
            }
            return null;
        }
    }
}
