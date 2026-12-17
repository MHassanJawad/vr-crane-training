using System;
using System.IO;
using UnityEngine;

namespace PortCrane
{
    /// <summary>Lives on the persistent bootstrap object and owns the saved profile.</summary>
    public class ProgressManager : MonoBehaviour
    {
        /// <summary>Tests point this elsewhere so they never touch a real profile.</summary>
        public static string PathOverride;

        public ProfileData Profile { get; private set; }
        public event Action SettingsChanged;

        static string FilePath => PathOverride ?? Path.Combine(Application.persistentDataPath, "profile.json");

        void Awake() => Reload();

        public void Reload()
        {
            Profile = ProfileStore.Load(FilePath);
            AudioListener.volume = Profile.settings.volume;
        }

        public void RecordResult(ResultData r)
        {
            Profile.Apply(r);
            ProfileStore.Save(FilePath, Profile);
        }

        public void SaveSettings()
        {
            AudioListener.volume = Profile.settings.volume;
            ProfileStore.Save(FilePath, Profile);
            SettingsChanged?.Invoke();
        }
    }
}
