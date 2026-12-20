using System.Collections.Generic;
using UnityEngine;

namespace Game.UI
{
    public static class UiSkin
    {
        public static readonly Color Copper = new Color32(0xA8, 0x78, 0x38, 0xFF);
        public static readonly Color Highlight = new Color32(0xE8, 0xB4, 0x5A, 0xFF);
        public static readonly Color Good = new Color32(0x7F, 0xD6, 0xC2, 0xFF);
        public static readonly Color Blocked = new Color32(0xC8, 0x55, 0x3D, 0xFF);

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static bool? enabled;

        public static bool Enabled
        {
            get
            {
                if (!enabled.HasValue) enabled = Panel != null && Button != null;
                return enabled.Value;
            }
        }

        public static Sprite Panel => Load("UI/panel");
        public static Sprite Button => Load("UI/button");
        public static Sprite Slot => Load("UI/slot");
        public static Sprite TitleBackdrop => Load("UI/title_backdrop");
        public static Sprite EndingBackdrop => Load("UI/ending_backdrop");

        public static Sprite Icon(string name)
        {
            return string.IsNullOrEmpty(name) ? null : Load("UI/Icons/" + name);
        }

        static Sprite Load(string path)
        {
            if (cache.TryGetValue(path, out var sprite)) return sprite;
            sprite = Resources.Load<Sprite>(path);
            cache[path] = sprite;
            return sprite;
        }
    }
}
