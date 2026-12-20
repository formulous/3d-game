using System;
using UnityEngine;

namespace Game.Systems
{
    public static class FxSignals
    {
        public static event Action<float, float, Color> ScreenPulse;
        public static event Action<float, float, Color> SpillPulse;

        public static int ScreenCount { get; private set; }
        public static int SpillCount { get; private set; }

        public static void Screen(float exposure, float seconds, Color color)
        {
            ScreenCount++;
            ScreenPulse?.Invoke(exposure, seconds, color);
        }

        public static void Spill(float power, float seconds, Color color)
        {
            SpillCount++;
            SpillPulse?.Invoke(power, seconds, color);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ScreenPulse = null;
            SpillPulse = null;
            ScreenCount = 0;
            SpillCount = 0;
        }
    }
}
