using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public struct ElevatorStop
    {
        public string Id;
        public string Name;
        public float Depth;
        public bool Current;
        public bool Available;
        public string Reason;
    }

    public sealed class ElevatorView : MonoBehaviour
    {
        public const string StopButtonPrefix = "Button_Stop_";
        public const string CloseButton = "Button_ElevatorClose";

        RectTransform list;
        readonly List<GameObject> rows = new List<GameObject>();

        public bool IsOpen => gameObject.activeSelf;
        public int OpenedFrame { get; private set; } = -1;
        public int StopCount => rows.Count;
        public Action<string> TravelRequested;
        public Action CloseRequested;

        public static ElevatorView Create(Transform canvas)
        {
            var root = UiKit.Stretch(UiKit.Rect("Elevator", canvas));
            var view = root.gameObject.AddComponent<ElevatorView>();
            view.Build(root);
            root.gameObject.SetActive(false);
            return view;
        }

        void Build(RectTransform root)
        {
            var dim = UiKit.Image("Dim", root, UiKit.DimColor);
            dim.raycastTarget = true;
            UiKit.Stretch(dim.rectTransform);
            var panel = UiKit.Panel("Panel", root);
            panel.raycastTarget = true;
            UiKit.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 760f));
            UiKit.Vertical(panel.gameObject, 14f, new RectOffset(48, 48, 32, 32));
            var title = UiKit.Text("Title", panel.transform, "승강기", 48, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(title, preferredHeight: 60f);
            var hint = UiKit.Text("Hint", panel.transform, "가 본 거점 사이를 오르내림", 28, TextAnchor.MiddleLeft, UiKit.SubTextColor);
            UiKit.Layout(hint, preferredHeight: 40f);
            list = UiKit.Rect("List", panel.transform);
            UiKit.Vertical(list.gameObject, 10f, new RectOffset(0, 0, 8, 0)).childAlignment = TextAnchor.UpperLeft;
            UiKit.Layout(list, preferredHeight: 480f);
            var close = UiKit.Button(CloseButton, panel.transform, "닫기", () => CloseRequested?.Invoke());
            UiKit.Layout(close, preferredHeight: 64f);
        }

        public void Open(IReadOnlyList<ElevatorStop> stops)
        {
            foreach (var row in rows) Destroy(row);
            rows.Clear();
            if (stops != null)
            {
                foreach (var stop in stops) rows.Add(BuildRow(stop));
            }
            OpenedFrame = Time.frameCount;
            gameObject.SetActive(true);
        }

        GameObject BuildRow(ElevatorStop stop)
        {
            var row = UiKit.Image("Row_" + stop.Id, list, new Color(1f, 1f, 1f, 0.04f));
            UiKit.Horizontal(row.gameObject, 20f).padding = new RectOffset(16, 16, 6, 6);
            UiKit.Layout(row, preferredHeight: 72f);
            var name = UiKit.Text("Name", row.transform, stop.Name, 32, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(name, flexibleWidth: 1f);
            var depth = UiKit.Text("Depth", row.transform, $"지하 {stop.Depth:0}m", 28, TextAnchor.MiddleRight, UiKit.SubTextColor);
            UiKit.Layout(depth, preferredWidth: 160f);
            var id = stop.Id;
            var label = stop.Current ? "지금 여기" : stop.Available ? "이동" : string.IsNullOrEmpty(stop.Reason) ? "못 감" : stop.Reason;
            var button = UiKit.Button(StopButtonPrefix + id, row.transform, label, () => TravelRequested?.Invoke(id), 26);
            UiKit.Layout(button, preferredWidth: 220f);
            UiKit.SetInteractable(button, stop.Available && !stop.Current);
            return row.gameObject;
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        public bool Press(string buttonName)
        {
            return IsOpen && UiKit.Press(transform, buttonName);
        }
    }
}
