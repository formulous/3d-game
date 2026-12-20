using Game.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed class HintView : MonoBehaviour
    {
        public const float FadeIn = 0.3f;
        public const float FadeOut = 0.5f;
        public const float DefaultSeconds = 6f;

        Text text;
        Image back;
        CanvasGroup group;
        float shownAt = -100f;
        float seconds = DefaultSeconds;

        public string Current { get; private set; } = "";
        public int ShownCount { get; private set; }
        public bool Showing => Time.unscaledTime - shownAt < seconds;

        public static HintView Create(Transform canvas)
        {
            var root = UiKit.Place(UiKit.Rect("Hint", canvas), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(1100f, 64f));
            var view = root.gameObject.AddComponent<HintView>();
            view.group = root.gameObject.AddComponent<CanvasGroup>();
            view.group.blocksRaycasts = false;
            view.group.interactable = false;
            view.group.alpha = 0f;
            view.back = UiKit.Image("Back", root, new Color(0f, 0f, 0f, 0.55f));
            view.back.raycastTarget = false;
            UiKit.Stretch(view.back.rectTransform);
            view.text = UiKit.Outlined(UiKit.Text("Text", root, "", 30, TextAnchor.MiddleCenter, UiKit.TextColor));
            view.text.raycastTarget = false;
            UiKit.Stretch(view.text.rectTransform);
            return view;
        }

        public void Show(string message, float duration = DefaultSeconds)
        {
            Current = message ?? "";
            text.text = Current;
            seconds = Mathf.Max(1f, duration);
            shownAt = Time.unscaledTime;
            ShownCount++;
            var width = Mathf.Clamp(text.preferredWidth + 80f, 400f, 1600f);
            ((RectTransform)transform).sizeDelta = new Vector2(width, 64f);
        }

        void Update()
        {
            var age = Time.unscaledTime - shownAt;
            float alpha;
            if (age < FadeIn) alpha = age / FadeIn;
            else if (age < seconds - FadeOut) alpha = 1f;
            else alpha = Mathf.Clamp01((seconds - age) / FadeOut);
            if (UiFocus.IsAnyOpen) alpha = 0f;
            if (!Mathf.Approximately(group.alpha, alpha)) group.alpha = alpha;
        }
    }
}
