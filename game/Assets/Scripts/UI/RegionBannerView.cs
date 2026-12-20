using Game.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed class RegionBannerView : MonoBehaviour
    {
        public const float FadeIn = 1f;
        public const float Hold = 2f;
        public const float FadeOut = 1f;

        Text title;
        Image line;
        CanvasGroup group;
        float shownAt = -100f;

        public string Current { get; private set; } = "";
        public bool Showing => Time.unscaledTime - shownAt < FadeIn + Hold + FadeOut;
        public float Alpha => group.alpha;

        public static RegionBannerView Create(Transform canvas)
        {
            var root = UiKit.Place(UiKit.Rect("RegionBanner", canvas), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(1000f, 110f));
            var view = root.gameObject.AddComponent<RegionBannerView>();
            view.group = root.gameObject.AddComponent<CanvasGroup>();
            view.group.blocksRaycasts = false;
            view.group.interactable = false;
            view.group.alpha = 0f;
            view.title = UiKit.Outlined(UiKit.Text("Title", root, "", 64, TextAnchor.MiddleCenter, UiKit.TextColor));
            UiKit.Place(view.title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1000f, 84f));
            view.line = UiKit.Image("Line", root, new Color(1f, 1f, 1f, 0.6f));
            UiKit.Place(view.line.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(420f, 3f));
            return view;
        }

        public void Show(string regionName)
        {
            Current = regionName ?? "";
            title.text = Current;
            shownAt = Time.unscaledTime;
        }

        void Update()
        {
            var age = Time.unscaledTime - shownAt;
            float alpha;
            if (age < FadeIn) alpha = age / FadeIn;
            else if (age < FadeIn + Hold) alpha = 1f;
            else alpha = Mathf.Clamp01(1f - (age - FadeIn - Hold) / FadeOut);
            if (UiFocus.IsAnyOpen) alpha = 0f;
            if (!Mathf.Approximately(group.alpha, alpha)) group.alpha = alpha;
            var width = Mathf.Lerp(120f, 420f, Mathf.Clamp01(age / FadeIn));
            line.rectTransform.sizeDelta = new Vector2(width, 3f);
        }
    }
}
