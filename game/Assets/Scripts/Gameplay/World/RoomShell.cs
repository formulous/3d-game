using UnityEngine;

namespace Game.Gameplay
{
    public static class RoomShell
    {
        public static readonly Color BedrockColor = new Color(0.17f, 0.17f, 0.18f);
        public static readonly Color FloorColor = new Color(0.24f, 0.24f, 0.25f);
        public static readonly Color MarkerColor = new Color(0.85f, 0.85f, 0.85f);

        public static void Build(Transform root, Vector3 origin, float w, float h, float d)
        {
            const float t = 2f;
            var c = origin + new Vector3(w * 0.5f, 0f, d * 0.5f);
            Graybox.Box("Floor", root, c + new Vector3(0f, -t * 0.5f, 0f), new Vector3(w + t * 2f, t, d + t * 2f), FloorColor, true, false);
            Graybox.Box("Ceiling", root, c + new Vector3(0f, h + t * 0.5f, 0f), new Vector3(w + t * 2f, t, d + t * 2f), BedrockColor, true, false);
            Graybox.Box("WallFront", root, c + new Vector3(0f, h * 0.5f, -d * 0.5f - t * 0.5f), new Vector3(w + t * 2f, h, t), BedrockColor, true, false);
            Graybox.Box("WallBack", root, c + new Vector3(0f, h * 0.5f, d * 0.5f + t * 0.5f), new Vector3(w + t * 2f, h, t), BedrockColor, true, false);
            Graybox.Box("WallLeft", root, c + new Vector3(-w * 0.5f - t * 0.5f, h * 0.5f, 0f), new Vector3(t, h, d), BedrockColor, true, false);
            Graybox.Box("WallRight", root, c + new Vector3(w * 0.5f + t * 0.5f, h * 0.5f, 0f), new Vector3(t, h, d), BedrockColor, true, false);
        }

        public static void Doorway(Transform root, Vector3 basePoint, float yaw, Color color)
        {
            var pivot = new GameObject("Doorway").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = basePoint;
            pivot.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Graybox.Box("PostL", pivot, new Vector3(-1.3f, 1.6f, 0f), new Vector3(0.5f, 3.2f, 0.5f), color, true, true);
            Graybox.Box("PostR", pivot, new Vector3(1.3f, 1.6f, 0f), new Vector3(0.5f, 3.2f, 0.5f), color, true, true);
            Graybox.Box("Lintel", pivot, new Vector3(0f, 3.45f, 0f), new Vector3(3.1f, 0.5f, 0.5f), color, false, true);
            Graybox.Box("Dark", pivot, new Vector3(0f, 1.6f, 0.2f), new Vector3(2.1f, 3.2f, 0.2f), new Color(0.03f, 0.03f, 0.04f), true, false);
        }
    }
}
