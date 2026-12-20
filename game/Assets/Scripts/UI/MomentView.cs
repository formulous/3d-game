using Game.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed class MomentView : MonoBehaviour
    {
        public const float FlashSeconds = 0.9f;
        public const float FlashPeak = 0.55f;
        public const float BarSeconds = 4f;
        public const float BarSlide = 0.5f;
        public const float BarHeight = 96f;

        Text combo;
        float comboAt = -100f;
        public const float ComboSeconds = 2.2f;
        public int ComboShown { get; private set; }
        public string ComboText => combo != null ? combo.text : "";

        public void Combo(int chain, int total)
        {
            combo.text = $"연쇄 ×{chain}\n<size=34>{total}덩어리</size>";
            comboAt = Time.unscaledTime;
            ComboShown++;
        }

        Image flash;
        Image glow;
        RectTransform top;
        RectTransform bottom;
        float flashAt = -100f;
        float barsAt = -100f;
        Color flashColor = Color.white;

        public int FlashCount { get; private set; }
        public int BarsCount { get; private set; }
        public bool Flashing => Time.unscaledTime - flashAt < FlashSeconds;
        public bool BarsShowing => Time.unscaledTime - barsAt < BarSeconds;
        public float BarsAmount { get; private set; }

        public static MomentView Create(Transform canvas)
        {
            var root = UiKit.Stretch(UiKit.Rect("Moment", canvas));
            var view = root.gameObject.AddComponent<MomentView>();
            view.glow = UiKit.Image("Glow", root, new Color(1f, 1f, 1f, 0f));
            view.glow.sprite = UiSprites.Halo;
            UiKit.Place(view.glow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500f, 1500f));
            view.flash = UiKit.Image("Flash", root, new Color(1f, 1f, 1f, 0f));
            view.flash.sprite = UiSprites.Vignette;
            UiKit.Stretch(view.flash.rectTransform);
            view.top = UiKit.Image("BarTop", root, Color.black).rectTransform;
            UiKit.Place(view.top, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, BarHeight));
            view.top.pivot = new Vector2(0.5f, 0f);
            view.bottom = UiKit.Image("BarBottom", root, Color.black).rectTransform;
            UiKit.Place(view.bottom, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, BarHeight));
            view.bottom.pivot = new Vector2(0.5f, 1f);
            view.combo = UiKit.Outlined(UiKit.Text("Combo", root, "", 64, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.45f)));
            view.combo.supportRichText = true;
            view.combo.raycastTarget = false;
            UiKit.Place(view.combo.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(420f, 140f), new Vector2(520f, 160f));
            foreach (var image in root.GetComponentsInChildren<Image>()) image.raycastTarget = false;
            view.Apply(0f, 0f);
            return view;
        }

        public void Flash(Color color)
        {
            flashColor = color;
            flashAt = Time.unscaledTime;
            FlashCount++;
        }

        public void Bars()
        {
            barsAt = Time.unscaledTime;
            BarsCount++;
        }

        void Update()
        {
            var flashAge = Time.unscaledTime - flashAt;
            var f = flashAge < FlashSeconds ? Mathf.Sin(Mathf.Clamp01(flashAge / FlashSeconds) * Mathf.PI) * Mathf.Exp(-flashAge * 2f) : 0f;
            var barAge = Time.unscaledTime - barsAt;
            var b = 0f;
            if (barAge < BarSeconds)
            {
                b = barAge < BarSlide ? barAge / BarSlide : barAge > BarSeconds - BarSlide ? (BarSeconds - barAge) / BarSlide : 1f;
                b = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(b));
            }
            if (UiFocus.IsAnyOpen)
            {
                f = 0f;
                b = 0f;
            }
            Apply(f, b);
            var comboAge = Time.unscaledTime - comboAt;
            var ca = comboAge < ComboSeconds ? Mathf.Clamp01((ComboSeconds - comboAge) / 0.5f) : 0f;
            if (UiFocus.IsAnyOpen) ca = 0f;
            var punch = 1f + 0.25f * Mathf.Exp(-comboAge * 10f);
            combo.color = new Color(combo.color.r, combo.color.g, combo.color.b, ca);
            combo.rectTransform.localScale = new Vector3(punch, punch, 1f);
            combo.enabled = ca > 0.001f;
        }

        void Apply(float f, float b)
        {
            var c = flashColor;
            flash.color = new Color(c.r, c.g, c.b, f * FlashPeak);
            glow.color = new Color(c.r, c.g, c.b, f * FlashPeak * 0.5f);
            var scale = 0.6f + (1f - f) * 0.6f;
            glow.rectTransform.localScale = new Vector3(scale, scale, 1f);
            flash.enabled = f > 0.001f;
            glow.enabled = f > 0.001f;
            BarsAmount = b;
            top.anchoredPosition = new Vector2(0f, -BarHeight * b);
            bottom.anchoredPosition = new Vector2(0f, BarHeight * b);
            top.gameObject.SetActive(b > 0.001f);
            bottom.gameObject.SetActive(b > 0.001f);
        }
    }
}
