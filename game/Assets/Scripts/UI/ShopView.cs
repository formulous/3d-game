using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed class ShopView : MonoBehaviour
    {
        public const string SellAllButton = "Button_SellAll";
        public const string CloseButton = "Button_Close";
        public const string BuyButtonPrefix = "Button_Buy_";
        public const string TabButtonPrefix = "Button_Tab_";

        IShopSource source;
        Text titleText;
        Text moneyText;
        Text bagText;
        Text messageText;
        Button sellButton;
        RectTransform list;
        RectTransform tabs;
        readonly List<Button> tabButtons = new List<Button>();
        readonly List<string> sections = new List<string>();
        string sectionKey = "";

        public string SelectedSection { get; private set; } = "";
        public IReadOnlyList<string> Sections => sections;
        readonly List<GameObject> rows = new List<GameObject>();

        public bool IsOpen => gameObject.activeSelf;
        public int OpenedFrame { get; private set; } = -1;
        public string LastMessage { get; private set; } = "";
        public IReadOnlyList<ShopEntry> Entries { get; private set; } = new List<ShopEntry>();
        public System.Action CloseRequested;
        public System.Action ElevatorRequested;
        public const string ElevatorButton = "Button_ShopElevator";
        Button elevatorButton;
        public bool ElevatorShown => elevatorButton != null && elevatorButton.gameObject.activeSelf;

        public static ShopView Create(Transform canvas)
        {
            var root = UiKit.Stretch(UiKit.Rect("Shop", canvas));
            var view = root.gameObject.AddComponent<ShopView>();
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
            UiKit.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500f, 960f));
            UiKit.Vertical(panel.gameObject, 12f, new RectOffset(48, 48, 32, 32));

            titleText = UiKit.Text("Title", panel.transform, "상점", 48, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(titleText, preferredHeight: 60f);

            var status = UiKit.Rect("Status", panel.transform);
            UiKit.Horizontal(status.gameObject, 24f);
            UiKit.Layout(status, preferredHeight: 64f);
            moneyText = UiKit.Text("Money", status, "", 34, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(moneyText, preferredWidth: 300f);
            bagText = UiKit.Text("Bag", status, "", 30, TextAnchor.MiddleLeft, UiKit.SubTextColor);
            UiKit.Layout(bagText, flexibleWidth: 1f);
            sellButton = UiKit.Button(SellAllButton, status, "전부 팔기", () => Apply(Timed(() => source?.SellAll())));
            UiKit.Layout(sellButton, preferredWidth: 260f);

            tabs = UiKit.Rect("Tabs", panel.transform);
            UiKit.Horizontal(tabs.gameObject, 12f).childAlignment = TextAnchor.MiddleLeft;
            UiKit.Layout(tabs, preferredHeight: 56f);
            tabs.gameObject.SetActive(false);

            list = UiKit.Rect("List", panel.transform);
            var listLayout = UiKit.Vertical(list.gameObject, 8f, new RectOffset(0, 0, 8, 0));
            listLayout.childAlignment = TextAnchor.UpperLeft;
            UiKit.Layout(list, preferredHeight: 640f);

            messageText = UiKit.Text("Message", panel.transform, "", 30, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(messageText, preferredHeight: 44f);

            var footer = UiKit.Rect("Footer", panel.transform);
            UiKit.Horizontal(footer.gameObject, 16f).childAlignment = TextAnchor.MiddleRight;
            UiKit.Layout(footer, preferredHeight: 56f);
            var hint = UiKit.Text("Hint", footer, "E / ESC 닫기", 26, TextAnchor.MiddleRight, UiKit.SubTextColor);
            UiKit.Layout(hint, flexibleWidth: 1f);
            elevatorButton = UiKit.Button(ElevatorButton, footer, "승강기", () => ElevatorRequested?.Invoke());
            UiKit.Layout(elevatorButton, preferredWidth: 220f);
            elevatorButton.gameObject.SetActive(false);
            var close = UiKit.Button(CloseButton, footer, "닫기", () => CloseRequested?.Invoke());
            UiKit.Layout(close, preferredWidth: 200f);
        }

        public bool SellOnly { get; private set; }

        public void SetElevator(bool shown)
        {
            if (elevatorButton != null) elevatorButton.gameObject.SetActive(shown);
        }

        public void Open(IShopSource shopSource, bool sellOnly = false)
        {
            SellOnly = sellOnly;
            source = shopSource;
            LastMessage = "";
            messageText.text = "";
            gameObject.SetActive(true);
            OpenedFrame = Time.frameCount;
            Refresh();
        }

        public float Prewarm(IShopSource shopSource)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var wasActive = gameObject.activeSelf;
            source = shopSource;
            gameObject.SetActive(true);
            Refresh();
            Canvas.ForceUpdateCanvases();
            if (!wasActive)
            {
                gameObject.SetActive(false);
                source = null;
            }
            return (float)watch.Elapsed.TotalMilliseconds;
        }

        public void Close()
        {
            gameObject.SetActive(false);
            source = null;
        }

        public bool Press(string buttonName)
        {
            if (!IsOpen) return false;
            if (sections.Count > 1 && buttonName != null && buttonName.StartsWith(BuyButtonPrefix))
            {
                var id = buttonName.Substring(BuyButtonPrefix.Length);
                foreach (var entry in Entries)
                {
                    if (entry.Id == id && (entry.Section ?? "") != SelectedSection) SelectSection(entry.Section);
                }
            }
            return UiKit.Press(transform, buttonName);
        }

        public string BagText => bagText.text;

        public float LastActionMs { get; private set; }
        public float LastRefreshMs { get; private set; }

        void Apply(ShopResult? result)
        {
            if (result.HasValue)
            {
                LastMessage = result.Value.Message ?? "";
                messageText.text = LastMessage;
            }
            Refresh();
        }

        ShopResult? Timed(System.Func<ShopResult?> action)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var result = action();
            LastActionMs = (float)watch.Elapsed.TotalMilliseconds;
            return result;
        }

        public void Refresh()
        {
            if (source == null) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            RefreshCore();
            LastRefreshMs = (float)watch.Elapsed.TotalMilliseconds;
        }

        void RefreshCore()
        {
            titleText.text = string.IsNullOrEmpty(source.Title) ? "상점" : source.Title;
            moneyText.text = $"돈 {source.Money:N0}";
            var value = source.BagValue;
            var valueText = value >= 0 ? $"  ·  판매가 {value:N0}" : "";
            bagText.text = "가방 " + UiFormat.Weight(source.BagWeight, source.BagLimit) + valueText;
            UiKit.SetInteractable(sellButton, source.BagWeight > 0f);

            foreach (var row in rows)
            {
                row.SetActive(false);
                Destroy(row);
            }
            rows.Clear();
            var entries = SellOnly ? new List<ShopEntry>() : source.GetEntries() ?? new List<ShopEntry>();
            if (SellOnly) titleText.text = "휴대 판매대  ·  판매만 됨";
            Entries = entries;
            RefreshTabs(entries);
            string section = null;
            foreach (var entry in entries)
            {
                if (sections.Count > 1 && (entry.Section ?? "") != SelectedSection) continue;
                if (sections.Count > 1)
                {
                    rows.Add(BuildRow(entry));
                    continue;
                }
                if (!string.IsNullOrEmpty(entry.Section) && entry.Section != section)
                {
                    section = entry.Section;
                    var header = UiKit.Text("Section_" + section, list, section, 30, TextAnchor.LowerLeft, UiKit.SubTextColor);
                    UiKit.Layout(header, preferredHeight: 40f);
                    rows.Add(header.gameObject);
                }
                rows.Add(BuildRow(entry));
            }
        }

        public void SelectSection(string name)
        {
            if (!sections.Contains(name ?? "")) return;
            SelectedSection = name ?? "";
            Refresh();
        }

        void RefreshTabs(IReadOnlyList<ShopEntry> entries)
        {
            sections.Clear();
            foreach (var entry in entries)
            {
                var name = entry.Section ?? "";
                if (!sections.Contains(name)) sections.Add(name);
            }
            var key = string.Join("|", sections);
            var multi = sections.Count > 1;
            if (tabs.gameObject.activeSelf != multi) tabs.gameObject.SetActive(multi);
            if (!multi)
            {
                SelectedSection = sections.Count == 1 ? sections[0] : "";
                return;
            }
            if (!sections.Contains(SelectedSection)) SelectedSection = sections[0];
            if (key != sectionKey)
            {
                sectionKey = key;
                foreach (var button in tabButtons) Destroy(button.gameObject);
                tabButtons.Clear();
                foreach (var name in sections)
                {
                    var captured = name;
                    var button = UiKit.Button(TabButtonPrefix + name, tabs, name, () => SelectSection(captured), 28);
                    UiKit.Layout(button, preferredWidth: 220f, preferredHeight: 52f);
                    tabButtons.Add(button);
                }
            }
            for (var i = 0; i < sections.Count; i++)
            {
                var ready = false;
                foreach (var entry in entries)
                {
                    if ((entry.Section ?? "") == sections[i] && entry.State == ShopEntryState.Available) ready = true;
                }
                var selected = sections[i] == SelectedSection;
                UiKit.SetLabel(tabButtons[i], ready ? sections[i] + " •" : sections[i]);
                var image = tabButtons[i].GetComponent<Image>();
                if (image != null) image.color = UiSkin.Enabled ? (selected ? new Color(1f, 0.9f, 0.7f, 1f) : new Color(0.62f, 0.62f, 0.62f, 1f)) : (selected ? new Color(0.45f, 0.45f, 0.45f, 1f) : UiKit.ButtonColor);
            }
        }

        GameObject BuildRow(ShopEntry entry)
        {
            var maxed = entry.State == ShopEntryState.Maxed;
            var row = UiKit.Image("Row_" + entry.Id, list, new Color(1f, 1f, 1f, 0.04f));
            var layout = UiKit.Horizontal(row.gameObject, 20f);
            layout.padding = new RectOffset(20, 16, 10, 10);
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.MiddleLeft;

            var iconSprite = UiSkin.Icon(entry.Icon);
            if (iconSprite != null)
            {
                var icon = UiKit.Image("Icon", row.transform, maxed ? new Color(1f, 1f, 1f, 0.55f) : Color.white, iconSprite);
                icon.preserveAspect = true;
                UiKit.Layout(icon, preferredWidth: 76f, preferredHeight: 76f);
            }

            var info = UiKit.Rect("Info", row.transform);
            UiKit.Vertical(info.gameObject, 2f, new RectOffset(0, 0, 0, 0)).childAlignment = TextAnchor.UpperLeft;
            UiKit.Layout(info, flexibleWidth: 1f);

            var titleLine = string.IsNullOrEmpty(entry.Current) ? entry.Title : $"{entry.Title}   <size=26><color=#9E9E9E>{entry.Current}</color></size>";
            var title = UiKit.Text("Title", info, titleLine, 32, TextAnchor.MiddleLeft, UiKit.TextColor);
            title.supportRichText = true;
            UiKit.Layout(title, preferredHeight: 42f);
            if (entry.Changes != null && entry.Changes.Length > 0 && !maxed)
            {
                var changes = UiKit.Text("Changes", info, string.Join("     ", entry.Changes), 27, TextAnchor.MiddleLeft, UiKit.TextColor);
                changes.horizontalOverflow = HorizontalWrapMode.Overflow;
                UiKit.Layout(changes, preferredHeight: 36f);
            }
            if (!string.IsNullOrEmpty(entry.Unlocks) && !maxed)
            {
                var unlocks = UiKit.Text("Unlocks", info, entry.Unlocks, 26, TextAnchor.MiddleLeft, UiKit.SubTextColor);
                unlocks.horizontalOverflow = HorizontalWrapMode.Overflow;
                UiKit.Layout(unlocks, preferredHeight: 34f);
            }

            var price = UiKit.Text("Price", row.transform, maxed ? "" : $"{entry.Price:N0}", 32, TextAnchor.MiddleRight, UiKit.TextColor);
            UiKit.Layout(price, preferredWidth: 150f, preferredHeight: 50f);
            var reason = UiKit.Text("Reason", row.transform, ReasonText(entry), 26, TextAnchor.MiddleLeft, UiKit.SubTextColor);
            UiKit.Layout(reason, preferredWidth: 240f, preferredHeight: 50f);
            var id = entry.Id;
            var buy = UiKit.Button(BuyButtonPrefix + id, row.transform, maxed ? "최대" : "구매", () => Apply(Timed(() => source?.Purchase(id))), 28);
            UiKit.Layout(buy, preferredWidth: 140f, preferredHeight: 64f);
            UiKit.SetInteractable(buy, entry.State == ShopEntryState.Available);
            return row.gameObject;
        }

        static string ReasonText(ShopEntry entry)
        {
            switch (entry.State)
            {
                case ShopEntryState.NotEnoughMoney:
                    return string.IsNullOrEmpty(entry.Reason) ? "돈 부족" : entry.Reason;
                case ShopEntryState.Locked:
                    return string.IsNullOrEmpty(entry.Reason) ? "해금 조건 미달" : entry.Reason;
                case ShopEntryState.Maxed:
                    return "최대 단계";
                default:
                    return entry.Reason ?? "";
            }
        }
    }
}
