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

            yield return Recipes("g-recipe", app);
            yield return RealCharge("h-charge");

            if (game.SectorCount > 1 && game.Hooks.EnterSector(1))
            {
                yield return Wait(30);
                yield return Wide("c-crystal-wide", game.Ug.firstAreaId, game.Zones.Count > 2 ? game.Zones[2].top + 12f : 124f);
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

        public static readonly int[] BurstFrames = { 0, 1, 2, 3, 5, 8, 12, 18 };
        public const float FixedStep = 1f / 60f;

        IEnumerator Burst(string name)
        {
            var last = BurstFrames[BurstFrames.Length - 1];
            var next = 0;
            for (var f = 0; f <= last; f++)
            {
                if (f == BurstFrames[next])
                {
                    yield return Shot($"{name}-{f:00}");
                    next++;
                }
                else
                {
                    yield return null;
                }
            }
        }

        Chunk FindChunk(Func<Chunk, bool> match, float radius)
        {
            var here = game.Player.EyePosition;
            Chunk best = null;
            var bestD = radius * radius;
            foreach (var c in game.Field.Chunks)
            {
                if (c.IsBroken || c.IsFalling || !c.HasView || !game.Field.IsExposed(c) || !match(c)) continue;
                var d = (c.Position - here).sqrMagnitude;
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        void Aim(Vector3 stand, Chunk chunk)
        {
            game.Player.Teleport(stand, 0f, 0f);
            game.Player.LookAt(chunk.Position);
        }

        IEnumerator Effects(string label)
        {
            game.Hooks.TeleportToDepth(game.Ug.firstAreaId, 40f);
            yield return Wait(20);
            var stand = game.Player.Position;
            if (game.MapCellOf(stand, out var cx, out var cz))
            {
                var y = Mathf.RoundToInt((stand.y - 0.1f) / Mathf.Max(0.01f, game.MapCellSize));
                game.Hooks.Dig(new Vector3Int(cx, y, cz), new Vector3Int(cx, y, cz + 3));
                stand = game.StandPoint(cx, y, cz + 1);
            }
            yield return Wait(20);
            Time.captureDeltaTime = FixedStep;
            game.Hooks.SetToolTier("pickaxe", 1);
            var grade = game.Progress.CurrentTool.grade;

            var soft = FindChunk(c => c.mineral.hardness <= grade && !c.mineral.IsOre, 3.2f);
            if (soft != null)
            {
                Aim(stand, soft);
                yield return null;
                game.Hooks.Strike(soft);
                yield return Burst(label + "-hit");
                var n = 0;
                while (!soft.IsBroken && n++ < 40) game.Hooks.Strike(soft);
                if (!soft.IsBroken) Log("fx soft chunk not broken");
                yield return Burst(label + "-break");
            }
            else
            {
                Log("fx no breakable chunk");
                failed++;
            }

            var hard = FindChunk(c => c.mineral.hardness > grade, 3.2f);
            if (hard != null)
            {
                Aim(stand, hard);
                yield return null;
                var result = game.Hooks.Strike(hard);
                Log($"fx bounce on {hard.mineral.id} result={result}");
                yield return Burst(label + "-bounce");
            }
            else
            {
                Log("fx no hard chunk");
                failed++;
            }

            game.Hooks.SetToolTier("pickaxe", 5);
            var ore = FindChunk(c => c.mineral.IsOre, 3.2f) ?? FindChunk(c => true, 3.2f);
            if (ore != null)
            {
                Aim(stand, ore);
                yield return null;
                var before = game.Bag.Weight;
                var n = 0;
                while (!ore.IsBroken && n++ < 40) game.Hooks.Strike(ore);
                game.Player.LookAt(ore.Position + Vector3.down * 0.9f);
                yield return Wait(24);
                yield return Burst(label + "-pickup");
                Log($"fx pickup {ore.mineral.id} bag {before:0.##} -> {game.Bag.Weight:0.##}");
            }
            Time.captureDeltaTime = 0f;
        }

        IEnumerator Wide(string label, string areaId, float depth)
        {
            if (!game.Hooks.TeleportToDepth(areaId, depth))
            {
                Log($"{label} teleport failed");
                failed++;
                yield break;
            }
            yield return Wait(15);
            var stand = game.Player.Position;
            if (!game.MapCellOf(stand, out var cx, out var cz)) yield break;
            var y = Mathf.RoundToInt((stand.y - 0.1f) / Mathf.Max(0.01f, game.MapCellSize));
            for (var dy = 0; dy <= 4; dy += 2)
            {
                for (var dz = 0; dz <= 16; dz++) game.Hooks.Dig(new Vector3Int(cx - 8, y + dy, cz + dz), new Vector3Int(cx + 8, y + dy, cz + dz));
            }
            yield return Wait(30);
            Log($"{label} area {game.CurrentArea?.id} depth {game.PlayerDepth:0}m");
            var cs = game.MapCellSize;
            var corner = game.StandPoint(cx - 7, y, cz);
            game.Player.Teleport(corner + Vector3.up * 2.5f * cs, 35f, 14f);
            yield return Wait(10);
            yield return Pair(label + "-1", 35f);
            var far = game.StandPoint(cx + 7, y, cz + 16);
            game.Player.Teleport(far + Vector3.up * 2.5f * cs, 215f, 10f);
            yield return Wait(10);
            yield return Pair(label + "-2", 215f);
        }

        IEnumerator Recipes(string label, UgApp app)
        {
            var fx = app.FxBinding;
            if (fx == null || app.Fx == null || app.Fx.RecipeCount == 0)
            {
                Log("no fx recipes");
                failed++;
                yield break;
            }
            game.Hooks.TeleportToCavern();
            yield return Wait(30);
            var cam = game.Player.Camera.transform;
            game.Player.Teleport(game.Player.Position, 0f, 0f);
            yield return Wait(5);
            var rock = new Color(0.55f, 0.48f, 0.4f);
            var mineral = new Color(0.9f, 0.55f, 0.25f);
            var front = cam.position + cam.forward * 5f + Vector3.down * 0.8f;
            var toEye = (cam.position - front).normalized;
            var next = fx.NextZoneColor(1);
            Time.captureDeltaTime = FixedStep;
            var shots = new (string id, int tier, float scale, Vector3 at, Vector3 normal)[]
            {
                ("charge_blast", 1, 1.6f, front, toEye),
                ("collapse_curtain", 1, 1.5f, front, Vector3.up),
                ("wall_breach", 1, 1f, front + cam.forward * 2f, toEye),
                ("floor_breach", 1, 1f, front + Vector3.down * 0.5f, Vector3.up),
                ("pickup", 1, 1f, cam.position + cam.forward * 0.9f - cam.up * 0.25f, -cam.forward),
                ("pickup", 4, 1f, cam.position + cam.forward * 0.9f - cam.up * 0.25f, -cam.forward),
            };
            foreach (var shot in shots)
            {
                var ok = fx.Play(shot.id, shot.at, shot.normal, rock, mineral, shot.scale, shot.tier, next);
                if (!ok) { Log($"fx {shot.id} missing"); failed++; continue; }
                yield return Burst($"{label}-{shot.id}{(shot.id == "pickup" ? "-t" + shot.tier : "")}");
                yield return Wait(150);
            }
            var drillAt = cam.position + cam.forward * 1.6f;
            var last = BurstFrames[BurstFrames.Length - 1];
            var nextShot = 0;
            for (var f = 0; f <= last; f++)
            {
                app.Fx.PlayRepeating("drill_stream", drillAt, -cam.forward, rock, rock);
                if (f == BurstFrames[nextShot])
                {
                    yield return Shot($"{label}-drill_stream-{f:00}");
                    nextShot++;
                }
                else yield return null;
            }
            Time.captureDeltaTime = 0f;
            Log($"fx recipes {app.Fx.RecipeCount} systems {app.Fx.SystemCount} plays {app.Fx.PlayCount} avoid skipped {app.Fx.AvoidSkipped} killed {app.Fx.AvoidKilled}");
        }

        IEnumerator RealCharge(string label)
        {
            var app = UgApp.Instance;
            game.Hooks.SetToolTier("drill", 5);
            game.Hooks.SetToolTier("charge", 5);
            game.Hooks.TeleportToCavern();
            yield return Wait(30);
            var target = FindChunk(c => true, 8f);
            if (target == null)
            {
                Log("real charge: no chunk");
                yield break;
            }
            game.Player.LookAt(target.Position);
            yield return Wait(3);
            var before = app.FxBinding.Counts.TryGetValue("charge_blast", out var b) ? b : 0;
            Time.captureDeltaTime = FixedStep;
            game.Hooks.StrikeAimed();
            yield return Burst(label);
            Time.captureDeltaTime = 0f;
            var after = app.FxBinding.Counts.TryGetValue("charge_blast", out var a) ? a : 0;
            var curtains = app.FxBinding.Counts.TryGetValue("collapse_curtain", out var cc) ? cc : 0;
            Log($"real charge blast {after - before} curtain {curtains} tool {game.Progress.CurrentTool?.id}");
            game.Hooks.SetToolTier("charge", 0);
            game.Hooks.SetToolTier("drill", 0);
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
