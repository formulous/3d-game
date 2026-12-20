using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public enum ToastKind
    {
        Purchase,
        Record,
        Unlock,
    }

    public sealed class ToastView : MonoBehaviour
    {
        public const float FadeIn = 0.25f;
        public const float Hold = 2.6f;
        public const float FadeOut = 0.6f;
        public const int MaxShown = 2;
        public static readonly Color PurchaseColor = new Color(1f, 0.86f, 0.5f, 1f);
        public static readonly Color RecordColor = new Color(0.62f, 0.86f, 1f, 1f);
        public static readonly Color UnlockColor = new Color(0.72f, 1f, 0.7f, 1f);

        sealed class Item
        {
            public RectTransform root;
            public CanvasGroup group;
            public Text title;
            public Text detail;
            public float born;
        }

        readonly List<Item> items = new List<Item>();
        RectTransform rootRect;

        public int Count { get; private set; }
        public string LastTitle { get; private set; } = "";
        public int Showing => items.Count;

        public static ToastView Create(Transform parent)
        {
            var root = UiKit.Place(UiKit.Rect("Toasts", parent), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1000f, 180f));
            var view = root.gameObject.AddComponent<ToastView>();
            view.rootRect = root;
            return view;
        }

        public string LastIcon { get; private set; } = "";

        public void Show(ToastKind kind, string title, string detail = "", Sprite icon = null)
        {
            LastIcon = icon != null ? icon.name : "";
            Count++;
            LastTitle = title ?? "";
            if (items.Count >= MaxShown) Remove(items[0]);
            var item = new Item();
            item.root = UiKit.Place(UiKit.Rect("Toast", rootRect), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1000f, 92f));
            item.group = item.root.gameObject.AddComponent<CanvasGroup>();
            item.group.alpha = 0f;
            item.group.blocksRaycasts = false;
            var color = kind == ToastKind.Purchase ? PurchaseColor : kind == ToastKind.Record ? RecordColor : UnlockColor;
            item.title = UiKit.Outlined(UiKit.Text("Title", item.root, title ?? "", 40, TextAnchor.UpperCenter, color));
            UiKit.Place(item.title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1000f, 48f));
            item.detail = UiKit.Outlined(UiKit.Text("Detail", item.root, detail ?? "", 26, TextAnchor.UpperCenter, UiKit.TextColor));
            UiKit.Place(item.detail.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(1000f, 32f));
            if (icon != null)
            {
                var image = UiKit.Image("Icon", item.root, Color.white, icon);
                image.preserveAspect = true;
                var width = Mathf.Min(1000f, (title ?? "").Length * 40f);
                UiKit.Place(image.rectTransform, new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(-width * 0.5f - 12f, 6f), new Vector2(64f, 64f));
            }
            item.born = Time.unscaledTime;
            items.Add(item);
            Layout();
        }

        void Remove(Item item)
        {
            items.Remove(item);
            if (item.root != null) Destroy(item.root.gameObject);
        }

        void Layout()
        {
            for (var i = 0; i < items.Count; i++)
            {
                var y = -(items.Count - 1 - i) * 82f;
                items[i].root.anchoredPosition = new Vector2(0f, y);
            }
        }

        void Update()
        {
            var hidden = Game.Systems.UiFocus.IsAnyOpen;
            var removed = false;
            for (var i = items.Count - 1; i >= 0; i--)
            {
                var item = items[i];
                var age = Time.unscaledTime - item.born;
                if (age > FadeIn + Hold + FadeOut)
                {
                    Remove(item);
                    removed = true;
                    continue;
                }
                var a = age < FadeIn ? age / FadeIn : age < FadeIn + Hold ? 1f : 1f - (age - FadeIn - Hold) / FadeOut;
                var pop = age < FadeIn ? 1f + 0.15f * (1f - age / FadeIn) : 1f;
                item.root.localScale = new Vector3(pop, pop, 1f);
                item.group.alpha = hidden ? 0f : Mathf.Clamp01(a);
            }
            if (removed) Layout();
        }
    }
}
