using UnityEngine;

namespace PinballRpg.Runtime
{
    /// Device-level settings in PlayerPrefs (not in the profile: they belong to the phone, not the save).
    public static class GameSettings
    {
        const string SoundKey = "settings.sound_on";
        const string VolumeKey = "settings.volume";
        const string DevStatsKey = "settings.dev_stats";
        const string FightsStartedKey = "tips.fights_started";

        public static bool SoundOn
        {
            get => PlayerPrefs.GetInt(SoundKey, 1) == 1;
            set { PlayerPrefs.SetInt(SoundKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// 0..1
        public static float Volume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 0.8f));
            set { PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        /// Fights started on this phone, for the first-fight controls hint.
        public static int FightsStarted
        {
            get => PlayerPrefs.GetInt(FightsStartedKey, 0);
            set { PlayerPrefs.SetInt(FightsStartedKey, value); PlayerPrefs.Save(); }
        }

        /// The FPS readout and stress toggles in fights. On by default only in development builds,
        /// so players never see them unless they turn them on.
        public static bool DevStats
        {
            get => PlayerPrefs.GetInt(DevStatsKey, Debug.isDebugBuild ? 1 : 0) == 1;
            set { PlayerPrefs.SetInt(DevStatsKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
    }
}
