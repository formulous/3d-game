using UnityEngine;

namespace Game.Systems
{
    public static class GameTime
    {
        static float normalScale = 1f;

        public static float NormalScale
        {
            get => normalScale;
            set
            {
                normalScale = Mathf.Max(0f, value);
                UiFocus.Apply();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            normalScale = 1f;
        }
    }
}
