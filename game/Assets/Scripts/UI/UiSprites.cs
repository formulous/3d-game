using UnityEngine;

namespace Game.UI
{
    public static class UiSprites
    {
        static Sprite bag;
        static Sprite bagRim;
        static Sprite bagHalo;
        static float[] bagMask;
        static Color32[] bagShade;

        public const string BagResource = "UI/BagSilhouette";
        public const int BagPad = 8;
        public const int BagWidth = 128 + BagPad * 2;
        public const int BagHeight = 160 + BagPad * 2;
        static Sprite ring;
        static Sprite dot;
        static Sprite arrow;

        public static Sprite Bag => bag != null ? bag : bag = CreateBag(0f);
        public static Sprite BagRim => bagRim != null ? bagRim : bagRim = CreateBag(2.5f);
        public static Sprite BagHalo => bagHalo != null ? bagHalo : bagHalo = CreateBag(7f);

        public static float BagFill(float ratio)
        {
            return (BagPad + Mathf.Clamp01(ratio) * 160f) / BagHeight;
        }
        public static Sprite Ring => ring != null ? ring : ring = CreateCircle(64, 0.72f);
        public static Sprite Dot => dot != null ? dot : dot = CreateCircle(32, 0f);
        public static Sprite Arrow => arrow != null ? arrow : arrow = CreateArrow(48);
        static Sprite fadeRight;
        public static Sprite FadeRight => fadeRight != null ? fadeRight : fadeRight = CreateFadeRight(256);

        static Sprite halo;
        static Sprite vignette;
        public static Sprite Halo => halo != null ? halo : halo = CreateRadial(128, false);
        public static Sprite Vignette => vignette != null ? vignette : vignette = CreateRadial(128, true);

        static Sprite CreateRadial(int size, bool edge)
        {
            var texture = NewTexture(size, size);
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            var half = (size - 1) * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = (x - half) / half;
                    var dy = (y - half) / half;
                    var r = Mathf.Sqrt(dx * dx + dy * dy);
                    var a = edge ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((r - 0.45f) / 0.85f)) : Mathf.Pow(Mathf.Clamp01(1f - r), 2f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite backing;
        public static Sprite Backing => backing != null ? backing : backing = CreateBacking(128);

        static Sprite CreateBacking(int size)
        {
            var texture = NewTexture(size, size);
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            var half = (size - 1) * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = Mathf.Abs((x - half) / half);
                    var dy = Mathf.Abs((y - half) / half);
                    var d = Mathf.Pow(Mathf.Pow(dx, 4f) + Mathf.Pow(dy, 4f), 0.25f);
                    var a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 0.45f) / 0.55f));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite CreateFadeRight(int width)
        {
            var texture = NewTexture(width, 4);
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[width * 4];
            for (var x = 0; x < width; x++)
            {
                var a = (byte)((1f - x / (float)(width - 1)) * 255f);
                for (var y = 0; y < 4; y++) pixels[y * width + x] = new Color32(255, 255, 255, a);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, 4), new Vector2(0.5f, 0.5f), 100f);
        }

        static float[] BagMask()
        {
            if (bagMask != null) return bagMask;
            bagMask = new float[BagWidth * BagHeight];
            bagShade = new Color32[BagWidth * BagHeight];
            var source = LoadBagSource();
            BagFromResource = source != null;
            for (var y = 0; y < BagHeight; y++)
            {
                for (var x = 0; x < BagWidth; x++)
                {
                    var lx = x + 0.5f - BagPad;
                    var ly = y + 0.5f - BagPad;
                    bagMask[y * BagWidth + x] = source != null ? SourceAlpha(source, lx, ly) : BagAlpha(lx, ly);
                    bagShade[y * BagWidth + x] = source != null ? SourceShade(source, lx, ly) : new Color32(255, 255, 255, 255);
                }
            }
            return bagMask;
        }

        public static bool BagFromResource { get; private set; }

        public static void UseBagTexture(Texture2D source)
        {
            bagOverride = source;
            bagMask = null;
            bag = null;
            bagRim = null;
            bagHalo = null;
        }

        static Texture2D bagOverride;

        static Texture2D LoadBagSource()
        {
            var source = bagOverride != null ? bagOverride : Resources.Load<Texture2D>(BagResource);
            return source != null && source.isReadable ? source : null;
        }

        static Color32 SourceShade(Texture2D source, float x, float y)
        {
            const float w = BagWidth - BagPad * 2;
            const float h = BagHeight - BagPad * 2;
            if (x < 0f || y < 0f || x > w || y > h) return new Color32(255, 255, 255, 255);
            Color c = source.GetPixelBilinear(x / w, y / h);
            c.a = 1f;
            return c;
        }

        static float SourceAlpha(Texture2D source, float x, float y)
        {
            const float w = BagWidth - BagPad * 2;
            const float h = BagHeight - BagPad * 2;
            if (x < 0f || y < 0f || x > w || y > h) return 0f;
            return source.GetPixelBilinear(x / w, y / h).a;
        }

        static Sprite CreateBag(float grow)
        {
            const int width = BagWidth;
            const int height = BagHeight;
            var mask = BagMask();
            var reach = Mathf.CeilToInt(grow);
            var texture = NewTexture(width, height);
            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var a = mask[y * width + x];
                    for (var oy = -reach; oy <= reach && a < 1f; oy++)
                    {
                        var sy = y + oy;
                        if (sy < 0 || sy >= height) continue;
                        for (var ox = -reach; ox <= reach; ox++)
                        {
                            var sx = x + ox;
                            if (sx < 0 || sx >= width) continue;
                            var d = Mathf.Sqrt(ox * ox + oy * oy);
                            if (d > grow + 0.5f) continue;
                            var v = mask[sy * width + sx] * Mathf.Clamp01(grow + 0.5f - d);
                            if (v > a) a = v;
                        }
                    }
                    var shade = grow <= 0f && bagShade != null ? bagShade[y * width + x] : new Color32(255, 255, 255, 255);
                    pixels[y * width + x] = new Color32(shade.r, shade.g, shade.b, (byte)(a * 255f));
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

        static Sprite CreateArrow(int size)
        {
            var texture = NewTexture(size, size);
            var pixels = new Color32[size * size];
            var tip = new Vector2(size * 0.5f, size - 2f);
            var left = new Vector2(4f, 2f);
            var right = new Vector2(size - 4f, 2f);
            var notch = new Vector2(size * 0.5f, size * 0.3f);
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    var inside = InTriangle(p, tip, left, notch) || InTriangle(p, tip, notch, right);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(inside ? 255 : 0));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            var d1 = Cross(p, a, b);
            var d2 = Cross(p, b, c);
            var d3 = Cross(p, c, a);
            var neg = d1 < 0f || d2 < 0f || d3 < 0f;
            var pos = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(neg && pos);
        }

        static float Cross(Vector2 p, Vector2 a, Vector2 b)
        {
            return (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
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
