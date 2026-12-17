using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace PortCrane.EditorTools
{
    /// <summary>Player, quality, physics, layer, input and OpenXR settings. Safe to run repeatedly.</summary>
    public static class ProjectSetup
    {
        public const string InputPath = Art.Root + "Data/PortCraneInput.inputactions";

        public static void Run()
        {
            Layers();
            Physics();
            Rendering();
            Player();
            InputActions();
            OpenXR(BuildTargetGroup.Standalone, false);
            OpenXR(BuildTargetGroup.Android, true);
            AssetDatabase.SaveAssets();
        }

        static SerializedObject Settings(string file) =>
            new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/" + file)[0]);

        static void Layers()
        {
            var so = Settings("TagManager.asset");
            var layers = so.FindProperty("layers");
            void Set(int i, string n) => layers.GetArrayElementAtIndex(i).stringValue = n;
            Set(PortCrane.Layers.Ground, "Ground");
            Set(PortCrane.Layers.Load, "Load");
            Set(PortCrane.Layers.Obstacle, "Obstacle");
            Set(PortCrane.Layers.Player, "Player");
            Set(PortCrane.Layers.Crane, "Crane");
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Physics()
        {
            Time.fixedDeltaTime = 1f / 72f;
            var so = Settings("DynamicsManager.asset");
            so.FindProperty("m_SolverType").intValue = 1; // Temporal Gauss-Seidel: stiffer joints for the hanging load
            so.FindProperty("m_DefaultSolverIterations").intValue = 12;
            so.FindProperty("m_DefaultSolverVelocityIterations").intValue = 4;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Rendering()
        {
            var pc = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Art.Root + "Settings/PC_RPAsset.asset");
            var mobile = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Art.Root + "Settings/Mobile_RPAsset.asset");
            pc.msaaSampleCount = 4;
            pc.shadowDistance = 90f;
            pc.renderScale = 1f;
            mobile.msaaSampleCount = 4;
            mobile.renderScale = 1f;
            mobile.supportsHDR = false;
            mobile.shadowDistance = 45f;
            mobile.mainLightShadowmapResolution = 2048;
            EditorUtility.SetDirty(pc);
            EditorUtility.SetDirty(mobile);
            GraphicsSettings.defaultRenderPipeline = pc;
        }

        static void Player()
        {
            PlayerSettings.companyName = "NUST SEECS";
            PlayerSettings.productName = "Port Crane VR";
            PlayerSettings.bundleVersion = "1.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = false;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.SplashScreen.backgroundColor = new Color(.05f, .08f, .12f);

            var android = UnityEditor.Build.NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, "pk.edu.nust.portcranevr");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

            var so = Settings("ProjectSettings.asset");
            so.FindProperty("activeInputHandler").intValue = 1; // Input System only
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------ input

        static void InputActions()
        {
            var a = ScriptableObject.CreateInstance<InputActionAsset>();
            const string L = "<XRController>{LeftHand}/", R = "<XRController>{RightHand}/";

            InputAction Button(InputActionMap m, string name, params string[] paths)
            {
                var x = m.AddAction(name, InputActionType.Button);
                foreach (var p in paths) x.AddBinding(p);
                return x;
            }

            InputAction Vector(InputActionMap m, string name, bool wasd, params string[] paths)
            {
                var x = m.AddAction(name, InputActionType.Value, expectedControlLayout: "Vector2");
                if (wasd)
                    x.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                        .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
                foreach (var p in paths) x.AddBinding(p);
                return x;
            }

            var foot = a.AddActionMap("OnFoot");
            Vector(foot, "Move", true);
            Vector(foot, "Teleport", false, R + "{Primary2DAxis}");
            Button(foot, "Interact", "<Keyboard>/e", "<Mouse>/leftButton");
            Button(foot, "Inspect", "<Keyboard>/f");

            var cab = a.AddActionMap("Cabin");
            Vector(cab, "Travel", true, L + "{Primary2DAxis}");
            var hoist = cab.AddAction("Hoist", InputActionType.Value, expectedControlLayout: "Axis");
            hoist.AddCompositeBinding("1DAxis").With("Positive", "<Keyboard>/e").With("Negative", "<Keyboard>/q");
            hoist.AddBinding(R + "{Primary2DAxis}/y");
            Button(cab, "Fine", "<Keyboard>/leftShift");
            Button(cab, "Interact", "<Mouse>/leftButton");
            Button(cab, "Lock", "<Keyboard>/f", R + "{PrimaryButton}");
            Button(cab, "EmergencyStop", "<Keyboard>/space", R + "{SecondaryButton}");
            Button(cab, "ResetStop", "<Keyboard>/r");
            Button(cab, "Exit", "<Keyboard>/x", L + "{PrimaryButton}");

            var ui = a.AddActionMap("UI");
            Vector(ui, "Look", false, "<Mouse>/delta");
            Button(ui, "Tablet", "<Keyboard>/tab", L + "{SecondaryButton}");
            Button(ui, "Pause", "<Keyboard>/escape", L + "{MenuButton}");

            string json = a.ToJson();
            Object.DestroyImmediate(a);
            // ToJson makes fresh ids every time; only rewrite when the bindings really changed.
            string Strip(string s) => System.Text.RegularExpressions.Regex.Replace(s, "\"id\": \"[^\"]*\"", "").Replace("\r", "");
            string body = json.Replace("\"name\": \"\",\n    \"maps\"", "\"name\": \"PortCraneInput\",\n    \"maps\"");
            if (File.Exists(InputPath) && Strip(File.ReadAllText(InputPath)) == Strip(body)) return;
            File.WriteAllText(InputPath, body);
            AssetDatabase.ImportAsset(InputPath);
        }

        // ------------------------------------------------------------ OpenXR

        static void OpenXR(BuildTargetGroup group, bool startWithApp)
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget per))
            {
                Directory.CreateDirectory("Assets/XR");
                per = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(per, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, per, true);
            }
            if (!per.HasManagerSettingsForBuildTarget(group)) per.CreateDefaultManagerSettingsForBuildTarget(group);
            var general = per.SettingsForBuildTarget(group);
            general.InitManagerOnStart = startWithApp; // desktop stays flat unless started with -vr
            const string loader = "UnityEngine.XR.OpenXR.OpenXRLoader";
            if (!general.Manager.activeLoaders.Any(l => l is OpenXRLoader))
                XRPackageMetadataStore.AssignLoader(general.Manager, loader, group);
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(per);

            FeatureHelpers.RefreshFeatures(group);
            var xr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (xr == null) { Debug.LogWarning("[Setup] No OpenXR settings for " + group); return; }
            xr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            Enable<OculusTouchControllerProfile>(xr);
            Enable<MetaQuestTouchPlusControllerProfile>(xr);
            if (group == BuildTargetGroup.Android) Enable<MetaQuestFeature>(xr);
            EditorUtility.SetDirty(xr);
        }

        static void Enable<T>(OpenXRSettings xr) where T : UnityEngine.XR.OpenXR.Features.OpenXRFeature
        {
            var f = xr.GetFeature<T>();
            if (f == null) { Debug.LogWarning("[Setup] OpenXR feature missing: " + typeof(T).Name); return; }
            f.enabled = true;
            EditorUtility.SetDirty(f);
        }
    }
}
