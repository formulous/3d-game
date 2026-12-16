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
        float verticalSpeed;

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
            controller = root.gameObject.AddComponent<CharacterController>();
            controller.height = def.height;
            controller.radius = def.radius;
            controller.center = new Vector3(0f, def.height * 0.5f, 0f);
            controller.stepOffset = 0.3f;
            controller.slopeLimit = 50f;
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
            ApplyRotation();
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
            var velocity = (root.right * move.x + root.forward * move.y) * def.moveSpeed;
            if (controller.isGrounded)
            {
                if (verticalSpeed < 0f) verticalSpeed = -2f;
                if (GameInput.WasPressed(GameInput.Jump)) verticalSpeed = Mathf.Sqrt(2f * def.gravity * def.jumpHeight);
            }
            verticalSpeed -= def.gravity * dt;
            velocity.y = verticalSpeed;
            var flags = controller.Move(velocity * dt);
            if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;
            if (root.position.y < -10f) Teleport(new Vector3(root.position.x, 1f, root.position.z), Yaw, Pitch);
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
