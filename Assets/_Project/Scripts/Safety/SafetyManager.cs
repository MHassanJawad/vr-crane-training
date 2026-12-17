using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace PortCrane
{
    /// <summary>Every "may the crane move / lift" decision, emergency stop, pause, and focus or tracking loss.</summary>
    public class SafetyManager : MonoBehaviour
    {
        /// <summary>Automated runs lose window focus; they set this so that does not pause them.</summary>
        public static bool IgnoreFocus;

        public bool Paused { get; private set; }
        public string PauseReason { get; private set; }

        float nextBlockedToast, untrackedFor, snaggedFor;
        readonly List<InputDevice> devices = new List<InputDevice>();

        static Level L => Level.Current;

        void Start()
        {
            L.input.EmergencyStop += EmergencyStop;
            L.input.ResetStop += ResetStop;
            L.input.Lock += ToggleLock;
            L.input.Pause += TogglePause;
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        public bool CanLift(out string reason)
        {
            reason = L.crane.EmergencyStopped ? "Emergency stop is active. Reset it first." : L.inspections.BlockingReason();
            return reason == null;
        }

        /// <summary>Returns the command the crane may act on, or neutral plus an explanation.</summary>
        public CraneCommand Filter(CraneCommand c)
        {
            if (c.IsNeutral || L.player.Mode != PlayerMode.InCabin || Paused) return default;
            if (CanLift(out string reason)) return c;
            if (!L.crane.EmergencyStopped) L.score.Report(ScoreEvent.MissedInspection, "bypass", null);
            if (Time.time >= nextBlockedToast)
            {
                nextBlockedToast = Time.time + 3f;
                L.ui.Toast("Crane blocked. " + reason, ToastKind.Warning);
            }
            return default;
        }

        public void ToggleLock()
        {
            if (L.player.Mode != PlayerMode.InCabin || Paused) return;
            bool attached = L.spreader.Attached != null;
            string reason;
            bool ok = attached ? L.spreader.TryRelease(out reason) : L.spreader.TryLock(out reason);
            if (ok)
            {
                GameBootstrap.Instance.Audio.Play("lock");
                L.ui.Toast(attached ? "Container released." : "Locked on container " + L.spreader.Attached.id + ".", ToastKind.Success);
            }
            else L.ui.Toast(reason, ToastKind.Warning);
        }

        public void EmergencyStop()
        {
            if (L.player.Mode != PlayerMode.InCabin || L.crane.EmergencyStopped) return;
            Trip("EMERGENCY STOP. Centre the controls, then reset.");
        }

        void Trip(string message)
        {
            L.crane.EngageEmergencyStop();
            L.input.Neutralize();
            GameBootstrap.Instance.Audio.Play("alarm");
            L.ui.Toast(message, ToastKind.Warning);
        }

        public void ResetStop()
        {
            if (!L.crane.EmergencyStopped) return;
            bool ok = L.crane.ResetEmergencyStop(L.input.Command);
            L.ui.Toast(ok ? "Emergency stop reset." : "Centre the controls before resetting.", ok ? ToastKind.Success : ToastKind.Warning);
        }

        public void TogglePause()
        {
            if (!Paused) Pause(null);
            else if (PauseReason == null) Resume();
        }

        /// <summary>A null reason means the player asked; otherwise the panel explains what was lost.</summary>
        public void Pause(string reason)
        {
            if (Paused || L.tasks.State == TaskState.Briefing || L.tasks.State == TaskState.Results) return;
            Paused = true;
            PauseReason = reason;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            L.input.Neutralize();
            L.ui.ShowPause(reason);
        }

        public void Resume()
        {
            if (!Paused) return;
            if (!TrackingOk()) { L.ui.ShowPause("The headset or controllers are still not tracked."); return; }
            Paused = false;
            PauseReason = null;
            untrackedFor = 0f;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            L.ui.Close();
            L.input.Neutralize();
        }

        void OnApplicationFocus(bool focus) { if (!focus) FocusLost(); }
        void OnApplicationPause(bool paused) { if (paused) FocusLost(); }

        void FocusLost()
        {
            if (!IgnoreFocus && !Application.isBatchMode && L != null) Pause("The application lost focus.");
        }

        void Update()
        {
            if (GameBootstrap.IsXR && !GameBootstrap.ForceXR)
            {
                untrackedFor = TrackingOk() ? 0f : untrackedFor + Time.unscaledDeltaTime;
                if (untrackedFor > 0.5f) Pause("Tracking was lost. Hold both controllers in view.");
            }

            snaggedFor = L.crane.hoist.Snagged ? snaggedFor + Time.deltaTime : 0f;
            if (snaggedFor > 0.3f && !L.crane.EmergencyStopped) Trip("Load snagged. Emergency stop. Reset, then back away.");
        }

        bool TrackingOk()
        {
            if (!GameBootstrap.IsXR || GameBootstrap.ForceXR) return true;
            if (!Tracked(XRNode.Head)) return false;
            // Both hands matter only while operating the crane.
            return L.player.Mode != PlayerMode.InCabin || (Tracked(XRNode.LeftHand) && Tracked(XRNode.RightHand));
        }

        bool Tracked(XRNode node)
        {
            InputDevices.GetDevicesAtXRNode(node, devices);
            foreach (var d in devices)
                if (d.TryGetFeatureValue(CommonUsages.isTracked, out bool t) && t) return true;
            return false;
        }
    }
}
