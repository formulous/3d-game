using UnityEngine;

namespace Game.Systems
{
    public static class FrameStats
    {
        public const float WindowSeconds = 0.5f;

        static float windowTime;
        static int windowFrames;
        static float windowWorst;

        public static float LastFrameMs { get; private set; }
        public static float AverageFps { get; private set; }
        public static float AverageFrameMs { get; private set; }
        public static float WorstFrameMs { get; private set; }
        public static float WorstFrameMsSinceReset { get; private set; }
        public static int FrameCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            windowTime = 0f;
            windowFrames = 0;
            windowWorst = 0f;
            LastFrameMs = 0f;
            AverageFps = 0f;
            AverageFrameMs = 0f;
            WorstFrameMs = 0f;
            WorstFrameMsSinceReset = 0f;
            FrameCount = 0;
        }

        public static void Tick(float unscaledDeltaTime)
        {
            var ms = unscaledDeltaTime * 1000f;
            LastFrameMs = ms;
            FrameCount++;
            windowTime += unscaledDeltaTime;
            windowFrames++;
            if (ms > windowWorst) windowWorst = ms;
            if (ms > WorstFrameMsSinceReset) WorstFrameMsSinceReset = ms;
            if (windowTime < WindowSeconds) return;
            AverageFps = windowFrames / windowTime;
            AverageFrameMs = windowTime * 1000f / windowFrames;
            WorstFrameMs = windowWorst;
            windowTime = 0f;
            windowFrames = 0;
            windowWorst = 0f;
        }
    }
}
