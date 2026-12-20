using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Systems
{
    [Serializable]
    public sealed class Milestone
    {
        public float seconds;
        public string label;
    }

    public static class PlayClock
    {
        static readonly List<Milestone> milestones = new List<Milestone>();

        public static float Seconds { get; private set; }
        public static bool Running { get; set; }
        public static IReadOnlyList<Milestone> Milestones => milestones;
        public static event Action<Milestone> MilestoneAdded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Seconds = 0f;
            Running = false;
            milestones.Clear();
            MilestoneAdded = null;
        }

        public static void Restore(float seconds, IEnumerable<Milestone> saved)
        {
            Seconds = Mathf.Max(0f, seconds);
            milestones.Clear();
            if (saved != null) milestones.AddRange(saved);
        }

        public static void Reset()
        {
            Restore(0f, null);
        }

        public static void Tick(float unscaledDeltaTime)
        {
            if (!Running || UiFocus.IsPaused) return;
            Seconds += unscaledDeltaTime * GameTime.NormalScale;
        }

        public static Milestone Mark(string label)
        {
            var milestone = new Milestone { seconds = Seconds, label = label };
            milestones.Add(milestone);
            Debug.Log($"[PlayClock] {Format(milestone.seconds)} {label}");
            MilestoneAdded?.Invoke(milestone);
            return milestone;
        }

        public static bool Has(string label)
        {
            foreach (var m in milestones)
            {
                if (m.label == label) return true;
            }
            return false;
        }

        public static string Format(float seconds)
        {
            var total = Mathf.FloorToInt(seconds);
            var h = total / 3600;
            var m = total / 60 % 60;
            var s = total % 60;
            return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m:00}:{s:00}";
        }
    }
}
