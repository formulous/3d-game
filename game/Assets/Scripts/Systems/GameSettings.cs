using System;
using UnityEngine;

namespace Game.Systems
{
    public static class GameSettings
    {
        const string SensitivityKey = "settings.mouseSensitivity";
        const string ShowFpsKey = "settings.showFps";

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
