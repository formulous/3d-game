using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed class ShopView : MonoBehaviour
    {
        public const string SellAllButton = "Button_SellAll";
        public const string RegenerateButton = "Button_Regenerate";
        public const string CloseButton = "Button_Close";
        public const string BuyButtonPrefix = "Button_Buy_";

        IShopSource source;
        Text moneyText;
        Text bagText;
        Text messageText;
        Button sellButton;
        Button regenButton;
        RectTransform list;
        readonly List<GameObject> rows = new List<GameObject>();

        public bool IsOpen => gameObject.activeSelf;
        public int OpenedFrame { get; private set; } = -1;
        public string LastMessage { get; private set; } = "";
        public IReadOnlyList<ShopEntry> Entries { get; private set; } = new List<ShopEntry>();
        public System.Action CloseRequested;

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

            var panel = UiKit.Image("Panel", root, UiKit.PanelColor);
            panel.raycastTarget = true;
            UiKit.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1360f, 860f));
            UiKit.Vertical(panel.gameObject, 16f, new RectOffset(48, 48, 36, 36));

            var title = UiKit.Text("Title", panel.transform, "판매대", 48, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(title, preferredHeight: 64f);

            moneyText = UiKit.Text("Money", panel.transform, "", 34, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(moneyText, preferredHeight: 44f);
            bagText = UiKit.Text("Bag", panel.transform, "", 30, TextAnchor.MiddleLeft, UiKit.SubTextColor);
            UiKit.Layout(bagText, preferredHeight: 40f);

            var actions = UiKit.Rect("Actions", panel.transform);
            UiKit.Horizontal(actions.gameObject, 16f);
            UiKit.Layout(actions, preferredHeight: 64f);
            sellButton = UiKit.Button(SellAllButton, actions, "전부 팔기", () => Apply(source?.SellAll()));
            UiKit.Layout(sellButton, preferredWidth: 300f);
            regenButton = UiKit.Button(RegenerateButton, actions, "광맥 재생성", () => Apply(source?.Regenerate()));
            UiKit.Layout(regenButton, preferredWidth: 300f);

            var header = UiKit.Text("UpgradesTitle", panel.transform, "업그레이드", 36, TextAnchor.LowerLeft, UiKit.TextColor);
            UiKit.Layout(header, preferredHeight: 60f);

            list = UiKit.Rect("List", panel.transform);
            var listLayout = UiKit.Vertical(list.gameObject, 10f, new RectOffset(0, 0, 0, 0));
            listLayout.childAlignment = TextAnchor.UpperLeft;
            UiKit.Layout(list, preferredHeight: 380f);

            messageText = UiKit.Text("Message", panel.transform, "", 30, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(messageText, preferredHeight: 44f);

            var footer = UiKit.Rect("Footer", panel.transform);
            UiKit.Horizontal(footer.gameObject, 16f).childAlignment = TextAnchor.MiddleRight;
            UiKit.Layout(footer, preferredHeight: 60f);
            var hint = UiKit.Text("Hint", footer, "E / ESC 닫기", 26, TextAnchor.MiddleRight, UiKit.SubTextColor);
            UiKit.Layout(hint, flexibleWidth: 1f);
            var close = UiKit.Button(CloseButton, footer, "닫기", () => CloseRequested?.Invoke());
            UiKit.Layout(close, preferredWidth: 200f);
        }

        public void Open(IShopSource shopSource)
        {
            source = shopSource;
            LastMessage = "";
            messageText.text = "";
            gameObject.SetActive(true);
            OpenedFrame = Time.frameCount;
            Refresh();
        }

        public void Close()
        {
            gameObject.SetActive(false);
            source = null;
        }

        public bool Press(string buttonName)
        {
            return IsOpen && UiKit.Press(transform, buttonName);
        }

        void Apply(ShopResult? result)
        {
            if (result.HasValue)
            {
                LastMessage = result.Value.Message ?? "";
                messageText.text = LastMessage;
            }
            Refresh();
        }

        public void Refresh()
        {
            if (source == null) return;
            moneyText.text = $"돈 {source.Money:N0}";
            var value = source.BagValue;
            var valueText = value >= 0 ? $"  ·  판매가 {value:N0}" : "";
            bagText.text = $"가방 {source.BagWeight:0.#} / {source.BagLimit:0.#} kg{valueText}";
            UiKit.SetInteractable(sellButton, source.BagWeight > 0f);
            regenButton.gameObject.SetActive(source.CanRegenerate);

            foreach (var row in rows)
            {
                row.SetActive(false);
                Destroy(row);
            }
            rows.Clear();
            var entries = source.GetEntries() ?? new List<ShopEntry>();
            Entries = entries;
            foreach (var entry in entries) rows.Add(BuildRow(entry));
        }

        GameObject BuildRow(ShopEntry entry)
        {
            var row = UiKit.Rect("Row_" + entry.Id, list);
            UiKit.Horizontal(row.gameObject, 16f);
            UiKit.Layout(row, preferredHeight: 60f);

            var maxed = entry.State == ShopEntryState.Maxed;
            var title = UiKit.Text("Title", row, entry.Title, 32, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(title, preferredWidth: 300f);
            var detail = UiKit.Text("Detail", row, entry.Detail ?? "", 28, TextAnchor.MiddleLeft, UiKit.SubTextColor);
            UiKit.Layout(detail, preferredWidth: 240f);
            var price = UiKit.Text("Price", row, maxed ? "-" : $"{entry.Price:N0}", 30, TextAnchor.MiddleRight, UiKit.TextColor);
            UiKit.Layout(price, preferredWidth: 140f);
            var reason = UiKit.Text("Reason", row, ReasonText(entry), 28, TextAnchor.MiddleLeft, UiKit.SubTextColor);
            UiKit.Layout(reason, flexibleWidth: 1f);
            var id = entry.Id;
            var buy = UiKit.Button(BuyButtonPrefix + id, row, maxed ? "최대" : "구매", () => Apply(source?.Purchase(id)), 28);
            UiKit.Layout(buy, preferredWidth: 130f);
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
                    return "";
                default:
                    return entry.Reason ?? "";
            }
        }
    }
}
