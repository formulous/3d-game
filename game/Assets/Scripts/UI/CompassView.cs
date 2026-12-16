using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public enum MarkerKind
    {
        Town,
        Mine,
        Blocked
    }

    public struct CompassMarker
    {
        public string Label;
        public MarkerKind Kind;
        public Vector3 Position;
    }

    public sealed class CompassView : MonoBehaviour
    {
        const float Width = 900f;
        const float HalfRange = 90f;
        public const float HideWithin = 12f;

        static readonly string[] Cardinals = { "북", "동", "남", "서" };

        readonly List<Text> ticks = new List<Text>();
        readonly List<RectTransform> markers = new List<RectTransform>();
        RectTransform strip;

        public int VisibleMarkers { get; private set; }

        public static CompassView Create(Transform parent)
        {
            var root = UiKit.Place(UiKit.Rect("Compass", parent), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(Width, 92f));
            var view = root.gameObject.AddComponent<CompassView>();
            view.Build(root);
            return view;
        }

        void Build(RectTransform root)
        {
            var bar = UiKit.Image("Bar", root, new Color(0f, 0f, 0f, 0.35f));
            UiKit.Place(bar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(Width, 40f));
            var center = UiKit.Image("Center", root, UiKit.TextColor);
            UiKit.Place(center.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(3f, 40f));
            strip = UiKit.Place(UiKit.Rect("Strip", root), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(Width, 92f));
            for (var i = 0; i < 8; i++)
            {
                var label = i % 2 == 0 ? Cardinals[i / 2] : "·";
                var tick = UiKit.Outlined(UiKit.Text("Tick" + i, strip, label, i % 2 == 0 ? 26 : 26, TextAnchor.MiddleCenter, i % 2 == 0 ? UiKit.TextColor : UiKit.SubTextColor));
                UiKit.Place(tick.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(60f, 40f));
                ticks.Add(tick);
            }
        }

        RectTransform Marker(int index)
        {
            while (markers.Count <= index)
            {
                var root = UiKit.Place(UiKit.Rect("Marker" + markers.Count, strip), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(220f, 92f));
                var diamond = UiKit.Image("Diamond", root, UiKit.TextColor);
                UiKit.Place(diamond.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(14f, 14f));
                diamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var label = UiKit.Outlined(UiKit.Text("Label", root, "", 22, TextAnchor.UpperCenter, UiKit.TextColor));
                UiKit.Place(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(220f, 50f));
                markers.Add(root);
            }
            return markers[index];
        }

        public void SetView(float yaw, Vector3 position, IReadOnlyList<CompassMarker> list)
        {
            for (var i = 0; i < ticks.Count; i++)
            {
                var rel = Mathf.DeltaAngle(yaw, i * 45f);
                var visible = Mathf.Abs(rel) <= HalfRange;
                ticks[i].enabled = visible;
                if (visible) ticks[i].rectTransform.anchoredPosition = new Vector2(rel / HalfRange * Width * 0.5f, 0f);
            }

            var count = list != null ? list.Count : 0;
            VisibleMarkers = 0;
            for (var i = 0; i < count; i++)
            {
                var marker = list[i];
                var root = Marker(i);
                var dx = marker.Position.x - position.x;
                var dz = marker.Position.z - position.z;
                if (dx * dx + dz * dz < HideWithin * HideWithin)
                {
                    root.gameObject.SetActive(false);
                    continue;
                }
                root.gameObject.SetActive(true);
                var bearing = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
                var rel = Mathf.DeltaAngle(yaw, bearing);
                var inside = Mathf.Abs(rel) <= HalfRange;
                var x = Mathf.Clamp(rel, -HalfRange, HalfRange) / HalfRange * Width * 0.5f;
                root.anchoredPosition = new Vector2(x, 0f);
                var distance = Mathf.Sqrt(dx * dx + dz * dz);
                var label = root.GetComponentInChildren<Text>();
                var edge = inside ? "" : rel < 0f ? "◀ " : " ▶";
                label.text = rel < 0f ? $"{edge}{marker.Label}\n{distance:0}m" : $"{marker.Label}{edge}\n{distance:0}m";
                var alpha = inside ? 1f : 0.55f;
                var color = marker.Kind == MarkerKind.Town ? new Color(1f, 1f, 1f, alpha) : marker.Kind == MarkerKind.Blocked ? new Color(0.6f, 0.6f, 0.6f, alpha) : new Color(0.85f, 0.85f, 0.85f, alpha);
                label.color = color;
                root.Find("Diamond").GetComponent<Image>().color = color;
                if (inside) VisibleMarkers++;
            }
            for (var i = count; i < markers.Count; i++) markers[i].gameObject.SetActive(false);
        }
    }
}
