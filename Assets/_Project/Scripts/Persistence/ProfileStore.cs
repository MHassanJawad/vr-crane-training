using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PortCrane
{
    [Serializable]
    public class SettingsData
    {
        public float textScale = 1f, volume = 0.8f, mouseSensitivity = 1f, seatedOffset = 0f;
        public bool fades = true, voice = true;
    }

    [Serializable]
    public class LevelRecord
    {
        public int level, attempts;
        public ResultData best = new ResultData(), last = new ResultData();
    }

    [Serializable]
    public class ProfileData
    {
        public const int CurrentVersion = 1;
        public int schemaVersion = CurrentVersion;
        public int unlockedLevel = 1;
        public SettingsData settings = new SettingsData();
        public List<LevelRecord> levels = new List<LevelRecord>();

        public LevelRecord Record(int level)
        {
            var r = levels.Find(x => x.level == level);
            if (r == null) levels.Add(r = new LevelRecord { level = level });
            return r;
        }

        public void Apply(ResultData result)
        {
            var r = Record(result.level);
            bool better = r.attempts == 0 || (result.passed && !r.best.passed) ||
                          (result.passed == r.best.passed && result.score > r.best.score);
            r.attempts++;
            r.last = result;
            if (better) r.best = result;
            if (result.passed) unlockedLevel = Mathf.Max(unlockedLevel, Mathf.Min(3, result.level + 1));
        }
    }

    /// <summary>Versioned JSON on disk: temp file, read-back check, then replace with a .bak fallback.</summary>
    public static class ProfileStore
    {
        public static ProfileData Load(string path)
        {
            if (TryRead(path, out var p)) return p;
            if (File.Exists(path))
            {
                Debug.LogWarning("[Profile] Unreadable or unsupported profile kept as " + path + ".corrupt");
                try { File.Copy(path, path + ".corrupt", true); } catch (IOException e) { Debug.LogWarning(e.Message); }
            }
            return TryRead(path + ".bak", out p) ? p : new ProfileData();
        }

        public static bool Save(string path, ProfileData data)
        {
            string tmp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
                if (!TryRead(tmp, out _)) throw new IOException("read-back check failed");
                if (TryRead(path, out _)) File.Copy(path, path + ".bak", true); // never back up a corrupt file over a good one
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Profile] Save failed: " + e.Message);
                return false;
            }
        }

        static bool TryRead(string path, out ProfileData p)
        {
            p = null;
            try
            {
                if (!File.Exists(path)) return false;
                p = JsonUtility.FromJson<ProfileData>(File.ReadAllText(path));
                return p != null && p.schemaVersion > 0 && p.schemaVersion <= ProfileData.CurrentVersion && p.settings != null;
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
