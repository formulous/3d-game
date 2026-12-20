using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Gameplay
{
    public static class UgShell
    {
        const int Tile = 28;

        static readonly Color FloorColor = new Color(0.2f, 0.2f, 0.21f);
        static readonly Color CeilColor = new Color(0.15f, 0.15f, 0.16f);
        static readonly Color WallColor = new Color(0.09f, 0.09f, 0.11f);
        static readonly Color CavernFloorColor = new Color(0.2f, 0.2f, 0.21f);
        static readonly Color CavernCeilColor = new Color(0.24f, 0.25f, 0.28f);
        static readonly Color CavernWallColor = new Color(0.3f, 0.3f, 0.32f);
        static readonly Color BedrockColor = new Color(0.06f, 0.06f, 0.07f);
        static readonly Color BeamColor = new Color(0.95f, 0.98f, 1.05f, 0.11f);

        static Shader beamShader;
        public static readonly Color CounterColor = new Color(0.55f, 0.38f, 0.22f);
        public static readonly Color CounterTopColor = new Color(0.68f, 0.5f, 0.3f);

        sealed class Bucket
        {
            public readonly List<Vector3> vertices = new List<Vector3>();
            public readonly List<Color> colors = new List<Color>();
            public readonly List<int> triangles = new List<int>();

            public void Clear()
            {
                vertices.Clear();
                colors.Clear();
                triangles.Clear();
            }
        }

        public static int Build(Transform parent, UgWorld world, string firstId = null, string cavernId = null)
        {
            var root = new GameObject("Shell").transform;
            root.SetParent(parent, false);
            var buckets = new[] { new Bucket(), new Bucket(), new Bucket() };
            var materials = new[]
            {
                string.IsNullOrEmpty(firstId) ? null : Resources.Load<Material>("Chunks/shell_" + firstId),
                string.IsNullOrEmpty(cavernId) ? null : Resources.Load<Material>("Chunks/shell_" + cavernId),
                string.IsNullOrEmpty(firstId) ? null : Resources.Load<Material>("Chunks/shell_bedrock")
            };
            int quads = 0;
            float cs = world.cellSize;
            for (int tx = 0; tx < world.width; tx += Tile)
            {
                for (int tz = 0; tz < world.depth; tz += Tile)
                {
                    foreach (var bucket in buckets) bucket.Clear();
                    for (int x = tx; x < Mathf.Min(world.width, tx + Tile); x++)
                    {
                        for (int z = tz; z < Mathf.Min(world.depth, tz + Tile); z++)
                        {
                            if (!world.open[x, z]) continue;
                            float g = world.ground[x, z];
                            var f00 = new Vector3(x, g, z) * cs;
                            var f10 = new Vector3(x + 1, g, z) * cs;
                            var f11 = new Vector3(x + 1, g, z + 1) * cs;
                            var f01 = new Vector3(x, g, z + 1) * cs;
                            var c00 = new Vector3(x, world.ceilCorner[x, z], z) * cs;
                            var c10 = new Vector3(x + 1, world.ceilCorner[x + 1, z], z) * cs;
                            var c11 = new Vector3(x + 1, world.ceilCorner[x + 1, z + 1], z + 1) * cs;
                            var c01 = new Vector3(x, world.ceilCorner[x, z + 1], z + 1) * cs;
                            bool cavern = z >= world.cavern.yMin;
                            float tone = cavern ? 0.92f + 0.16f * Mathf.PerlinNoise(x * 0.23f + 5.1f, z * 0.23f + 9.7f) : 1f;
                            var wall = cavern ? CavernWallColor : WallColor;
                            var zone = buckets[cavern ? 1 : 0];
                            var bed = buckets[2];
                            if (!world.hole[x, z]) Quad(bed, f00, f10, f11, f01, Vector3.up, BedrockColor);
                            Quad(zone, c00, c10, c11, c01, Vector3.down, (cavern ? CavernCeilColor : CeilColor) * tone);
                            Side(world, zone, bed, x, z, -1, 0, f00, f01, c01, c00, Vector3.right, wall, cs);
                            Side(world, zone, bed, x, z, 1, 0, f10, f11, c11, c10, Vector3.left, wall, cs);
                            Side(world, zone, bed, x, z, 0, -1, f00, f10, c10, c00, Vector3.forward, wall, cs);
                            Side(world, zone, bed, x, z, 0, 1, f01, f11, c11, c01, Vector3.back, wall, cs);
                        }
                    }
                    for (int b = 0; b < buckets.Length; b++)
                    {
                        var bucket = buckets[b];
                        if (bucket.vertices.Count == 0) continue;
                        quads += bucket.vertices.Count / 4;
                        var mesh = new Mesh { name = "Shell", indexFormat = IndexFormat.UInt32 };
                        mesh.SetVertices(bucket.vertices);
                        mesh.SetColors(bucket.colors);
                        mesh.SetTriangles(bucket.triangles, 0);
                        mesh.RecalculateNormals();
                        mesh.RecalculateBounds();
                        var go = new GameObject("ShellTile");
                        go.transform.SetParent(root, false);
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var renderer = go.AddComponent<MeshRenderer>();
                        renderer.sharedMaterial = materials[b] != null ? materials[b] : Graybox.Get(Color.white);
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        go.AddComponent<MeshCollider>().sharedMesh = mesh;
                    }
                }
            }
            return quads;
        }

        static void Quad(Bucket bucket, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Color color)
        {
            Quad(bucket.vertices, bucket.colors, bucket.triangles, a, b, c, d, facing, color);
        }

        static void Side(UgWorld world, Bucket zone, Bucket bed, int x, int z, int dx, int dz, Vector3 a, Vector3 b, Vector3 topB, Vector3 topA, Vector3 facing, Color wall, float cs)
        {
            if (!Open(world, x + dx, z + dz))
            {
                Quad(zone, a, b, topB, topA, facing, wall);
                return;
            }
            float other = world.ground[x + dx, z + dz] * cs;
            if (other <= a.y + 0.001f) return;
            var upA = new Vector3(a.x, other, a.z);
            var upB = new Vector3(b.x, other, b.z);
            Quad(bed, a, b, upB, upA, facing, BedrockColor);
        }

        static bool Open(UgWorld world, int x, int z)
        {
            return x >= 0 && z >= 0 && x < world.width && z < world.depth && world.open[x, z];
        }

        static void Quad(List<Vector3> vertices, List<Color> colors, List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Color color)
        {
            int i = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            for (int k = 0; k < 4; k++) colors.Add(color);
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), facing) < 0f;
            if (flip)
            {
                triangles.Add(i);
                triangles.Add(i + 2);
                triangles.Add(i + 1);
                triangles.Add(i);
                triangles.Add(i + 3);
                triangles.Add(i + 2);
            }
            else
            {
                triangles.Add(i);
                triangles.Add(i + 1);
                triangles.Add(i + 2);
                triangles.Add(i);
                triangles.Add(i + 2);
                triangles.Add(i + 3);
            }
        }

        public static int Shafts(Transform parent, UgWorld world)
        {
            if (world.shafts.Count == 0) return 0;
            if (beamShader == null) beamShader = Resources.Load<Shader>("UgBeam");
            if (beamShader == null && Resources.Load<Material>("Fx/mat_shaft") == null) return 0;
            var root = new GameObject("Shafts").transform;
            root.SetParent(parent, false);
            float cs = world.cellSize;
            foreach (var shaft in world.shafts)
            {
                float x = shaft.x * cs;
                float z = shaft.y * cs;
                float floor = world.FloorAt(x, z);
                float top = world.CeilAt(x, z);
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = "Shaft";
                Object.Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(x, (floor + top) * 0.5f, z);
                float radius = shaft.z * cs * 0.55f;
                go.transform.localScale = new Vector3(radius * 2f, (top - floor) * 0.5f, radius * 2f);
                var renderer = go.GetComponent<MeshRenderer>();
                var color = BeamColor;
                color.a *= shaft.w;
                var art = Resources.Load<Material>("Fx/mat_shaft");
                if (art != null)
                {
                    renderer.sharedMaterial = art;
                }
                else
                {
                    var material = new Material(beamShader) { name = "UgBeam" };
                    material.SetColor(Graybox.BaseColorId, color);
                    renderer.sharedMaterial = material;
                }
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return world.shafts.Count;
        }

        public static Transform Prop(string path, Transform parent, Vector3 position, float yaw, Vector3 colliderSize)
        {
            var prefab = Resources.Load<GameObject>(path);
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, parent, false);
            go.name = prefab.name;
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            foreach (var renderer in go.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (colliderSize.sqrMagnitude > 0f)
            {
                var box = go.AddComponent<BoxCollider>();
                box.size = colliderSize;
                box.center = new Vector3(0f, colliderSize.y * 0.5f, 0f);
            }
            return go.transform;
        }

        public static Transform Counter(Transform parent, Vector3 floorPosition, Vector3 customer = default, bool elevator = false, string counter = "counter", string lantern = "lantern")
        {
            var root = new GameObject("Counter").transform;
            root.SetParent(parent, false);
            root.localPosition = floorPosition;
            var toward = customer - floorPosition;
            toward.y = 0f;
            float yaw = toward.sqrMagnitude > 0.01f ? Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg : 180f;
            var art = Prop("Props/" + counter, root, Vector3.zero, yaw, new Vector3(1.6f, 1f, 0.9f));
            if (art == null && counter != "counter") art = Prop("Props/counter", root, Vector3.zero, yaw, new Vector3(1.6f, 1f, 0.9f));
            if (art == null)
            {
                Graybox.Box("Body", root, new Vector3(0f, 0.45f, 0f), new Vector3(0.9f, 0.9f, 0.9f), CounterColor, true, false);
                Graybox.Box("Top", root, new Vector3(0f, 0.95f, 0f), new Vector3(1f, 0.1f, 1f), CounterTopColor, true, false);
            }
            var side = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            if (Prop("Props/" + lantern, root, side * 1.5f, yaw, Vector3.zero) == null && lantern != "lantern") Prop("Props/lantern", root, side * 1.5f, yaw, Vector3.zero);
            if (elevator) Prop("Props/elevator", root, side * -2.2f, yaw, Vector3.zero);
            return root;
        }
    }
}
