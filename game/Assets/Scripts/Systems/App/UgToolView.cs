using Game.Gameplay;
using Game.Systems;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.App
{
    public sealed class UgToolView : MonoBehaviour
    {
        public static readonly Vector3 Rest = new Vector3(0.36f, -0.34f, 0.6f);
        public static readonly Vector3 DrillOffset = new Vector3(-0.04f, 0.08f, 0.15f);
        public static readonly Vector3 ChargeOffset = new Vector3(-0.1f, 0.3f, 0.06f);
        public const float DrillScale = 1.1f;
        public const float ChargeScale = 1.6f;
        public const float DrillShake = 0.003f;
        public const float DrillPush = 0.01f;
        public const float DrillPushHz = 9f;
        public const float ChargeThrustSeconds = 0.15f;
        public const float ChargeReturnSeconds = 0.35f;
        public const float ChargeThrust = 0.28f;
        public const float ChargeTrauma = 0.55f;

        public const int ToolLayer = 31;
        public const float OverlayNear = 0.02f;

        UgGame game;
        Transform holder;
        Camera baseCamera;
        Camera overlay;
        int layeredModel;

        public Camera Overlay => overlay;
        string family = "";
        float thrustAt = -100f;
        int chargeFrame = -1;
        float drillTime;

        public int ChargeThrusts { get; private set; }
        public bool Drilling { get; private set; }
        public string Family => family;
        public Vector3 HolderPosition => holder != null ? holder.localPosition : Vector3.zero;

        public void Bind(UgGame target)
        {
            Unbind();
            game = target;
            if (game == null) return;
            game.ChunkHit += OnHit;
            game.ChargePlanted += OnPlanted;
        }

        public void Unbind()
        {
            if (game == null) return;
            game.ChunkHit -= OnHit;
            game.ChargePlanted -= OnPlanted;
            ClearMarkers();
            game = null;
            holder = null;
            DropOverlay();
        }

        void OnDestroy()
        {
            Unbind();
            if (OffscreenCapture.CanvasCamera == CanvasFor) OffscreenCapture.CanvasCamera = null;
        }

        Camera CanvasFor(Camera camera)
        {
            return camera == baseCamera && overlay != null && overlay.isActiveAndEnabled ? overlay : null;
        }

        void DropOverlay()
        {
            if (baseCamera != null)
            {
                baseCamera.cullingMask |= 1 << ToolLayer;
                var data = baseCamera.GetUniversalAdditionalCameraData();
                if (data != null && overlay != null) data.cameraStack.Remove(overlay);
            }
            if (overlay != null) Destroy(overlay.gameObject);
            overlay = null;
            baseCamera = null;
            layeredModel = 0;
        }

        void EnsureOverlay(Camera camera, Transform h)
        {
            if (camera != baseCamera) DropOverlay();
            if (overlay == null)
            {
                baseCamera = camera;
                var go = new GameObject("ToolOverlayCamera");
                go.transform.SetParent(camera.transform, false);
                overlay = go.AddComponent<Camera>();
                overlay.clearFlags = CameraClearFlags.Depth;
                overlay.cullingMask = 1 << ToolLayer;
                overlay.nearClipPlane = OverlayNear;
                overlay.farClipPlane = 5f;
                var data = overlay.GetUniversalAdditionalCameraData();
                data.renderType = CameraRenderType.Overlay;
                data.renderShadows = false;
                data.renderPostProcessing = true;
                var baseData = camera.GetUniversalAdditionalCameraData();
                if (!baseData.cameraStack.Contains(overlay)) baseData.cameraStack.Add(overlay);
                camera.cullingMask &= ~(1 << ToolLayer);
                OffscreenCapture.CanvasCamera = CanvasFor;
            }
            overlay.fieldOfView = camera.fieldOfView;
            var model = h.childCount > 0 ? h.GetChild(h.childCount - 1).GetInstanceID() : 0;
            if (model != layeredModel || h.childCount == 0)
            {
                layeredModel = model;
                foreach (var t in h.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ToolLayer;
                foreach (var r in h.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        public const float MarkerScale = 1.2f;
        public const float MarkerLightRange = 3.5f;
        public const float MarkerLightIntensity = 6f;
        public static readonly Color MarkerLightColor = new Color(1f, 0.25f, 0.12f);
        public const float MarkerLift = 0.06f;
        public const float BlinkSlowHz = 3f;
        public const float BlinkFastHz = 12f;

        sealed class Marker
        {
            public Transform root;
            public Renderer[] renderers;
            public Light light;
            public float plantedAt;
            public float fuse;
        }

        readonly System.Collections.Generic.List<Marker> markers = new System.Collections.Generic.List<Marker>();
        public int Planted { get; private set; }
        public int MarkerCount => markers.Count;
        public Vector3 LastMarkerPosition { get; private set; }

        void OnPlanted(Vector3 point, Vector3 normal, float fuse)
        {
            thrustAt = Time.time;
            ChargeThrusts++;
            Planted++;
            var source = holder != null && holder.childCount > 0 ? holder.GetChild(holder.childCount - 1) : null;
            if (source == null) return;
            if (normal.sqrMagnitude < 0.0001f) normal = Vector3.up;
            var root = new GameObject("ChargeMarker").transform;
            root.position = point + normal.normalized * MarkerLift;
            root.rotation = Quaternion.LookRotation(-normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
            var copy = Instantiate(source.gameObject, root, false);
            copy.transform.localPosition = Vector3.zero;
            copy.transform.localRotation = Quaternion.identity;
            copy.transform.localScale = Vector3.one * MarkerScale;
            foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
            var renderers = copy.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                var n = normal.normalized;
                var depth = Mathf.Abs(Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z))));
                var want = point + n * (depth + MarkerLift);
                copy.transform.position += want - bounds.center;
            }
            LastMarkerPosition = copy.transform.position;
            var lightGo = new GameObject("Blink");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.position = LastMarkerPosition + normal.normalized * 0.25f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = MarkerLightRange;
            light.color = MarkerLightColor;
            light.intensity = MarkerLightIntensity;
            light.shadows = LightShadows.None;
            markers.Add(new Marker { root = root, renderers = renderers, light = light, plantedAt = Time.time, fuse = Mathf.Max(0.1f, fuse) });
        }

        void TickMarkers()
        {
            for (var i = markers.Count - 1; i >= 0; i--)
            {
                var m = markers[i];
                var age = Time.time - m.plantedAt;
                if (m.root == null || age >= m.fuse)
                {
                    if (m.root != null) Destroy(m.root.gameObject);
                    markers.RemoveAt(i);
                    continue;
                }
                var t = age / m.fuse;
                var hz = Mathf.Lerp(BlinkSlowHz, BlinkFastHz, t);
                var on = Mathf.Repeat(age * hz, 1f) < 0.5f;
                if (m.light != null) m.light.intensity = on ? MarkerLightIntensity * (1f + t) : 0.3f;
            }
        }

        void ClearMarkers()
        {
            foreach (var m in markers) if (m.root != null) Destroy(m.root.gameObject);
            markers.Clear();
        }

        void OnHit(HitReport report)
        {
            if (family != "charge" || chargeFrame == Time.frameCount) return;
            chargeFrame = Time.frameCount;
            if (report.result != HitResult.Bounce) game.Feel?.AddTrauma(ChargeTrauma);
        }

        Transform Holder()
        {
            if (holder != null) return holder;
            var camera = game.Player != null ? game.Player.Camera : null;
            if (camera == null) return null;
            holder = camera.transform.Find("ToolHolder");
            return holder;
        }

        void LateUpdate()
        {
            if (game == null) return;
            TickMarkers();
            var tool = game.Progress.CurrentTool;
            family = tool != null ? tool.family : "";
            var h = Holder();
            if (h == null) return;
            EnsureOverlay(game.Player.Camera, h);
            switch (family)
            {
                case "drill":
                    PoseDrill(h);
                    break;
                case "charge":
                    PoseCharge(h);
                    break;
                default:
                    Drilling = false;
                    if (h.localScale != Vector3.one) h.localScale = Vector3.one;
                    break;
            }
        }

        void PoseDrill(Transform h)
        {
            var pressed = !UiFocus.IsAnyOpen && GameInput.Mine != null && GameInput.Mine.enabled && GameInput.Mine.IsPressed();
            Drilling = pressed && game.AimInfo.chunk != null;
            var position = Rest + DrillOffset;
            var roll = 0f;
            if (Drilling)
            {
                drillTime += Time.deltaTime;
                position += Random.insideUnitSphere * DrillShake;
                position.z += Mathf.Sin(drillTime * DrillPushHz * Mathf.PI * 2f) * DrillPush;
                roll = Mathf.Sin(drillTime * 70f) * 2.5f;
            }
            else if (pressed)
            {
                position += Random.insideUnitSphere * DrillShake * 0.4f;
            }
            h.localPosition = position;
            h.localRotation = Quaternion.Euler(-3f, -8f, roll);
            h.localScale = Vector3.one * DrillScale;
        }

        void PoseCharge(Transform h)
        {
            Drilling = false;
            var age = Time.time - thrustAt;
            var forward = 0f;
            if (age < ChargeThrustSeconds) forward = Mathf.SmoothStep(0f, 1f, age / ChargeThrustSeconds);
            else if (age < ChargeThrustSeconds + ChargeReturnSeconds) forward = 1f - Mathf.SmoothStep(0f, 1f, (age - ChargeThrustSeconds) / ChargeReturnSeconds);
            var position = Rest + ChargeOffset + new Vector3(-0.12f * forward, 0.1f * forward, ChargeThrust * forward);
            h.localPosition = position;
            h.localRotation = Quaternion.Euler(-10f - 25f * forward, -14f + 10f * forward, 8f);
            h.localScale = Vector3.one * ChargeScale;
        }
    }
}
