using System;
using System.Collections;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

namespace Game.Systems
{
    public sealed class ScreenFader : MonoBehaviour
    {
        public const float DefaultFadeSeconds = 0.25f;

        static ScreenFader instance;

        Image overlay;
        object focusOwner = new object();

        public static bool IsTransitioning { get; private set; }
        public static float LastSwapMs { get; private set; }
        public static float LastTotalMs { get; private set; }
        public static event Action<string, float> TransitionFinished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            IsTransitioning = false;
            LastSwapMs = 0f;
            LastTotalMs = 0f;
            TransitionFinished = null;
        }

        static ScreenFader Instance
        {
            get
            {
                if (instance != null) return instance;
                var go = new GameObject("ScreenFader", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                DontDestroyOnLoad(go);
                var canvas = go.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100;
                var imageGo = new GameObject("Overlay", typeof(RectTransform), typeof(Image));
                imageGo.transform.SetParent(go.transform, false);
                var rt = (RectTransform)imageGo.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                instance = go.AddComponent<ScreenFader>();
                instance.overlay = imageGo.GetComponent<Image>();
                instance.overlay.color = new Color(0f, 0f, 0f, 0f);
                instance.overlay.raycastTarget = false;
                return instance;
            }
        }

        public static bool Run(string label, Action swap, float fadeSeconds = DefaultFadeSeconds)
        {
            return Run(label, Wrap(swap), fadeSeconds);
        }

        public static bool Run(string label, Func<IEnumerator> swap, float fadeSeconds = DefaultFadeSeconds)
        {
            if (IsTransitioning) return false;
            var fader = Instance;
            fader.StartCoroutine(fader.Transition(label, swap, fadeSeconds));
            return true;
        }

        static Func<IEnumerator> Wrap(Action swap)
        {
            return () => Once(swap);
        }

        static IEnumerator Once(Action swap)
        {
            swap?.Invoke();
            yield break;
        }

        IEnumerator Transition(string label, Func<IEnumerator> swap, float fadeSeconds)
        {
            IsTransitioning = true;
            var total = Stopwatch.StartNew();
            UiFocus.Open(focusOwner, false);
            yield return Fade(0f, 1f, fadeSeconds);
            var swapWatch = Stopwatch.StartNew();
            var routine = swap != null ? swap() : null;
            while (routine != null)
            {
                bool next;
                try
                {
                    next = routine.MoveNext();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    break;
                }
                if (!next) break;
                yield return routine.Current;
            }
            swapWatch.Stop();
            LastSwapMs = (float)swapWatch.Elapsed.TotalMilliseconds;
            yield return null;
            yield return Fade(1f, 0f, fadeSeconds);
            UiFocus.Close(focusOwner);
            total.Stop();
            LastTotalMs = (float)total.Elapsed.TotalMilliseconds;
            IsTransitioning = false;
            Debug.Log($"[ScreenFader] {label} swap={LastSwapMs:0}ms total={LastTotalMs:0}ms");
            TransitionFinished?.Invoke(label, LastSwapMs);
        }

        IEnumerator Fade(float from, float to, float seconds)
        {
            var t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                SetAlpha(Mathf.Lerp(from, to, Mathf.Clamp01(t / seconds)));
                yield return null;
            }
            SetAlpha(to);
        }

        void SetAlpha(float alpha)
        {
            overlay.color = new Color(0f, 0f, 0f, alpha);
        }
    }
}
