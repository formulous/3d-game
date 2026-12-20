using System;
using System.Collections.Generic;
using Game.Systems;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.App
{
    [Serializable]
    public sealed class LookPost
    {
        public string tonemapping = "Neutral";
        public float exposure;
        public float contrast = 12f;
        public float saturation = 22f;
        public float hueShift;
        public float[] colorFilter = { 1f, 1f, 1f };
        public float temperature;
        public float tint;
        public float[] shadows = { 0.5f, 0.5f, 0.5f };
        public float[] highlights = { 0.5f, 0.5f, 0.5f };
        public float splitBalance;
        public float bloomIntensity = 0.45f;
        public float bloomThreshold = 0.95f;
        public float bloomScatter = 0.65f;
        public float[] bloomTint = { 1f, 1f, 1f };
        public float vignette = 0.22f;
        public float vignetteSmoothness = 0.45f;
        public float[] vignetteColor = { 0f, 0f, 0f };
    }

    [Serializable]
    public sealed class LookZone
    {
        public string id;
        public LookPost post = new LookPost();
    }

    [Serializable]
    public sealed class LookFile
    {
        public float blendSeconds = 1.5f;
        public LookZone[] zones = new LookZone[0];
    }

    public sealed class ZoneLook : MonoBehaviour
    {
        public const string Resource = "Look/zones";
        public const string FallbackZone = "default";

        LookFile file;
        Volume volume;
        VolumeProfile profile;
        Tonemapping tonemapping;
        ColorAdjustments color;
        WhiteBalance white;
        SplitToning split;
        Bloom bloom;
        Vignette vignette;
        LookPost from;
        LookPost to;
        float blendStart;
        Camera boundCamera;

        public string CurrentZone { get; private set; } = "";
        public bool FromFile { get; private set; }
        public float Blend { get; private set; } = 1f;
        public static ZoneLook Instance { get; private set; }

        public static ZoneLook Create(Transform parent)
        {
            var go = new GameObject("ZoneLook");
            go.transform.SetParent(parent, false);
            return go.AddComponent<ZoneLook>();
        }

        void Awake()
        {
            Instance = this;
            Load();
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            tonemapping = profile.Add<Tonemapping>(true);
            color = profile.Add<ColorAdjustments>(true);
            white = profile.Add<WhiteBalance>(true);
            split = profile.Add<SplitToning>(true);
            bloom = profile.Add<Bloom>(true);
            vignette = profile.Add<Vignette>(true);
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
            var start = Find(FallbackZone) ?? new LookPost();
            from = start;
            to = start;
            Apply(start, start, 1f);
        }

        void OnDestroy()
        {
            if (profile != null) Destroy(profile);
            if (Instance == this) Instance = null;
        }

        public void Load()
        {
            file = null;
            FromFile = false;
            var asset = Resources.Load<TextAsset>(Resource);
            if (asset != null)
            {
                try
                {
                    file = JsonUtility.FromJson<LookFile>(asset.text);
                    FromFile = file != null;
                }
                catch (ArgumentException e)
                {
                    Debug.LogWarning("[ZoneLook] bad look file: " + e.Message);
                }
            }
            if (file == null) file = Defaults();
            Debug.Log($"[ZoneLook] {(FromFile ? "file" : "defaults")} zones={file.zones.Length}");
        }

        LookPost Find(string id)
        {
            if (file?.zones == null) return null;
            foreach (var zone in file.zones)
            {
                if (zone != null && zone.id == id) return zone.post ?? new LookPost();
            }
            return null;
        }

        public void SetZone(string id, bool instant = false)
        {
            id = id ?? "";
            if (id == CurrentZone && !instant) return;
            var target = Find(id) ?? Find(FallbackZone) ?? new LookPost();
            from = instant ? target : Snapshot();
            to = target;
            CurrentZone = id;
            blendStart = Time.unscaledTime;
            Blend = instant ? 1f : 0f;
            if (instant) Apply(target, target, 1f);
        }

        LookPost current;

        LookPost Snapshot()
        {
            return current ?? to ?? new LookPost();
        }

        public const float PulseTint = 0.3f;
        float pulseAt = -100f;
        float pulseSeconds;
        float pulseExposure;
        Color pulseColor = Color.white;
        bool pulsing;
        public int PulseCount { get; private set; }
        public float PulseAmount { get; private set; }

        public void Pulse(float exposure, float seconds, Color tint)
        {
            pulseAt = Time.unscaledTime;
            pulseSeconds = Mathf.Max(0.05f, seconds);
            pulseExposure = exposure;
            pulseColor = tint;
            PulseCount++;
        }

        void OnEnable()
        {
            FxSignals.ScreenPulse += Pulse;
        }

        void OnDisable()
        {
            FxSignals.ScreenPulse -= Pulse;
        }

        void Update()
        {
            BindCamera();
            var blending = Blend < 1f;
            if (blending)
            {
                var seconds = Mathf.Max(0.01f, file != null ? file.blendSeconds : 1.5f);
                Blend = Mathf.Clamp01((Time.unscaledTime - blendStart) / seconds);
                Apply(from, to, Mathf.SmoothStep(0f, 1f, Blend));
            }
            var age = Time.unscaledTime - pulseAt;
            var k = age < pulseSeconds ? 1f - Mathf.SmoothStep(0f, 1f, age / pulseSeconds) : 0f;
            PulseAmount = k;
            if (k <= 0f && !pulsing) return;
            pulsing = k > 0f;
            var p = Snapshot();
            if (color == null) return;
            color.postExposure.Override(p.exposure + pulseExposure * k);
            color.colorFilter.Override(Color.Lerp(ToColor(p.colorFilter, Color.white), pulseColor, PulseTint * k));
        }

        void BindCamera()
        {
            var camera = Camera.main;
            if (camera == null || camera == boundCamera) return;
            boundCamera = camera;
            var data = camera.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }
            camera.allowHDR = true;
        }

        public bool PostEnabled
        {
            get
            {
                var camera = Camera.main;
                var data = camera != null ? camera.GetUniversalAdditionalCameraData() : null;
                return data != null && data.renderPostProcessing;
            }
        }

        void Apply(LookPost a, LookPost b, float t)
        {
            current = Lerp(a, b, t);
            var p = current;
            tonemapping.mode.Override(ParseTonemap(t < 0.5f ? a.tonemapping : b.tonemapping));
            color.postExposure.Override(p.exposure);
            color.contrast.Override(p.contrast);
            color.saturation.Override(p.saturation);
            color.hueShift.Override(p.hueShift);
            color.colorFilter.Override(ToColor(p.colorFilter, Color.white));
            white.temperature.Override(p.temperature);
            white.tint.Override(p.tint);
            split.shadows.Override(ToColor(p.shadows, Color.grey));
            split.highlights.Override(ToColor(p.highlights, Color.grey));
            split.balance.Override(p.splitBalance);
            bloom.intensity.Override(p.bloomIntensity);
            bloom.threshold.Override(p.bloomThreshold);
            bloom.scatter.Override(p.bloomScatter);
            bloom.tint.Override(ToColor(p.bloomTint, Color.white));
            vignette.intensity.Override(p.vignette);
            vignette.smoothness.Override(p.vignetteSmoothness);
            vignette.color.Override(ToColor(p.vignetteColor, Color.black));
        }

        static TonemappingMode ParseTonemap(string name)
        {
            switch ((name ?? "").ToLowerInvariant())
            {
                case "aces": return TonemappingMode.ACES;
                case "none": return TonemappingMode.None;
                default: return TonemappingMode.Neutral;
            }
        }

        static Color ToColor(float[] v, Color fallback)
        {
            if (v == null || v.Length < 3) return fallback;
            return new Color(v[0], v[1], v[2], v.Length > 3 ? v[3] : 1f);
        }

        static float[] LerpArray(float[] a, float[] b, float t, float[] fallback)
        {
            a = a != null && a.Length >= 3 ? a : fallback;
            b = b != null && b.Length >= 3 ? b : fallback;
            return new[] { Mathf.Lerp(a[0], b[0], t), Mathf.Lerp(a[1], b[1], t), Mathf.Lerp(a[2], b[2], t) };
        }

        static LookPost Lerp(LookPost a, LookPost b, float t)
        {
            var white3 = new[] { 1f, 1f, 1f };
            var grey3 = new[] { 0.5f, 0.5f, 0.5f };
            var black3 = new[] { 0f, 0f, 0f };
            return new LookPost
            {
                tonemapping = t < 0.5f ? a.tonemapping : b.tonemapping,
                exposure = Mathf.Lerp(a.exposure, b.exposure, t),
                contrast = Mathf.Lerp(a.contrast, b.contrast, t),
                saturation = Mathf.Lerp(a.saturation, b.saturation, t),
                hueShift = Mathf.Lerp(a.hueShift, b.hueShift, t),
                colorFilter = LerpArray(a.colorFilter, b.colorFilter, t, white3),
                temperature = Mathf.Lerp(a.temperature, b.temperature, t),
                tint = Mathf.Lerp(a.tint, b.tint, t),
                shadows = LerpArray(a.shadows, b.shadows, t, grey3),
                highlights = LerpArray(a.highlights, b.highlights, t, grey3),
                splitBalance = Mathf.Lerp(a.splitBalance, b.splitBalance, t),
                bloomIntensity = Mathf.Lerp(a.bloomIntensity, b.bloomIntensity, t),
                bloomThreshold = Mathf.Lerp(a.bloomThreshold, b.bloomThreshold, t),
                bloomScatter = Mathf.Lerp(a.bloomScatter, b.bloomScatter, t),
                bloomTint = LerpArray(a.bloomTint, b.bloomTint, t, white3),
                vignette = Mathf.Lerp(a.vignette, b.vignette, t),
                vignetteSmoothness = Mathf.Lerp(a.vignetteSmoothness, b.vignetteSmoothness, t),
                vignetteColor = LerpArray(a.vignetteColor, b.vignetteColor, t, black3),
            };
        }

        static LookFile Defaults()
        {
            return new LookFile
            {
                zones = new[]
                {
                    new LookZone { id = FallbackZone, post = new LookPost() },
                    new LookZone { id = "first", post = new LookPost { temperature = 18f, saturation = 18f, contrast = 14f, shadows = new[] { 0.42f, 0.48f, 0.6f }, highlights = new[] { 0.62f, 0.52f, 0.38f }, bloomIntensity = 0.55f, vignette = 0.32f } },
                    new LookZone { id = "cavern1", post = new LookPost { temperature = 10f, saturation = 30f, contrast = 10f, exposure = 0.1f, shadows = new[] { 0.38f, 0.56f, 0.58f }, highlights = new[] { 0.66f, 0.56f, 0.4f }, bloomIntensity = 0.7f, bloomThreshold = 0.85f, bloomTint = new[] { 1f, 0.9f, 0.72f }, vignette = 0.2f } },
                    new LookZone { id = "crystal", post = new LookPost { temperature = -18f, saturation = 34f, contrast = 16f, shadows = new[] { 0.4f, 0.42f, 0.66f }, highlights = new[] { 0.5f, 0.64f, 0.7f }, bloomIntensity = 1.0f, bloomThreshold = 0.8f, bloomTint = new[] { 0.7f, 0.9f, 1f }, vignette = 0.26f } },
                    new LookZone { id = "deep", post = new LookPost { temperature = 28f, saturation = 28f, contrast = 18f, shadows = new[] { 0.5f, 0.36f, 0.34f }, highlights = new[] { 0.72f, 0.5f, 0.3f }, bloomIntensity = 0.9f, bloomThreshold = 0.8f, bloomTint = new[] { 1f, 0.6f, 0.3f }, vignette = 0.3f } },
                }
            };
        }
    }
}
