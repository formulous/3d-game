using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Game.Systems
{
    public static class OffscreenCapture
    {
        public static Func<Camera, Camera> CanvasCamera;

        public const string OffscreenArg = "-offscreenCapture";
        public const int DefaultWidth = 1600;
        public const int DefaultHeight = 900;

        public static bool Preferred => Application.isBatchMode || Array.IndexOf(Environment.GetCommandLineArgs(), OffscreenArg) >= 0;
        public static float LastMs { get; private set; }
        public static string LastError { get; private set; } = "";

        struct CanvasState
        {
            public Canvas canvas;
            public RenderMode mode;
            public Camera camera;
            public float plane;
        }

        public static Texture2D Render(int width = DefaultWidth, int height = DefaultHeight)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            LastError = "";
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var camera = PickCamera();
            GameObject temp = null;
            if (camera == null)
            {
                temp = new GameObject("OffscreenCaptureCamera");
                camera = temp.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 0;
            }
            var states = new List<CanvasState>();
            foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || !canvas.isActiveAndEnabled || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                states.Add(new CanvasState { canvas = canvas, mode = canvas.renderMode, camera = canvas.worldCamera, plane = canvas.planeDistance });
            }
            states.Sort((a, b) => a.canvas.sortingOrder.CompareTo(b.canvas.sortingOrder));
            var uiCamera = CanvasCamera != null ? CanvasCamera(camera) ?? camera : camera;
            var near = uiCamera.nearClipPlane;
            for (var i = 0; i < states.Count; i++)
            {
                var canvas = states[i].canvas;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = uiCamera;
                canvas.planeDistance = near + 0.02f + (states.Count - 1 - i) * 0.001f;
            }
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            Texture2D result = null;
            try
            {
                camera.targetTexture = rt;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = rt;
                result = new Texture2D(width, height, TextureFormat.RGB24, false);
                result.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                result.Apply();
            }
            catch (Exception e)
            {
                LastError = e.Message;
                Debug.LogWarning("[OffscreenCapture] " + e);
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                foreach (var state in states)
                {
                    if (state.canvas == null) continue;
                    state.canvas.renderMode = state.mode;
                    state.canvas.worldCamera = state.camera;
                    state.canvas.planeDistance = state.plane;
                }
                Canvas.ForceUpdateCanvases();
                RenderTexture.ReleaseTemporary(rt);
                if (temp != null) UnityEngine.Object.Destroy(temp);
            }
            LastMs = (float)watch.Elapsed.TotalMilliseconds;
            return result;
        }

        public static bool Save(string path, int width = DefaultWidth, int height = DefaultHeight)
        {
            var texture = Render(width, height);
            if (texture == null) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.Destroy(texture);
            return true;
        }

        static Camera PickCamera()
        {
            var main = Camera.main;
            if (main != null && main.isActiveAndEnabled) return main;
            Camera best = null;
            foreach (var camera in Camera.allCameras)
            {
                if (camera.targetTexture != null) continue;
                if (best == null || camera.depth > best.depth) best = camera;
            }
            return best;
        }
    }
}
