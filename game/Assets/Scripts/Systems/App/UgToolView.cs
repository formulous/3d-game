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
        }

        public void Unbind()
        {
            if (game == null) return;
            game.ChunkHit -= OnHit;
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

        void OnHit(HitReport report)
        {
            if (family != "charge" || chargeFrame == Time.frameCount) return;
            chargeFrame = Time.frameCount;
            thrustAt = Time.time;
            ChargeThrusts++;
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
