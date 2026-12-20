using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.ArtTools
{
    public static class PropArtBuilder
    {
        const string MeshDir = "Assets/Art/Models";
        const string PropDir = "Assets/Art/Resources/Props";
        const string ToolDir = "Assets/Art/Resources/Tools";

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

        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

        static bool IsTool(string name)
        {
            return name.StartsWith("pickaxe_") || name.StartsWith("drill_") || name.StartsWith("charge_");
        }

        public static void Build()
        {
            var file = JsonUtility.FromJson<MeshFile>(File.ReadAllText(Path.Combine(Root, "art-src/props/out/props.json")));
            Directory.CreateDirectory(MeshDir);
            Directory.CreateDirectory(PropDir);
            Directory.CreateDirectory(ToolDir);
            AssetDatabase.Refresh();
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(PropDir + "/PropLit.shader");
            if (shader == null) throw new Exception("PropLit.shader 없음");
            string matPath = PropDir + "/mat_prop.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (material == null)
            {
                material = new Material(shader) { name = "mat_prop" };
                AssetDatabase.CreateAsset(material, matPath);
            }
            material.shader = shader;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);

            int count = 0;
            foreach (var e in file.meshes)
            {
                var mesh = SaveMesh(e);
                var go = new GameObject(e.name);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                PrefabUtility.SaveAsPrefabAsset(go, (IsTool(e.name) ? ToolDir : PropDir) + "/" + e.name + ".prefab");
                UnityEngine.Object.DestroyImmediate(go);
                count++;
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[PropArt] prefabs={count}");
        }

        static Mesh SaveMesh(MeshEntry e)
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
                bool flip = Vector3.Dot(Vector3.Cross(positions[i + 1] - positions[i], positions[i + 2] - positions[i]), normals[i]) < 0f;
                indices[i] = i;
                indices[i + 1] = flip ? i + 2 : i + 1;
                indices[i + 2] = flip ? i + 1 : i + 2;
            }
            string path = MeshDir + "/" + e.name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            mesh.Clear();
            mesh.name = e.name;
            mesh.vertices = positions;
            mesh.normals = normals;
            mesh.colors = colors;
            mesh.uv = uvs;
            mesh.triangles = indices;
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static string Arg(string name, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return fallback;
        }

        static GameObject Place(Transform root, string path, Vector3 position, Vector3 euler, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return null;
            var go = UnityEngine.Object.Instantiate(prefab, root);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(euler);
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        public static void Preview()
        {
            string outBase = Arg("-artOut", Path.Combine(Root, "art-src/props/out/preview"));
            var root = new GameObject("PropArtPreview");
            string[] families = { "pickaxe", "drill", "charge" };
            for (int f = 0; f < 3; f++)
                for (int t = 1; t <= 5; t++)
                    Place(root.transform, $"{ToolDir}/{families[f]}_{t}.prefab", new Vector3((t - 3) * 0.62f, f == 0 ? 1.45f : 1.15f - f * 0.5f, 0f), new Vector3(f == 0 ? 0f : f == 1 ? 10f : 0f, f == 1 ? 60f : f == 0 ? 90f : 30f, f == 0 ? -20f : 0f), 1f);
            Shoot(new Vector3(0f, 1.2f, -2.9f), new Vector3(0f, 1.15f, 0f), 50f, outBase + "-tools.png", new Vector4(0f, 1.6f, -2.2f, 9f));
            UnityEngine.Object.DestroyImmediate(root);

            root = new GameObject("PropArtPreview2");
            var rock = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Resources/Chunks/mat_blackrock.mat");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(root.transform, false);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(30f, 1f, 30f);
            if (rock != null) floor.GetComponent<MeshRenderer>().sharedMaterial = rock;
            Place(root.transform, PropDir + "/counter.prefab", new Vector3(-3.2f, 0f, 1f), new Vector3(0f, 200f, 0f), 1f);
            Place(root.transform, PropDir + "/lantern.prefab", new Vector3(-0.9f, 0f, 1.2f), new Vector3(0f, 160f, 0f), 1f);
            Place(root.transform, PropDir + "/elevator.prefab", new Vector3(1.2f, 0f, 1.6f), new Vector3(0f, 25f, 0f), 1f);
            Place(root.transform, PropDir + "/heartstone.prefab", new Vector3(3.6f, 0f, 1f), Vector3.zero, 1f);
            Shoot(new Vector3(0f, 1.7f, -5.2f), new Vector3(0f, 1.3f, 1f), 55f, outBase + "-props.png", new Vector4(0f, 2.2f, -4f, 16f));
            UnityEngine.Object.DestroyImmediate(root);

            root = new GameObject("PropArtPreview3");
            floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(root.transform, false);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(40f, 1f, 30f);
            if (rock != null) floor.GetComponent<MeshRenderer>().sharedMaterial = rock;
            string[] bases = { "counter_first", "counter", "counter_crystal", "counter_deep" };
            for (int i = 0; i < bases.Length; i++) Place(root.transform, PropDir + "/" + bases[i] + ".prefab", new Vector3((i - 1.5f) * 3.6f, 0f, 1f), new Vector3(0f, 180f, 0f), 1f);
            Place(root.transform, PropDir + "/lantern_crystal.prefab", new Vector3(3.3f, 0f, 0.2f), new Vector3(0f, 160f, 0f), 1f);
            Place(root.transform, PropDir + "/lantern_deep.prefab", new Vector3(7.3f, 0f, 0.2f), new Vector3(0f, 160f, 0f), 1f);
            Shoot(new Vector3(0f, 2.0f, -8.5f), new Vector3(0f, 1.3f, 1f), 60f, outBase + "-bases.png", new Vector4(0f, 3f, -5f, 22f));
            UnityEngine.Object.DestroyImmediate(root);
        }

        static void Shoot(Vector3 from, Vector3 to, float fov, string path, Vector4 lamp)
        {
            var camGo = new GameObject("PreviewCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.transform.position = from;
            cam.transform.rotation = Quaternion.LookRotation(to - from);
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.012f, 0.012f, 0.018f);
            Shader.SetGlobalFloat("_UgMode", 1f);
            Shader.SetGlobalVector("_UgLamp", lamp);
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
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Shader.SetGlobalFloat("_UgMode", 0f);
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            Debug.Log("[PropArt] preview " + path);
        }
    }
}
