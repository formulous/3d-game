using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed class GlareView : MonoBehaviour
    {
        public const float Duration = 0.8f;
        public const float Rise = 0.08f;
        public const float Peak = 0.6f;

        Image image;
        float startedAt = -100f;

        public bool Active => Time.unscaledTime - startedAt < Duration;
        public float Alpha => image.color.a;
        public int Count { get; private set; }

        public static GlareView Create(Transform canvas)
        {
            var image = UiKit.Image("Glare", canvas, new Color(1f, 0.98f, 0.92f, 0f));
            UiKit.Stretch(image.rectTransform);
            image.raycastTarget = false;
            image.transform.SetAsFirstSibling();
            var view = image.gameObject.AddComponent<GlareView>();
            view.image = image;
            image.enabled = false;
            return view;
        }

        public void Flash()
        {
            startedAt = Time.unscaledTime;
            Count++;
        }

        public static float AlphaAt(float age)
        {
            if (age < 0f || age >= Duration) return 0f;
            if (age < Rise) return Peak * age / Rise;
            var t = (age - Rise) / (Duration - Rise);
            return Peak * (1f - t) * (1f - t);
        }

        void Update()
        {
            var alpha = AlphaAt(Time.unscaledTime - startedAt);
            var on = alpha > 0.001f;
            if (image.enabled != on) image.enabled = on;
            if (on) image.color = new Color(1f, 0.98f, 0.92f, alpha);
        }
    }
}
