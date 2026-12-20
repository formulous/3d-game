using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.ArtTools
{
    public static class UiArtBuilder
    {
        const string FxDir = "Assets/Art/Resources/Fx";
        const string UiDir = "Assets/Art/UI/Resources/UI";
        const string IconDir = UiDir + "/Icons";
        const string ChunkDir = "Assets/Art/Resources/Chunks";

        public static void Build()
        {
            Directory.CreateDirectory(FxDir);
            Directory.CreateDirectory(IconDir);
            AssetDatabase.Refresh();
            BuildFx();
            BuildSkin();
            BuildIcons();
            BuildBackdrops();
            AssetDatabase.Refresh();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { UiDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith("BagSilhouette.png")) continue;
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                bool skin = path.EndsWith("panel.png") || path.EndsWith("button.png") || path.EndsWith("slot.png");
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 2048;
                importer.textureCompression = path.Contains("backdrop") ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
                if (skin) importer.spriteBorder = new Vector4(16, 16, 16, 16);
                importer.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[UiArt] done");
        }

        static void BuildFx()
        {
            Vector3[] k =
            {
                new Vector3(-0.5f, -0.28f, -0.3f), new Vector3(0.46f, -0.34f, -0.22f), new Vector3(0.1f, -0.25f, 0.5f),
                new Vector3(-0.12f, 0.42f, 0.05f), new Vector3(0.32f, 0.2f, 0.18f),
            };
            int[][] faces = { new[] { 0, 1, 2 }, new[] { 0, 3, 1 }, new[] { 1, 3, 4 }, new[] { 1, 4, 2 }, new[] { 2, 4, 3 }, new[] { 2, 3, 0 } };
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var indices = new List<int>();
            foreach (var f in faces)
            {
                var a = k[f[0]];
                var b = k[f[1]];
                var c = k[f[2]];
                var n = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(n, (a + b + c) / 3f) < 0f)
                {
                    (b, c) = (c, b);
                    n = -n;
                }
                int i = positions.Count;
                positions.AddRange(new[] { a, b, c });
                normals.AddRange(new[] { n, n, n });
                indices.AddRange(new[] { i, i + 1, i + 2 });
            }
            string path = FxDir + "/chip.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            mesh.Clear();
            mesh.name = "chip";
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);

            var shader = AssetDatabase.LoadAssetAtPath<Shader>(FxDir + "/FxSoft.shader");
            FxMaterial(shader, "mat_spark", 5, 1, 3f, 0f, 0f);
            FxMaterial(shader, "mat_glow", 5, 1, 1f, 1f, 0f);
            FxMaterial(shader, "mat_dust", 5, 10, 1f, 1f, 1f);
            var shaftShader = AssetDatabase.LoadAssetAtPath<Shader>(FxDir + "/FxShaft.shader");
            var shaft = AssetDatabase.LoadAssetAtPath<Material>(FxDir + "/mat_shaft.mat");
            if (shaft == null)
            {
                shaft = new Material(shaftShader) { name = "mat_shaft" };
                AssetDatabase.CreateAsset(shaft, FxDir + "/mat_shaft.mat");
            }
            shaft.shader = shaftShader;
            shaft.SetColor("_Tint", new Color(1f, 0.82f, 0.55f, 1f));
            shaft.SetFloat("_Strength", 0.5f);
            shaft.renderQueue = 3000;
            EditorUtility.SetDirty(shaft);
        }

        static void FxMaterial(Shader shader, string name, int src, int dst, float boost, float soft, float lit)
        {
            string path = FxDir + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = material == null;
            if (isNew) material = new Material(shader);
            material.shader = shader;
            material.name = name;
            material.SetFloat("_SrcBlend", src);
            material.SetFloat("_DstBlend", dst);
            material.SetFloat("_Boost", boost);
            material.SetFloat("_Soft", soft);
            material.SetFloat("_Lit", lit);
            material.renderQueue = 3000;
            material.enableInstancing = true;
            if (isNew) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
        }

        static void BuildSkin()
        {
            WriteSkin("panel", 48, 7, new Color(0.055f, 0.06f, 0.075f, 0.94f), new Color(0.09f, 0.095f, 0.115f, 0.94f), new Color(0.66f, 0.47f, 0.22f, 1f), 2);
            WriteSkin("button", 48, 5, new Color(0.17f, 0.165f, 0.16f, 1f), new Color(0.27f, 0.255f, 0.24f, 1f), new Color(0.78f, 0.58f, 0.28f, 1f), 2);
            WriteSkin("slot", 48, 5, new Color(0.03f, 0.032f, 0.04f, 0.9f), new Color(0.06f, 0.063f, 0.075f, 0.9f), new Color(0.32f, 0.3f, 0.28f, 1f), 1);
        }

        static void WriteSkin(string name, int size, int cut, Color bottom, Color top, Color border, int thickness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int ex = Mathf.Min(x, size - 1 - x);
                    int ey = Mathf.Min(y, size - 1 - y);
                    int diag = ex + ey - cut;
                    int edge = Mathf.Min(Mathf.Min(ex, ey), diag);
                    Color c;
                    if (diag < 0) c = new Color(0, 0, 0, 0);
                    else if (edge < thickness) c = border;
                    else if (edge < thickness + 1) c = new Color(0f, 0f, 0f, bottom.a);
                    else c = Color.Lerp(bottom, top, y / (float)(size - 1));
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            File.WriteAllBytes(UiDir + "/" + name + ".png", tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static void Globals(Vector4 lamp, Vector4 lampColor, Vector4 spill, Vector4 spillColor)
        {
            Shader.SetGlobalFloat("_UgMode", 1f);
            Shader.SetGlobalVector("_UgLamp", lamp);
            Shader.SetGlobalVector("_UgLampColor", lampColor);
            Shader.SetGlobalVector("_UgCavern", Vector4.zero);
            Shader.SetGlobalVector("_UgCavernColor", new Vector4(0.7f, 0.85f, 1f, 0f));
            Shader.SetGlobalVector("_UgSpill", spill);
            Shader.SetGlobalVector("_UgSpillColor", spillColor);
            Shader.SetGlobalVector("_UgLeak", Vector4.zero);
            Shader.SetGlobalFloat("_UgShaftCount", 0f);
        }

        static void Glow(Vector3 position, float range, Color color)
        {
            var at = new Vector4[8];
            var tint = new Vector4[8];
            at[0] = new Vector4(position.x, position.y, position.z, range);
            tint[0] = new Vector4(color.r, color.g, color.b, 1f);
            Shader.SetGlobalVectorArray("_LookGlows", at);
            Shader.SetGlobalVectorArray("_LookGlowColors", tint);
            Shader.SetGlobalFloat("_LookGlowCount", 1f);
            Shader.SetGlobalVector("_LookAmbientSky", new Vector4(0.4f, 0.45f, 0.8f, 1f));
            Shader.SetGlobalVector("_LookAmbientGround", new Vector4(1.2f, 0.55f, 0.3f, 1f));
        }

        static void Render(Camera cam, int width, int height, bool alpha, string path)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
        }

        static Camera NewCamera(Color background)
        {
            var go = new GameObject("ArtCamera");
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 200f;
            cam.enabled = false;
            return cam;
        }

        static void Icon(GameObject go, Vector3 dir, string name)
        {
            var renderer = go.GetComponentInChildren<Renderer>();
            var bounds = renderer.bounds;
            var cam = NewCamera(new Color(0, 0, 0, 0));
            cam.orthographic = true;
            dir = dir.normalized;
            cam.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
            float right = 0f, up = 0f;
            for (int i = 0; i < 8; i++)
            {
                var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)) - bounds.center;
                right = Mathf.Max(right, Mathf.Abs(Vector3.Dot(corner, cam.transform.right)));
                up = Mathf.Max(up, Mathf.Abs(Vector3.Dot(corner, cam.transform.up)));
            }
            cam.orthographicSize = Mathf.Max(right, up) * 1.08f;
            cam.transform.position = bounds.center + dir * 20f;
            var lampPos = cam.transform.position + cam.transform.up * 8f - cam.transform.right * 6f;
            Globals(new Vector4(lampPos.x, lampPos.y, lampPos.z, 400f), new Vector4(1.45f, 1.38f, 1.25f, 0.3f), Vector4.zero, Vector4.zero);
            Render(cam, 256, 256, true, IconDir + "/" + name + ".png");
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
        }

        static void BuildIcons()
        {
            var side = new Vector3(1f, 0.12f, 0.2f);
            string[] families = { "pickaxe", "drill", "charge" };
            foreach (var family in families)
            {
                for (int t = 1; t <= 5; t++)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Resources/Tools/{family}_{t}.prefab");
                    if (prefab == null) continue;
                    var go = UnityEngine.Object.Instantiate(prefab);
                    go.transform.position = new Vector3(0f, 50f, 0f);
                    go.transform.rotation = family == "pickaxe" ? Quaternion.Euler(-28f, 0f, 0f) : family == "drill" ? Quaternion.Euler(-18f, 0f, 0f) : Quaternion.identity;
                    Icon(go, family == "charge" ? new Vector3(0.45f, 0.3f, 1f) : side, $"tool_{family}_{t}");
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
            string[] props = { "gear_boots", "gear_magnet", "gear_lamp", "gear_shop", "gear_detector", "gear_bag", "elevator", "heartstone", "counter", "lantern" };
            foreach (var name in props)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Resources/Props/{name}.prefab");
                if (prefab == null) continue;
                var go = UnityEngine.Object.Instantiate(prefab);
                go.transform.position = new Vector3(0f, 50f, 0f);
                Icon(go, new Vector3(0.55f, 0.4f, 1f), name);
                UnityEngine.Object.DestroyImmediate(go);
            }
            foreach (var guid in AssetDatabase.FindAssets("piece_ t:Mesh", new[] { ChunkDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string id = Path.GetFileNameWithoutExtension(path).Substring("piece_".Length);
                var material = AssetDatabase.LoadAssetAtPath<Material>($"{ChunkDir}/mat_{id}.mat");
                if (material == null) continue;
                var go = new GameObject(id);
                go.transform.position = new Vector3(0f, 50f, 0f);
                go.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                Icon(go, new Vector3(0.5f, 0.55f, 1f), "ore_" + id);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static float Hash(int x, int y, int z)
        {
            float h = Mathf.Sin(x * 127.1f + y * 311.7f + z * 74.7f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        static void Chunk(Transform root, Dictionary<string, string> shapeOf, string id, Vector3 position)
        {
            shapeOf.TryGetValue(id, out var shape);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ChunkDir + "/" + (string.IsNullOrEmpty(shape) ? "rock" : "shape_" + shape) + ".asset");
            var go = new GameObject(id);
            go.transform.SetParent(root, false);
            go.transform.position = position;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ChunkDir + "/mat_" + id + ".mat");
        }

        static void BuildBackdrops()
        {
            var shapeOf = new Dictionary<string, string>
            {
                { "copper", "lump" }, { "tin", "bead" }, { "quartz", "spire" }, { "silver", "wire" }, { "gold", "nugget" },
                { "amethyst", "druse" }, { "topaz", "prism" }, { "salt", "cube" }, { "jade", "boulder" },
            };
            string[] ores = { "copper", "tin", "quartz", "silver", "gold", "amethyst", "topaz", "salt", "jade" };
            string[] rocks = { "rock", "rock", "hardrock", "blackrock", "crystalrock", "crystalrock", "deeprock" };

            var root = new GameObject("Backdrop");
            int length = 15;
            for (int z = 0; z < length; z++)
            {
                int drop = z;
                for (int x = -3; x <= 3; x++)
                {
                    for (int y = -2; y <= 4; y++)
                    {
                        bool hollow = Mathf.Abs(x) <= 1 && y >= 0 && y <= 2;
                        if (hollow && z < length - 1) continue;
                        if (Mathf.Abs(x) == 3 && (y == -2 || y == 4)) continue;
                        float h = Hash(x, y - drop, z);
                        string id = rocks[Mathf.Min(rocks.Length - 1, z * rocks.Length / length)];
                        if (h > 0.86f) id = ores[Mathf.Min(ores.Length - 1, (int)(Hash(z / 3, y, x / 2) * 3f) + z * (ores.Length - 2) / length)];
                        if (hollow) id = "heartshell";
                        Chunk(root.transform, shapeOf, id, new Vector3(x + 0.5f, y - drop + 0.5f, z + 0.5f));
                    }
                }
            }
            var heartPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Resources/Props/heartstone.prefab");
            var heart = UnityEngine.Object.Instantiate(heartPrefab, root.transform);
            float endY = -(length - 2);
            heart.transform.position = new Vector3(0.5f, endY, length - 2.2f);
            heart.transform.localScale = Vector3.one * 1.5f;
            var cam = NewCamera(new Color(0.004f, 0.004f, 0.006f));
            cam.fieldOfView = 50f;
            cam.transform.position = new Vector3(0.9f, 1.6f, 0.6f);
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(0.5f, endY + 1.3f, length - 2.2f) - cam.transform.position);
            Globals(new Vector4(0.9f, 1.8f, 0.4f, 9f), new Vector4(1.1f, 0.85f, 0.58f, 0.045f), Vector4.zero, Vector4.zero);
            Glow(new Vector3(0.5f, endY + 1.6f, length - 3f), 13f, new Color(2.6f, 0.85f, 0.25f));
            Render(cam, 1920, 1080, false, UiDir + "/title_backdrop.png");
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
            UnityEngine.Object.DestroyImmediate(root);

            root = new GameObject("Backdrop2");
            for (int x = -5; x <= 5; x++)
            {
                for (int z = -1; z <= 6; z++)
                {
                    for (int y = -1; y <= 6; y++)
                    {
                        bool inside = Mathf.Abs(x) <= 3 && z <= 4 && y >= 0 && y <= 4;
                        if (inside) continue;
                        bool shell = Mathf.Abs(x) <= 4 && z <= 5 && y <= 5;
                        if (!shell) continue;
                        Chunk(root.transform, shapeOf, Hash(x, y, z) > 0.96f ? "gold" : Hash(x, z, y) > 0.8f ? "heartshell" : "deeprock", new Vector3(x + 0.5f, y + 0.5f, z + 0.5f));
                    }
                }
            }
            heart = UnityEngine.Object.Instantiate(heartPrefab, root.transform);
            heart.transform.position = new Vector3(0.5f, 0f, 2.6f);
            heart.transform.localScale = Vector3.one * 1.5f;
            cam = NewCamera(new Color(0.004f, 0.004f, 0.006f));
            cam.fieldOfView = 58f;
            cam.transform.position = new Vector3(-1.4f, 0.9f, -1.6f);
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(0.6f, 1.7f, 2.6f) - cam.transform.position);
            Globals(new Vector4(-1.4f, 1.2f, -1.6f, 9f), new Vector4(0.5f, 0.38f, 0.26f, 0.06f), Vector4.zero, Vector4.zero);
            Glow(new Vector3(0.5f, 1.4f, 2.4f), 9f, new Color(1.1f, 0.38f, 0.12f));
            Render(cam, 1920, 1080, false, UiDir + "/ending_backdrop.png");
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
            UnityEngine.Object.DestroyImmediate(root);
            Shader.SetGlobalFloat("_UgMode", 0f);
            Shader.SetGlobalFloat("_LookGlowCount", 0f);
            Shader.SetGlobalVector("_LookAmbientSky", Vector4.zero);
            Shader.SetGlobalVector("_LookAmbientGround", Vector4.zero);
        }
    }
}
