using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.ArtTools
{
    public static class ChunkArtBuilder
    {
        const string OutDir = "Assets/Art/Resources/Chunks";

        [Serializable]
        class MeshFile
        {
            public MeshEntry[] meshes;
        }

        [Serializable]
        class MeshEntry
        {
            public string name;
            public float[] p;
            public float[] n;
            public float[] c;
            public float[] uv;
        }

        [Serializable]
        class BalanceFile
        {
            public MineralEntry[] minerals;
        }

        [Serializable]
        class MineralEntry
        {
            public string id;
            public int tier;
            public int pieces;
            public float[] color;
            public string shape;
            public float[] fleck;
            public float fleckAmount;
        }

        struct Look
        {
            public int kind;
            public float gloss;
            public int grain;
            public Vector3 emis;
            public Vector3 lift;

            public Look(int kind, float gloss, int grain = 0, Vector3 emis = default, Vector3 lift = default)
            {
                this.kind = kind;
                this.gloss = gloss;
                this.grain = grain;
                this.emis = emis;
                this.lift = lift;
            }
        }

        static readonly Dictionary<string, Look> looks = new Dictionary<string, Look>
        {
            { "rock", new Look(0, 0f, 0) },
            { "hardrock", new Look(0, 0f, 1) },
            { "blackrock", new Look(0, 0.15f, 2) },
            { "ironrock", new Look(0, 0.35f, 3) },
            { "gate", new Look(0, 0.55f, 4) },
            { "gate2", new Look(0, 0.6f, 5) },
            { "bedrock", new Look(0, 0.9f, 6) },
            { "pebble", new Look(0, 0f, 0) },
            { "copper", new Look(1, 0.5f) },
            { "tin", new Look(1, 0.65f) },
            { "iron", new Look(1, 0.22f) },
            { "quartz", new Look(2, 0.8f) },
            { "coal", new Look(5, 0.45f, 0, default, new Vector3(0.016f, 0.016f, 0.018f)) },
            { "salt", new Look(2, 0.4f) },
            { "lead", new Look(1, 0.3f) },
            { "silver", new Look(1, 0.95f) },
            { "gold", new Look(1, 0.85f) },
            { "jade", new Look(2, 0.55f) },
            { "amethyst", new Look(4, 0.8f, 0, new Vector3(0.42f, 0.16f, 0.62f)) },
            { "topaz", new Look(2, 0.8f) },
            { "obsidian", new Look(5, 0.95f, 0, default, new Vector3(0.01f, 0.006f, 0.014f)) },
            { "crystalrock", new Look(0, 0.4f, 7) },
            { "deeprock", new Look(0, 0.2f, 8) },
            { "heartshell", new Look(0, 0.3f, 8, new Vector3(1.6f, 0f, 0f)) },
        };

        static readonly Dictionary<string, Color> rockPalette = new Dictionary<string, Color>
        {
            { "rock", new Color(0.54f, 0.42f, 0.33f) },
            { "pebble", new Color(0.6f, 0.5f, 0.4f) },
            { "hardrock", new Color(0.4f, 0.34f, 0.4f) },
            { "blackrock", new Color(0.1f, 0.11f, 0.15f) },
            { "ironrock", new Color(0.15f, 0.18f, 0.24f) },
            { "gate", new Color(0.11f, 0.08f, 0.16f) },
            { "gate2", new Color(0.075f, 0.055f, 0.12f) },
            { "coal", new Color(0.17f, 0.17f, 0.22f) },
            { "obsidian", new Color(0.17f, 0.07f, 0.26f) },
            { "nightglass", new Color(0.12f, 0.12f, 0.24f) },
            { "crystalrock", new Color(0.2f, 0.27f, 0.38f) },
            { "hiddenlight", new Color(0.13f, 0.12f, 0.14f) },
            { "deeprock", new Color(0.075f, 0.065f, 0.075f) },
            { "heartshell", new Color(0.2f, 0.07f, 0.05f) },
        };

        static readonly Dictionary<string, Look> shapeLooks = new Dictionary<string, Look>
        {
            { "frond", new Look(1, 0.9f) },
            { "geode", new Look(5, 0.7f, 0, default, new Vector3(0.01f, 0.012f, 0.03f)) },
            { "pillow", new Look(3, 0.6f) },
            { "chime", new Look(1, 0.8f) },
            { "seam", new Look(4, 0.8f, 0, new Vector3(0.9f, 0.9f, 0.9f)) },
            { "pane", new Look(2, 0.95f, 0, default, new Vector3(0.012f, 0.012f, 0.02f)) },
        };

        static readonly MineralEntry[] provisional =
        {
            new MineralEntry { id = "bedrock", color = new[] { 0.13f, 0.13f, 0.16f } },
            new MineralEntry { id = "crystalrock", color = new[] { 0.34f, 0.5f, 0.56f } },
            new MineralEntry { id = "deeprock", color = new[] { 0.16f, 0.09f, 0.08f } },
            new MineralEntry { id = "frostsilver", tier = 3, pieces = 1, shape = "frond", color = new[] { 0.72f, 0.86f, 1f } },
            new MineralEntry { id = "starwell", tier = 3, pieces = 1, shape = "geode", color = new[] { 0.12f, 0.14f, 0.42f }, fleck = new[] { 1f, 1f, 1f }, fleckAmount = 0.1f },
            new MineralEntry { id = "duskjade", tier = 3, pieces = 1, shape = "pillow", color = new[] { 1f, 0.5f, 0.42f } },
            new MineralEntry { id = "ringiron", tier = 3, pieces = 1, shape = "chime", color = new[] { 0.1f, 0.55f, 0.5f } },
            new MineralEntry { id = "hiddenlight", tier = 4, pieces = 1, shape = "seam", color = new[] { 0.5f, 0.5f, 0.52f } },
            new MineralEntry { id = "nightglass", tier = 4, pieces = 1, shape = "pane", color = new[] { 0.04f, 0.04f, 0.07f } },
        };

        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

        static BalanceFile LoadBalance()
        {
            var balance = JsonUtility.FromJson<BalanceFile>(File.ReadAllText(Path.Combine(Application.dataPath, "Data/Resources/UgBalance.json")));
            var list = new List<MineralEntry>(balance.minerals);
            foreach (var extra in provisional) if (list.Find(m => m.id == extra.id) == null) list.Add(extra);
            balance.minerals = list.ToArray();
            return balance;
        }

        public static void Build()
        {
            var file = JsonUtility.FromJson<MeshFile>(File.ReadAllText(Path.Combine(Root, "art-src/ore-rock/out/meshes.json")));
            var source = new Dictionary<string, MeshEntry>();
            foreach (var m in file.meshes) source[m.name] = m;
            var balance = LoadBalance();
            Directory.CreateDirectory(OutDir);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(OutDir + "/RockLit.shader");
            if (shader == null) throw new Exception("RockLit.shader 없음");

            int meshCount = 0;
            int matCount = 0;
            var shapes = new HashSet<string>();
            foreach (var mineral in balance.minerals)
            {
                bool ore = mineral.tier > 0 && mineral.pieces > 0 && !string.IsNullOrEmpty(mineral.shape);
                if (ore)
                {
                    if (shapes.Add(mineral.shape) && source.TryGetValue("Ore_" + mineral.shape, out var body))
                    {
                        SaveMesh(body, "shape_" + mineral.shape, true);
                        meshCount++;
                    }
                    if (source.TryGetValue("Piece_" + mineral.shape, out var piece))
                    {
                        SaveMesh(piece, "piece_" + mineral.id, false);
                        meshCount++;
                    }
                }
                else if (mineral.id == "pebble")
                {
                    SaveMesh(source["Piece_pebble"], "piece_pebble", false);
                    meshCount++;
                }
                SaveMaterial(shader, mineral);
                matCount++;
            }
            SaveMesh(source["RockChunk"], "rock", true);
            ShellMaterial(shader, "first", new Color(0.46f, 0.35f, 0.27f), 0);
            ShellMaterial(shader, "cavern1", new Color(0.4f, 0.4f, 0.38f), 1);
            ShellMaterial(shader, "crystal", new Color(0.18f, 0.25f, 0.36f), 7);
            ShellMaterial(shader, "deep", new Color(0.06f, 0.05f, 0.06f), 8);
            ShellMaterial(shader, "bedrock", new Color(0.13f, 0.13f, 0.18f), 2);
            meshCount++;
            foreach (var pair in source)
            {
                if (!pair.Key.StartsWith("Ore_")) continue;
                string shape = pair.Key.Substring(4);
                if (shapes.Add(shape))
                {
                    SaveMesh(pair.Value, "shape_" + shape, true);
                    meshCount++;
                }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[ChunkArt] meshes={meshCount} materials={matCount}");
        }

        static void SaveMesh(MeshEntry e, string name, bool chunk)
        {
            int count = e.p.Length / 3;
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var colors = new Color[count];
            var uvs = new Vector2[count];
            var indices = new int[count];
            for (int i = 0; i < count; i++)
            {
                positions[i] = new Vector3(e.p[i * 3], e.p[i * 3 + 1], e.p[i * 3 + 2]);
                normals[i] = new Vector3(e.n[i * 3], e.n[i * 3 + 1], e.n[i * 3 + 2]);
                colors[i] = new Color(e.c[i * 4], e.c[i * 4 + 1], e.c[i * 4 + 2], e.c[i * 4 + 3]);
                uvs[i] = new Vector2(e.uv[i * 2], e.uv[i * 2 + 1]);
            }
            for (int i = 0; i < count; i += 3)
            {
                var a = positions[i];
                var b = positions[i + 1];
                var c = positions[i + 2];
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), normals[i] + normals[i + 1] + normals[i + 2]) < 0f;
                indices[i] = i;
                indices[i + 1] = flip ? i + 2 : i + 1;
                indices[i + 2] = flip ? i + 1 : i + 2;
            }
            string path = OutDir + "/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            mesh.Clear();
            mesh.name = name;
            mesh.indexFormat = count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = positions;
            mesh.normals = normals;
            mesh.colors = colors;
            mesh.uv = uvs;
            mesh.triangles = indices;
            mesh.RecalculateBounds();
            if (chunk)
            {
                var bounds = mesh.bounds;
                bounds.Expand(0.3f);
                mesh.bounds = bounds;
            }
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
        }

        static void ShellMaterial(Shader shader, string zone, Color color, int grain)
        {
            string path = OutDir + "/shell_" + zone + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = material == null;
            if (isNew) material = new Material(shader);
            material.shader = shader;
            material.name = "shell_" + zone;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Kind", 0f);
            material.SetFloat("_Grain", grain);
            material.SetFloat("_Gloss", 0.1f);
            material.SetFloat("_Shell", 1f);
            material.SetFloat("_LineStrength", 0f);
            material.enableInstancing = true;
            if (isNew) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
        }

        static void SaveMaterial(Shader shader, MineralEntry mineral)
        {
            bool ore = mineral.tier > 0 && mineral.pieces > 0;
            if (!looks.TryGetValue(mineral.id, out var look) && !(ore && !string.IsNullOrEmpty(mineral.shape) && shapeLooks.TryGetValue(mineral.shape, out look))) look = ore ? new Look(1, 0.5f) : new Look(0, 0.1f, 0);
            string path = OutDir + "/mat_" + mineral.id + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = material == null;
            if (isNew) material = new Material(shader);
            material.shader = shader;
            material.name = "mat_" + mineral.id;
            var c = mineral.color != null && mineral.color.Length >= 3 ? new Color(mineral.color[0], mineral.color[1], mineral.color[2], 1f) : Color.gray;
            if (rockPalette.TryGetValue(mineral.id, out var pc)) c = pc;
            material.SetColor("_BaseColor", c);
            bool fleck = mineral.fleckAmount > 0f && mineral.fleck != null && mineral.fleck.Length >= 3;
            material.SetColor("_SpeckColor", fleck ? new Color(mineral.fleck[0], mineral.fleck[1], mineral.fleck[2], mineral.fleckAmount) : new Color(0, 0, 0, 0));
            material.SetVector("_EmisColor", look.emis);
            material.SetVector("_BodyLift", look.lift);
            material.SetFloat("_Kind", look.kind);
            material.SetFloat("_Grain", look.grain);
            material.SetFloat("_Gloss", look.gloss);
            material.SetFloat("_LineStrength", 0.2f);
            material.SetFloat("_WarpAmp", 1f);
            material.SetFloat("_Iris", mineral.shape == "seam" ? 1f : 0f);
            material.enableInstancing = true;
            if (isNew) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
        }

        static string Arg(string name, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return fallback;
        }

        public static void Preview()
        {
            string outPath = Arg("-artOut", Path.Combine(Root, "art-src/ore-rock/out/preview.png"));
            string[][] rows =
            {
                new[] { "coal", "coal", "rock", "quartz", "hardrock", "lead", "ironrock", "jade" },
                new[] { "copper", "copper", "rock", "tin", "quartz", "silver", "gold", "obsidian" },
                new[] { "rock", "copper", "salt", "tin", "tin", "amethyst", "topaz", "gate" },
                new[] { "blackrock", "iron", "iron", "rock", "gate2", "gate2", "bedrock", "gate" },
                new[] { "crystalrock", "frostsilver", "crystalrock", "starwell", "duskjade", "crystalrock", "ringiron", "crystalrock" },
                new[] { "deeprock", "deeprock", "hiddenlight", "deeprock", "nightglass", "deeprock", "hiddenlight", "nightglass" },
            };
            var balance = LoadBalance();
            var shapeOf = new Dictionary<string, string>();
            foreach (var m in balance.minerals) shapeOf[m.id] = m.tier > 0 && m.pieces > 0 ? m.shape : "";
            var root = new GameObject("ChunkArtPreview");
            var made = new List<UnityEngine.Object> { root };
            var block = new MaterialPropertyBlock();
            for (int r = 0; r < rows.Length; r++)
            {
                for (int x = 0; x < rows[r].Length; x++)
                {
                    string id = rows[r][x];
                    string shape = shapeOf.TryGetValue(id, out var s) ? s : "";
                    var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(OutDir + "/" + (string.IsNullOrEmpty(shape) ? "rock" : "shape_" + shape) + ".asset");
                    var material = AssetDatabase.LoadAssetAtPath<Material>(OutDir + "/mat_" + id + ".mat");
                    var go = new GameObject(id);
                    go.transform.SetParent(root.transform, false);
                    go.transform.position = new Vector3(x + 0.5f, rows.Length - r - 0.5f, 3.5f);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    if (r == 1 && x == 2)
                    {
                        block.SetFloat("_Aim", 1f);
                        renderer.SetPropertyBlock(block);
                    }
                    if (!(r == 1 && x == 2) && !(r == 2 && x == 0))
                    {
                        block.Clear();
                        block.SetFloat("_Open", 32f + (r == 0 ? 4f : 0f) + (x == 0 ? 2f : 0f) + (x == rows[r].Length - 1 ? 1f : 0f));
                        renderer.SetPropertyBlock(block);
                    }
                    var lone = UnityEngine.Object.Instantiate(go, root.transform);
                    lone.transform.position = new Vector3(-8.5f + (x + r * 8) % 12 * 1.55f, 0.5f + ((x + r * 8) / 12) * 1.6f, -9f);
                    block.Clear();
                    block.SetFloat("_Open", 63f);
                    lone.GetComponent<MeshRenderer>().SetPropertyBlock(block);
                    block.Clear();
                    if (r == 2 && x == 0)
                    {
                        block.Clear();
                        block.SetFloat("_Damage", 0.8f);
                        renderer.SetPropertyBlock(block);
                    }
                }
            }
            string[] pieces = { "copper", "tin", "iron", "quartz", "coal", "salt", "lead", "silver", "gold", "jade", "amethyst", "topaz", "obsidian", "pebble", "frostsilver", "starwell", "duskjade", "ringiron", "hiddenlight", "nightglass" };
            for (int i = 0; i < pieces.Length; i++)
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(OutDir + "/piece_" + pieces[i] + ".asset");
                if (mesh == null) continue;
                var go = new GameObject("piece_" + pieces[i]);
                go.transform.SetParent(root.transform, false);
                go.transform.position = new Vector3(0.6f + i * 0.36f, 0.02f, 1.6f);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(OutDir + "/mat_" + pieces[i] + ".mat");
            }
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(root.transform, false);
            floor.transform.position = new Vector3(4f, -0.5f, 1f);
            floor.transform.localScale = new Vector3(40f, 1f, 30f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(OutDir + "/mat_rock.mat");

            var camGo = new GameObject("PreviewCamera");
            made.Add(camGo);
            var cam = camGo.AddComponent<Camera>();
            cam.transform.position = new Vector3(4f, 2.6f, -2.6f);
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0.03f, 1f));
            cam.fieldOfView = 68f;
            cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.01f, 0.015f);
            cam.allowHDR = true;

            Shader.SetGlobalFloat("_UgMode", 1f);
            Shader.SetGlobalVector("_UgLamp", new Vector4(4f, 2.8f, -2.2f, 18f));
            Shader.SetGlobalVector("_UgLampColor", new Vector4(1.5f, 1.32f, 1.08f, 0.035f));
            Shader.SetGlobalVector("_UgCavern", Vector4.zero);
            Shader.SetGlobalVector("_UgCavernColor", new Vector4(0.7f, 0.85f, 1f, 0f));
            Shader.SetGlobalVector("_UgSpill", Vector4.zero);
            Shader.SetGlobalVector("_UgSpillColor", Vector4.zero);
            Shader.SetGlobalVector("_UgLeak", Vector4.zero);
            Shader.SetGlobalFloat("_UgShaftCount", 0f);

            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Shader.SetGlobalFloat("_UgMode", 0f);
            cam.transform.position = new Vector3(0f, 3.2f, -17.5f);
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -0.06f, 1f));
            cam.fieldOfView = 55f;
            Shader.SetGlobalFloat("_UgMode", 1f);
            Shader.SetGlobalVector("_UgLamp", new Vector4(0f, 3.5f, -15f, 22f));
            cam.targetTexture = rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.Render();
            RenderTexture.active = rt;
            tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            File.WriteAllBytes(outPath.Replace(".png", "-lone.png"), tex.EncodeToPNG());
            Shader.SetGlobalFloat("_UgMode", 0f);
            foreach (var o in made) UnityEngine.Object.DestroyImmediate(o);
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            Debug.Log("[ChunkArt] preview " + outPath);
        }
    }
}
