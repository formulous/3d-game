using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.App
{
    public class UgRenderBudget : MonoBehaviour
    {
        public const float MaxPixels = 1920f * 1080f;
        public const float MinScale = 0.5f;

        public static float Scale { get; private set; } = 1f;
        public static int Width { get; private set; }
        public static int Height { get; private set; }

        float initialScale = 1f;
        int lastWidth;
        int lastHeight;

        public static float ScaleFor(int width, int height)
        {
            var pixels = Mathf.Max(1f, (float)width * height);
            return Mathf.Clamp(Mathf.Sqrt(MaxPixels / pixels), MinScale, 1f);
        }

        void Awake()
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) initialScale = urp.renderScale;
        }

        void Update()
        {
            if (Screen.width == lastWidth && Screen.height == lastHeight) return;
            lastWidth = Screen.width;
            lastHeight = Screen.height;
            Width = lastWidth;
            Height = lastHeight;
            Scale = Application.isBatchMode ? 1f : ScaleFor(lastWidth, lastHeight);
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) urp.renderScale = Scale;
            Debug.Log($"[RenderBudget] screen {lastWidth}x{lastHeight} renderScale {Scale:0.00}");
        }

        void OnDestroy()
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) urp.renderScale = initialScale;
        }
    }
}
