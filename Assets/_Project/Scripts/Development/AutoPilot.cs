using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PortCrane
{
    /// <summary>
    /// Plays a level through the same public commands a trainee uses. Automated tests drive it, and a build started
    /// with "-autopilot [folder]" plays all three levels, saves screenshots and a report there, then quits.
    /// </summary>
    public class AutoPilot : MonoBehaviour
    {
        static string reportFolder;

        public string Error { get; private set; }
        public bool Finished { get; private set; }

        int frames;
        float frameTime, worst;
        Vector2 drift;

        static Level L => Level.Current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void FromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-autopilot");
            if (i < 0 || i + 1 >= args.Length) return;
            reportFolder = Path.GetFullPath(args[i + 1]);
            Directory.CreateDirectory(reportFolder);
            ProgressManager.PathOverride = Path.Combine(reportFolder, "profile.json");
            GameBootstrap.Instance.Progress.Reload();
            SafetyManager.IgnoreFocus = true;
            Application.runInBackground = true;
            var go = new GameObject("AutoPilot");
            DontDestroyOnLoad(go);
            var pilot = go.AddComponent<AutoPilot>();
            pilot.StartCoroutine(pilot.PlayAll());
        }

        void Update()
        {
            if (Time.unscaledDeltaTime > 1f) return; // loading hitch
            frames++;
            frameTime += Time.unscaledDeltaTime;
            worst = Mathf.Max(worst, Time.unscaledDeltaTime);
        }

        IEnumerator PlayAll()
        {
            string report = $"{SystemInfo.operatingSystem}, {SystemInfo.graphicsDeviceName}, {Screen.width}x{Screen.height}, simulation speed x3\n";
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("menu");
            foreach (string scene in MenuController.Scenes)
            {
                GameBootstrap.Instance.Load(scene);
                while (SceneManager.GetActiveScene().name != scene || L == null || GameBootstrap.Instance.Loading) yield return null;
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Shot(scene + "_1_briefing");
                frames = 0;
                frameTime = worst = 0f;
                Time.timeScale = 3f;
                yield return Play();
                Time.timeScale = 1f;
                var r = L.tasks.Result;
                report += $"{scene}: {Error ?? "completed"} score={r?.score} passed={r?.passed} time={r?.timeSeconds:0}s maxSwing={r?.maxSwing:0.0} " +
                          $"transfers={L.tasks.TransfersDone}/{L.tasks.TransfersTotal} avgFps={frames / Mathf.Max(0.01f, frameTime):0} worstFrameMs={worst * 1000f:0}\n";
                yield return new WaitForSecondsRealtime(0.7f);
                yield return Shot(scene + "_8_end");
                if (Error != null) break;
            }
            File.WriteAllText(Path.Combine(reportFolder, "autopilot_report.txt"), report);
            Application.Quit(Error == null ? 0 : 1);
        }

        static IEnumerator Shot(string name)
        {
            if (reportFolder == null) yield break;
            float scale = Time.timeScale;
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(0.25f);
            ScreenCapture.CaptureScreenshot(Path.Combine(reportFolder, name + ".png"));
            yield return new WaitForSecondsRealtime(0.1f);
            Time.timeScale = scale;
        }

        static void Look(Vector3 at)
        {
            if (L.player.Rig is DesktopRig d) d.LookAt(at);
        }

        /// <summary>Briefing to results in the loaded level.</summary>
        public IEnumerator Play()
        {
            Error = null;
            Finished = false;
            string scene = L.config.sceneName;
            L.ui.Close();
            L.tasks.Begin();
            yield return new WaitForSeconds(1f);
            yield return Shot(scene + "_2_spawn");

            bool hazardShot = false;
            foreach (var p in L.inspections.points)
            {
                if (!Stand(p.transform)) { Fail("no clear spot beside " + p.title); yield break; }
                yield return new WaitForSeconds(0.3f);
                if (!p.InRange) { Fail("cannot reach " + p.title); yield break; }
                if (p.hasHazard && !hazardShot) { hazardShot = true; yield return Shot(scene + "_3_hazard"); }
                p.Use();
                yield return null;
                if (!L.ui.ModalOpen) { Fail("no panel for " + p.title); yield break; }
                if (p == L.inspections.points[0]) yield return Shot(scene + "_3_inspect");
                L.ui.Close();
                if (p.hasHazard) { p.Report(); L.ui.Close(); p.Resolve(); }
                else p.MarkOk();
            }
            if (!L.inspections.Ready) { Fail("inspections incomplete"); yield break; }

            if (!Stand(L.player.access.transform)) { Fail("no clear spot beside the access post"); yield break; }
            yield return new WaitForSeconds(0.3f);
            yield return Shot(scene + "_4_access");
            L.player.access.Use();
            yield return Until(() => L.player.Mode == PlayerMode.InCabin, 5f, "enter cabin");
            yield return new WaitForSeconds(0.6f);

            foreach (var t in L.config.transfers)
            {
                yield return Transfer(t, scene);
                if (Error != null) yield break;
            }

            yield return Hoist(6f);
            yield return Travel(() => new Vector3(L.crane.parkPosition.x, 0f, L.crane.parkPosition.y), 0.4f, 60f);
            yield return Until(() => L.crane.Parked, 10f, "park");
            if (Error != null) yield break;
            L.player.RequestExit();
            yield return Until(() => L.player.Mode == PlayerMode.OnFoot, 5f, "exit: " + L.ui.LastToast);
            if (Error != null) yield break;
            yield return new WaitForSeconds(0.6f);
            yield return Shot(scene + "_7_exit");
            if (!Stand(L.tasks.finalCheck.transform)) { Fail("no clear spot beside the final check"); yield break; }
            yield return new WaitForSeconds(0.3f);
            L.tasks.finalCheck.Use();
            yield return null;
            if (!L.ui.ModalOpen) { Fail("final check not available"); yield break; }
            L.ui.Close();
            L.tasks.CompleteFinalInspection();
            if (L.tasks.State != TaskState.Results) Fail("no results");
            Finished = Error == null;
        }

        /// <summary>From the cabin: find a container, lock on and raise it.</summary>
        public IEnumerator LiftOnly(string cargoId)
        {
            var cargo = L.Cargo(cargoId);
            yield return Hoist(9f);
            yield return Travel(() => cargo.AttachPoint, 0.12f, 90f);
            yield return Lower(() => cargo.AttachPoint, () => L.spreader.BottomPoint.y - cargo.AttachPoint.y < 0.06f);
            if (Error != null) yield break;
            L.safety.ToggleLock();
            if (L.spreader.Attached != cargo) { Fail($"lock {cargoId}: {L.ui.LastToast}"); yield break; }
            yield return Hoist(7f);
        }

        IEnumerator Transfer(LevelConfig.Transfer t, string scene)
        {
            var cargo = L.Cargo(t.cargoId);
            var zone = L.Zone(t.zoneId);
            bool first = t.cargoId == L.config.transfers[0].cargoId;

            yield return LiftOnly(t.cargoId);
            if (Error != null) yield break;
            if (first)
            {
                Look(L.spreader.BottomPoint);
                yield return Shot(scene + "_5_carry");
            }
            yield return Hoist(9f);
            yield return Travel(() => zone.transform.position, 0.08f, 90f);
            yield return Lower(() => zone.transform.position, () => L.spreader.Supported);
            if (Error != null) yield break;
            for (int i = 0; i < 20 && L.spreader.Attached != null; i++)
            {
                L.safety.ToggleLock();
                yield return new WaitForSeconds(0.2f);
            }
            if (L.spreader.Attached != null) { Fail($"release {t.cargoId}: {L.ui.LastToast}"); yield break; }
            yield return Until(() => zone.Filled, 5f, $"credit {t.cargoId}, error {Placement.CentreError(cargo.transform.position, zone.transform.position):0.00} m");
            if (first)
            {
                Look(zone.transform.position);
                yield return Shot(scene + "_6_placed");
            }
        }

        void Fail(string why)
        {
            if (Error != null) return;
            Error = why;
            if (L != null) L.input.external = null;
            Debug.LogWarning("[AutoPilot] " + why);
        }

        /// <summary>Stands the player on a clear spot beside the target, facing it.</summary>
        static bool Stand(Transform target)
        {
            for (int i = 0; i < 16; i++)
            {
                int turn = (i + 1) / 2 * (i % 2 == 0 ? 1 : -1); // try in front first, then fan out
                Vector3 p = target.position + Quaternion.Euler(0f, turn * 22.5f, 0f) * -target.forward * 2.4f;
                p.y = 0f;
                if (!TeleportRules.IsClear(p)) continue;
                Vector3 d = target.position - p;
                L.player.Rig.PlaceOnGround(p + Vector3.up * 0.05f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
                return true;
            }
            return false;
        }

        IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            float limit = Time.time + seconds;
            while (!done())
            {
                if (Time.time > limit) { Fail("timeout: " + what); yield break; }
                yield return null;
            }
        }

        IEnumerator Hoist(float height)
        {
            if (Error != null) yield break;
            float limit = Time.time + 40f;
            while (L.spreader.Height < height)
            {
                L.input.external = new CraneCommand { hoist = Mathf.Clamp(height - L.spreader.Height, 0.1f, 1f) };
                if (Time.time > limit) { Fail($"hoist timeout at {L.spreader.Height:0.0} m: {L.ui.LastToast}"); yield break; }
                yield return new WaitForFixedUpdate();
            }
            L.input.external = default(CraneCommand);
        }

        /// <summary>Trolley position, minus a load-velocity term that damps swing, minus the slow average drift that wind causes.</summary>
        CraneCommand Steer(Vector3 goal, float hoist)
        {
            Vector3 now = L.spreader.BottomPoint;
            Vector2 pos = L.crane.Position;
            drift = Vector2.Lerp(drift, new Vector2(now.x - pos.x, now.z - pos.y), Time.fixedDeltaTime * 0.15f);
            Vector3 v = L.spreader.body.linearVelocity;
            Vector2 e = new Vector2(goal.x, goal.z) - drift * 0.9f - new Vector2(v.x, v.z) * 0.3f - pos;
            float Axis(float x) => Mathf.Abs(x) < 0.02f ? 0f : Mathf.Sign(x) * Mathf.Clamp(Mathf.Sqrt(Mathf.Abs(x)) * 0.33f, 0.05f, 0.75f);
            return new CraneCommand { trolley = Axis(e.x), gantry = Axis(e.y), hoist = hoist };
        }

        static float LoadError(Vector3 goal) => Placement.CentreError(L.spreader.BottomPoint, goal);

        IEnumerator Travel(Func<Vector3> goal, float tolerance, float seconds)
        {
            if (Error != null) yield break;
            float limit = Time.time + seconds, steady = 0f;
            drift = Vector2.zero;
            while (steady < 1.2f && Time.time < limit) // on timeout, lowering keeps correcting and its own checks decide
            {
                L.input.external = Steer(goal(), 0f);
                steady = LoadError(goal()) < tolerance ? steady + Time.fixedDeltaTime : 0f;
                yield return new WaitForFixedUpdate();
            }
            L.input.external = default(CraneCommand);
        }

        IEnumerator Lower(Func<Vector3> goal, Func<bool> touched)
        {
            if (Error != null) yield break;
            float limit = Time.time + 90f;
            while (!touched())
            {
                float gap = L.spreader.BottomPoint.y - 2.6f; // same for picking up and for setting down on the ground
                float speed = gap > 2f ? -1f : gap > 0.6f ? -0.5f : LoadError(goal()) < 0.15f && L.crane.TravelSpeed < 0.15f ? -0.3f : 0f;
                L.input.external = Steer(goal(), speed);
                if (Time.time > limit) { Fail($"lower timeout, gap {gap:0.00} m, error {LoadError(goal()):0.00} m: {L.ui.LastToast}"); yield break; }
                yield return new WaitForFixedUpdate();
            }
            float until = Time.time + 0.6f; // let the cable go slack so the ground carries the weight
            while (Time.time < until)
            {
                L.input.external = new CraneCommand { hoist = -0.3f };
                yield return new WaitForFixedUpdate();
            }
            L.input.external = default(CraneCommand);
            yield return new WaitForSeconds(0.5f);
        }
    }
}
