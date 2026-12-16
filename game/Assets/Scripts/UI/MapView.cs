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
    }

    public sealed class MapView : MonoBehaviour
    {
        const float MapSize = 820f;

        RectTransform area;
        RawImage terrain;
        RectTransform player;
        Text titleText;
        Text emptyText;
        Rect bounds = new Rect(-100f, -100f, 200f, 200f);
        readonly List<GameObject> points = new List<GameObject>();

        public bool IsOpen => gameObject.activeSelf;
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

            var frame = UiKit.Image("Frame", root, new Color(0.18f, 0.18f, 0.18f, 1f));
            UiKit.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(MapSize + 12f, MapSize + 12f));
            area = UiKit.Place(UiKit.Rect("Area", frame.transform), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MapSize, MapSize));
            terrain = area.gameObject.AddComponent<RawImage>();
            terrain.color = new Color(0.3f, 0.3f, 0.3f, 1f);
            terrain.raycastTarget = false;

            player = UiKit.Image("Player", area, UiKit.TextColor, UiSprites.Arrow).rectTransform;
            player.sizeDelta = new Vector2(30f, 36f);
            player.anchorMin = player.anchorMax = new Vector2(0f, 0f);
            player.pivot = new Vector2(0.5f, 0.5f);

            emptyText = UiKit.Text("Empty", area, "아직 발견한 곳이 없음", 30, TextAnchor.MiddleCenter, UiKit.SubTextColor);
            UiKit.Place(emptyText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(600f, 50f));

            var hint = UiKit.Text("Hint", root, "Tab / ESC 닫기", 26, TextAnchor.MiddleCenter, UiKit.SubTextColor);
            UiKit.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(600f, 40f));
        }

        public void Open(Rect worldBounds, Texture terrainTexture, IReadOnlyList<MapPoint> mapPoints)
        {
            bounds = worldBounds.width > 0f && worldBounds.height > 0f ? worldBounds : bounds;
            terrain.texture = terrainTexture;
            terrain.color = terrainTexture != null ? Color.white : new Color(0.3f, 0.3f, 0.3f, 1f);
            foreach (var p in points) Destroy(p);
            points.Clear();
            PointCount = mapPoints != null ? mapPoints.Count : 0;
            if (mapPoints != null)
            {
                foreach (var point in mapPoints) points.Add(BuildPoint(point));
            }
            emptyText.enabled = PointCount <= 1;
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

            var color = point.Kind == MarkerKind.Town ? Color.white : point.Kind == MarkerKind.Blocked ? new Color(0.55f, 0.55f, 0.55f) : new Color(0.85f, 0.85f, 0.85f);
            var size = point.Kind == MarkerKind.Town ? 24f : 18f;
            var icon = UiKit.Image("Icon", root, color, point.Kind == MarkerKind.Blocked ? null : UiSprites.Dot);
            UiKit.Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            if (point.Kind == MarkerKind.Mine) icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            if (point.Kind == MarkerKind.Mine) icon.sprite = null;

            var text = string.IsNullOrEmpty(point.Detail) ? point.Name : $"{point.Name}\n<size=20><color=#BDBDBD>{point.Detail}</color></size>";
            var label = UiKit.Outlined(UiKit.Text("Label", root, text, 24, TextAnchor.UpperCenter, UiKit.TextColor));
            label.supportRichText = true;
            UiKit.Place(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(360f, 80f));
            return root.gameObject;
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
