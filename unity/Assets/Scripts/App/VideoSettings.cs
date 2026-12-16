using UnityEngine;

namespace LemonadeWars.Unity
{
    /// <summary>
    /// Fullscreen or windowed, kept in our own pref rather than left to Unity's: Unity reopens
    /// in whatever mode it last ran in, so a player who once ran windowed would never get the
    /// fullscreen default.
    /// </summary>
    public static class VideoSettings
    {
        private const string FullscreenPref = "lw_fullscreen";
        private const int WindowedWidthPx = 1280;
        private const int WindowedHeightPx = 720;

        /// <summary>Persisted, and applied to the window the moment it is set.</summary>
        public static bool IsFullscreen
        {
            get => PlayerPrefs.GetInt(FullscreenPref, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(FullscreenPref, value ? 1 : 0);
                PlayerPrefs.Save();
                ApplySavedMode();
            }
        }

        /// <summary>
        /// Call once at boot. Leaves a window already in the saved mode alone, so a resized
        /// window keeps its size. A no-op in the Editor, whose Game view owns the size.
        /// </summary>
        public static void ApplySavedMode()
        {
            if (Application.isEditor)
            {
                return;
            }
            if (IsFullscreen && Screen.fullScreenMode != FullScreenMode.FullScreenWindow)
            {
                Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight,
                    FullScreenMode.FullScreenWindow);
            }
            else if (!IsFullscreen && Screen.fullScreenMode != FullScreenMode.Windowed)
            {
                Screen.SetResolution(WindowedWidthPx, WindowedHeightPx, FullScreenMode.Windowed);
            }
        }
    }
}
