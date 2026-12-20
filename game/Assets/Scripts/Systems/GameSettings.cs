using System;
using UnityEngine;

namespace Game.Systems
{
    public static class GameSettings
    {
        const string SensitivityKey = "settings.mouseSensitivity";
        const string ShowFpsKey = "settings.showFps";
        const string VolumeKey = "settings.sfxVolume";

        public const float DefaultVolume = 0.6f;
        public const string NoSoundArg = "-nosound";
        static readonly string[] AutoPrefixes = { "-ug", "-m0", "-m1", "-ui", "-frameProbe", NoSoundArg };
        static bool? autoMuted;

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
                var muted = Application.isBatchMode;
                foreach (var arg in Environment.GetCommandLineArgs())
                {
                    foreach (var prefix in AutoPrefixes)
                    {
                        if (arg.StartsWith(prefix, StringComparison.Ordinal)) muted = true;
                    }
                }
                autoMuted = muted;
                return muted;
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
