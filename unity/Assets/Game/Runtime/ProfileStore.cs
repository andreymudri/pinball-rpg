using System;
using System.IO;
using PinballRpg.Core;
using UnityEngine;

namespace PinballRpg.Runtime
{
    /// Loads and saves the player profile as JSON in Application.persistentDataPath.
    /// Saves go to a temp file first and then replace the old one, so a crash mid-write
    /// can't corrupt the profile. An unreadable file is kept as profile.corrupt.json.
    public static class ProfileStore
    {
        const string FileName = "profile.json";

        static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        public static ProfileData LoadOrCreate(Func<ProfileData> createNew)
        {
            string path = FilePath;
            if (File.Exists(path))
            {
                try
                {
                    var p = JsonUtility.FromJson<ProfileData>(File.ReadAllText(path));
                    if (p != null && p.version >= 1 && p.version <= ProfileData.CurrentVersion) return p;
                    Debug.LogError($"[profile] Unsupported profile version {p?.version}; starting a new profile.");
                }
                catch (Exception e)
                {
                    Debug.LogError($"[profile] Could not read {path}: {e.Message}; starting a new profile.");
                }
                try { File.Copy(path, Path.Combine(Application.persistentDataPath, "profile.corrupt.json"), true); }
                catch (Exception e) { Debug.LogWarning($"[profile] Could not back up the unreadable profile: {e.Message}"); }
            }
            var fresh = createNew();
            Save(fresh);
            return fresh;
        }

        public static void Save(ProfileData profile)
        {
            string path = FilePath;
            string tmp = path + ".tmp";
            try
            {
                File.WriteAllText(tmp, JsonUtility.ToJson(profile, prettyPrint: true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e)
            {
                Debug.LogError($"[profile] Save failed: {e.Message}");
            }
        }

        /// Dev helper: wipe the save (PinballRpg > Reset Profile in the editor).
        public static void Delete()
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
        }
    }
}
