using System;
using UnityEngine;

namespace Game.UI
{
    [Serializable]
    public sealed class MapZoneColor
    {
        public string id;
        public float[] color;
    }

    [Serializable]
    public sealed class HudConfig
    {
        public const string Resource = "HudConfig";

        public bool bagFullPulse;
        public bool bagFullText;
        public float[] weightFullColor = { 0.776f, 0.176f, 0.149f, 1f };
        public MapZoneColor[] mapZones = new MapZoneColor[0];
        public float endingShadeWidth = 0.45f;
        public float endingShadeAlpha = 0.6f;

        public Color MapZoneColorFor(string id, Color fallback)
        {
            if (mapZones != null)
            {
                foreach (var zone in mapZones)
                {
                    if (zone != null && zone.id == id && zone.color != null && zone.color.Length >= 3) return new Color(zone.color[0], zone.color[1], zone.color[2], 1f);
                }
            }
            return fallback;
        }

        static HudConfig current;

        public static HudConfig Current => current ?? (current = Load());

        public Color WeightFullColor => weightFullColor != null && weightFullColor.Length >= 3
            ? new Color(weightFullColor[0], weightFullColor[1], weightFullColor[2], weightFullColor.Length >= 4 ? weightFullColor[3] : 1f)
            : new Color(0.776f, 0.176f, 0.149f, 1f);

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
