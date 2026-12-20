using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public enum MarkerKind
    {
        Base,
        Region,
        Wall,
        Ore,
        Gate
    }

    public struct CompassMarker
    {
        public string Label;
        public MarkerKind Kind;
        public Vector3 Position;
        public Color Tint;
    }

    public sealed class CompassView : MonoBehaviour
    {
        const float Width = 900f;
        const float HalfRange = 90f;
        public const float HideWithin = 12f;
        const float LabelSpacing = 200f;
        const float RowHeight = 26f;

        readonly List<Entry> entries = new List<Entry>();
        readonly float[] rowEnds = new float[3];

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
                var root = UiKit.Place(UiKit.Rect("Marker" + markers.Count, strip), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(260f, 120f));
                var diamond = UiKit.Image("Diamond", root, UiKit.TextColor);
                UiKit.Place(diamond.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(14f, 14f));
                diamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var label = UiKit.Outlined(UiKit.Text("Label", root, "", 22, TextAnchor.MiddleCenter, UiKit.TextColor));
                UiKit.Place(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(260f, 28f));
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
            entries.Clear();
            for (var i = 0; i < count; i++)
            {
                var marker = list[i];
                var dx = marker.Position.x - position.x;
                var dz = marker.Position.z - position.z;
                var distance = Mathf.Sqrt(dx * dx + dz * dz);
                if (distance < HideWithin) continue;
                var rel = Mathf.DeltaAngle(yaw, Mathf.Atan2(dx, dz) * Mathf.Rad2Deg);
                var side = Mathf.Abs(rel) <= HalfRange ? 0 : rel < 0f ? -1 : 1;
                entries.Add(new Entry { index = i, rel = rel, side = side, distance = distance });
            }

            for (var side = -1; side <= 1; side += 2)
            {
                var nearest = -1;
                var hidden = 0;
                for (var e = 0; e < entries.Count; e++)
                {
                    if (entries[e].side != side) continue;
                    if (nearest < 0 || entries[e].distance < entries[nearest].distance) nearest = e;
                }
                for (var e = 0; e < entries.Count; e++)
                {
                    if (entries[e].side != side || e == nearest) continue;
                    var entry = entries[e];
                    entry.hide = true;
                    entries[e] = entry;
                    hidden++;
                }
                if (nearest >= 0)
                {
                    var entry = entries[nearest];
                    entry.others = hidden;
                    entries[nearest] = entry;
                }
            }

            entries.Sort((l, r) => l.rel.CompareTo(r.rel));
            for (var r = 0; r < rowEnds.Length; r++) rowEnds[r] = float.MinValue;
            VisibleMarkers = 0;
            var used = 0;
            foreach (var entry in entries)
            {
                if (entry.hide) continue;
                var x = Mathf.Clamp(entry.rel, -HalfRange, HalfRange) / HalfRange * Width * 0.5f;
                var row = -1;
                for (var r = 0; r < rowEnds.Length; r++)
                {
                    if (x - rowEnds[r] >= LabelSpacing)
                    {
                        row = r;
                        break;
                    }
                }
                if (row < 0) continue;
                rowEnds[row] = x;

                var marker = list[entry.index];
                var root = Marker(used++);
                root.gameObject.SetActive(true);
                root.anchoredPosition = new Vector2(x, 0f);
                var label = root.GetComponentInChildren<Text>();
                label.rectTransform.anchoredPosition = new Vector2(0f, -40f - row * RowHeight);
                var more = entry.others > 0 ? $" 외 {entry.others}" : "";
                var text = $"{marker.Label} {entry.distance:0}m{more}";
                label.text = entry.side < 0 ? "◀ " + text : entry.side > 0 ? text + " ▶" : text;
                var alpha = entry.side == 0 ? 1f : 0.6f;
                var color = MarkerColor(marker, alpha);
                label.color = color;
                root.Find("Diamond").GetComponent<Image>().color = color;
                if (entry.side == 0) VisibleMarkers++;
            }
            for (var i = used; i < markers.Count; i++) markers[i].gameObject.SetActive(false);
        }

        static Color MarkerColor(CompassMarker marker, float alpha)
        {
            switch (marker.Kind)
            {
                case MarkerKind.Base: return new Color(1f, 1f, 1f, alpha);
                case MarkerKind.Wall: return new Color(0.6f, 0.6f, 0.6f, alpha);
                case MarkerKind.Gate: return new Color(UiSkin.Highlight.r, UiSkin.Highlight.g, UiSkin.Highlight.b, alpha);
                case MarkerKind.Ore:
                    var tint = marker.Tint.a > 0f ? marker.Tint : UiSkin.Good;
                    return new Color(tint.r, tint.g, tint.b, alpha);
                default: return new Color(0.85f, 0.85f, 0.85f, alpha);
            }
        }

        struct Entry
        {
            public int index;
            public float rel;
            public int side;
            public float distance;
            public bool hide;
            public int others;
        }
    }
}
