using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.XR;

namespace PortCrane
{
    public class MenuController : MonoBehaviour
    {
        public static readonly string[] Scenes = { "Level01_Basic", "Level02_Operational", "Level03_Assessment" };
        static readonly string[] Names = { "1  Basic Training", "2  Operational Training", "3  Readiness Assessment" };

        public UIController ui;

        void Start() => ShowMain();

        void ShowMain()
        {
            var p = GameBootstrap.Instance.Progress.Profile;
            var list = new List<UIController.Btn>();
            for (int i = 0; i < Scenes.Length; i++)
            {
                string scene = Scenes[i];
                var r = p.levels.Find(x => x.level == i + 1);
                string state = r != null && r.attempts > 0 ? (r.best.passed ? "passed, best " : "best ") + r.best.score
                    : i + 1 > p.unlockedLevel ? "practice" : "new";
                list.Add(new UIController.Btn($"{Names[i]}   ({state})", () => GameBootstrap.Instance.Load(scene)));
            }
            list.Add(new UIController.Btn("Results", ShowHistory));
            list.Add(new UIController.Btn("Controls", () => ui.ShowControls(ShowMain)));
            list.Add(new UIController.Btn("Settings", () => ui.ShowSettings(ShowMain)));
            if (GameBootstrap.IsXR) list.Add(new UIController.Btn("Headset check", ShowHeadsetCheck));
            else list.Add(new UIController.Btn("Quit", GameBootstrap.Quit));
            ui.Show("PORT CRANE SIMULATOR", "Inspect the berth, operate a rail-mounted gantry crane, and place each container safely.\n" +
                "<size=75%><color=#9FB3C8>University training prototype. Not certified for real machinery.</color></size>", list.ToArray());
        }

        void ShowHistory()
        {
            var s = new StringBuilder();
            for (int i = 0; i < Scenes.Length; i++)
            {
                var r = GameBootstrap.Instance.Progress.Profile.levels.Find(x => x.level == i + 1);
                s.AppendLine("<color=#FFB833>" + Names[i] + "</color>");
                s.AppendLine(r == null || r.attempts == 0 ? "No attempts yet.\n" :
                    $"Attempts {r.attempts}.   Best {r.best.score}{(r.best.passed ? " (pass)" : "")}.   Last {r.last.score}{(r.last.passed ? " (pass)" : "")}, {r.last.timeSeconds:0} s, max swing {r.last.maxSwing:0.0}°.\n");
            }
            ui.Show("Previous results", s.ToString().TrimEnd(), new UIController.Btn("Back", ShowMain));
        }

        /// <summary>Boundary, floor height and tracking, checked before playing as the proposal requires.</summary>
        void ShowHeadsetCheck()
        {
            string Line(string label, bool ok, string detail) => $"{(ok ? "<color=#5BD68A>OK</color>" : "<color=#F2594D>CHECK</color>")}   {label}  {detail}";
            bool Tracked(XRNode n) => InputDevices.GetDeviceAtXRNode(n).TryGetFeatureValue(CommonUsages.isTracked, out bool t) && t;
            float height = ui.player.Rig.Cam.transform.localPosition.y;
            var subs = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subs);
            var boundary = new List<Vector3>();
            bool hasBoundary = subs.Count > 0 && subs[0].TryGetBoundaryPoints(boundary) && boundary.Count > 0;
            ui.Show("Headset check", string.Join("\n", Line("Headset", Tracked(XRNode.Head), ""),
                Line("Left controller", Tracked(XRNode.LeftHand), ""), Line("Right controller", Tracked(XRNode.RightHand), ""),
                Line("Floor height", height > 0.6f && height < 2.2f, $"eyes at {height:0.00} m"),
                Line("Boundary", hasBoundary, hasBoundary ? "" : "not reported by the headset; confirm it yourself")),
                new UIController.Btn("Back", ShowMain), new UIController.Btn("Check again", ShowHeadsetCheck),
                new UIController.Btn("Calibrate seated", () => { ui.player.Rig.Recenter(); ShowHeadsetCheck(); }));
        }
    }
}
