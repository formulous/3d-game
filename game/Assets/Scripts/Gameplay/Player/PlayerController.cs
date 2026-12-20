using Game.Systems;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class PlayerController
    {
        readonly PlayerDef def;
        readonly Transform root;
        readonly Transform head;
        readonly Transform shakePivot;
        readonly CharacterController controller;
        readonly bool ownsCamera;
        readonly Transform cameraOldParent;
        const float SlopeLimit = 50f;

        float verticalSpeed;
        float groundedGrace;
        float stepSmooth;
        float airTop;
        bool wasGrounded = true;
        float slowTimer;
        Vector3 push;

        public event System.Action<float> Landed;
        public float LastFallHeight { get; private set; }
        public bool IsLandingSlow => slowTimer > 0f;
        public float SpeedScale = 1f;

        public bool IsSprinting { get; private set; }
        public bool IsSliding { get; private set; }

        public Camera Camera { get; }
        public Collider Collider => controller;
        public Transform ShakePivot => shakePivot;
        public Vector3 Position => root.position;
        public Vector3 EyePosition => head.position;
        public Vector3 Forward => head.forward;
        public Vector3 ChestPosition => root.position + Vector3.up * (def.height * 0.55f);
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public bool IsGrounded => controller.isGrounded;

        internal PlayerController(PlayerDef def, Transform parent, Vector3 spawn, float yaw)
        {
            this.def = def;
            root = new GameObject("Player").transform;
            root.SetParent(parent, false);
            root.gameObject.layer = 2;
            controller = root.gameObject.AddComponent<CharacterController>();
            controller.height = def.height;
            controller.radius = def.radius;
            controller.center = new Vector3(0f, def.height * 0.5f, 0f);
            controller.stepOffset = Mathf.Clamp(def.stepHeight, 0.1f, def.height - 0.1f);
            controller.slopeLimit = SlopeLimit;
            controller.minMoveDistance = 0f;
            head = new GameObject("Head").transform;
            head.SetParent(root, false);
            head.localPosition = new Vector3(0f, def.eyeHeight, 0f);
            shakePivot = new GameObject("ShakePivot").transform;
            shakePivot.SetParent(head, false);

            var camera = Camera.main;
            if (camera == null)
            {
                var go = new GameObject("PlayerCamera") { tag = "MainCamera" };
                camera = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
                ownsCamera = true;
            }
            else
            {
                cameraOldParent = camera.transform.parent;
            }
            camera.transform.SetParent(shakePivot, false);
            camera.transform.localPosition = Vector3.zero;
            camera.transform.localRotation = Quaternion.identity;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 200f;
            camera.fieldOfView = 75f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.05f, 0.06f);
            Camera = camera;
            Teleport(spawn, yaw, 0f);
        }

        public void Teleport(Vector3 position, float yaw, float pitch)
        {
            controller.enabled = false;
            root.position = position;
            controller.enabled = true;
            Yaw = yaw;
            Pitch = Mathf.Clamp(pitch, -def.maxPitch, def.maxPitch);
            verticalSpeed = 0f;
            stepSmooth = 0f;
            push = Vector3.zero;
            wasGrounded = true;
            airTop = position.y;
            head.localPosition = new Vector3(0f, def.eyeHeight, 0f);
            ApplyRotation();
        }

        public void Push(Vector3 velocity)
        {
            push += velocity;
        }

        public void SlowFor(float seconds)
        {
            slowTimer = Mathf.Max(slowTimer, seconds);
        }

        public void LookAt(Vector3 point)
        {
            var dir = point - EyePosition;
            if (dir.sqrMagnitude < 0.0001f) return;
            Yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            Pitch = Mathf.Clamp(-Mathf.Asin(dir.normalized.y) * Mathf.Rad2Deg, -def.maxPitch, def.maxPitch);
            ApplyRotation();
        }

        internal void Tick(float dt)
        {
            var look = Read(GameInput.Look);
            if (look.sqrMagnitude > 0f)
            {
                float scale = def.lookDegreesPerPixel * GameSettings.MouseSensitivity;
                Yaw += look.x * scale;
                Pitch = Mathf.Clamp(Pitch - look.y * scale, -def.maxPitch, def.maxPitch);
                ApplyRotation();
            }

            var move = Vector2.ClampMagnitude(Read(GameInput.Move), 1f);
            var sprint = GameInput.Sprint;
            IsSprinting = sprint != null && sprint.enabled && sprint.IsPressed() && move.y > 0.1f;
            float sprintSpeed = def.sprintSpeed > 0f ? def.sprintSpeed : def.moveSpeed;
            slowTimer = Mathf.Max(0f, slowTimer - dt);
            float pace = SpeedScale * (slowTimer > 0f ? def.landSlow : 1f);
            var velocity = (root.right * move.x + root.forward * move.y) * ((IsSprinting ? sprintSpeed : def.moveSpeed) * pace);
            velocity += push;
            push = Vector3.Lerp(push, Vector3.zero, 1f - Mathf.Exp(-6f * dt));

            IsSliding = false;
            if (controller.isGrounded && SteepGround(out var slideDirection))
            {
                IsSliding = true;
                float uphill = Vector3.Dot(velocity, -slideDirection);
                if (uphill > 0f) velocity += slideDirection * uphill;
                velocity += slideDirection * 9f;
            }

            groundedGrace = controller.isGrounded && !IsSliding ? 0.1f : groundedGrace - dt;
            if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
            if (groundedGrace > 0f && GameInput.WasPressed(GameInput.Jump))
            {
                verticalSpeed = Mathf.Sqrt(2f * def.gravity * def.jumpHeight);
                groundedGrace = 0f;
            }
            verticalSpeed -= def.gravity * dt;
            velocity.y += verticalSpeed;
            float beforeY = root.position.y;
            bool groundedBefore = controller.isGrounded;
            var flags = controller.Move(velocity * dt);
            if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;
            float rise = root.position.y - beforeY;
            if (groundedBefore && controller.isGrounded && rise > 0.15f) stepSmooth = Mathf.Max(-1.2f, stepSmooth - rise);
            stepSmooth = Mathf.MoveTowards(stepSmooth, 0f, dt * Mathf.Max(2.5f, Mathf.Abs(stepSmooth) * 9f));
            head.localPosition = new Vector3(0f, def.eyeHeight + stepSmooth, 0f);
            if (controller.isGrounded)
            {
                if (!wasGrounded)
                {
                    LastFallHeight = Mathf.Max(0f, airTop - root.position.y);
                    Landed?.Invoke(LastFallHeight);
                }
                airTop = root.position.y;
            }
            else
            {
                airTop = Mathf.Max(airTop, root.position.y);
            }
            wasGrounded = controller.isGrounded;
            if (root.position.y < FallLimit) Teleport(new Vector3(root.position.x, FallLimit + 12f, root.position.z), Yaw, Pitch);
        }

        internal float FallLimit = -10f;

        bool SteepGround(out Vector3 slideDirection)
        {
            slideDirection = Vector3.zero;
            var origin = root.position + Vector3.up * (def.radius + 0.2f);
            if (!Physics.SphereCast(origin, def.radius * 0.9f, Vector3.down, out var hit, 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            if (!(hit.collider is MeshCollider)) return false;
            if (Vector3.Angle(hit.normal, Vector3.up) <= SlopeLimit) return false;
            slideDirection = Vector3.ProjectOnPlane(Vector3.down, hit.normal).normalized;
            return true;
        }

        internal void Dispose()
        {
            if (Camera == null) return;
            if (ownsCamera) return;
            Camera.transform.SetParent(cameraOldParent, false);
        }

        void ApplyRotation()
        {
            root.localRotation = Quaternion.Euler(0f, Yaw, 0f);
            head.localRotation = Quaternion.Euler(Pitch, 0f, 0f);
        }

        static Vector2 Read(UnityEngine.InputSystem.InputAction action)
        {
            return action != null && action.enabled ? action.ReadValue<Vector2>() : Vector2.zero;
        }
    }
}
