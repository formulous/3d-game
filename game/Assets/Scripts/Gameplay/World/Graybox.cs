using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Gameplay
{
    public static class Graybox
    {
        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        static readonly Dictionary<Color32, Material> materials = new Dictionary<Color32, Material>();
        static Shader shader;
        static Mesh cube;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            materials.Clear();
            shader = null;
            cube = null;
        }

        public static Mesh Cube
        {
            get
            {
                if (cube == null) cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                return cube;
            }
        }

        public static Material Get(Color color)
        {
            Color32 key = color;
            if (materials.TryGetValue(key, out var material) && material != null) return material;
            if (shader == null) shader = Resources.Load<Shader>("GrayboxLit");
            material = new Material(shader) { name = "Graybox" };
            material.SetColor(BaseColorId, color);
            materials[key] = material;
            return material;
        }

        public static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Color color, bool collider, bool castShadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = Cube;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Get(color);
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (collider) go.AddComponent<BoxCollider>();
            return go;
        }
    }
}
