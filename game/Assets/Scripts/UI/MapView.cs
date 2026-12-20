using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public struct MapPoint
    {
        public string Id;
        public string Name;
        public string Detail;
        public MarkerKind Kind;
        public Vector3 Position;
        public string Icon;
        public Color Tint;
    }

    public sealed class MapView : MonoBehaviour
    {
        const float MapSize = 820f;

        RectTransform area;
        RawImage terrain;
        RectTransform player;
        Text titleText;
        Text legendText;

        public string Legend => legendText != null ? legendText.text : "";

        Text zoneLegendText;
        public string ZoneLegend => zoneLegendText != null ? zoneLegendText.text : "";
        public int IconPointCount { get; private set; }

        public void SetZoneLegend(string text)
        {
            if (zoneLegendText != null) zoneLegendText.text = text ?? "";
        }

        public void SetLegend(string text)
        {
            legendText.text = text ?? "";
        }
        Text emptyText;
        Rect bounds = new Rect(-100f, -100f, 200f, 200f);
        readonly List<GameObject> points = new List<GameObject>();

        public bool IsOpen => gameObject.activeSelf;
        public Rect TextureUv { get; set; } = new Rect(0f, 0f, 1f, 1f);
        public int OpenedFrame { get; private set; } = -1;
        public int PointCount { get; private set; }

        public static MapView Create(Transform canvas)
        {
            var root = UiKit.Stretch(UiKit.Rect("Map", canvas));
            var view = root.gameObject.AddComponent<MapView>();
            view.Build(root);
            root.gameObject.SetActive(false);
            return view;
        }

        void Build(RectTransform root)
        {
            var dim = UiKit.Image("Dim", root, new Color(0f, 0f, 0f, 0.75f));
            dim.raycastTarget = true;
            UiKit.Stretch(dim.rectTransform);

            titleText = UiKit.Text("Title", root, "지도", 44, TextAnchor.MiddleCenter, UiKit.TextColor);
            UiKit.Place(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(800f, 60f));
            legendText = UiKit.Text("Legend", root, "", 26, TextAnchor.MiddleCenter, UiKit.SubTextColor);
            UiKit.Place(legendText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(1000f, 36f));

            var frame = UiKit.Image("Frame", root, new Color(0.18f, 0.18f, 0.18f, 1f));
            UiKit.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(MapSize + 12f, MapSize + 12f));
            area = UiKit.Place(UiKit.Rect("Area", frame.transform), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MapSize, MapSize));
            terrain = area.gameObject.AddComponent<RawImage>();
            terrain.color = new Color(0.3f, 0.3f, 0.3f, 1f);
            terrain.raycastTarget = false;

            player = UiKit.Image("Player", area, UiKit.TextColor, UiSprites.Arrow).rectTransform;
            player.sizeDelta = new Vector2(40f, 48f);
            player.anchorMin = player.anchorMax = new Vector2(0f, 0f);
            player.pivot = new Vector2(0.5f, 0.5f);

            emptyText = UiKit.Text("Empty", area, "아직 발견한 곳이 없음", 30, TextAnchor.MiddleCenter, UiKit.SubTextColor);
            UiKit.Place(emptyText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(600f, 50f));

            zoneLegendText = UiKit.Outlined(UiKit.Text("ZoneLegend", root, "", 26, TextAnchor.MiddleCenter, UiKit.TextColor));
            zoneLegendText.supportRichText = true;
            UiKit.Place(zoneLegendText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1600f, 36f));

            var hint = UiKit.Text("Hint", root, "Tab / ESC 닫기", 26, TextAnchor.MiddleCenter, UiKit.SubTextColor);
            UiKit.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(600f, 40f));
        }

        public void Open(Rect worldBounds, Texture terrainTexture, IReadOnlyList<MapPoint> mapPoints)
        {
            bounds = worldBounds.width > 0f && worldBounds.height > 0f ? worldBounds : bounds;
            terrain.texture = terrainTexture;
            terrain.color = terrainTexture != null ? Color.white : new Color(0.3f, 0.3f, 0.3f, 1f);
            terrain.uvRect = TextureUv;
            foreach (var p in points) Destroy(p);
            points.Clear();
            PointCount = mapPoints != null ? mapPoints.Count : 0;
            IconPointCount = 0;
            if (mapPoints != null)
            {
                foreach (var point in mapPoints) points.Add(BuildPoint(point));
            }
            emptyText.enabled = terrainTexture == null && PointCount <= 1;
            player.SetAsLastSibling();
            gameObject.SetActive(true);
            OpenedFrame = Time.frameCount;
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        public void SetPlayer(Vector3 position, float yaw)
        {
            player.anchoredPosition = ToMap(position);
            player.localRotation = Quaternion.Euler(0f, 0f, -yaw);
        }

        Vector2 ToMap(Vector3 world)
        {
            var u = Mathf.InverseLerp(bounds.xMin, bounds.xMax, world.x);
            var v = Mathf.InverseLerp(bounds.yMin, bounds.yMax, world.z);
            return new Vector2(u * MapSize, v * MapSize);
        }

        GameObject BuildPoint(MapPoint point)
        {
            var root = UiKit.Rect("Point_" + point.Id, area);
            root.anchorMin = root.anchorMax = Vector2.zero;
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(10f, 10f);
            root.anchoredPosition = ToMap(point.Position);

            var sprite = UiSkin.Icon(point.Icon);
            if (sprite != null)
            {
                IconPointCount++;
                var back = UiKit.Image("Back", root, new Color(0f, 0f, 0f, 0.55f), UiSprites.Dot);
                UiKit.Place(back.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 54f));
                var image = UiKit.Image("Icon", root, Color.white, sprite);
                image.preserveAspect = true;
                UiKit.Place(image.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
            }
            else
            {
                var color = point.Tint.a > 0f ? point.Tint : point.Kind == MarkerKind.Base ? new Color(0.78f, 0.58f, 0.34f) : point.Kind == MarkerKind.Wall ? new Color(0.6f, 0.35f, 0.8f) : new Color(0.85f, 0.85f, 0.85f);
                var diamond = point.Kind == MarkerKind.Region || point.Kind == MarkerKind.Gate;
                var size = point.Kind == MarkerKind.Base ? 24f : diamond ? 22f : 18f;
                var icon = UiKit.Image("Icon", root, color, diamond || point.Kind == MarkerKind.Wall ? null : UiSprites.Dot);
                UiKit.Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
                if (diamond) icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }

            var text = string.IsNullOrEmpty(point.Detail) ? point.Name : $"{point.Name}\n<size=20><color=#BDBDBD>{point.Detail}</color></size>";
            var label = UiKit.Outlined(UiKit.Text("Label", root, text, 24, TextAnchor.UpperCenter, UiKit.TextColor));
            label.supportRichText = true;
            UiKit.Place(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, sprite != null ? -30f : -14f), new Vector2(360f, 80f));
            return root.gameObject;
        }

        public const byte CellRock = 0;
        public const byte CellDug = 1;
        public const byte CellCavern = 2;
        public const byte CellSolid = 3;
        public const byte CellWall = 4;

        static readonly Color32[] CellColors =
        {
            new Color32(0, 0, 0, 0),
            new Color32(170, 170, 170, 255),
            new Color32(120, 140, 165, 255),
            new Color32(0, 0, 0, 0),
            new Color32(120, 60, 160, 255)
        };

        public const float DeepShade = 0.38f;
        public const float ZoneRelativeShade = 0.65f;

        public static Texture2D BuildCellTexture(int width, int height, byte[] cells, Texture2D reuse = null)
        {
            return BuildCellTexture(width, height, cells, null, 0f, 0f, reuse);
        }

        public static float ShadeFor(float depth, float shallow, float deep)
        {
            if (depth <= 0f || deep <= shallow) return 1f;
            return Mathf.Lerp(1f, DeepShade, Mathf.Clamp01((depth - shallow) / (deep - shallow)));
        }

        public const float CavernBrightness = 0.8f;

        public static Texture2D BuildCellTexture(int width, int height, byte[] cells, float[] depths, float shallow, float deep, Texture2D reuse = null)
        {
            return BuildCellTexture(width, height, cells, depths, shallow, deep, null, reuse);
        }

        public static Texture2D BuildCellTexture(int width, int height, byte[] cells, float[] depths, float shallow, float deep, System.Func<float, byte, Color> zoneTint, Texture2D reuse = null)
        {
            var texture = reuse;
            if (texture == null || texture.width != width || texture.height != height)
            {
                if (texture != null) Destroy(texture);
                texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Point;
            }
            var pixels = new Color32[width * height];
            var count = Mathf.Min(pixels.Length, cells != null ? cells.Length : 0);
            for (var i = 0; i < count; i++)
            {
                var c = cells[i];
                var color = c < CellColors.Length ? CellColors[c] : CellColors[CellDug];
                if (zoneTint != null && depths != null && i < depths.Length && (c == CellDug || c == CellCavern))
                {
                    var tint = zoneTint(depths[i], c);
                    var b = c == CellCavern ? CavernBrightness : 1f;
                    color = new Color32((byte)(tint.r * b * 255f), (byte)(tint.g * b * 255f), (byte)(tint.b * b * 255f), 255);
                }
                if (depths != null && i < depths.Length && color.a > 0)
                {
                    var k = ShadeFor(depths[i], shallow, deep);
                    if (zoneTint != null) k = Mathf.Lerp(1f, ZoneRelativeShade, Mathf.InverseLerp(1f, DeepShade, k));
                    color = new Color32((byte)(color.r * k), (byte)(color.g * k), (byte)(color.b * k), color.a);
                }
                pixels[i] = color;
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        public static RectInt OpenExtent(int width, int height, byte[] cells)
        {
            int minX = width, minY = height, maxX = -1, maxY = -1;
            for (var y = 0; y < height; y++)
            {
                var row = y * width;
                for (var x = 0; x < width; x++)
                {
                    var cell = cells[row + x];
                    if (cell == CellRock || cell == CellSolid) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
            return maxX < 0 ? new RectInt(0, 0, width, height) : new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
        }

        public static Rect SquareAround(Rect rect, float margin, float minSize)
        {
            var size = Mathf.Max(minSize, Mathf.Max(rect.width, rect.height) + margin * 2f);
            return new Rect(rect.center.x - size * 0.5f, rect.center.y - size * 0.5f, size, size);
        }

        public static Texture2D BuildTerrainTexture(Rect worldBounds, System.Func<float, float, float> heightAt, float minHeight, float maxHeight, int size = 160)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var wx = Mathf.Lerp(worldBounds.xMin, worldBounds.xMax, (x + 0.5f) / size);
                    var wz = Mathf.Lerp(worldBounds.yMin, worldBounds.yMax, (y + 0.5f) / size);
                    var h = Mathf.InverseLerp(minHeight, maxHeight, heightAt(wx, wz));
                    var band = Mathf.Floor(h * 8f) / 8f;
                    var g = (byte)Mathf.Lerp(45f, 150f, band);
                    pixels[y * size + x] = new Color32(g, g, g, 255);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }
    }
}
