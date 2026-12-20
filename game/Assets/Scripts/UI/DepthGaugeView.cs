using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public struct DepthZone
    {
        public string Name;
        public float Top;
        public float Limit;
    }

    public sealed class DepthGaugeView : MonoBehaviour
    {
        public const float BarHeight = 480f;
        public const float BarWidth = 10f;
        public static readonly Color BarColor = new Color(0f, 0f, 0f, 0.45f);
        public static readonly Color ZoneColor = new Color(1f, 1f, 1f, 0.18f);
        public static readonly Color CurrentZoneColor = new Color(1f, 1f, 1f, 0.42f);
        public static readonly Color ReachedColor = new Color(0.98f, 0.86f, 0.52f, 0.9f);
        public static readonly Color GoalColor = new Color(1f, 0.55f, 0.3f, 1f);

        RectTransform bar;
        RectTransform zoneRoot;
        Image reached;
        RectTransform marker;
        Text depthText;
        Text goalText;
        readonly List<Image> zoneBands = new List<Image>();
        readonly List<Text> zoneLabels = new List<Text>();
        readonly List<DepthZone> zones = new List<DepthZone>();
        float goal = 300f;
        float shownDepth = -1f;
        float shownMax = -1f;
        int shownZone = -2;

        public float Depth { get; private set; }
        public float MaxDepth { get; private set; }
        public float Goal => goal;
        public string DepthLabel => depthText.text;
        public string GoalLabel => goalText.text;
        public float MarkerY => marker.anchoredPosition.y;
        public int ZoneCount => zones.Count;

        public static DepthGaugeView Create(Transform parent)
        {
            var root = UiKit.Place(UiKit.Rect("DepthGauge", parent), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -120f), new Vector2(260f, BarHeight + 110f));
            var view = root.gameObject.AddComponent<DepthGaugeView>();
            view.Build(root);
            return view;
        }

        void Build(RectTransform root)
        {
            UiKit.Backing("GaugeBacking", root, new Vector2(0.5f, 0.5f), new Vector2(70f, 0f), new Vector2(330f, BarHeight + 170f));
            depthText = UiKit.Outlined(UiKit.Text("Depth", root, "", 34, TextAnchor.UpperRight, UiKit.TextColor));
            UiKit.Place(depthText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(260f, 44f));
            var barImage = UiKit.Image("Bar", root, BarColor);
            bar = UiKit.Place(barImage.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-6f, -56f), new Vector2(BarWidth, BarHeight));
            zoneRoot = UiKit.Place(UiKit.Rect("Zones", bar), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(BarWidth, BarHeight));
            reached = UiKit.Image("Reached", bar, ReachedColor);
            UiKit.Place(reached.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(BarWidth - 4f, 0f));
            var heart = UiSkin.Icon("heartstone");
            var goalMark = UiKit.Image("GoalMark", bar, heart != null ? Color.white : GoalColor, heart != null ? heart : UiSprites.Dot);
            goalMark.preserveAspect = true;
            UiKit.Place(goalMark.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, heart != null ? new Vector2(44f, 44f) : new Vector2(22f, 22f));
            goalText = UiKit.Outlined(UiKit.Text("Goal", root, "", 24, TextAnchor.UpperRight, GoalColor));
            UiKit.Place(goalText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -56f - BarHeight - 26f), new Vector2(260f, 34f));
            var markerImage = UiKit.Image("Marker", bar, UiKit.TextColor, UiSprites.Arrow);
            marker = UiKit.Place(markerImage.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(22f, 22f));
            marker.localRotation = Quaternion.Euler(0f, 0f, -90f);
            SetGoal(goal);
        }

        public void SetGoal(float goalDepth)
        {
            goal = Mathf.Max(1f, goalDepth);
            goalText.text = $"심장석 {goal:0}m";
            shownDepth = -1f;
            Layout();
        }

        public void SetZones(IReadOnlyList<DepthZone> list)
        {
            zones.Clear();
            if (list != null) zones.AddRange(list);
            foreach (var band in zoneBands) Destroy(band.gameObject);
            foreach (var label in zoneLabels) Destroy(label.gameObject);
            zoneBands.Clear();
            zoneLabels.Clear();
            for (var i = 0; i < zones.Count; i++)
            {
                var band = UiKit.Image("Zone" + i, zoneRoot, ZoneColor);
                zoneBands.Add(band);
                var label = UiKit.Outlined(UiKit.Text("ZoneLabel" + i, zoneRoot, zones[i].Name, 20, TextAnchor.MiddleRight, UiKit.SubTextColor));
                zoneLabels.Add(label);
            }
            shownZone = -2;
            Layout();
        }

        public const float PulseSeconds = 1.1f;
        public static readonly Color PulseColor = new Color(1f, 0.84f, 0.35f, 1f);
        float pulseAt = -100f;
        public int PulseCount { get; private set; }
        public bool Pulsing => Time.unscaledTime - pulseAt < PulseSeconds;

        public void Pulse()
        {
            pulseAt = Time.unscaledTime;
            PulseCount++;
        }

        void Update()
        {
            var age = Time.unscaledTime - pulseAt;
            if (age > PulseSeconds + 0.1f)
            {
                if (depthText.rectTransform.localScale.x != 1f)
                {
                    depthText.rectTransform.localScale = Vector3.one;
                    depthText.color = UiKit.TextColor;
                }
                return;
            }
            var t = Mathf.Clamp01(age / PulseSeconds);
            var k = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.5f);
            var scale = 1f + 0.4f * k;
            depthText.rectTransform.localScale = new Vector3(scale, scale, 1f);
            depthText.color = Color.Lerp(UiKit.TextColor, PulseColor, Mathf.Clamp01(k * 1.6f));
        }

        public void SetDepth(float depth, float maxDepth)
        {
            Depth = Mathf.Max(0f, depth);
            MaxDepth = Mathf.Max(Depth, maxDepth);
            var rounded = Mathf.Round(Depth);
            if (!Mathf.Approximately(rounded, shownDepth))
            {
                shownDepth = rounded;
                depthText.text = $"지하 {rounded:0}m";
                marker.anchoredPosition = new Vector2(-4f, -Y(Depth));
            }
            if (!Mathf.Approximately(MaxDepth, shownMax))
            {
                shownMax = MaxDepth;
                reached.rectTransform.sizeDelta = new Vector2(BarWidth - 4f, Y(MaxDepth));
            }
            var zone = ZoneIndex(Depth);
            if (zone != shownZone)
            {
                shownZone = zone;
                for (var i = 0; i < zoneBands.Count; i++)
                {
                    var current = i == zone;
                    zoneBands[i].color = current ? CurrentZoneColor : ZoneColor;
                    zoneLabels[i].color = current ? UiKit.TextColor : UiKit.SubTextColor;
                }
            }
        }

        public int ZoneIndex(float depth)
        {
            for (var i = zones.Count - 1; i >= 0; i--) if (depth >= zones[i].Top) return i;
            return zones.Count > 0 ? 0 : -1;
        }

        float Y(float depth)
        {
            return Mathf.Clamp01(depth / goal) * BarHeight;
        }

        void Layout()
        {
            if (zoneRoot == null) return;
            for (var i = 0; i < zones.Count; i++)
            {
                var top = Y(zones[i].Top);
                var bottom = Y(Mathf.Max(zones[i].Top, zones[i].Limit));
                var height = Mathf.Max(2f, bottom - top - 3f);
                UiKit.Place(zoneBands[i].rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -top), new Vector2(BarWidth, height));
                UiKit.Place(zoneLabels[i].rectTransform, new Vector2(0f, 1f), new Vector2(1f, 0.5f), new Vector2(-30f, -(top + bottom) * 0.5f), new Vector2(220f, 26f));
            }
            shownMax = -1f;
            SetDepth(Depth, MaxDepth);
        }
    }
}
