using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Game.Gameplay;
using Game.Systems;
using UnityEngine;

namespace Game.App
{
    public sealed class UgTour : MonoBehaviour
    {
        public const string Arg = "-ugTour";
        public const string OutArg = "-ugTourOut";

        public static bool Active => Array.IndexOf(Environment.GetCommandLineArgs(), Arg) >= 0;

        string outDir;
        UgGame game;
        int total;
        int failed;
        readonly List<Renderer> toolRenderers = new List<Renderer>();

        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, OutArg);
            outDir = i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.Combine(Application.temporaryCachePath, "tour");
            Directory.CreateDirectory(outDir);
            StartCoroutine(Run());
        }

        IEnumerator Wait(int frames)
        {
            for (var i = 0; i < frames; i++) yield return null;
        }

        IEnumerator Run()
        {
            yield return Wait(30);
            var app = UgApp.Instance;
            game = app != null ? app.Game : null;
            if (game == null)
            {
                Debug.Log("[UgTour] no game");
                Application.Quit(1);
                yield break;
            }
            var hud = app.Ui.transform.Find("HudCanvas");
            if (hud != null) hud.gameObject.SetActive(false);
            game.Hooks.SetToolTier("pickaxe", 5);

            yield return Zone("a-first", 0, game.Ug.firstAreaId, 42f, false, true);
            yield return Cavern("b-cavern");
            yield return Effects("f-fx");

            if (game.SectorCount > 1 && game.Hooks.EnterSector(1))
            {
                yield return Wait(30);
                yield return Zone("c-crystal", 1, game.Ug.firstAreaId, game.Zones.Count > 2 ? game.Zones[2].top + 8f : 120f, true, true);
                yield return Zone("d-deep", 1, game.Ug.cavern.id, game.Zones.Count > 3 ? game.Zones[3].top + 8f : 220f, true, true);
            }
            else
            {
                Log("sector B not available");
            }
            if (game.Hooks.TeleportToHeartstone())
            {
                yield return Wait(30);
                yield return Pair("e-heart-1", 0f);
                yield return Pair("e-heart-2", 180f);
            }
            else
            {
                Log("heartstone not available");
            }
            Log($"done {total} captures failed {failed} -> {outDir}");
            Application.Quit(total > 0 ? 0 : 1);
        }

        void Log(string text)
        {
            Debug.Log("[UgTour] " + text);
        }

        IEnumerator Zone(string label, int sector, string areaId, float depth, bool overview, bool wall)
        {
            if (!game.Hooks.TeleportToDepth(areaId, depth))
            {
                Log($"{label} teleport failed {areaId} {depth:0}m");
                failed++;
                yield break;
            }
            yield return Wait(15);
            var stand = game.Player.Position;
            if (!game.MapCellOf(stand, out var cx, out var cz)) yield break;
            var y = Mathf.RoundToInt((stand.y - 0.1f) / Mathf.Max(0.01f, game.MapCellSize));
            game.Hooks.Dig(new Vector3Int(cx, y, cz), new Vector3Int(cx, y, cz + 14));
            game.Hooks.Dig(new Vector3Int(cx - 1, y, cz), new Vector3Int(cx + 1, y, cz + 1));
            yield return Wait(20);
            Log($"{label} area {game.CurrentArea?.id} depth {game.PlayerDepth:0}m");
            if (wall)
            {
                game.Player.Teleport(stand, 90f, 0f);
                yield return Wait(10);
                yield return Pair(label + "-wall-near", 90f);
                game.Player.Teleport(stand, 0f, 2f);
                yield return Wait(10);
                yield return Pair(label + "-wall-far", 0f);
            }
            if (overview)
            {
                game.Player.Teleport(stand + Vector3.forward * 7f, 180f, -8f);
                yield return Wait(10);
                yield return Pair(label + "-view", 180f);
            }
        }

        IEnumerator Cavern(string label)
        {
            game.Hooks.TeleportToCavern();
            yield return Wait(40);
            var p = game.Player.Position;
            Log($"{label} area {game.CurrentArea?.id} depth {game.PlayerDepth:0}m");
            game.Player.Teleport(p, 0f, -6f);
            yield return Wait(10);
            yield return Pair(label + "-view-1", 0f);
            game.Player.Teleport(p, 50f, 12f);
            yield return Wait(10);
            yield return Pair(label + "-view-2", 50f);
        }

        IEnumerator Effects(string label)
        {
            game.Hooks.TeleportToDepth(game.Ug.firstAreaId, 40f);
            yield return Wait(20);
            var p = game.Player.Position;
            var yaws = new[] { 0f, 90f, 180f, 270f };
            var found = false;
            foreach (var yaw in yaws)
            {
                game.Player.Teleport(p, yaw, 10f);
                yield return Wait(3);
                if (game.AimInfo.chunk != null) { found = true; break; }
            }
            if (!found)
            {
                Log("fx no chunk in aim");
                failed++;
                yield break;
            }
            game.Hooks.SetToolTier("pickaxe", 1);
            yield return Wait(2);
            game.Hooks.StrikeAimed();
            yield return Shot(label + "-hit-0");
            yield return Wait(2);
            yield return Shot(label + "-hit-2");
            var broke = false;
            for (var n = 0; n < 40 && !broke; n++)
            {
                var chunk = game.AimInfo.chunk;
                if (chunk == null) break;
                game.Hooks.StrikeAimed();
                broke = chunk.IsBroken;
                if (!broke) yield return Wait(2);
            }
            yield return Shot(label + "-break-0");
            yield return Wait(3);
            yield return Shot(label + "-break-3");
            yield return Wait(30);
            var before = game.Bag.Weight;
            game.Hooks.CollectAll();
            yield return Shot(label + "-pickup-0");
            yield return Wait(3);
            yield return Shot(label + "-pickup-3");
            Log($"fx broke={broke} bag {before:0.##} -> {game.Bag.Weight:0.##}");

            game.Hooks.TeleportToStrongWall();
            yield return Wait(20);
            game.Player.Teleport(game.Player.Position, 0f, 0f);
            yield return Wait(3);
            game.Hooks.StrikeAimed();
            yield return Shot(label + "-bounce-0");
            yield return Wait(3);
            yield return Shot(label + "-bounce-3");
            game.Hooks.SetToolTier("pickaxe", 5);
        }

        IEnumerator Pair(string name, float yaw)
        {
            yield return Shot(name);
            SetTool(false);
            yield return null;
            yield return Shot(name + "-notool");
            SetTool(true);
        }

        void SetTool(bool visible)
        {
            toolRenderers.Clear();
            var cam = game.Player.Camera;
            if (cam == null) return;
            cam.GetComponentsInChildren(true, toolRenderers);
            foreach (var r in toolRenderers) r.enabled = visible;
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var path = Path.Combine(outDir, name + ".png");
            var ok = OffscreenCapture.Preferred ? OffscreenCapture.Save(path) : SaveScreen(path);
            if (ok) total++; else failed++;
            Log($"{name} {(ok ? "ok" : "failed")}");
        }

        static bool SaveScreen(string path)
        {
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Destroy(texture);
            return true;
        }
    }
}
