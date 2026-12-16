using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Systems
{
    public static class UiFocus
    {
        static readonly List<object> owners = new List<object>();
        static readonly List<object> pausers = new List<object>();

        public static event Action Changed;

        public static bool IsAnyOpen => owners.Count > 0;
        public static bool IsPaused => pausers.Count > 0;
        public static bool ControlsCursor { get; set; } = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            owners.Clear();
            pausers.Clear();
            Changed = null;
            ControlsCursor = true;
        }

        public static bool IsOpen(object owner)
        {
            return owners.Contains(owner);
        }

        public static void Open(object owner, bool pause)
        {
            if (!owners.Contains(owner)) owners.Add(owner);
            if (pause && !pausers.Contains(owner)) pausers.Add(owner);
            Apply();
        }

        public static void Close(object owner)
        {
            owners.Remove(owner);
            pausers.Remove(owner);
            Apply();
        }

        public static void Apply()
        {
            if (IsAnyOpen)
            {
                GameInput.DisablePlayer();
            }
            else
            {
                GameInput.EnablePlayer();
            }
            if (ControlsCursor)
            {
                Cursor.lockState = IsAnyOpen ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = IsAnyOpen;
            }
            Time.timeScale = IsPaused ? 0f : GameTime.NormalScale;
            Changed?.Invoke();
        }
    }
}
