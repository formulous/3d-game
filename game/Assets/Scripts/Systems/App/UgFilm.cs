using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Gameplay;
using Game.Systems;
using Game.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Game.App
{
    public sealed class UgFilm : MonoBehaviour
    {
        public const string Arg = "-ugFilm";
        public const string OutArg = "-ugFilmOut";
        public const int Fps = 30;
        public const int Width = 1280;
        public const int Height = 720;

        public static bool Active => Array.IndexOf(Environment.GetCommandLineArgs(), Arg) >= 0;

        UgApp app;
        UgGame game;
        string outDir;
        int part = 1;
        bool recording;
        int frames;
        int failed;
        Keyboard keyboard;
        Mouse mouse;
        readonly HashSet<Key> keys = new HashSet<Key>();
        bool mine;
        bool dirty = true;
        Key tap = Key.None;

        PlayerController P => game.Player;
        float Recorded => frames / (float)Fps;
        const float Step = 1f / Fps;

        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, Arg);
            if (i >= 0 && i + 1 < args.Length) int.TryParse(args[i + 1], out part);
            var o = Array.IndexOf(args, OutArg);
            outDir = o >= 0 && o + 1 < args.Length ? args[o + 1] : Path.Combine(Application.temporaryCachePath, "film");
            Directory.CreateDirectory(outDir);
            keyboard = InputSystem.AddDevice<Keyboard>("FilmKeyboard");
            mouse = InputSystem.AddDevice<Mouse>("FilmMouse");
            Time.captureFramerate = Fps;
            StartCoroutine(Run());
            StartCoroutine(Capture());
        }

        void OnDestroy()
        {
            Time.captureFramerate = 0;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
        }

        void LateUpdate()
        {
            if (keyboard == null || (!dirty && tap == Key.None)) return;
            var list = new List<Key>(keys);
            var hadTap = tap != Key.None;
            if (hadTap) list.Add(tap);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(list.ToArray()));
            var state = new MouseState();
            if (mine) state = state.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(mouse, state);
            tap = Key.None;
            dirty = hadTap;
        }

        void Hold(Key key, bool on)
        {
            if (on ? keys.Add(key) : keys.Remove(key)) dirty = true;
        }

        void Mine(bool on)
        {
            if (mine == on) return;
            mine = on;
            dirty = true;
        }

        void Tap(Key key)
        {
            tap = key;
        }

        void Release()
        {
            keys.Clear();
            mine = false;
            dirty = true;
        }

        IEnumerator Capture()
        {
            var wait = new WaitForEndOfFrame();
            while (true)
            {
                yield return wait;
                if (!recording) continue;
                var texture = OffscreenCapture.Render(Width, Height);
                if (texture == null)
                {
                    failed++;
                    continue;
                }
                File.WriteAllBytes(Path.Combine(outDir, $"f{frames:00000}.jpg"), texture.EncodeToJPG(92));
                Destroy(texture);
                frames++;
                if (Recorded > 75f)
                {
                    Log($"watchdog stop frames {frames}");
                    Application.Quit(1);
                }
            }
        }

        IEnumerator Wait(int count)
        {
            for (var i = 0; i < count; i++) yield return null;
        }

        IEnumerator Seconds(float seconds)
        {
            for (var t = 0f; t < seconds; t += Step) yield return null;
        }

        void Log(string text)
        {
            Debug.Log("[UgFilm] " + text);
        }

        IEnumerator Run()
        {
            yield return Wait(40);
            app = UgApp.Instance;
            game = app != null ? app.Game : null;
            if (game == null)
            {
                Log("no game");
                Application.Quit(1);
                yield break;
            }
            foreach (var view in FindObjectsByType<FpsView>(FindObjectsInactive.Include, FindObjectsSortMode.None)) view.gameObject.SetActive(false);
            IEnumerator scene = null;
            switch (part)
            {
                case 1: scene = StartRoom(); break;
                case 2: scene = Breach(); break;
                case 3: scene = Drill(); break;
                case 4: scene = Charge(); break;
                case 5: scene = Crystal(); break;
                case 6: scene = Deep(); break;
                case 7: scene = Heart(); break;
            }
            if (scene != null) yield return scene;
            Release();
            yield return null;
            recording = false;
            Log($"done part {part} frames {frames} failed {failed} seconds {Recorded:0.0} -> {outDir}");
            Application.Quit(frames > 0 ? 0 : 1);
        }

        void OnlyTool(string family, int tier)
        {
            foreach (var f in new[] { "charge", "drill" }) game.Hooks.SetToolTier(f, f == family ? tier : 0);
            game.Hooks.SetToolTier("pickaxe", family == "pickaxe" ? tier : 5);
            if (part >= 3) game.Hooks.SetBagTier(8);
        }

        void TurnTo(float yaw, float pitch, float speed)
        {
            var dt = Step;
            var error = Mathf.Abs(Mathf.DeltaAngle(P.Yaw, yaw));
            var step = Mathf.Min(speed * dt, Mathf.Max(error * (1f - Mathf.Exp(-7f * dt)), 10f * dt));
            var y = Mathf.MoveTowardsAngle(P.Yaw, yaw, step);
            var p = Mathf.MoveTowards(P.Pitch, pitch, Mathf.Max(Mathf.Abs(pitch - P.Pitch) * (1f - Mathf.Exp(-7f * dt)), 8f * dt));
            P.LookAt(P.EyePosition + Quaternion.Euler(p, y, 0f) * Vector3.forward * 10f);
        }

        static void Angles(Vector3 from, Vector3 to, out float yaw, out float pitch)
        {
            var d = to - from;
            yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            pitch = d.sqrMagnitude < 1e-4f ? 0f : -Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        void Turn(Vector3 point, float speed)
        {
            Angles(P.EyePosition, point, out var yaw, out var pitch);
            TurnTo(yaw, pitch, speed);
        }

        IEnumerator Pan(float yaw, float pitch, float seconds)
        {
            for (var t = 0f; t < seconds; t += Step)
            {
                TurnTo(yaw, pitch, 70f);
                yield return null;
            }
        }

        IEnumerator LookAt(Vector3 point, float seconds)
        {
            for (var t = 0f; t < seconds; t += Step)
            {
                Turn(point, 120f);
                yield return null;
            }
        }

        IEnumerator WalkTo(Vector3 target, float stop, float timeout, float pitch = 0f, bool sprint = false)
        {
            var stuck = 0f;
            var last = P.Position;
            for (var t = 0f; t < timeout; t += Step)
            {
                var flat = target - P.Position;
                flat.y = 0f;
                if (flat.magnitude <= stop) break;
                var yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
                TurnTo(yaw, pitch, 150f);
                var facing = Mathf.Abs(Mathf.DeltaAngle(P.Yaw, yaw)) < 35f;
                Hold(Key.W, facing);
                Hold(Key.LeftShift, sprint && facing);
                if ((P.Position - last).sqrMagnitude > 0.01f)
                {
                    last = P.Position;
                    stuck = 0f;
                }
                else if (facing)
                {
                    stuck += Step;
                    if (stuck > 0.5f)
                    {
                        Tap(Key.Space);
                        stuck = -0.5f;
                    }
                }
                yield return null;
            }
            Hold(Key.W, false);
            Hold(Key.LeftShift, false);
        }

        IEnumerator Backpedal(Vector3 look, float seconds)
        {
            Hold(Key.S, true);
            for (var t = 0f; t < seconds; t += Step)
            {
                Turn(look, 120f);
                yield return null;
            }
            Hold(Key.S, false);
        }

        Chunk FindChunk(Func<Chunk, bool> match, float radius, Vector3 from)
        {
            Chunk best = null;
            var bestD = radius * radius;
            foreach (var c in game.Field.Chunks)
            {
                if (c.IsBroken || c.IsFalling || !c.HasView || !game.Field.IsExposed(c) || !match(c)) continue;
                var d = (c.Position - from).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = c;
                }
            }
            return best;
        }

        bool Mineable(Chunk c)
        {
            var tool = game.Progress.CurrentTool;
            return tool != null && c.mineral.hardness <= tool.grade && c.mineral.id != "heartstone";
        }

        IEnumerator MineChunk(Chunk c, float timeout)
        {
            if (c == null) yield break;
            var tool = game.Progress.CurrentTool;
            var reach = tool != null ? tool.reach : 3f;
            var flat = c.Position - P.Position;
            flat.y = 0f;
            if (flat.magnitude > reach - 0.5f)
            {
                Angles(P.EyePosition, c.Position, out _, out var pitch);
                yield return WalkTo(c.Position, Mathf.Max(1.4f, reach - 0.9f), timeout * 0.6f, Mathf.Clamp(pitch, -30f, 45f));
            }
            for (var t = 0f; t < timeout && !c.IsBroken && !c.IsFalling; t += Step)
            {
                Turn(c.Position, 160f);
                var aimed = game.AimInfo.chunk;
                Mine(aimed == c || (t > 0.8f && aimed != null && Mineable(aimed)));
                Hold(Key.W, aimed == null && t > 0.5f);
                yield return null;
            }
            Mine(false);
            Hold(Key.W, false);
        }

        IEnumerator HoldMine(float seconds, Func<Vector3> aim, bool walk)
        {
            for (var t = 0f; t < seconds; t += Step)
            {
                if (aim != null) Turn(aim(), 90f);
                Mine(true);
                Hold(Key.W, walk);
                yield return null;
            }
            Mine(false);
            Hold(Key.W, false);
        }

        BaseInfo NearestBase()
        {
            BaseInfo best = null;
            var bestD = float.MaxValue;
            foreach (var b in game.Bases)
            {
                if (!b.active) continue;
                var d = (b.position - P.Position).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = b;
                }
            }
            return best;
        }

        Vector3Int Cell(Vector3 position)
        {
            var cs = game.MapCellSize;
            return new Vector3Int(Mathf.FloorToInt(position.x / cs), Mathf.RoundToInt((position.y - 0.1f) / cs), Mathf.FloorToInt(position.z / cs));
        }

        IEnumerator StartRoom()
        {
            OnlyTool("pickaxe", 1);
            game.Hooks.SetMoney(1250);
            yield return Wait(30);
            recording = true;
            yield return Pan(P.Yaw + 35f, 4f, 1.2f);
            var mined = 0;
            for (var i = 0; i < 8 && mined < 3 && Recorded < 22f; i++)
            {
                var c = FindChunk(x => x.mineral.IsOre && Mineable(x), 18f, P.EyePosition) ?? FindChunk(Mineable, 6f, P.EyePosition);
                if (c == null) break;
                var ore = c.mineral.IsOre;
                yield return MineChunk(c, 8f);
                if (!c.IsBroken) continue;
                if (ore) mined++;
                yield return WalkTo(c.Position, 0.6f, 1.6f, 30f);
                yield return Seconds(0.6f);
            }
            Log($"start room mined ore {mined} bag {game.Bag.Weight:0.0} at {Recorded:0.0}s");
            var shop = NearestBase();
            if (shop != null)
            {
                yield return WalkTo(shop.position, 1.0f, 10f, 8f);
                for (var t = 0f; t < 2f && !game.AtShop; t += Step)
                {
                    Hold(Key.W, true);
                    yield return null;
                }
                Hold(Key.W, false);
                Tap(Key.E);
                yield return Seconds(1.2f);
                Log($"shop open {app.Ui.IsShopOpen} at {Recorded:0.0}s");
                if (app.Ui.IsShopOpen)
                {
                    app.Ui.Shop.Press(ShopView.SellAllButton);
                    yield return Seconds(1.2f);
                    var price = 0;
                    foreach (var e in app.Ui.Shop.Entries) if (e.Id != null && e.Id.Contains("pickaxe")) price = e.Price;
                    if (price > 0 && game.Progress.Money < price)
                    {
                        Log($"money topped {game.Progress.Money} -> {price}");
                        game.Hooks.SetMoney(price + 40);
                    }
                    app.Ui.Shop.Refresh();
                    yield return Seconds(0.5f);
                    var entry = app.Ui.Shop.Entries.FirstOrDefault(e => e.Id != null && e.Id.Contains("pickaxe") && e.State == ShopEntryState.Available);
                    var bought = entry.Id != null && app.Ui.Shop.Press(ShopView.BuyButtonPrefix + entry.Id);
                    Log($"buy {entry.Id} {bought} tool {game.Progress.CurrentTool?.id}");
                    yield return Seconds(1.6f);
                    Tap(Key.E);
                    yield return Seconds(0.4f);
                    if (app.Ui.IsShopOpen) app.Ui.CloseShop();
                }
            }
            for (var i = 0; i < 6 && Recorded < 38f; i++)
            {
                var c = FindChunk(x => x.mineral.IsOre && Mineable(x), 14f, P.EyePosition) ?? FindChunk(Mineable, 8f, P.EyePosition);
                if (c == null) break;
                yield return MineChunk(c, 6f);
                if (c.IsBroken) yield return WalkTo(c.Position, 0.6f, 1.2f, 30f);
            }
        }

        IEnumerator Breach()
        {
            OnlyTool("pickaxe", 5);
            var w = game.World;
            var start = game.Hooks.StartColumn();
            int x = start.x, y = start.y;
            var lastRow = w.wallBand.yMax - 1;
            var open = lastRow - 2;
            game.Hooks.Dig(start, new Vector3Int(x, y, open));
            game.Hooks.Dig(new Vector3Int(x - 1, y, open - 2), new Vector3Int(x + 1, y, open));
            yield return Wait(10);
            P.Teleport(game.StandPoint(x, y, w.wallBand.yMin - 6), 0f, 0f);
            yield return Wait(20);
            recording = true;
            yield return WalkTo(game.StandPoint(x, y, open), 1.6f, 7f, 4f);
            for (var z = open + 1; z <= lastRow && game.StrongWallOpenedAt < 0f && Recorded < 26f; z++)
            {
                for (var dy = 1; dy >= 0 && game.StrongWallOpenedAt < 0f; dy--)
                {
                    var c = game.Field.ChunkAt(new Vector3Int(x, y + dy, z));
                    if (c != null && !c.IsBroken) yield return MineChunk(c, 8f);
                }
                if (game.StrongWallOpenedAt < 0f) yield return WalkTo(game.StandPoint(x, y, z), 1.8f, 1.5f, 4f);
            }
            Log($"breach wall opened {game.StrongWallOpenedAt >= 0f} at {Recorded:0.0}s");
            yield return Seconds(1.5f);
            var inside = game.StandPoint(x, w.surface[x, w.wallBand.yMax + 4], w.wallBand.yMax + 4);
            yield return WalkTo(inside, 1.0f, 8f, -6f);
            yield return Pan(P.Yaw - 45f, -14f, 2.2f);
            yield return Pan(P.Yaw + 90f, -8f, 3f);
            yield return Pan(P.Yaw - 45f, 0f, 1.5f);
        }

        IEnumerator Drill()
        {
            OnlyTool("drill", 3);
            game.Hooks.TeleportToDepth(game.Ug.firstAreaId, 34f);
            yield return Wait(20);
            var p = P.Position;
            var c = Cell(p);
            game.Hooks.Dig(new Vector3Int(c.x, c.y, c.z - 3), new Vector3Int(c.x, c.y, c.z));
            P.Teleport(game.StandPoint(c.x, c.y, c.z - 3), 0f, 0f);
            yield return Wait(20);
            recording = true;
            yield return Pan(0f, 6f, 1f);
            var ahead = P.EyePosition;
            yield return HoldMine(6f, () => new Vector3(ahead.x, ahead.y - 0.2f, P.EyePosition.z + 6f), true);
            yield return Seconds(0.4f);
            yield return HoldMine(3.5f, () => new Vector3(P.EyePosition.x + 6f, ahead.y + 0.3f, P.EyePosition.z + 2f), true);
            yield return HoldMine(3.5f, () => new Vector3(P.EyePosition.x - 3f, ahead.y - 0.4f, P.EyePosition.z + 6f), true);
            yield return Pan(P.Yaw + 160f, 0f, 1.5f);
        }

        Chunk BestPillar(Vector3 from, float radius, int minZ)
        {
            var field = game.Field;
            Chunk best = null;
            var bestScore = 0f;
            foreach (var c in field.Chunks.ToList())
            {
                if (c.IsBroken || c.IsFalling || !c.HasView || !field.IsExposed(c)) continue;
                var d = (c.Position - from).magnitude;
                if (d > radius || d < 4f) continue;
                if (Mathf.Abs(c.Position.y - from.y) > 2.5f || c.cell.z < minZ || !Mineable(c)) continue;
                var above = 0;
                for (var dy = 1; dy <= 8; dy++)
                {
                    var up = field.ChunkAt(c.cell + new Vector3Int(0, dy, 0));
                    if (up == null || up.IsBroken) break;
                    above++;
                }
                if (above < 4) continue;
                var score = above * 0.5f - d * 0.2f + 10f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }
            return best;
        }

        IEnumerator Blast(Chunk target, float back)
        {
            if (target == null) yield break;
            yield return WalkTo(target.Position, 2.4f, 5f, 0f);
            for (var t = 0f; t < 1.5f; t += Step)
            {
                Turn(target.Position, 160f);
                if (game.AimInfo.chunk != null && t > 0.3f) break;
                yield return null;
            }
            Mine(true);
            yield return Wait(3);
            Mine(false);
            yield return Backpedal(target.Position, back);
            yield return LookAt(target.Position + Vector3.up * 2.5f, 2.4f);
        }

        IEnumerator Charge()
        {
            OnlyTool("charge", 5);
            game.Hooks.TeleportToCavern();
            yield return Wait(40);
            var biggest = 0;
            Action<int> onCollapse = n => biggest = Mathf.Max(biggest, n);
            game.Collapsed += onCollapse;
            recording = true;
            var w = game.World;
            var minZ = w.wallBand.yMax + 5;
            var x = Cell(P.Position).x;
            yield return WalkTo(game.StandPoint(x, w.surface[x, minZ + 3], minZ + 3), 1.2f, 4f, -4f);
            for (var i = 0; i < 5 && Recorded < 22f; i++)
            {
                var target = BestPillar(P.Position, 34f, minZ);
                if (target == null) break;
                yield return Blast(target, 1.2f);
                yield return Seconds(0.4f);
            }
            game.Collapsed -= onCollapse;
            Log($"charge biggest collapse {biggest} at {Recorded:0.0}s");
        }

        IEnumerator Crystal()
        {
            if (!game.Hooks.EnterSector(1))
            {
                Log("crystal: no sector");
                yield break;
            }
            yield return Wait(40);
            OnlyTool("drill", 5);
            var geodes = game.World.geodes;
            if (geodes == null || geodes.Count == 0)
            {
                Log("crystal: no geode");
                yield break;
            }
            var g = geodes[0];
            var entrance = new Vector3Int(g.x - 12, g.y, g.z);
            game.Hooks.Dig(entrance, new Vector3Int(g.x - 5, g.y, g.z));
            yield return Wait(20);
            P.Teleport(game.StandPoint(entrance.x, entrance.y, entrance.z), 90f, 0f);
            yield return Wait(20);
            recording = true;
            yield return Pan(110f, -4f, 1.2f);
            yield return WalkTo(game.StandPoint(g.x - 5, g.y, g.z), 1.0f, 5f, -4f);
            var core = game.StandPoint(g.x, g.y, g.z);
            yield return HoldMine(3f, () => core + Vector3.up * 1.2f, true);
            yield return Seconds(0.5f);
            yield return LookAt(core + Vector3.up * 1.8f, 1.4f);
            yield return Pan(P.Yaw - 50f, -10f, 1.6f);
            yield return HoldMine(2.5f, () => core + new Vector3(0f, 1.5f, -2.5f), true);
            yield return Pan(P.Yaw + 100f, -6f, 2f);
            yield return HoldMine(2.5f, () => core + new Vector3(0f, 1f, 2.5f), true);
            yield return WalkTo(core, 1.2f, 2.5f, -10f);
            yield return Pan(P.Yaw + 160f, -8f, 3f);
            var first = g.x;
            Log($"crystal area {game.CurrentArea?.id} first {first} at {Recorded:0.0}s");
        }

        IEnumerator Deep()
        {
            if (!game.Hooks.EnterSector(1))
            {
                Log("deep: no sector");
                yield break;
            }
            yield return Wait(40);
            OnlyTool("charge", 3);
            var depth = game.Zones.Count > 3 ? game.Zones[3].top + 8f : 220f;
            if (!game.Hooks.TeleportToDepth(game.Ug.cavern.id, depth)) Log("deep: teleport failed");
            yield return Wait(20);
            var c = Cell(P.Position);
            game.Hooks.Dig(new Vector3Int(c.x, c.y, c.z), new Vector3Int(c.x, c.y, c.z + 9));
            game.Hooks.Dig(new Vector3Int(c.x - 1, c.y, c.z), new Vector3Int(c.x + 1, c.y, c.z + 1));
            yield return Wait(20);
            Log($"deep area {game.CurrentArea?.id} depth {game.PlayerDepth:0}m");
            recording = true;
            yield return Pan(-60f, -4f, 1.4f);
            yield return Pan(30f, 2f, 1.6f);
            yield return WalkTo(game.StandPoint(c.x, c.y, c.z + 8), 1.0f, 5f, 0f);
            for (var i = 0; i < 6 && Recorded < 19f; i++)
            {
                var target = FindChunk(x => x.mineral.IsOre && Mineable(x), 10f, P.EyePosition) ?? FindChunk(x => Mineable(x) && x.Position.z > P.EyePosition.z + 1f, 5f, P.EyePosition);
                if (target == null) break;
                yield return MineChunk(target, 3f);
                if (target.IsBroken && target.mineral.IsOre) yield return WalkTo(target.Position, 0.8f, 1.2f, 20f);
            }
        }

        IEnumerator Heart()
        {
            if (game.SectorCount > 1) game.Hooks.EnterSector(1);
            yield return Wait(40);
            if (!game.Hooks.TeleportToHeartstone())
            {
                Log("heart: none");
                yield break;
            }
            OnlyTool("charge", 5);
            yield return Wait(20);
            var heart = game.Field.ChunkAt(game.World.heartCell);
            if (heart == null)
            {
                Log("heart: no chunk");
                yield break;
            }
            var center = game.HeartstonePosition;
            var away = P.Position - center;
            away.y = 0f;
            var back = P.Position + away.normalized * 3.5f;
            P.Teleport(back, P.Yaw, 0f);
            yield return Wait(20);
            var stage = 0;
            var stages = 5;
            Action<int, int, Vector3> onStage = (s, n, at) =>
            {
                stage = s;
                stages = n;
                Log($"heart stage {s}/{n} at {Recorded:0.0}s");
            };
            game.HeartStage += onStage;
            recording = true;
            yield return LookAt(center, 1.6f);
            yield return WalkTo(center, 2.6f, 3f, 10f);
            var guard = 0f;
            while (!heart.IsBroken && guard < 40f)
            {
                var before = stage;
                for (var t = 0f; t < 0.8f; t += Step)
                {
                    Turn(center, 160f);
                    yield return null;
                }
                Mine(true);
                yield return Wait(4);
                Mine(false);
                for (var t = 0f; t < 1.4f && !heart.IsBroken; t += Step)
                {
                    Turn(center, 120f);
                    yield return null;
                }
                if (stage == before && !heart.IsBroken)
                {
                    var r = game.Hooks.Strike(heart);
                    Log($"heart assist strike {r} stage {stage}");
                    yield return Seconds(0.9f);
                }
                guard += 2.5f;
            }
            game.HeartStage -= onStage;
            Log($"heart broken {heart.IsBroken} stage {stage}/{stages} at {Recorded:0.0}s");
            for (var t = 0f; t < 6f && !app.Ui.IsEndingOpen; t += Step)
            {
                Turn(center + Vector3.up, 60f);
                yield return null;
            }
            Log($"ending open {app.Ui.IsEndingOpen} at {Recorded:0.0}s");
            yield return Seconds(9f);
        }
    }
}
