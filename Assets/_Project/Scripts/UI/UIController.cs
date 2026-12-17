using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PortCrane
{
    /// <summary>
    /// All on-screen UI. One reusable modal panel serves every dialog; the HUD and toasts sit beside it.
    /// Desktop draws on the camera, VR draws in the world (modal ahead, HUD on the left wrist).
    /// </summary>
    public class UIController : MonoBehaviour
    {
        public struct Btn
        {
            public string label;
            public Action action;
            public Btn(string label, Action action) { this.label = label; this.action = action; }
        }

        public PlayerModeController player;
        /// <summary>Menu scene: dock the panel left so the port stays visible.</summary>
        public bool dockLeft;

        public bool ModalOpen { get; private set; }
        public string ModalTitle { get; private set; }
        public IReadOnlyList<Btn> ModalButtons => buttons;
        public string LastToast { get; private set; } = "";

        Btn[] buttons = Array.Empty<Btn>();
        Canvas modalCanvas, hudCanvas, toastCanvas;
        RectTransform hudRoot, telemetry, toastPanel;
        GameObject promptPanel;
        TextMeshProUGUI objective, prompt, help, toast;
        float toastUntil, nextHud;

        static Level L => Level.Current;
        bool XR; // fixed for the life of the scene
        static bool InCabin => L != null && L.player.Mode == PlayerMode.InCabin;
        Camera Cam => player.Rig.Cam;

        void Awake()
        {
            XR = GameBootstrap.IsXR;
            UiKit.EnsureEventSystem();
        }

        void Start()
        {
            GameBootstrap.Instance.Progress.SettingsChanged += BuildHud;
            if (L != null) L.input.Tablet += ShowTablet;
            EnsureCanvases();
            BuildHud();
        }

        void OnDestroy()
        {
            if (GameBootstrap.Instance != null) GameBootstrap.Instance.Progress.SettingsChanged -= BuildHud;
        }

        void EnsureCanvases()
        {
            if (modalCanvas != null) return;
            modalCanvas = XR ? UiKit.WorldCanvas("Modal", new Vector2(1100, 1000), 0.0012f, Cam) : UiKit.ScreenCanvas("Modal", Cam, 20);
            hudCanvas = XR ? UiKit.WorldCanvas("HUD", new Vector2(640, 420), 0.0005f, Cam) : UiKit.ScreenCanvas("HUD", Cam, 10);
            toastCanvas = XR ? UiKit.WorldCanvas("Toast", new Vector2(1000, 160), 0.0011f, Cam) : UiKit.ScreenCanvas("Toast", Cam, 30);
            if (XR) hudCanvas.transform.SetParent(((XRRig)player.Rig).wristAnchor, false);
            modalCanvas.gameObject.SetActive(false);

            toastPanel = UiKit.Stack("ToastPanel", toastCanvas.transform, UiKit.Navy, 20, 0f);
            UiKit.Pin(toastPanel, new Vector2(0.5f, XR ? 0.5f : 1f), new Vector2(0f, XR ? 0f : -36f), new Vector2(620f, 60f));
            toast = UiKit.Text(toastPanel, "", 28f, UiKit.White, TextAlignmentOptions.Center, FontStyles.Bold);
            toastPanel.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- modal

        public void Show(string title, string body, params Btn[] options)
        {
            EnsureCanvases();
            foreach (Transform t in modalCanvas.transform) Destroy(t.gameObject);
            ModalOpen = true;
            ModalTitle = title;
            buttons = options;
            modalCanvas.gameObject.SetActive(true);
            if (L != null) L.input.SetUIOpen(true);

            bool docked = dockLeft && !XR;
            var panel = UiKit.Stack("Panel", modalCanvas.transform, UiKit.Navy, 44, 20f);
            UiKit.Pin(panel, docked ? new Vector2(0f, 0.5f) : Vector2.one * 0.5f, new Vector2(docked ? 110f : 0f, 0f),
                new Vector2(dockLeft ? 800f : 940f, 100f));

            UiKit.Text(panel, title, 46f, UiKit.Amber, TextAlignmentOptions.Left, FontStyles.Bold);
            if (!string.IsNullOrEmpty(body)) UiKit.Text(panel, body, 26f, UiKit.White);

            int columns = dockLeft ? (options.Length > 7 ? 2 : 1) : options.Length <= 3 ? Mathf.Max(1, options.Length) : 2;
            var grid = UiKit.Rect("Buttons", panel).gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = columns;
            grid.spacing = new Vector2(16f, 14f);
            float width = panel.sizeDelta.x - 88f;
            grid.cellSize = new Vector2((width - 16f * (columns - 1)) / columns, 66f);
            for (int i = 0; i < options.Length; i++) UiKit.Button(grid.transform, options[i].label, options[i].action, i == 0);

            if (XR) PlaceInFront(modalCanvas.transform, InCabin ? 0.95f : 1.4f);
        }

        void PlaceInFront(Transform t, float distance)
        {
            Transform head = Cam.transform;
            Vector3 f = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            f = f.sqrMagnitude < 0.01f ? Vector3.forward : f.normalized;
            t.SetParent(InCabin ? L.player.seat : null, true); // ride with the cabin
            t.SetPositionAndRotation(head.position + f * distance + Vector3.down * 0.1f, Quaternion.LookRotation(f));
        }

        public void Close()
        {
            ModalOpen = false;
            if (modalCanvas != null) modalCanvas.gameObject.SetActive(false);
            if (L != null) L.input.SetUIOpen(false);
        }

        // ---------------------------------------------------------------- toast

        public void Toast(string message, ToastKind kind)
        {
            EnsureCanvases();
            LastToast = message;
            toast.text = message;
            toast.color = kind == ToastKind.Warning ? UiKit.Amber : kind == ToastKind.Success ? UiKit.Green : UiKit.White;
            toastPanel.gameObject.SetActive(true);
            toastUntil = Time.unscaledTime + 4f;
            GameBootstrap.Instance.Audio.Play(kind == ToastKind.Warning ? "warning" : kind == ToastKind.Success ? "success" : "click");
            if (kind == ToastKind.Warning) AudioFeedback.Pulse(0.7f, 0.2f);
        }

        // ---------------------------------------------------------------- HUD

        void BuildHud()
        {
            if (L == null || hudCanvas == null) return;
            foreach (Transform t in hudCanvas.transform) Destroy(t.gameObject);
            var glass = new Color(0.05f, 0.08f, 0.12f, 0.8f);

            hudRoot = UiKit.Stack("Objective", hudCanvas.transform, glass, 22, 8f);
            UiKit.Pin(hudRoot, new Vector2(0f, 1f), XR ? Vector2.zero : new Vector2(36f, -36f), new Vector2(XR ? 640f : 500f, 60f));
            UiKit.Text(hudRoot, L.config.displayName.ToUpperInvariant(), 18f, UiKit.Grey, TextAlignmentOptions.Left, FontStyles.Bold);
            objective = UiKit.Text(hudRoot, "", 24f, UiKit.White);
            telemetry = null;
            if (XR) return;

            promptPanel = UiKit.Panel("Prompt", hudCanvas.transform, UiKit.Navy).gameObject;
            UiKit.Pin(promptPanel.GetComponent<RectTransform>(), Vector2.one * 0.5f, new Vector2(0f, -300f), new Vector2(620f, 56f));
            prompt = UiKit.Text(promptPanel.transform, "", 28f, UiKit.White, TextAlignmentOptions.Center, FontStyles.Bold);
            UiKit.Stretch(prompt.rectTransform, 0f);
            var dot = UiKit.Panel("Crosshair", hudCanvas.transform, new Color(1f, 1f, 1f, 0.8f));
            UiKit.Pin(dot.rectTransform, Vector2.one * 0.5f, Vector2.zero, Vector2.one * 8f);

            var tele = UiKit.Panel("Telemetry", hudCanvas.transform, glass);
            telemetry = UiKit.Pin(tele.rectTransform, Vector2.one, new Vector2(-36f, -36f), new Vector2(610f, 210f));
            TelemetryView.Build(telemetry);

            help = UiKit.Text(hudCanvas.transform, "", 20f, new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.BottomLeft);
            UiKit.Pin(help.rectTransform, Vector2.zero, new Vector2(36f, 28f), new Vector2(460f, 240f));
        }

        void LateUpdate()
        {
            if (toastPanel != null && toastPanel.gameObject.activeSelf)
            {
                if (Time.unscaledTime > toastUntil) toastPanel.gameObject.SetActive(false);
                if (XR) FollowHead(toastCanvas.transform);
            }
            if (L == null || hudRoot == null) return;

            if (!XR) hudCanvas.enabled = !ModalOpen;
            if (ModalOpen || Time.unscaledTime < nextHud) return;
            nextHud = Time.unscaledTime + 0.1f;

            string text = L.tasks.ObjectiveText();
            if (L.tasks.State == TaskState.PreInspection) text += "\n<size=80%>" + L.inspections.Checklist().TrimEnd() + "</size>";
            objective.text = text;

            if (XR) return;
            telemetry.gameObject.SetActive(InCabin);
            var focus = player.Rig is DesktopRig d ? d.Focus : null;
            promptPanel.SetActive(focus != null);
            prompt.text = focus != null ? $"<color=#FFB833>[{(InCabin ? "Click" : "E")}]</color>  {focus.Prompt}" : "";
            help.text = L.config.hints == HintMode.Minimal ? "Tab  tablet      Esc  pause" : InCabin
                ? "W/S  gantry      A/D  trolley\nE  raise      Q  lower\nShift  fine control\nF  lock / release\nSpace  emergency stop      R  reset\nX  exit cabin"
                : "WASD  walk      Mouse  look\nE  interact      Tab  tablet\nEsc  pause";
        }

        void FollowHead(Transform t)
        {
            Transform head = Cam.transform;
            Vector3 want = head.position + head.forward * 1.2f + Vector3.down * 0.22f;
            t.position = (t.position - want).sqrMagnitude > 9f ? want : Vector3.Lerp(t.position, want, Time.unscaledDeltaTime * 5f);
            t.rotation = Quaternion.LookRotation(t.position - head.position);
        }

        // ---------------------------------------------------------------- panels

        public void ShowBriefing() => Show(L.config.displayName, L.config.briefing,
            new Btn("Start", () => { Close(); L.tasks.Begin(); }),
            new Btn("Controls", () => ShowControls(ShowBriefing)),
            new Btn("Menu", () => Load("MainMenu")));

        public void ShowTablet()
        {
            if (ModalOpen || L.tasks.State == TaskState.Results) return;
            var s = new StringBuilder();
            s.AppendLine(L.tasks.ObjectiveText()).AppendLine();
            s.AppendLine("<color=#FFB833>Inspections</color>").AppendLine(L.inspections.Checklist());
            s.AppendLine("<color=#FFB833>Transfers</color>");
            foreach (var t in L.config.transfers)
                s.AppendLine((L.Zone(t.zoneId).Filled ? "<color=#5BD68A>[x]</color>" : "[  ]") + $" Container {t.cargoId} to zone {t.zoneId}");
            Show("Tablet", s.ToString().TrimEnd(), new Btn("Close", Close),
                new Btn("Recover container", () => { Close(); RecoverCargo(); }),
                new Btn("Pause menu", () => { Close(); L.safety.Pause(null); }));
        }

        /// <summary>Puts any dropped, unfinished container back at its start so an attempt cannot get stuck.</summary>
        void RecoverCargo()
        {
            bool any = false;
            foreach (var c in L.cargos) any |= c.Recover();
            Toast(any ? "Container returned to its start position." : "No loose container to recover.", ToastKind.Info);
        }

        public void ShowPause(string reason)
        {
            Show(reason == null ? "Paused" : "Paused for safety", reason == null ? "" : reason + "\nControls are neutral. Resume when ready.",
                new Btn("Resume", L.safety.Resume), new Btn("Settings", () => ShowSettings(() => ShowPause(reason))),
                new Btn("Controls", () => ShowControls(() => ShowPause(reason))), new Btn("Recenter view", () => player.Rig.Recenter()),
                new Btn("Restart level", () => Load(L.config.sceneName)), new Btn("Main menu", () => Load("MainMenu")));
        }

        public void ShowControls(Action back) => Show("Controls", XR
            ? "<color=#FFB833>On foot</color>\nRight stick forward: aim teleport, let go to move\nRight stick left / right: turn 30°\nPoint and pull the trigger: use or inspect\n\n" +
              "<color=#FFB833>In the cabin</color>\nGrip the left lever: gantry and trolley\nGrip the right lever: hoist\nSticks also work. Left: travel. Right: hoist.\nA: lock / release     B: emergency stop\nX: exit cabin     Y: tablet     Menu: pause"
            : "<color=#FFB833>On foot</color>\nW A S D: walk     Mouse: look     E or F: inspect / interact\nTab: tablet     Esc: pause\n\n" +
              "<color=#FFB833>In the cabin</color>\nW / S: gantry     A / D: trolley     E / Q: raise / lower\nShift: fine control     F: lock / release\nSpace: emergency stop     R: reset it     X: exit cabin",
            new Btn("Back", back));

        public void ShowSettings(Action back)
        {
            var s = GameBootstrap.Settings;
            void Set(Action change)
            {
                change();
                GameBootstrap.Instance.Progress.SaveSettings();
                ShowSettings(back);
            }
            Show("Settings", XR ? "Sit upright and look ahead before calibrating." : "",
                new Btn("Back", back),
                new Btn($"Text size: {s.textScale * 100f:0}%", () => Set(() => s.textScale = Cycle(s.textScale, 0.85f, 1f, 1.15f, 1.3f))),
                new Btn($"Volume: {s.volume * 100f:0}%", () => Set(() => s.volume = Cycle(s.volume, 0f, 0.2f, 0.4f, 0.6f, 0.8f, 1f))),
                new Btn("Screen fades: " + (s.fades ? "full" : "short"), () => Set(() => s.fades = !s.fades)),
                new Btn("Spoken guidance: " + (s.voice ? "on" : "off"), () => Set(() => s.voice = !s.voice)),
                XR ? new Btn("Calibrate seated height", () => { player.Rig.Recenter(); ShowSettings(back); })
                   : new Btn($"Mouse speed: {s.mouseSensitivity * 100f:0}%", () => Set(() => s.mouseSensitivity = Cycle(s.mouseSensitivity, 0.5f, 0.75f, 1f, 1.5f, 2f))));
        }

        static float Cycle(float value, params float[] steps)
        {
            foreach (float x in steps) if (x > value + 0.01f) return x;
            return steps[0];
        }

        public void ShowResults(ResultData r)
        {
            var s = new StringBuilder();
            s.AppendLine($"<size=140%><b>{(r.passed ? "<color=#5BD68A>PASS</color>" : "<color=#F2594D>NOT PASSED</color>")}   {r.score}</b></size> / 100   (needs {L.config.passScore})\n");
            s.AppendLine($"Time  {(int)r.timeSeconds / 60}:{(int)r.timeSeconds % 60:00}        Max swing  {r.maxSwing:0.0}°        Collisions  {r.collisions}");
            s.AppendLine($"Swing warnings  {r.swingEvents}        Unsafe releases  {r.unsafeReleases}        Restricted entries  {r.restrictedEntries}");
            s.AppendLine($"Inspections  {r.inspectionsDone}/{L.inspections.Required}        Missed  {r.missedInspections}        Hazards reported  {r.hazardsReported}");
            s.AppendLine("Placement error  " + string.Join(", ", r.placementErrors.ConvertAll(e => e.ToString("0.00") + " m")) + $"  (-{r.placementPenalty})");
            s.AppendLine("\n<color=#FFB833>Advice</color>");
            foreach (string f in r.feedback) s.AppendLine("• " + f);

            var list = new List<Btn>();
            if (r.passed && L.config.levelIndex < MenuController.Scenes.Length)
                list.Add(new Btn("Next level", () => Load(MenuController.Scenes[L.config.levelIndex])));
            list.Add(new Btn("Retry", () => Load(L.config.sceneName)));
            list.Add(new Btn("Main menu", () => Load("MainMenu")));
            Show("Results: " + L.config.displayName, s.ToString().TrimEnd(), list.ToArray());
        }

        static void Load(string scene) => GameBootstrap.Instance.Load(scene);
    }
}
