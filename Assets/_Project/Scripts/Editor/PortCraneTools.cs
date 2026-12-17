using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PortCrane.EditorTools
{
    /// <summary>Tools/Port Crane menu and batch-mode entry points.</summary>
    public static class PortCraneTools
    {
        [MenuItem("Tools/Port Crane/Generate Project (rebuilds scenes)", priority = 1)]
        static void GenerateMenu()
        {
            if (File.Exists(Art.Root + "Scenes/MainMenu.unity") && !EditorUtility.DisplayDialog("Generate Project",
                    "This rebuilds the generated scenes, prefabs and meshes. Hand edits inside them will be lost.\n\nAssets stay at the same paths and keep their GUIDs.", "Rebuild", "Cancel")) return;
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Generate();
        }

        /// <summary>Batch: -executeMethod PortCrane.EditorTools.PortCraneTools.Generate</summary>
        public static void Generate()
        {
            ProjectSetup.Run();
            AssetDatabase.Refresh();
            Art.Build();
            PrefabFactory.Build();
            SceneFactory.Sandbox();
            SceneFactory.Level1();
            SceneFactory.Level2();
            SceneFactory.Level3();
            SceneFactory.Menu();
            SceneFactory.RegisterScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[Generator] Done.");
        }

        [MenuItem("Tools/Port Crane/Open Main Menu Scene", priority = 20)]
        static void OpenMenu() => EditorSceneManager.OpenScene(Art.Root + "Scenes/MainMenu.unity");

        [MenuItem("Tools/Port Crane/Open Crane Sandbox", priority = 21)]
        static void OpenSandbox() => EditorSceneManager.OpenScene(Art.Root + "Scenes/Development/CraneSandbox.unity");

        [MenuItem("Tools/Port Crane/Validate Scenes", priority = 22)]
        public static void Validate()
        {
            int bad = 0;
            foreach (var s in EditorBuildSettings.scenes)
            {
                var scene = EditorSceneManager.OpenScene(s.path, OpenSceneMode.Single);
                foreach (var t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)))
                {
                    int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                    if (missing > 0) { bad++; Debug.LogError($"[Validate] {scene.name}/{t.name}: missing script"); }
                    foreach (var mf in t.GetComponents<MeshFilter>()) if (mf.sharedMesh == null) { bad++; Debug.LogError($"[Validate] {scene.name}/{t.name}: missing mesh"); }
                    // TextMeshPro builds its own mesh and material at run time.
                    foreach (var r in t.GetComponents<Renderer>()) if (r.sharedMaterials.Any(m => m == null)) { bad++; Debug.LogError($"[Validate] {scene.name}/{t.name}: missing material"); }
                }
            }
            Debug.Log(bad == 0 ? "[Validate] All scenes clean." : $"[Validate] {bad} problems.");
            if (Application.isBatchMode && bad > 0) EditorApplication.Exit(1);
        }

        [MenuItem("Tools/Port Crane/Build Windows", priority = 40)]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/PortCraneVR.exe");

        [MenuItem("Tools/Port Crane/Build Quest APK", priority = 41)]
        public static void BuildQuest() => Build(BuildTarget.Android, "Builds/Quest/PortCraneVR.apk");

        static void Build(BuildTarget target, string path)
        {
            var group = BuildPipeline.GetBuildTargetGroup(target);
            if (!BuildPipeline.IsBuildTargetSupported(group, target)) throw new Exception(target + " build support is not installed. Add it in Unity Hub.");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = path, target = target, targetGroup = group, options = BuildOptions.None
            });
            Debug.Log($"[Build] {target}: {report.summary.result}, {report.summary.totalSize / 1048576f:0.0} MB, {report.summary.totalErrors} errors, {report.summary.totalTime}");
            if (report.summary.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
