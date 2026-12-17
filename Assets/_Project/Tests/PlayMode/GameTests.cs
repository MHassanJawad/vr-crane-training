using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PortCrane.Tests
{
    /// <summary>Real scenes, real prefabs, real physics. Time runs fast; the physics step does not change.</summary>
    public class GameTests
    {
        static Level L => Level.Current;
        Keyboard keyboard;
        Mouse mouse;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            ProgressManager.PathOverride = Path.Combine(Path.GetTempPath(), "PortCraneTests", "profile.json");
            if (File.Exists(ProgressManager.PathOverride)) File.Delete(ProgressManager.PathOverride);
            GameBootstrap.Instance.Progress.Reload();
            GameBootstrap.ForceXR = false;
            SafetyManager.IgnoreFocus = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>("TestKeyboard");
            mouse = InputSystem.AddDevice<Mouse>("TestMouse");
            Time.timeScale = 1f;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            GameBootstrap.ForceXR = false;
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
        }

        static IEnumerator Open(string scene)
        {
            string dir = scene == "CraneSandbox" ? "Development/" : "";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode($"Assets/_Project/Scenes/{dir}{scene}.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        static IEnumerator Sandbox(bool inspect = true, bool enter = true)
        {
            yield return Open("CraneSandbox");
            L.ui.Close();
            L.tasks.Begin();
            if (inspect) foreach (var p in L.inspections.points) p.MarkOk();
            if (!enter) yield break;
            L.player.RequestEnter();
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.AreEqual(PlayerMode.InCabin, L.player.Mode);
        }

        static IEnumerator Drive(CraneCommand c, float seconds)
        {
            L.input.external = c;
            yield return new WaitForSeconds(seconds);
            L.input.external = default(CraneCommand);
        }

        static AutoPilot Pilot() => new GameObject("Pilot").AddComponent<AutoPilot>();

        static void OneCameraOneListener()
        {
            Assert.AreEqual(1, Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Length, "cameras");
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, "listeners");
            Assert.AreEqual(1, Object.FindObjectsByType<PlayerRig>(FindObjectsSortMode.None).Length, "rigs");
        }

        IEnumerator Press(params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            yield return null;
            yield return null;
        }

        // ------------------------------------------------ scenes

        [UnityTest]
        public IEnumerator T03_EverySceneLoadsCleanly([Values("MainMenu", "Level01_Basic", "Level02_Operational", "Level03_Assessment")] string scene)
        {
            yield return Open(scene);
            yield return new WaitForSecondsRealtime(0.5f);
            OneCameraOneListener();
            Assert.AreEqual(1, Object.FindObjectsByType<GameBootstrap>(FindObjectsSortMode.None).Length);
            Assert.IsTrue(Object.FindFirstObjectByType<UIController>().ModalOpen, "briefing or menu is showing");
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator T17_FullLevelFromBriefingToResults([Values("Level01_Basic", "Level02_Operational", "Level03_Assessment")] string scene)
        {
            yield return Open(scene);
            Time.timeScale = 5f;
            var pilot = Pilot();
            yield return pilot.Play();
            Time.timeScale = 1f;
            Assert.IsNull(pilot.Error);
            Assert.IsTrue(pilot.Finished);
            var r = L.tasks.Result;
            Debug.Log($"[E2E] {scene}: score {r.score}, time {r.timeSeconds:0} s, swing {r.maxSwing:0.0}, collisions {r.collisions}, swing warnings {r.swingEvents}, errors {string.Join(" ", r.placementErrors.Select(e => e.ToString("0.00")))}");
            Assert.AreEqual(L.config.transfers.Length, r.placementErrors.Count);
            Assert.AreEqual(3, r.inspectionsDone);
            Assert.IsTrue(r.passed, "score " + r.score);
            Assert.AreEqual("Results: " + L.config.displayName, L.ui.ModalTitle);
            var saved = ProfileStore.Load(ProgressManager.PathOverride);
            Assert.AreEqual(r.score, saved.Record(L.config.levelIndex).best.score, "result saved to disk");
        }

        // ------------------------------------------------ crane physics

        [UnityTest, Timeout(300000)]
        public IEnumerator T07_ExtremesHoldAndTheJointStaysTogether()
        {
            yield return Sandbox();
            Time.timeScale = 4f;
            yield return Drive(new CraneCommand { hoist = 1 }, 14);
            foreach (var c in new[] { new CraneCommand { gantry = 1, trolley = 1 }, new CraneCommand { gantry = -1, trolley = -1, hoist = 1 }, new CraneCommand { gantry = 1, trolley = -1, hoist = -1 } })
            {
                L.input.external = c;
                for (float t = 0; t < 24f; t += Time.fixedDeltaTime)
                {
                    yield return new WaitForFixedUpdate();
                    Vector2 p = L.crane.Position;
                    Assert.That(p.x, Is.InRange(L.crane.trolleyRange.x - .001f, L.crane.trolleyRange.y + .001f));
                    Assert.That(p.y, Is.InRange(L.crane.gantryRange.x - .001f, L.crane.gantryRange.y + .001f));
                    Assert.That(L.crane.hoist.Length, Is.InRange(L.crane.hoist.minLength - .001f, L.crane.hoist.maxLength + .001f));
                    Assert.That(L.crane.hoist.Distance, Is.LessThan(L.crane.hoist.Length + 0.3f), "cable stretched");
                }
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator T11_RapidReversalSwingsNaturallyAndStaysBounded()
        {
            yield return Sandbox();
            Time.timeScale = 3f;
            yield return Drive(new CraneCommand { hoist = 1 }, 6);
            float max = 0f;
            for (int i = 0; i < 8; i++)
            {
                L.input.external = new CraneCommand { trolley = i % 2 == 0 ? 1 : -1 };
                for (float t = 0; t < 2.2f; t += Time.fixedDeltaTime)
                {
                    yield return new WaitForFixedUpdate();
                    max = Mathf.Max(max, L.crane.SwingAngle);
                }
            }
            Debug.Log("[Physics] swing under rapid reversal: " + max.ToString("0.0"));
            Assert.That(max, Is.InRange(1.5f, 35f));
            L.input.external = default(CraneCommand);
            yield return new WaitForSeconds(45f);
            Assert.That(L.crane.SwingAngle, Is.LessThan(max * 0.5f), "swing decays");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator T09_MisalignedLockIsRefusedAndCargoStaysPut()
        {
            yield return Sandbox();
            var cargo = L.Cargo("T1");
            Vector3 start = cargo.transform.position;
            Assert.IsFalse(L.spreader.TryLock(out string reason), "nothing underneath yet");
            StringAssert.Contains("under the spreader", reason);

            L.spreader.body.isKinematic = true; // hold it 0.6 m off centre at resting height
            L.spreader.body.position = cargo.AttachPoint + new Vector3(0.6f, 0.16f, 0f);
            Assert.IsFalse(L.spreader.TryLock(out reason));
            StringAssert.Contains("Not centred", reason);
            L.spreader.body.position = cargo.AttachPoint + new Vector3(0f, 1.2f, 0f);
            Assert.IsFalse(L.spreader.TryLock(out reason));
            StringAssert.Contains("Lower the spreader", reason);
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(start, cargo.transform.position, "cargo must not snap");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator T10_T12_LoadHangsFromAJointSwingsAndCannotBeDropped()
        {
            yield return Sandbox();
            var cargo = L.Cargo("T1");
            Time.timeScale = 4f;
            var pilot = Pilot();
            yield return pilot.LiftOnly("T1");
            Assert.IsNull(pilot.Error);
            Assert.AreEqual(cargo, L.spreader.Attached);
            Assert.IsNotNull(L.spreader.GetComponent<FixedJoint>());
            Assert.IsNull(cargo.transform.parent, "held by a joint, not by parenting");
            Assert.That(cargo.transform.position.y, Is.GreaterThan(3f));

            Assert.IsFalse(L.spreader.TryRelease(out string reason), "must not drop a hanging load");
            StringAssert.Contains("Unsafe", reason);
            Assert.AreEqual(1, L.score.Model.Count(ScoreEvent.UnsafeRelease));
            Assert.AreEqual(cargo, L.spreader.Attached);

            float max = 0f;
            L.input.external = new CraneCommand { trolley = 1 };
            for (float t = 0; t < 4; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                max = Mathf.Max(max, L.crane.SwingAngle);
            }
            L.input.external = default(CraneCommand);
            Assert.That(max, Is.GreaterThan(0.5f), "load swings");
            Assert.That(Vector3.Distance(cargo.transform.position, L.spreader.BottomPoint - Vector3.up * 1.295f), Is.LessThan(0.2f), "load follows");
            Assert.IsFalse(L.player.CanExit(out reason));
            StringAssert.Contains("attached", reason);
        }

        [UnityTest]
        public IEnumerator T13_T14_OnlyTheRightContainerInTheRightPlaceCountsOnce()
        {
            yield return Sandbox();
            var cargo = L.Cargo("T1");
            void Put(Vector3 p, float yaw)
            {
                cargo.OnAttached();
                cargo.OnReleased();
                cargo.transform.SetPositionAndRotation(new Vector3(p.x, 1.3f, p.z), Quaternion.Euler(0, yaw, 0));
                cargo.body.position = cargo.transform.position;
                cargo.body.rotation = cargo.transform.rotation;
            }
            Vector3 z1 = L.Zone("T1").transform.position;

            Put(L.Zone("T2").transform.position, 0);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(0, L.tasks.TransfersDone, "wrong zone");
            Put(z1, 20);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(0, L.tasks.TransfersDone, "wrong rotation");
            Put(z1 + Vector3.right * 1.2f, 0);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(0, L.tasks.TransfersDone, "off centre");
            Put(z1 + Vector3.right * 0.3f, 0);
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(0, L.tasks.TransfersDone, "dwell not finished");
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(1, L.tasks.TransfersDone);
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(1, L.tasks.TransfersDone, "counted once");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator T16_EmergencyStopHaltsAndNeedsADeliberateReset()
        {
            yield return Sandbox();
            yield return Drive(new CraneCommand { hoist = 1 }, 2);
            L.input.external = new CraneCommand { gantry = 1 };
            yield return new WaitForSeconds(3f);
            Assert.That(L.crane.TravelSpeed, Is.GreaterThan(1f));
            Vector3 load = L.spreader.body.position;
            L.safety.EmergencyStop();
            yield return new WaitForSeconds(0.5f);
            Assert.That(L.crane.TravelSpeed, Is.LessThan(0.02f));
            Assert.That(Vector3.Distance(load, L.spreader.body.position), Is.LessThan(1.5f), "load must not jump");

            yield return new WaitForSeconds(0.5f);
            Assert.That(L.crane.TravelSpeed, Is.LessThan(0.02f), "still held");
            Assert.IsFalse(L.crane.ResetEmergencyStop(new CraneCommand { gantry = 1 }), "reset refused with the lever pushed");
            L.input.external = default(CraneCommand);
            yield return null;
            yield return null;
            L.safety.ResetStop();
            Assert.IsFalse(L.crane.EmergencyStopped);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator T15_HittingAnObstacleIsPenalisedOncePerEpisode()
        {
            yield return Sandbox();
            Time.timeScale = 3f;
            // The parked stack is at (6, 0) and the spreader starts at 1.6 m, so travel straight into it.
            yield return Drive(new CraneCommand { gantry = 1 }, 5f);
            yield return Drive(new CraneCommand { trolley = 1 }, 6f);
            Assert.That(L.score.Model.Count(ScoreEvent.Collision), Is.InRange(1, 2));
        }

        // ------------------------------------------------ gates

        [UnityTest]
        public IEnumerator T08_NothingMovesBeforeInspection()
        {
            yield return Sandbox(inspect: false);
            Vector2 before = L.crane.Position;
            yield return Drive(new CraneCommand { gantry = 1, trolley = 1, hoist = 1 }, 1.5f);
            Assert.AreEqual(before, L.crane.Position);
            Assert.AreEqual(1, L.score.Model.Count(ScoreEvent.MissedInspection));
            StringAssert.Contains("Inspect first", L.ui.LastToast);
            foreach (var p in L.inspections.points) p.MarkOk();
            yield return Drive(new CraneCommand { hoist = 1 }, 1f);
            yield return Drive(new CraneCommand { gantry = 1 }, 1.5f);
            Assert.AreNotEqual(before, L.crane.Position);
        }

        [UnityTest]
        public IEnumerator T08_HazardsMustBeReportedThenResolved()
        {
            yield return Open("Level02_Operational");
            L.ui.Close();
            L.tasks.Begin();
            var hazard = L.inspections.points.First(p => p.hasHazard);
            hazard.MarkOk();
            Assert.IsFalse(hazard.Inspected, "a hazard cannot be waved through");
            Assert.AreEqual(1, L.score.Model.Count(ScoreEvent.MissedInspection));
            foreach (var p in L.inspections.points)
            {
                Assert.IsFalse(L.safety.CanLift(out _));
                if (p.hasHazard)
                {
                    p.Report();
                    L.ui.Close();
                    Assert.IsFalse(p.Done);
                    p.Resolve();
                }
                else p.MarkOk();
            }
            Assert.IsTrue(L.safety.CanLift(out _));
            Assert.IsFalse(hazard.hazardObject.activeSelf, "obstruction removed");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator T05_EnterAndExitFiveTimesThenWalk()
        {
            yield return Sandbox(enter: false);
            for (int i = 0; i < 5; i++)
            {
                L.player.RequestEnter();
                yield return new WaitForSecondsRealtime(1.2f);
                Assert.AreEqual(PlayerMode.InCabin, L.player.Mode);
                Assert.That(Vector3.Distance(L.player.Rig.Cam.transform.position, L.player.seat.position), Is.LessThan(0.05f));
                OneCameraOneListener();
                L.player.RequestExit();
                yield return new WaitForSecondsRealtime(1.2f);
                Assert.AreEqual(PlayerMode.OnFoot, L.player.Mode);
                Assert.That(L.player.Rig.transform.position.y, Is.LessThan(0.3f), "back on the ground");
                Assert.IsTrue(L.input.Command.IsNeutral);
            }
            Vector3 p = L.player.Rig.transform.position;
            yield return Press(Key.W);
            yield return new WaitForSeconds(0.6f);
            yield return Press();
            Assert.That(Vector3.Distance(p, L.player.Rig.transform.position), Is.GreaterThan(0.8f), "walks after exit");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator T06_UnsafeExitIsRefusedWithAReason()
        {
            yield return Sandbox();
            yield return Drive(new CraneCommand { hoist = 1 }, 3);
            L.input.external = new CraneCommand { gantry = 1 };
            yield return new WaitForSeconds(2.5f);
            Assert.IsFalse(L.player.CanExit(out string reason));
            StringAssert.Contains("moving", reason);
            L.input.external = default(CraneCommand);
            yield return new WaitForSeconds(4f);
            Assert.IsFalse(L.player.CanExit(out reason));
            StringAssert.Contains("park", reason);
        }

        // ------------------------------------------------ input, pause, UI

        [UnityTest]
        public IEnumerator T04_KeyboardDrivesTheCrane()
        {
            yield return Sandbox();
            float h = L.spreader.Height;
            yield return Press(Key.E);
            yield return new WaitForSeconds(2f);
            yield return Press();
            Assert.That(L.spreader.Height, Is.GreaterThan(h + 0.3f), "E raises");
            float z = L.crane.Position.y;
            yield return Press(Key.W);
            yield return new WaitForSeconds(2f);
            yield return Press();
            Assert.That(L.crane.Position.y, Is.GreaterThan(z + 0.3f), "W drives the gantry forward");
            yield return Press(Key.Space);
            yield return Press();
            Assert.IsTrue(L.crane.EmergencyStopped, "space stops");
            yield return Press(Key.R);
            yield return Press();
            Assert.IsFalse(L.crane.EmergencyStopped, "R resets");
        }

        [UnityTest]
        public IEnumerator T04_MouseClickWorksOnPanels()
        {
            yield return Open("Level01_Basic");
            yield return new WaitForSecondsRealtime(0.8f);
            var button = Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).First(b => b.name == "Button Start");
            Vector2 at = RectTransformUtility.WorldToScreenPoint(L.player.Rig.Cam, button.transform.position);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return null;
            yield return null;
            Assert.IsFalse(L.ui.ModalOpen);
            Assert.AreEqual(TaskState.PreInspection, L.tasks.State);
        }

        [UnityTest]
        public IEnumerator T18_T20_PauseStopsTimeAndNeedsNeutralControls()
        {
            yield return Sandbox();
            L.input.external = new CraneCommand { hoist = 1 };
            yield return new WaitForSeconds(0.5f);
            L.safety.Pause("The application lost focus.");
            yield return null;
            float elapsed = L.tasks.Elapsed, height = L.spreader.body.position.y;
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.AreEqual(elapsed, L.tasks.Elapsed);
            Assert.AreEqual(height, L.spreader.body.position.y);
            Assert.AreEqual("Paused for safety", L.ui.ModalTitle);
            L.safety.TogglePause();
            Assert.IsTrue(L.safety.Paused, "a safety pause needs the Resume button");
            L.safety.Resume();
            yield return null;
            Assert.IsTrue(L.input.Command.IsNeutral, "held lever is ignored until it is centred");
            L.input.external = default(CraneCommand);
            yield return null;
            L.input.external = new CraneCommand { hoist = 1 };
            yield return null;
            yield return null;
            Assert.IsFalse(L.input.Command.IsNeutral);
        }

        [UnityTest]
        public IEnumerator T18_RetryResetsEverything()
        {
            yield return Open("Level01_Basic");
            L.ui.Close();
            L.tasks.Begin();
            L.inspections.points[0].MarkOk();
            L.score.Report(ScoreEvent.Collision, "x", "");
            var old = L;
            GameBootstrap.Instance.Load("Level01_Basic");
            GameBootstrap.Instance.Load("Level01_Basic"); // a double request must load once
            float limit = Time.realtimeSinceStartup + 20f;
            while ((L == null || L == old || GameBootstrap.Instance.Loading) && Time.realtimeSinceStartup < limit) yield return null;
            yield return null;
            Assert.AreEqual(TaskState.Briefing, L.tasks.State);
            Assert.AreEqual(0, L.inspections.Inspected);
            Assert.AreEqual(100, L.score.Model.Score);
            OneCameraOneListener();
        }

        // ------------------------------------------------ wind, restricted areas, VR rig

        [UnityTest, Timeout(120000)]
        public IEnumerator T22_WindPushesTheLoadInLevel3Only()
        {
            foreach (string scene in new[] { "Level01_Basic", "Level03_Assessment" })
            {
                yield return Open(scene);
                Time.timeScale = 4f;
                yield return new WaitForSeconds(20f);
                float sum = 0f;
                int n = 0;
                for (float t = 0; t < 20f; t += Time.fixedDeltaTime, n++)
                {
                    yield return new WaitForFixedUpdate();
                    sum += L.spreader.body.position.x - L.crane.Position.x;
                }
                Time.timeScale = 1f;
                Debug.Log($"[Physics] mean wind drift in {scene}: {sum / n:0.000} m");
                if (scene == "Level03_Assessment") Assert.That(sum / n, Is.InRange(0.05f, 0.5f));
                else Assert.That(Mathf.Abs(sum / n), Is.LessThan(0.02f));
            }
        }

        [UnityTest]
        public IEnumerator RestrictedAreaChargesOncePerEntryAndRefusesTeleport()
        {
            yield return Open("Level02_Operational");
            L.ui.Close();
            L.tasks.Begin();
            var zone = Object.FindFirstObjectByType<RestrictedZone>();
            Assert.IsFalse(TeleportRules.IsClear(zone.transform.position));
            L.player.Rig.PlaceOnGround(zone.transform.position, 0f);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(1, L.score.Model.Count(ScoreEvent.RestrictedZone));
            L.player.Rig.PlaceOnGround(L.player.spawn.position, 0f);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(TeleportRules.IsClear(L.player.spawn.position));
            Assert.AreEqual(1, L.score.Model.Count(ScoreEvent.RestrictedZone));
        }

        [UnityTest]
        public IEnumerator T21_VrRigWorksWithoutAHeadsetAttached()
        {
            GameBootstrap.ForceXR = true;
            yield return Open("Level01_Basic");
            OneCameraOneListener();
            Assert.IsInstanceOf<XRRig>(L.player.Rig);
            Assert.IsTrue(L.ui.ModalOpen);
            Assert.AreEqual(RenderMode.WorldSpace, GameObject.Find("Modal").GetComponent<Canvas>().renderMode);
            L.ui.Close();
            L.tasks.Begin();
            L.player.RequestEnter();
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.AreEqual(PlayerMode.InCabin, L.player.Mode);
            Assert.That(Vector3.Distance(L.player.Rig.Cam.transform.position, L.player.seat.position), Is.LessThan(0.05f), "eyes at the seat");
            L.player.RequestExit();
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.AreEqual(PlayerMode.OnFoot, L.player.Mode);
            Assert.That(Placement.CentreError(L.player.Rig.Cam.transform.position, L.player.exitPoint.position), Is.LessThan(0.05f));
        }
    }
}
