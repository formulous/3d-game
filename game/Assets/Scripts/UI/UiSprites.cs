using UnityEngine;

namespace Game.UI
{
    public static class UiSprites
    {
        static Sprite bag;
        static Sprite ring;
        static Sprite dot;

        public static Sprite Bag => bag != null ? bag : bag = CreateBag();
        public static Sprite Ring => ring != null ? ring : ring = CreateCircle(64, 0.72f);
        public static Sprite Dot => dot != null ? dot : dot = CreateCircle(32, 0f);

        static Sprite CreateBag()
        {
            const int width = 128;
            const int height = 160;
            var texture = NewTexture(width, height);
            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var a = BagAlpha(x + 0.5f, y + 0.5f);
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
        }

        static float BagAlpha(float x, float y)
        {
            var body = RoundedRect(x, y, 6f, 4f, 122f, 116f, 26f);
            var neck = RoundedRect(x, y, 34f, 100f, 94f, 126f, 8f);
            var dx = x - 64f;
            var dy = y - 124f;
            var r = Mathf.Sqrt(dx * dx + dy * dy);
            var handle = y >= 120f ? Mathf.Clamp01(Mathf.Min(r - 18f, 32f - r) + 0.5f) : 0f;
            return Mathf.Max(body, Mathf.Max(neck, handle));
        }

        static float RoundedRect(float x, float y, float x0, float y0, float x1, float y1, float radius)
        {
            var cx = Mathf.Clamp(x, x0 + radius, x1 - radius);
            var cy = Mathf.Clamp(y, y0 + radius, y1 - radius);
            var dx = x - cx;
            var dy = y - cy;
            var d = radius - Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Clamp01(d + 0.5f);
        }

        static Sprite CreateCircle(int size, float innerRatio)
        {
            var texture = NewTexture(size, size);
            var pixels = new Color32[size * size];
            var radius = size * 0.5f;
            var inner = radius * innerRatio;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = x + 0.5f - radius;
                    var dy = y + 0.5f - radius;
                    var r = Mathf.Sqrt(dx * dx + dy * dy);
                    var a = Mathf.Clamp01(radius - r);
                    if (innerRatio > 0f) a = Mathf.Min(a, Mathf.Clamp01(r - inner));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Texture2D NewTexture(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            return texture;
        }
    }
}
