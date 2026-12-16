using Game.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed class FpsView : MonoBehaviour
    {
        Text text;
        int shownFrame = -1;

        public static FpsView Create(Transform canvas)
        {
            var text = UiKit.Text("Fps", canvas, "", 26, TextAnchor.UpperRight, UiKit.TextColor);
            UiKit.Place(text.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-32f, -24f), new Vector2(520f, 80f));
            var view = text.gameObject.AddComponent<FpsView>();
            view.text = text;
            return view;
        }

        void Update()
        {
            text.enabled = GameSettings.ShowFps;
            if (!text.enabled) return;
            if (Time.frameCount - shownFrame < 15) return;
            shownFrame = Time.frameCount;
            text.text = $"{FrameStats.AverageFps:0} FPS  {FrameStats.AverageFrameMs:0.0} ms\n최악 {FrameStats.WorstFrameMs:0.0} ms (0.5초)";
        }
    }
}
