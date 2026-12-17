using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Management;

namespace PortCrane
{
    /// <summary>The single persistent root. Created before any scene loads, so any scene can be played directly.</summary>
    public class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }
        /// <summary>Tests force the VR rig without a headset.</summary>
        public static bool ForceXR;

        public ProgressManager Progress { get; private set; }
        public AudioFeedback Audio { get; private set; }
        public bool Loading { get; private set; }

        public static bool IsXR => ForceXR || (XRGeneralSettings.Instance != null && XRGeneralSettings.Instance.Manager != null
                                               && XRGeneralSettings.Instance.Manager.activeLoader != null);

        public static SettingsData Settings => Instance.Progress.Profile.settings;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Create()
        {
            if (Instance != null) return;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-vr") >= 0) StartXR();
            var go = new GameObject("GameBootstrap");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameBootstrap>();
            Instance.Progress = go.AddComponent<ProgressManager>();
            Instance.Audio = go.AddComponent<AudioFeedback>();
            if (Application.platform == RuntimePlatform.Android) Application.targetFrameRate = 72;
        }

        /// <summary>PC VR (Quest Link) is opt-in; Android starts OpenXR by itself.</summary>
        static void StartXR()
        {
            var m = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
            if (m == null || m.activeLoader != null) return;
            m.InitializeLoaderSync();
            if (m.activeLoader != null) m.StartSubsystems();
            else Debug.LogWarning("[XR] No headset runtime found; staying in desktop mode.");
        }

        public void Load(string scene)
        {
            if (!Loading) StartCoroutine(LoadRoutine(scene));
        }

        IEnumerator LoadRoutine(string scene)
        {
            Loading = true;
            if (ScreenFader.Current != null) yield return ScreenFader.Current.Fade(1f, 0.3f);
            Time.timeScale = 1f;
            AudioListener.pause = false;
            yield return SceneManager.LoadSceneAsync(scene);
            Loading = false;
        }

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
