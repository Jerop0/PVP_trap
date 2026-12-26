using UnityEngine;

namespace RuneTrap
{
    // Player choices, kept on the phone.
    public static class Settings
    {
        public enum Level { Low, Medium, High, Ultra }
        public static int Preset { get { return PlayerPrefs.GetInt("set.gfx", 0); } set { PlayerPrefs.SetInt("set.gfx", value); Apply(); } }      // 0 = automatic, 1..4
        public static Level Quality { get; private set; }
        public static float Sound { get { return PlayerPrefs.GetFloat("set.sound", 0.8f); } set { PlayerPrefs.SetFloat("set.sound", value); } }
        public static float Dead { get { return PlayerPrefs.GetFloat("set.dead", 0.12f); } set { PlayerPrefs.SetFloat("set.dead", value); } }
        public static float ButtonSize { get { return PlayerPrefs.GetFloat("set.size", 1f); } set { PlayerPrefs.SetFloat("set.size", value); } }
        public static int Cross { get { return PlayerPrefs.GetInt("set.cross", 0); } set { PlayerPrefs.SetInt("set.cross", value); } }        // which crosshair
        public static int CrossColor { get { return PlayerPrefs.GetInt("set.crosscol", 0); } set { PlayerPrefs.SetInt("set.crosscol", value); } }
        public static float AimSpeed { get { return PlayerPrefs.GetFloat("set.aim", 0.6f); } set { PlayerPrefs.SetFloat("set.aim", value); } }       // turning while aiming, compared to normal
        public static bool Near { get { return PlayerPrefs.GetInt("set.near", 0) == 1; } set { PlayerPrefs.SetInt("set.near", value ? 1 : 0); } }     // camera closer to the soldier
        public static bool Help { get { return PlayerPrefs.GetInt("set.help", 1) == 1; } set { PlayerPrefs.SetInt("set.help", value ? 1 : 0); } }     // the view turns a little slower over an enemy
        public static float HudAlpha { get { return PlayerPrefs.GetFloat("set.hud", 1f); } set { PlayerPrefs.SetFloat("set.hud", value); } }       // how clearly the thumb buttons are seen
        public static float CameraSpeed { get { return PlayerPrefs.GetFloat("set.cam", 1f); } set { PlayerPrefs.SetFloat("set.cam", value); } }
        public static bool Calm { get { return PlayerPrefs.GetInt("set.calm", 0) == 1; } set { PlayerPrefs.SetInt("set.calm", value ? 1 : 0); } }      // less motion, no shaking
        public static bool LeftHanded { get { return PlayerPrefs.GetInt("set.left", 0) == 1; } set { PlayerPrefs.SetInt("set.left", value ? 1 : 0); } }
        public static bool AutoFire { get { return PlayerPrefs.GetInt("set.auto", 0) == 1; } set { PlayerPrefs.SetInt("set.auto", value ? 1 : 0); } }      // shoots by itself at enemies in reach
        public static bool Thirty { get { return PlayerPrefs.GetInt("set.30", 0) == 1; } set { PlayerPrefs.SetInt("set.30", value ? 1 : 0); Apply(); } }

        static float slow;      // seconds of bad frame times in automatic mode
        static int autoLevel = -1;

        public static void Apply()
        {
            if (autoLevel < 0) autoLevel = SystemInfo.systemMemorySize < 3000 || SystemInfo.processorCount < 6 ? 0 : SystemInfo.systemMemorySize < 5500 ? 1 : 2;
            Quality = (Level)(Preset == 0 ? autoLevel : Mathf.Clamp(Preset - 1, 0, 3));
            Application.targetFrameRate = Thirty ? 30 : 60;
            QualitySettings.vSyncCount = 0;
            QualitySettings.shadows = Quality == Level.Low ? ShadowQuality.Disable : Quality >= Level.High ? ShadowQuality.All : ShadowQuality.HardOnly;
            QualitySettings.shadowResolution = Quality == Level.Ultra ? ShadowResolution.VeryHigh : Quality == Level.High ? ShadowResolution.High : ShadowResolution.Medium;
            QualitySettings.shadowDistance = Quality == Level.Medium ? 32 : Quality == Level.High ? 48 : 70;
            QualitySettings.shadowCascades = Quality == Level.Ultra ? 2 : 0;
            QualitySettings.pixelLightCount = Quality == Level.Low ? 1 : Quality == Level.Medium ? 2 : 4;
            QualitySettings.anisotropicFiltering = Quality == Level.Low ? AnisotropicFiltering.Disable : AnisotropicFiltering.Enable;
            QualitySettings.antiAliasing = Quality >= Level.High ? 4 : Quality == Level.Medium ? 2 : 0;
            // Fewer pixels on slow phones. The interface keeps its size because it scales with the screen.
            if (Application.isMobilePlatform)
            {
                int full = Mathf.Max(Display.main.systemWidth, Display.main.systemHeight), other = Mathf.Min(Display.main.systemWidth, Display.main.systemHeight);
                float k = Mathf.Min(1, (Quality == Level.Low ? 1280f : Quality == Level.Medium ? 1600f : Quality == Level.High ? 2000f : 3000f) / Mathf.Max(1, full));
                Screen.SetResolution((int)(full * k), (int)(other * k), true);
            }
        }

        // How many particles to show, compared to High.
        public static float Particles { get { return Quality == Level.Low ? 0.35f : Quality == Level.Medium ? 0.65f : Quality == Level.High ? 1 : 1.35f; } }

        // Automatic mode steps down when the phone cannot hold the frame rate for four seconds.
        public static void Watch(float frame)
        {
            if (Preset != 0 || Application.isBatchMode) return;
            slow = frame > (Thirty ? 0.042f : 0.024f) ? slow + frame : Mathf.Max(0, slow - frame * 2);
            if (slow < 4 || autoLevel <= 0) return;
            slow = 0;
            autoLevel--;
            Apply();
        }
    }
}
