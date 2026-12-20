using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Game.Gameplay;
using Game.Systems;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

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
            yield return RockTunnels("k-rock");
            yield return Finds("m-find", true);
            yield return BreachWall("i-breach-wall");
            yield return Cavern("b-cavern");
            yield return BaseViews("l-base");
            yield return Effects("f-fx");

            yield return Recipes("g-recipe", app);
            yield return RealCharge("h-charge");
            yield return Swings("j-swing");
            yield return BreachFloor("i-breach-floor");

            if (game.SectorCount > 1 && game.Hooks.EnterSector(1))
            {
                yield return Wait(30);
                yield return Wide("c-crystal-wide", game.Ug.firstAreaId, game.Zones.Count > 2 ? game.Zones[2].top + 12f : 124f);
                yield return Geode("c-crystal-geode");
                yield return Finds("m-find", false);
                game.Hooks.TeleportToCavern();
                yield return Wait(20);
                yield return BaseViews("l-base");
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
                yield return HeartStages("e-heart-stage");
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

        public static readonly int[] SwingFrames = { 0, 2, 5, 8, 12, 18, 30, 45, 60 };
        public static readonly int[] BreachFrames = { 0, 1, 2, 3, 5, 8, 12, 18, 30 };

        IEnumerator Frames(string name, int[] frames)
        {
            var last = frames[frames.Length - 1];
            var next = 0;
            for (var f = 0; f <= last; f++)
            {
                if (f == frames[next])
                {
                    yield return Shot($"{name}-{f:00}");
                    next++;
                }
                else yield return null;
            }
        }

        void OnlyTool(string family, int tier)
        {
            game.Hooks.SetToolTier(family, tier);
            if (family != "pickaxe") game.Hooks.SetToolTier("pickaxe", 1);
            foreach (var f in new[] { "charge", "drill" }) if (f != family) game.Hooks.SetToolTier(f, 0);
            if (family == "pickaxe") game.Hooks.SetToolTier("pickaxe", tier);
        }

        bool StrikeUntil(Chunk chunk, Func<bool> done, int max = 60)
        {
            for (var i = 0; i < max && !done(); i++)
            {
                if (chunk == null || chunk.IsBroken) return done();
                if (game.Hooks.Strike(chunk) == HitResult.Bounce && i == 0)
                {
                    foreach (var family in new[] { "drill", "charge" })
                    {
                        OnlyTool(family, 5);
                        if (game.Hooks.Strike(chunk) != HitResult.Bounce) break;
                    }
                }
            }
            return done();
        }

        public static readonly int[] HeartFrames = { 0, 5, 12, 30, 60 };

        IEnumerator HeartStages(string label)
        {
            var heart = game.Field.ChunkAt(game.World.heartCell);
            if (heart == null) { Log($"{label}: no heartstone chunk"); yield break; }
            game.Player.LookAt(game.HeartstonePosition);
            Lock(game.Player.Position);
            OnlyTool("charge", 5);
            yield return Wait(10);
            var stage = 0;
            var stages = 5;
            Action<int, int, Vector3> onStage = (s, n, p) => { stage = s; stages = n; };
            game.HeartStage += onStage;
            Time.captureDeltaTime = FixedStep;
            var shotStage = 0;
            for (var i = 0; i < 400 && shotStage < stages; i++)
            {
                if (stage > shotStage)
                {
                    shotStage = stage;
                    if (shotStage < stages)
                    {
                        yield return Wait(3);
                        yield return Shot($"{label}-{shotStage}");
                        continue;
                    }
                    var last = HeartFrames[HeartFrames.Length - 1];
                    for (var f = 0; f <= last; f++)
                    {
                        if (Array.IndexOf(HeartFrames, f) >= 0) yield return Shot($"{label}-{shotStage}-{f:00}");
                        else yield return null;
                    }
                    continue;
                }
                if (heart.IsBroken) break;
                var r = game.Hooks.Strike(heart);
                if (r == HitResult.Bounce)
                {
                    foreach (var family in new[] { "drill", "charge" })
                    {
                        OnlyTool(family, 5);
                        if (game.Hooks.Strike(heart) != HitResult.Bounce) break;
                    }
                }
                yield return Wait(6);
            }
            Time.captureDeltaTime = 0f;
            game.HeartStage -= onStage;
            locked = false;
            Log($"{label} stages {shotStage}/{stages} broken {heart.IsBroken}");
        }

        IEnumerator BreachWall(string label)
        {
            if (game.StrongWallOpenedAt >= 0f)
            {
                Log("breach wall: already open");
                failed++;
                yield break;
            }
            var world = game.World;
            var start = game.Hooks.StartColumn();
            var x = start.x;
            var y = start.y;
            var last = world.wallBand.yMax - 1;
            game.Hooks.Dig(new Vector3Int(x, y, world.wallBand.yMin - 1), new Vector3Int(x, y, last - 1));
            game.Hooks.Dig(new Vector3Int(x - 1, y, last - 3), new Vector3Int(x + 1, y, last - 1));
            yield return Wait(10);
            var opened = game.StrongWallOpenedAt >= 0f;
            if (opened)
            {
                Log("breach wall: opened by digging");
                failed++;
                yield break;
            }
            var target = new Vector3Int(x, y, last);
            var stand = game.StandPoint(x, y, last - 1) + new Vector3(0f, 0f, -1f);
            game.Player.Teleport(stand, 0f, 0f);
            game.Player.LookAt(game.Field.CellCenter(target));
            yield return Wait(5);
            var chunk = game.Field.ChunkAt(target) ?? game.AimInfo.chunk;
            OnlyTool("pickaxe", 5);
            var before = Counted("wall_breach");
            Time.captureDeltaTime = FixedStep;
            var ok = StrikeUntil(chunk, () => game.StrongWallOpenedAt >= 0f);
            yield return Frames(label, BreachFrames);
            Time.captureDeltaTime = 0f;
            Log($"breach wall opened={ok} fx={Counted("wall_breach") - before} tool={game.Progress.CurrentTool?.id} at {UgApp.Instance?.FxBinding?.LastBreachPoint} target {game.Field.CellCenter(target)} screen {FxSignals.ScreenCount} spill {FxSignals.SpillCount} banner '{UgApp.Instance?.Ui.Banner.Current}'");
            if (!ok) failed++;
            OnlyTool("pickaxe", 5);
        }

        IEnumerator BreachFloor(string label)
        {
            var world = game.World;
            if (world.pitRadius <= 0 || game.StrongFloorOpenedAt >= 0f)
            {
                Log("breach floor: no plate or already open");
                yield break;
            }
            var x = world.pitCenter.x;
            var z = world.pitCenter.y;
            for (var y = world.cavernLimit + 1; y < world.plateTop + 3; y += 2) game.Hooks.Dig(new Vector3Int(x, y, z), new Vector3Int(x, y, z));
            game.Hooks.Dig(new Vector3Int(x - 4, world.cavernLimit + 1, z - 3), new Vector3Int(x + 3, world.cavernLimit + 7, z + 3));
            yield return Wait(10);
            if (game.StrongFloorOpenedAt >= 0f)
            {
                Log("breach floor: opened by digging");
                failed++;
                yield break;
            }
            var target = new Vector3Int(x, world.cavernLimit, z);
            var chunk = game.Field.ChunkAt(target) ?? game.AimInfo.chunk;
            game.Player.Teleport(game.Field.CellCenter(target) + new Vector3(-1.6f, 3.2f, 0f), 90f, 60f);
            game.Player.LookAt(game.Field.CellCenter(target));
            Log($"breach floor view eye {game.Player.EyePosition} target {game.Field.CellCenter(target)} aim {game.AimInfo.chunk?.Position}");
            OnlyTool("pickaxe", 5);
            var before = Counted("floor_breach");
            Time.captureDeltaTime = FixedStep;
            var ok = StrikeUntil(chunk, () => game.StrongFloorOpenedAt >= 0f);
            yield return Frames(label, BreachFrames);
            Time.captureDeltaTime = 0f;
            Log($"breach floor opened={ok} fx={Counted("floor_breach") - before} tool={game.Progress.CurrentTool?.id} at {UgApp.Instance?.FxBinding?.LastBreachPoint} target {game.Field.CellCenter(target)} screen {FxSignals.ScreenCount} spill {FxSignals.SpillCount} banner '{UgApp.Instance?.Ui.Banner.Current}'");
            if (!ok) failed++;
            OnlyTool("pickaxe", 5);
        }

        int Counted(string id)
        {
            var app = UgApp.Instance;
            return app != null && app.FxBinding != null && app.FxBinding.Counts.TryGetValue(id, out var n) ? n : 0;
        }

        Mouse tourMouse;

        void SetMine(bool pressed)
        {
            if (tourMouse == null) tourMouse = InputSystem.AddDevice<Mouse>("TourMouse");
            var state = new MouseState();
            if (pressed) state = state.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(tourMouse, state);
        }

        IEnumerator Swings(string label)
        {
            game.Hooks.TeleportToDepth(game.Ug.firstAreaId, 48f);
            yield return Wait(15);
            var stand = game.Player.Position;
            if (game.MapCellOf(stand, out var cx, out var cz))
            {
                var y = Mathf.RoundToInt((stand.y - 0.1f) / Mathf.Max(0.01f, game.MapCellSize));
                game.Hooks.Dig(new Vector3Int(cx, y, cz), new Vector3Int(cx, y, cz + 2));
                stand = game.StandPoint(cx, y, cz + 1);
            }
            foreach (var family in new[] { "pickaxe", "drill", "charge" })
            {
                OnlyTool(family, family == "charge" ? 3 : 5);
                yield return Wait(5);
                var target = FindChunk(c => true, 3.2f);
                if (target == null) { Log($"swing {family}: no chunk"); continue; }
                Aim(stand, target);
                yield return Wait(3);
                var hits = Counted("drill_stream") + Counted("charge_blast");
                Time.captureDeltaTime = FixedStep;
                SetMine(true);
                if (family == "drill") yield return Burst($"{label}-{family}");
                else
                {
                    yield return Frames($"{label}-{family}", SwingFrames);
                }
                SetMine(false);
                Time.captureDeltaTime = 0f;
                if (family == "charge") Log($"charge planted {UgApp.Instance?.ToolView?.Planted} marker at {UgApp.Instance?.ToolView?.LastMarkerPosition}");
                Log($"swing {family} tool={game.Progress.CurrentTool?.id} fx={Counted("drill_stream") + Counted("charge_blast") - hits} view {UgApp.Instance?.ToolView?.Family} thrusts {UgApp.Instance?.ToolView?.ChargeThrusts} holder {UgApp.Instance?.ToolView?.HolderPosition}");
                yield return Wait(30);
            }
            if (tourMouse != null) { InputSystem.RemoveDevice(tourMouse); tourMouse = null; }
            OnlyTool("pickaxe", 5);
        }

        IEnumerator Geode(string label)
        {
            var geodes = game.World.geodes;
            if (geodes == null || geodes.Count == 0)
            {
                Log("geode: none");
                failed++;
                yield break;
            }
            var g = geodes[0];
            var cs = game.MapCellSize;
            var entrance = new Vector3Int(g.x - 7, g.y, g.z);
            game.Hooks.Dig(entrance, new Vector3Int(g.x - 2, g.y, g.z));
            game.Hooks.Dig(new Vector3Int(entrance.x, entrance.y, entrance.z - 1), new Vector3Int(entrance.x + 1, entrance.y, entrance.z + 1));
            yield return Wait(20);
            game.Player.Teleport(game.StandPoint(entrance.x, entrance.y, entrance.z), 90f, -4f);
            yield return Wait(15);
            Log($"{label} at {g} area {game.CurrentArea?.id} depth {game.PlayerDepth:0}m");
            yield return Pair(label + "-1", 90f);
            var inside = game.StandPoint(g.x - 4, g.y, g.z);
            game.Player.Teleport(inside, 90f, -12f);
            game.Player.LookAt(game.StandPoint(g.x, g.y, g.z) + Vector3.up * 1.4f);
            yield return Wait(10);
            yield return Pair(label + "-2", game.Player.Yaw);
            var side = game.StandPoint(g.x + 4, g.y, g.z + 1);
            game.Player.Teleport(side, 0f, -12f);
            game.Player.LookAt(game.StandPoint(g.x, g.y, g.z) + Vector3.up * 1.4f);
            yield return Wait(10);
            yield return Pair(label + "-3", game.Player.Yaw);
        }

        public static readonly string[] RockViews = { "hardrock", "blackrock", "ironrock" };
        public const int RockRun = 9;

        bool FindRockRun(string id, out Vector3Int start)
        {
            var field = game.Field;
            start = default;
            var best = 0;
            for (var y = field.Height - 6; y >= 3; y -= 2)
            {
                for (var x = 3; x < field.Width - 4; x += 3)
                {
                    for (var z = 3; z < field.Depth - RockRun - 3; z += 3)
                    {
                        var c = new Vector3Int(x, y, z);
                        var m = field.MineralAt(c);
                        if (m == null || m.id != id) continue;
                        var hits = 0;
                        var total = 0;
                        for (var dz = 0; dz < RockRun; dz += 2)
                        for (var dx = -2; dx <= 3; dx += 5)
                        for (var dy = -1; dy <= 3; dy += 2)
                        {
                            total++;
                            var n = field.MineralAt(new Vector3Int(x + dx, y + dy, z + dz));
                            if (n != null && n.id == id) hits++;
                        }
                        if (hits > best)
                        {
                            best = hits;
                            start = c;
                            if (hits >= total * 0.8f) return true;
                        }
                    }
                }
            }
            return best > 0;
        }

        IEnumerator RockTunnels(string label)
        {
            foreach (var id in RockViews)
            {
                if (!FindRockRun(id, out var c))
                {
                    Log($"{label}-{id}: not found");
                    continue;
                }
                game.Hooks.Dig(new Vector3Int(c.x, c.y, c.z), new Vector3Int(c.x + 1, c.y + 2, c.z + RockRun));
                yield return Wait(10);
                game.Player.Teleport(game.StandPoint(c.x, c.y, c.z), 0f, -4f);
                game.Player.LookAt(game.Field.CellCenter(new Vector3Int(c.x, c.y + 1, c.z + RockRun)));
                yield return Wait(15);
                Log($"{label}-{id} at {c} depth {game.PlayerDepth:0}m area {game.CurrentArea?.id}");
                yield return Pair($"{label}-{id}", game.Player.Yaw);
            }
        }

        public static readonly int[] OpenFrames = { 0, 2, 5, 8, 12, 18, 30 };

        bool locked;
        Vector3 lockPosition;
        float lockYaw;
        float lockPitch;

        void LateUpdate()
        {
            if (locked && game != null) game.Player.Teleport(lockPosition, lockYaw, lockPitch);
        }

        void Lock(Vector3 position)
        {
            lockPosition = position;
            lockYaw = game.Player.Yaw;
            lockPitch = game.Player.Pitch;
            locked = true;
        }

        IEnumerator Finds(string label, bool openFrames)
        {
            var done = new HashSet<string>();
            var framed = !openFrames;
            foreach (var pocket in game.World.pockets)
            {
                if (done.Contains(pocket.id)) continue;
                done.Add(pocket.id);
                var c = pocket.cell;
                var r = Mathf.CeilToInt(pocket.radius);
                var before = UgApp.Instance != null ? UgApp.Instance.Discoveries.Count : 0;
                Vector3 eye;
                Vector3 target = game.Field.CellCenter(c);
                if (pocket.open && pocket.id == "shaftvein")
                {
                    var face0 = new Vector3Int(c.x - r - 1, c.y, c.z);
                    game.Hooks.Dig(new Vector3Int(face0.x - 5, c.y, c.z), new Vector3Int(face0.x, c.y + 1, c.z));
                    eye = game.StandPoint(face0.x, c.y, c.z);
                }
                else if (pocket.open)
                {
                    var floor = c.y - Mathf.Max(0, r - 1);
                    var mouth = new Vector3Int(c.x - r, floor, c.z);
                    game.Hooks.Dig(new Vector3Int(mouth.x - 5, floor, c.z - 1), new Vector3Int(mouth.x + 1, floor + 2, c.z + 1));
                    eye = game.StandPoint(mouth.x - 2, floor, c.z);
                    target = game.Field.CellCenter(new Vector3Int(c.x, floor + 1, c.z));
                }
                else
                {
                    var core = game.Field.MineralAt(c);
                    var face = new Vector3Int(c.x - r, c.y, c.z);
                    for (var x = c.x - r - 3; x <= c.x; x++)
                    {
                        var m = game.Field.MineralAt(new Vector3Int(x, c.y, c.z));
                        if (core != null && m != null && m.id == core.id)
                        {
                            face = new Vector3Int(x - 1, c.y, c.z);
                            break;
                        }
                    }
                    var stand = new Vector3Int(face.x - 3, c.y, c.z);
                    game.Hooks.Dig(new Vector3Int(stand.x - 2, c.y, c.z), new Vector3Int(face.x - 1, c.y + 1, c.z));
                    yield return Wait(10);
                    var standPoint = game.StandPoint(stand.x, c.y, c.z);
                    game.Player.Teleport(standPoint, 90f, 0f);
                    game.Player.LookAt(game.Field.CellCenter(face));
                    yield return Wait(10);
                    var wall = game.Field.ChunkAt(face) ?? game.AimInfo.chunk;
                    if (!framed && wall != null)
                    {
                        framed = true;
                        OnlyTool("pickaxe", 5);
                        Lock(standPoint);
                        Time.captureDeltaTime = FixedStep;
                        var name = $"{label}-open-{pocket.id}";
                        yield return Shot($"{name}-00");
                        yield return null;
                        StrikeUntil(wall, () => !game.Field.IsSolid(face));
                        var last = OpenFrames[OpenFrames.Length - 1];
                        var next = 1;
                        for (var f = 2; f <= last + 2; f++)
                        {
                            if (next < OpenFrames.Length && f - 2 == OpenFrames[next])
                            {
                                yield return Shot($"{name}-{OpenFrames[next]:00}");
                                next++;
                            }
                            else yield return null;
                        }
                        Log($"{name} broke {!game.Field.IsSolid(face)} face {face}");
                        Time.captureDeltaTime = 0f;
                        locked = false;
                        OnlyTool("pickaxe", 5);
                    }
                    game.Hooks.Dig(face, new Vector3Int(face.x + 1, c.y + 1, c.z));
                    eye = standPoint;
                }
                yield return Wait(10);
                game.Player.Teleport(eye, 90f, 0f);
                game.Player.LookAt(target);
                Lock(eye);
                yield return Wait(15);
                var after = UgApp.Instance != null ? UgApp.Instance.Discoveries.Count : 0;
                Log($"{label}-{pocket.id} '{pocket.name}' at {c} r {pocket.radius} open {pocket.open} depth {game.PlayerDepth:0}m discovered {after - before} eye {eye}");
                yield return Pair($"{label}-{pocket.id}", game.Player.Yaw);
                locked = false;
                if (pocket.open && pocket.id != "shaftvein")
                {
                    var floorIn = c.y - Mathf.Max(0, r - 1);
                    var inside = game.StandPoint(c.x - r + 1, floorIn, c.z);
                    game.Player.Teleport(inside, 90f, 0f);
                    game.Player.LookAt(game.Field.CellCenter(c));
                    Lock(inside);
                    yield return Wait(15);
                    yield return Shot($"{label}-{pocket.id}-in");
                    locked = false;
                }
            }
            if (done.Count == 0) Log($"{label}: no pockets in sector {game.Sector}");
        }

        void LogParticles(string name)
        {
            var eye = game.Player.EyePosition;
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                if (ps.particleCount == 0) continue;
                var buffer = new ParticleSystem.Particle[ps.particleCount];
                var n = ps.GetParticles(buffer);
                var near = 0;
                var sum = Vector3.zero;
                for (var i = 0; i < n; i++)
                {
                    if ((buffer[i].position - eye).sqrMagnitude > 30f * 30f) continue;
                    near++;
                    sum += buffer[i].position;
                }
                if (near > 0) Log($"{name} particles {ps.transform.parent?.name}/{ps.name} near {near}/{n} center {sum / near} life {buffer[0].remainingLifetime:0.0}");
            }
        }

        IEnumerator BaseViews(string label)
        {
            var shown = 0;
            foreach (var info in game.Bases)
            {
                if (info.sector != game.Sector) continue;
                if (!game.MapCellOf(info.position, out var bx, out var bz)) continue;
                var by = Mathf.RoundToInt(info.position.y / Mathf.Max(0.01f, game.MapCellSize));
                var found = false;
                var stand = Vector3.zero;
                var customer = Vector3.Distance(info.position, game.World.counterPosition) < 1f ? game.World.startSpawn - info.position : Vector3.forward;
                customer.y = 0f;
                customer = customer.normalized;
                var side = Vector3.Cross(Vector3.up, customer);
                var chosen = "";
                var floating = false;
                foreach (var front in new[] { customer, side, -side })
                {
                    if (found) break;
                    foreach (var angle in new[] { 15f, -15f, 25f, -25f, 0f })
                    {
                        foreach (var distance in new[] { 4f, 4.5f, 3.5f, 5f, 3f })
                        {
                            var dir = Quaternion.Euler(0f, angle, 0f) * front;
                            var at = info.position + dir * distance;
                            if (!game.MapCellOf(at, out var fx, out var fz)) continue;
                            var cell = new Vector3Int(fx, by, fz);
                            if (game.Field.IsSolid(cell) || game.Field.IsSolid(cell + Vector3Int.up)) continue;
                            var floored = game.Field.IsSolid(cell + Vector3Int.down);
                            if (!floored && front != customer) continue;
                            stand = floored ? game.StandPoint(fx, by, fz) : new Vector3((fx + 0.5f) * game.MapCellSize, info.position.y + 0.05f, (fz + 0.5f) * game.MapCellSize);
                            floating = !floored;
                            found = true;
                            chosen = $"front {front} angle {angle} dist {distance}";
                            break;
                        }
                        if (found) break;
                    }
                }
                if (!found) foreach (var d in new[] { new Vector2Int(0, -4), new Vector2Int(4, 0), new Vector2Int(-4, 0), new Vector2Int(0, 4), new Vector2Int(3, -3), new Vector2Int(-3, 3) })
                {
                    var cell = new Vector3Int(bx + d.x, by, bz + d.y);
                    if (game.Field.IsSolid(cell) || game.Field.IsSolid(cell + Vector3Int.up)) continue;
                    stand = game.StandPoint(cell.x, cell.y, cell.z);
                    found = true;
                    break;
                }
                if (!found)
                {
                    var room = game.World.startRoom;
                    var cx = Mathf.RoundToInt(room.center.x);
                    var cz = Mathf.RoundToInt(room.center.y);
                    stand = game.StandPoint(cx, by, cz);
                }
                game.Player.Teleport(stand, 0f, 0f);
                game.Player.LookAt(info.position + Vector3.up * 1.1f);
                yield return Wait(20);
                var look = UgApp.Instance != null ? UgApp.Instance.Look : null;
                if (look != null && game.CurrentArea != null) look.SetZone(game.CurrentArea.id, true);
                yield return null;
                if (floating)
                {
                    game.Player.Teleport(stand, 0f, 0f);
                    game.Player.LookAt(info.position + Vector3.up * 1.1f);
                    yield return null;
                }
                var name = $"{label}-{game.Sector}-{info.id}";
                Log($"{name} '{info.name}' at {info.position} area {game.CurrentArea?.id} open {found} {chosen} customer {customer}");
                LogParticles(name);
                if (UgApp.Instance != null && UgApp.Instance.Fx != null) UgApp.Instance.Fx.ClearAll();
                yield return Pair(name, game.Player.Yaw);
                shown++;
            }
            if (shown == 0) Log($"{label}: no base in sector {game.Sector}");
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
