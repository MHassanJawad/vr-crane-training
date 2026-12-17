using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PortCrane.Tests
{
    public class LogicTests
    {
        const float Dt = 1f / 72f;

        [Test]
        public void T07_AxisNeverPassesItsLimits()
        {
            var a = new AxisMotor();
            for (int i = 0; i < 72 * 60; i++)
            {
                a.Step(i / 400 % 2 == 0 ? 1f : -1f, 2f, 0.6f, -3f, 3f, Dt);
                Assert.That(a.position, Is.InRange(-3f, 3f));
                Assert.That(Mathf.Abs(a.velocity), Is.LessThanOrEqualTo(2.0001f));
            }
        }

        [Test]
        public void AxisRespectsAccelerationAndSlowsBeforeTheStop()
        {
            var a = new AxisMotor();
            a.Step(1f, 2f, 0.6f, -50f, 50f, Dt);
            Assert.That(a.velocity, Is.EqualTo(0.6f * Dt).Within(1e-4f));
            a.position = 40f;
            a.velocity = 2f;
            for (int i = 0; i < 1500; i++) a.Step(1f, 2f, 0.6f, -50f, 50f, Dt);
            Assert.That(a.position, Is.InRange(49.9f, 50f));
            Assert.That(a.velocity, Is.LessThan(0.05f));
        }

        [Test]
        public void T15_SwingCountsOncePerEpisode()
        {
            var g = new SwingGate();
            Assert.IsTrue(g.Step(16f, 15f));
            Assert.IsFalse(g.Step(17f, 15f));
            Assert.IsFalse(g.Step(14f, 15f));
            Assert.IsFalse(g.Step(16f, 15f), "needs to fall below 70 % first");
            Assert.IsFalse(g.Step(9f, 15f));
            Assert.IsTrue(g.Step(16f, 15f));
        }

        [Test]
        public void T15_ContinuousContactIsOnePenalty()
        {
            var s = new ScoreModel();
            int charged = 0;
            for (float t = 0; t < 20f; t += 0.1f) if (s.Report(ScoreEvent.Collision, "box", t)) charged++;
            Assert.AreEqual(1, charged);
            Assert.AreEqual(90, s.Score);
            Assert.IsTrue(s.Report(ScoreEvent.Collision, "box", 40f));
            Assert.IsTrue(s.Report(ScoreEvent.Collision, "other", 40f));
            Assert.AreEqual(70, s.Score);
        }

        [Test]
        public void ScoreIsClampedAndPlacementPenaltyIsAveraged()
        {
            var s = new ScoreModel();
            for (int i = 0; i < 4; i++) s.AddPlacement(0.125f, 0.25f);
            Assert.That(s.PlacementPenalty, Is.InRange(7, 8)); // half the tolerance, half of 15
            s.AddPlacement(99f, 0.25f);
            Assert.That(s.PlacementPenalty, Is.LessThanOrEqualTo(15));
            for (int i = 0; i < 30; i++) s.Report(ScoreEvent.UnsafeRelease, "k" + i, 0f);
            Assert.AreEqual(0, s.Score);
        }

        [Test]
        public void ScoreAloneNeverPassesAnIncompleteAttempt()
        {
            var c = ScriptableObject.CreateInstance<LevelConfig>();
            Assert.IsFalse(new ScoreModel().Build(c, false, 1f, 0f, 3, 0).passed);
            Assert.IsTrue(new ScoreModel().Build(c, true, 1f, 0f, 3, 0).passed);
        }

        [Test]
        public void T13_PlacementChecksDistanceAndRotation()
        {
            Vector3 zone = new Vector3(5, 0, 5);
            Assert.IsTrue(Placement.Valid(new Vector3(5.2f, 1.3f, 5f), 178f, zone, 0f, 0.25f, 5f), "180 degrees is the same container");
            Assert.IsFalse(Placement.Valid(new Vector3(5.3f, 1.3f, 5f), 0f, zone, 0f, 0.25f, 5f));
            Assert.IsFalse(Placement.Valid(new Vector3(5f, 1.3f, 5f), 8f, zone, 0f, 0.25f, 5f));
        }

        [Test]
        public void T22_WindIsBoundedAndRepeatable()
        {
            var c = AssetDatabase.LoadAssetAtPath<LevelConfig>("Assets/_Project/Data/Level3.asset");
            Assert.IsTrue(c.wind);
            for (float t = 0; t < 600f; t += 0.5f)
            {
                float w = WindController.StrengthAt(c, t);
                Assert.That(w, Is.InRange(0f, c.windMean + c.windGust + 1e-4f));
                Assert.AreEqual(w, WindController.StrengthAt(c, t));
            }
        }

        // ------------------------------------------------ profile

        string dir, path;

        [SetUp]
        public void MakeDir()
        {
            dir = Path.Combine(Path.GetTempPath(), "PortCraneTests_" + System.Guid.NewGuid().ToString("N"));
            path = Path.Combine(dir, "profile.json");
        }

        [TearDown]
        public void DropDir()
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        static ResultData Result(int level, int score, bool passed) => new ResultData { level = level, score = score, passed = passed, complete = true };

        [Test]
        public void T19_ProfileRoundTrip()
        {
            var p = new ProfileData();
            p.settings.textScale = 1.3f;
            p.Apply(Result(1, 85, true));
            Assert.IsTrue(ProfileStore.Save(path, p));
            var q = ProfileStore.Load(path);
            Assert.AreEqual(2, q.unlockedLevel);
            Assert.AreEqual(85, q.Record(1).best.score);
            Assert.AreEqual(1.3f, q.settings.textScale);
            Assert.IsFalse(File.Exists(path + ".tmp"));
        }

        [Test]
        public void T19_CorruptProfileFallsBackToBackup()
        {
            var p = new ProfileData();
            p.Apply(Result(1, 85, true));
            ProfileStore.Save(path, p);
            p.Apply(Result(2, 80, true));
            ProfileStore.Save(path, p); // the first save is now the backup
            File.WriteAllText(path, "{ not json");
            Assert.AreEqual(2, ProfileStore.Load(path).unlockedLevel, "restored from backup");
            Assert.IsTrue(File.Exists(path + ".corrupt"));
            // a save over a corrupt file must not replace the good backup with it
            ProfileStore.Save(path, new ProfileData());
            File.WriteAllText(path, "");
            Assert.AreEqual(2, ProfileStore.Load(path).unlockedLevel);
        }

        [Test]
        public void T19_UnsupportedOrMissingProfileGivesDefaults()
        {
            Assert.AreEqual(1, ProfileStore.Load(path).unlockedLevel);
            Directory.CreateDirectory(dir);
            File.WriteAllText(path, "{\"schemaVersion\":99,\"unlockedLevel\":3}");
            Assert.AreEqual(1, ProfileStore.Load(path).unlockedLevel);
            Assert.IsTrue(File.Exists(path + ".corrupt"), "a newer profile is kept, not destroyed");
        }

        [Test]
        public void BestResultIsKeptAndAPassBeatsAHigherFail()
        {
            var p = new ProfileData();
            p.Apply(Result(3, 95, false));
            p.Apply(Result(3, 82, true));
            p.Apply(Result(3, 40, false));
            Assert.AreEqual(82, p.Record(3).best.score);
            Assert.AreEqual(40, p.Record(3).last.score);
            Assert.AreEqual(3, p.Record(3).attempts);
        }

        // ------------------------------------------------ generated content

        [TestCase("Level01_Basic", 1, 0.75f, 15f, 70)]
        [TestCase("Level02_Operational", 3, 0.5f, 10f, 75)]
        [TestCase("Level03_Assessment", 4, 0.25f, 8f, 80)]
        public void T17_LevelMatchesTheSpecAndEveryTargetIsReachable(string scene, int transfers, float tolerance, float swing, int pass)
        {
            EditorSceneManager.OpenScene($"Assets/_Project/Scenes/{scene}.unity", OpenSceneMode.Single);
            var level = Object.FindFirstObjectByType<Level>();
            var c = level.config;
            Assert.AreEqual(transfers, c.transfers.Length);
            Assert.AreEqual(tolerance, c.placementTolerance);
            Assert.AreEqual(swing, c.swingWarning);
            Assert.AreEqual(pass, c.passScore);
            Assert.AreEqual(3, level.inspections.points.Count(p => !p.isStandaloneHazard));
            Assert.AreEqual(transfers, level.cargos.Select(x => x.id).Distinct().Count());

            Physics.SyncTransforms();
            Vector3 half = new Vector3(1.22f, 1.2f, 6.05f);
            foreach (var t in c.transfers)
            {
                foreach (Vector3 p in new[] { level.Cargo(t.cargoId).transform.position, level.Zone(t.zoneId).transform.position })
                {
                    Assert.That(p.x, Is.InRange(level.crane.trolleyRange.x, level.crane.trolleyRange.y), t.cargoId);
                    Assert.That(p.z, Is.InRange(level.crane.gantryRange.x, level.crane.gantryRange.y), t.cargoId);
                }
                Vector3 zone = level.Zone(t.zoneId).transform.position + Vector3.up * 1.4f;
                Assert.IsFalse(Physics.CheckBox(zone, half, Quaternion.identity, 1 << Layers.Obstacle), "zone " + t.zoneId + " is blocked");
            }
            Assert.IsFalse(level.zones.Any(z => level.cargos.Any(b => Placement.CentreError(b.transform.position, z.transform.position) < 2f)), "a container starts inside a zone");
        }

        [Test]
        public void BlenderCraneIsAssembledAroundTheSeat()
        {
            var crane = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Crane.prefab"));
            Bounds Of(string n) => crane.GetComponentsInChildren<Renderer>().Single(r => r.name == n).bounds;
            var shell = Of("Crane_Cabin");
            shell.Expand(0.1f);
            foreach (string part in new[] { "Crane_Cabin_Glass", "Crane_Console", "Crane_Screen", "Crane_Seat", "Crane_Lever_Left", "Crane_Lever_Right", "Crane_EStop_Button" })
                Assert.IsTrue(shell.Contains(Of(part).min) && shell.Contains(Of(part).max), part + " sits outside the cabin");
            Assert.IsTrue(shell.Contains(crane.GetComponent<CraneController>().trolleyVisual.Find("Cabin/SeatAnchor").position), "eyes");
            Assert.That(shell.max.y, Is.LessThan(Of("Crane_Gantry").max.y), "cabin hangs under the girders");
            var sp = crane.GetComponent<CraneController>().spreader;
            Assert.That(Of("Crane_Spreader").min.y, Is.InRange(sp.box.bounds.min.y - 0.2f, sp.box.bounds.min.y), "only the twistlocks reach below the frame");
            Object.DestroyImmediate(crane);
        }

        [Test]
        public void T03_BuildListHasMenuAndThreeLevels()
        {
            CollectionAssert.AreEqual(new[] { "MainMenu", "Level01_Basic", "Level02_Operational", "Level03_Assessment" },
                EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => Path.GetFileNameWithoutExtension(s.path)));
        }
    }
}
