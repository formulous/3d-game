using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Game.Gameplay;
using Game.Systems;
using Game.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    public sealed class UgShowcase : MonoBehaviour
    {
        public const string Arg = "-ugShowcase";
        public const string OutArg = "-ugShowcaseOut";
        public const int PerPage = 5;
        public const float Distance = 3.6f;
        public const float Spacing = 1.6f;

        public static bool Active => Array.IndexOf(Environment.GetCommandLineArgs(), Arg) >= 0;

        string outDir;
        readonly List<GameObject> shown = new List<GameObject>();
        Text caption;
        GameObject captionCanvas;
        MaterialPropertyBlock block;

        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, OutArg);
            outDir = i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.Combine(Application.temporaryCachePath, "showcase");
            Directory.CreateDirectory(outDir);
            block = new MaterialPropertyBlock();
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            for (var i = 0; i < 30; i++) yield return null;
            var app = UgApp.Instance;
            var game = app != null ? app.Game : null;
            if (game == null)
            {
                Debug.Log("[UgShowcase] no game");
                Application.Quit(1);
                yield break;
            }
            var hud = app.Ui.transform.Find("HudCanvas");
            if (hud != null) hud.gameObject.SetActive(false);
            BuildCaption();
            var minerals = new List<MineralDef>(game.Balance.minerals);
            minerals.Sort((a, b) => a.IsOre == b.IsOre ? a.tier.CompareTo(b.tier) : a.IsOre ? 1 : -1);
            Debug.Log($"[UgShowcase] minerals {minerals.Count}");

            var firstId = game.Balance.underground.firstAreaId;
            var cavernId = game.Balance.underground.cavern.id;
            var scenes = new[] { ("tunnel", firstId, 40f), ("cavern", cavernId, 40f) };
            var total = 0;
            foreach (var (label, areaId, depth) in scenes)
            {
                if (!game.Hooks.TeleportToDepth(areaId, depth))
                {
                    Debug.Log($"[UgShowcase] teleport failed {label}");
                    continue;
                }
                for (var i = 0; i < 10; i++) yield return null;
                var stand = game.Player.Position;
                game.Player.Teleport(stand, 0f, 2f);
                ClearPocket(game, stand);
                for (var i = 0; i < 30; i++) yield return null;
                var pages = (minerals.Count + PerPage - 1) / PerPage;
                for (var page = 0; page < pages; page++)
                {
                    Show(game, minerals, page * PerPage);
                    for (var i = 0; i < 6; i++) yield return null;
                    var name = $"{label}-{page + 1:00}";
                    var path = Path.Combine(outDir, name + ".png");
                    var ok = OffscreenCapture.Preferred ? OffscreenCapture.Save(path) : SaveScreen(path);
                    total += ok ? 1 : 0;
                    Debug.Log($"[UgShowcase] {name} {(ok ? "ok" : "failed")} {caption.text.Replace("\n", " ")}");
                }
            }
            Clear();
            Debug.Log($"[UgShowcase] done {total} captures -> {outDir}");
            Application.Quit(total > 0 ? 0 : 1);
        }

        static bool SaveScreen(string path)
        {
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Destroy(texture);
            return true;
        }

        void ClearPocket(UgGame game, Vector3 stand)
        {
            if (!game.MapCellOf(stand, out var cx, out var cz)) return;
            var y = Mathf.RoundToInt(stand.y / Mathf.Max(0.01f, game.MapCellSize));
            for (var dz = 0; dz <= 6; dz++)
            {
                game.Hooks.Dig(new Vector3Int(cx - 5, y, cz + dz), new Vector3Int(cx + 5, y, cz + dz));
                game.Hooks.Dig(new Vector3Int(cx - 5, y + 2, cz + dz), new Vector3Int(cx + 5, y + 2, cz + dz));
            }
        }

        void Show(UgGame game, List<MineralDef> minerals, int start)
        {
            Clear();
            var cam = game.Player.Camera.transform;
            var forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            var right = Vector3.Cross(Vector3.up, forward);
            var center = cam.position + forward * Distance + Vector3.up * 0.15f;
            var names = new List<string>();
            var count = Mathf.Min(PerPage, minerals.Count - start);
            for (var i = 0; i < count; i++)
            {
                var mineral = minerals[start + i];
                var offset = (i - (count - 1) * 0.5f) * Spacing;
                var position = center + right * offset;
                shown.Add(Build(mineral, position, Quaternion.LookRotation(forward) * Quaternion.Euler(0f, 20f, 0f)));
                names.Add($"{mineral.name}({mineral.id}{(string.IsNullOrEmpty(mineral.shape) ? "" : "·" + mineral.shape)})");
            }
            caption.text = string.Join("    ", names);
        }

        GameObject Build(MineralDef mineral, Vector3 position, Quaternion rotation)
        {
            var look = ChunkLook.For(mineral);
            GameObject go;
            if (look != null && look.mesh != null && look.material != null)
            {
                go = new GameObject("Show_" + mineral.id);
                go.AddComponent<MeshFilter>().sharedMesh = look.mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = look.material;
                block.Clear();
                block.SetVector(ChunkLook.AnchorId, new Vector4(position.x, position.y, position.z, 1f));
                renderer.SetPropertyBlock(block);
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Show_" + mineral.id;
                Destroy(go.GetComponent<Collider>());
                var color = mineral.Color;
                go.GetComponent<MeshRenderer>().sharedMaterial = mineral.HasFleck ? Graybox.Get(color, mineral.FleckColor, mineral.fleckAmount) : Graybox.Get(color);
                go.transform.localScale = Vector3.one * 0.97f;
            }
            go.transform.SetPositionAndRotation(position, rotation);
            return go;
        }

        void Clear()
        {
            foreach (var go in shown)
            {
                if (go != null) Destroy(go);
            }
            shown.Clear();
        }

        void BuildCaption()
        {
            var canvas = UiKit.CreateCanvas("ShowcaseCanvas", transform, 50);
            captionCanvas = canvas.gameObject;
            caption = UiKit.Outlined(UiKit.Text("Caption", canvas.transform, "", 26, TextAnchor.LowerCenter, UiKit.TextColor));
            UiKit.Place(caption.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1860f, 80f));
        }

        void OnDestroy()
        {
            Clear();
            if (captionCanvas != null) Destroy(captionCanvas);
        }
    }
}
