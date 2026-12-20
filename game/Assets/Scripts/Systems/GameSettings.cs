using System;
using UnityEngine;

namespace Game.Systems
{
    public static class GameSettings
    {
        const string SensitivityKey = "settings.mouseSensitivity";
        const string ShowFpsKey = "settings.showFps";
        const string VolumeKey = "settings.sfxVolume";
        const string VSyncKey = "settings.vsync";
        public const int NoVSyncFrameCap = 60;

        public static bool VSync
        {
            get => PlayerPrefs.GetInt(VSyncKey, 1) != 0;
            set
            {
                PlayerPrefs.SetInt(VSyncKey, value ? 1 : 0);
                ApplyDisplay();
                Changed?.Invoke();
            }
        }

        public static bool Fullscreen
        {
            get => Screen.fullScreenMode != FullScreenMode.Windowed;
            set
            {
                if (value) Screen.SetResolution(Screen.currentResolution.width, Screen.currentResolution.height, FullScreenMode.FullScreenWindow);
                else Screen.SetResolution(Mathf.RoundToInt(Screen.currentResolution.width * 0.75f), Mathf.RoundToInt(Screen.currentResolution.height * 0.75f), FullScreenMode.Windowed);
                Changed?.Invoke();
            }
        }

        public static void ApplyDisplay()
        {
            if (Application.isBatchMode) return;
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = VSync ? -1 : NoVSyncFrameCap;
        }

        public const float DefaultVolume = 0.6f;
        public const string NoSoundArg = "-nosound";
        static readonly string[] AutoPrefixes = { "-ug", "-m0", "-m1", "-ui", "-frameProbe" };
        static bool? autoMuted;
        static bool? autoRun;

        public static bool IsAutoRun
        {
            get
            {
                if (autoRun.HasValue) return autoRun.Value;
                var result = Application.isBatchMode;
                foreach (var arg in Environment.GetCommandLineArgs())
                {
                    foreach (var prefix in AutoPrefixes)
                    {
                        if (arg.StartsWith(prefix, StringComparison.Ordinal)) result = true;
                    }
                }
                autoRun = result;
                return result;
            }
            set => autoRun = value;
        }

        public static float Volume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, DefaultVolume));
            set
            {
                PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value));
                Changed?.Invoke();
            }
        }

        public static bool AutoMuted
        {
            get
            {
                if (autoMuted.HasValue) return autoMuted.Value;
                autoMuted = IsAutoRun || Array.IndexOf(Environment.GetCommandLineArgs(), NoSoundArg) >= 0;
                return autoMuted.Value;
            }
            set => autoMuted = value;
        }

        public static float EffectiveVolume => AutoMuted ? 0f : Volume;

        public const float MinSensitivity = 0.1f;
        public const float MaxSensitivity = 3f;
        public const float DefaultSensitivity = 1f;

        public static event Action Changed;

        public static float MouseSensitivity
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey, DefaultSensitivity), MinSensitivity, MaxSensitivity);
            set
            {
                PlayerPrefs.SetFloat(SensitivityKey, Mathf.Clamp(value, MinSensitivity, MaxSensitivity));
                Changed?.Invoke();
            }
        }

        public static bool ShowFps
        {
            get => PlayerPrefs.GetInt(ShowFpsKey, 0) != 0;
            set
            {
                PlayerPrefs.SetInt(ShowFpsKey, value ? 1 : 0);
                Changed?.Invoke();
            }
        }

        public static bool IsMenuOpen => UiFocus.IsAnyOpen;
    }
}
