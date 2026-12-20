using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Gameplay
{
    public static class Graybox
    {
        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        public static readonly int SpeckColorId = Shader.PropertyToID("_SpeckColor");

        static readonly Dictionary<long, Material> speckled = new Dictionary<long, Material>();

        static readonly Dictionary<Color32, Material> materials = new Dictionary<Color32, Material>();
        static Shader shader;
        static Mesh cube;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            materials.Clear();
            speckled.Clear();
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

        public static Material Get(Color color, Color speck, float amount)
        {
            Color32 a = color;
            Color32 b = speck;
            long key = ((long)a.r << 40) | ((long)a.g << 32) | ((long)a.b << 24) | ((long)b.r << 16) | ((long)b.g << 8) | b.b;
            key = key * 4 + (amount > 0.07f ? 1 : 0);
            if (speckled.TryGetValue(key, out var material) && material != null) return material;
            if (shader == null) shader = Resources.Load<Shader>("GrayboxLit");
            material = new Material(shader) { name = "GrayboxSpeck" };
            material.SetColor(BaseColorId, color);
            material.SetColor(SpeckColorId, new Color(speck.r, speck.g, speck.b, amount));
            speckled[key] = material;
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

    public sealed class ChunkLookEntry
    {
        public Mesh mesh;
        public Material material;
        public Mesh pieceMesh;
    }

    public static class ChunkLook
    {
        public static bool Enabled;
        public static readonly int DamageId = Shader.PropertyToID("_Damage");
        public static readonly int AimId = Shader.PropertyToID("_Aim");
        public static readonly int AnchorId = Shader.PropertyToID("_Anchor");
        static readonly Dictionary<string, ChunkLookEntry> cache = new Dictionary<string, ChunkLookEntry>();

        public static ChunkLookEntry For(MineralDef mineral)
        {
            if (!Enabled || mineral == null) return null;
            if (cache.TryGetValue(mineral.id, out var entry)) return entry;
            entry = new ChunkLookEntry();
            entry.material = Resources.Load<Material>("Chunks/mat_" + mineral.id);
            entry.mesh = Resources.Load<Mesh>("Chunks/" + mineral.id);
            if (entry.mesh == null && mineral.IsOre && !string.IsNullOrEmpty(mineral.shape)) entry.mesh = Resources.Load<Mesh>("Chunks/shape_" + mineral.shape);
            if (entry.mesh == null) entry.mesh = Resources.Load<Mesh>("Chunks/rock");
            entry.pieceMesh = Resources.Load<Mesh>("Chunks/piece_" + mineral.id);
            if (entry.material == null && !string.IsNullOrEmpty(mineral.look)) entry.material = Resources.Load<Material>("Chunks/mat_" + mineral.look);
            if (entry.pieceMesh == null && !string.IsNullOrEmpty(mineral.look)) entry.pieceMesh = Resources.Load<Mesh>("Chunks/piece_" + mineral.look);
            cache[mineral.id] = entry;
            return entry;
        }
    }
}
