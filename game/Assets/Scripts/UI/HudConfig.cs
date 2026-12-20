using System;
using UnityEngine;

namespace Game.UI
{
    [Serializable]
    public sealed class HudConfig
    {
        public const string Resource = "HudConfig";

        public bool bagFullPulse;
        public bool bagFullText;
        public float[] weightFullColor = { 0.62f, 0.16f, 0.14f, 1f };

        static HudConfig current;

        public static HudConfig Current => current ?? (current = Load());

        public Color WeightFullColor => weightFullColor != null && weightFullColor.Length >= 3
            ? new Color(weightFullColor[0], weightFullColor[1], weightFullColor[2], weightFullColor.Length >= 4 ? weightFullColor[3] : 1f)
            : new Color(0.62f, 0.16f, 0.14f, 1f);

        static HudConfig Load()
        {
            var asset = Resources.Load<TextAsset>(Resource);
            if (asset == null) return new HudConfig();
            try
            {
                return JsonUtility.FromJson<HudConfig>(asset.text) ?? new HudConfig();
            }
            catch (ArgumentException)
            {
                return new HudConfig();
            }
        }
    }
}
