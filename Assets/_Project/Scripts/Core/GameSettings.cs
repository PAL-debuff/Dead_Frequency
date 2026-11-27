using UnityEngine;

namespace DeadFrequency.Core
{
    /// <summary>Player preferences that aren't audio (audio volumes live in AudioService). Saved in PlayerPrefs.</summary>
    public static class GameSettings
    {
        const string ShakeKey = "df_screen_shake";
        const string FullscreenKey = "df_fullscreen";

        static bool s_Loaded;
        static bool s_ScreenShake = true;

        public static bool ScreenShake
        {
            get { Load(); return s_ScreenShake; }
            set { s_ScreenShake = value; Save(ShakeKey, value); }
        }

        public static bool Fullscreen
        {
            get => Screen.fullScreenMode != FullScreenMode.Windowed;
            set
            {
                Screen.fullScreenMode = value ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                if (!value) Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
                Save(FullscreenKey, value);
            }
        }

        static void Load()
        {
            if (s_Loaded) return;
            s_Loaded = true;
            try { s_ScreenShake = PlayerPrefs.GetInt(ShakeKey, 1) == 1; }
            catch { /* defaults */ }
        }

        static void Save(string key, bool value)
        {
            try
            {
                PlayerPrefs.SetInt(key, value ? 1 : 0);
                PlayerPrefs.Save();
            }
            catch { /* preferences are a convenience */ }
        }
    }
}
