using System;
using System.Collections;
using System.IO;
using System.Linq;
using Game.Gameplay;
using Game.Systems;
using Game.UI;
using UnityEngine;

namespace Game.App
{
    public sealed class UgSmoke : MonoBehaviour
    {
        public const string Arg = "-ugSmoke";
        public const string OutArg = "-ugSmokeOut";
        public const string StageArg = "-ugSmokeStage";
        public const float TimeLimit = 120f;

        [Serializable]
        sealed class Expect
        {
            public int money;
            public string tool;
            public int bagTier;
            public int dugCells;
            public int bases;
            public float playSeconds;
            public int milestones;
            public int seen;
        }

        string outDir;
        int failures;
        bool finished;

        public static bool Active => Array.IndexOf(Environment.GetCommandLineArgs(), Arg) >= 0;

        static string ArgValue(string name, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : fallback;
        }

        void Start()
        {
            outDir = ArgValue(OutArg, Path.Combine(Application.persistentDataPath, "ugsmoke"));
            Directory.CreateDirectory(outDir);
            UiFocus.ControlsCursor = false;
            Application.logMessageReceived += OnLog;
            StartCoroutine(Run());
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
        }

        void OnLog(string message, string stack, LogType type)
        {
            if (finished || type != LogType.Exception) return;
            failures++;
            Debug.Log("[UgSmoke] FAIL exception " + message);
        }

        void Update()
        {
            if (!finished && Time.realtimeSinceStartup > TimeLimit)
            {
                failures++;
                Log("FAIL time limit");
                Finish();
            }
        }

        void Finish()
        {
            if (finished) return;
            finished = true;
            StopAllCoroutines();
            Log(failures == 0 ? "RESULT PASS" : $"RESULT FAIL {failures}");
            Application.Quit(failures == 0 ? 0 : 1);
        }

        IEnumerator Run()
        {
            var stage = ArgValue(StageArg, "1");
            var app = GetComponent<UgApp>();
            while (app.Game == null) yield return null;
            for (var i = 0; i < 30; i++) yield return null;
            Log($"stage {stage} save={SaveStore.FilePath} enabled={SaveStore.Enabled} fromSave={app.StartedFromSave} build={app.Game.BuildMs:0}ms chunks={app.Game.Field.Chunks.Count} views={app.Game.Field.ViewCount}");
            yield return Guard(stage == "old" ? StageOld(app) : stage == "2" ? Stage2(app) : Stage1(app));
            Finish();
        }

        IEnumerator StageOld(UgApp app)
        {
            Check(!app.StartedFromSave, "old save not continued");
            Check(app.OldSaveVersion > 0, "old save version detected " + app.OldSaveVersion);
            Check(app.Game.Progress.Money == 0, "fresh money " + app.Game.Progress.Money);
            app.OpenTitle();
            yield return null;
            Check(app.Ui.IsTitleOpen && app.Ui.Title.Info.Contains("이전 버전"), "title notice '" + app.Ui.Title.Info + "'");
            yield return Capture("old-save-title");
            app.CloseTitle();
            yield return null;
        }

        IEnumerator Guard(IEnumerator routine)
        {
            while (true)
            {
                object current;
                try
                {
                    if (!routine.MoveNext()) yield break;
                    current = routine.Current;
                }
                catch (Exception e)
                {
                    failures++;
                    Log("FAIL exception " + e);
                    yield break;
                }
                if (current is IEnumerator nested) yield return Guard(nested);
                else yield return current;
            }
        }

        IEnumerator Stage1(UgApp app)
        {
            var game = app.Game;
            var ui = app.Ui;
            Check(!app.StartedFromSave, "new game");
            Check(game.CurrentArea != null && game.CurrentArea.id == "first", "start in first zone: " + game.CurrentArea?.id);
            Check(game.Bases.Count >= 1 && game.NearestBase != null, "start base " + game.NearestBase?.name);
            Check(ui.Hud.CompassVisible, "base direction visible");
            Check(!game.NextGate(out _, out var gateName, out var gateOpen) || app.Markers.Any(m => m.Label == UgApp.GateMarkerLabel(gateName, gateOpen)), "gate marker " + gateName);
            Check(app.Look != null && app.Look.PostEnabled && app.Look.CurrentZone == game.CurrentArea.id, $"zone look '{app.Look?.CurrentZone}' file={app.Look?.FromFile} post={app.Look?.PostEnabled}");
            Check(ui.Depth.DepthLabel.StartsWith("지하 ") && ui.Depth.GoalLabel.Contains("300m"), $"depth gauge '{ui.Depth.DepthLabel}' goal '{ui.Depth.GoalLabel}' zones={ui.Depth.ZoneCount}");
            Check(game.Focus != null && game.Focus.kind == InteractKind.Shop, "shop focus in start room");
            yield return Measure("start room");
            yield return Capture("01-start-room");

            var room = game.World.startRoom;
            var cx = room.xMin + room.width / 2;
            var cz = room.yMin + room.height / 2;
            var endX = Mathf.Max(1, cx - 14);
            var removed = game.Hooks.Dig(new Vector3Int(cx, 0, cz), new Vector3Int(endX, 0, cz));
            Check(removed > 0 && game.CellAt(endX + 2, cz) == MapCell.Dug, $"dug tunnel removed={removed}");
            game.Player.Teleport(game.StandPoint(endX, game.StandY(endX, cz, game.World.zoneFloor + 1), cz), 90f, 0f);
            for (var i = 0; i < 20; i++) yield return null;
            yield return Capture("02-tunnel");

            var orePicked = 0;
            var pebblePicked = 0;
            Action<MineralDef> onPicked = m => { if (m != null && m.tier > 0) orePicked++; else pebblePicked++; };
            game.PiecePicked += onPicked;
            var deadline = Time.realtimeSinceStartup + 20f;
            var grade = game.Progress.CurrentTool.grade;
            var here = game.Player.Position;
            while (game.Bag.Weight <= 0f && Time.realtimeSinceStartup < deadline)
            {
                var target = game.Field.Chunks.Where(c => !c.IsBroken && c.HasView && c.mineral.hardness <= grade).OrderBy(c => (c.Position - here).sqrMagnitude).FirstOrDefault();
                if (target == null) break;
                for (var hit = 0; hit < 60 && !target.IsBroken; hit++)
                {
                    game.Hooks.Strike(target);
                    yield return null;
                }
                for (var i = 0; i < 20; i++) yield return null;
                game.Hooks.CollectAll();
            }
            Check(game.Bag.Weight > 0f, $"mined {game.Bag.Weight:0.00}kg");
            yield return null;
            game.PiecePicked -= onPicked;
            Check(ui.Hud.WeightText.Length > 0, "bag weight '" + ui.Hud.WeightText + "'");
            Check(UiSprites.BagFromResource, "bag silhouette from resource");
            if (orePicked > 0) Check(ui.Hud.PickupText.StartsWith("+"), $"ore notice '{ui.Hud.PickupText}' ore={orePicked} pebble={pebblePicked}");
            else Check(ui.Hud.PickupText.Length == 0, $"pebble silent '{ui.Hud.PickupText}' pebble={pebblePicked}");
            yield return Capture("03-mined");

            game.Hooks.TeleportToStrongWall();
            for (var i = 0; i < 30; i++) yield return null;
            Check(game.StrongWallFoundAt >= 0f, "strong wall found");
            Check(PlayClock.Milestones.Any(m => m.label == "강한 벽 발견"), "milestone wall found");
            yield return Capture("04-strong-wall");
            yield return OpenMapAndCapture(app, "05-map-tunnel");

            var glareBefore = ui.Glare.Count;
            game.Hooks.TeleportToCavern();
            var waitUntil = Time.realtimeSinceStartup + 5f;
            while (ui.Glare.Count == glareBefore && Time.realtimeSinceStartup < waitUntil) yield return null;
            Check(ui.Glare.Count > glareBefore, "glare on entering cavern");
            yield return null;
            yield return Capture("06a-glare");
            Log($"glare alpha at capture {ui.Glare.Alpha:0.00}");
            while (!game.CavernEntered && Time.realtimeSinceStartup < waitUntil) yield return null;
            Check(game.CavernEntered, "cavern entered");
            Check(app.Fx != null && app.Fx.RecipeCount > 0, "fx recipes " + app.Fx?.RecipeCount);
            Check(app.Scatter != null && app.Scatter.RubbleCount + app.Scatter.ScreeCount > 0, $"scatter rubble {app.Scatter?.RubbleCount} scree {app.Scatter?.ScreeCount}");
            Check(app.Look.CurrentZone == game.CurrentArea.id, "zone look follows area " + app.Look.CurrentZone);
            Check(ui.Banner.Showing && ui.Banner.Current.Length > 0, "region banner '" + ui.Banner.Current + "'");
            Check(ui.Moment.BarsCount > 0, "region letterbox " + ui.Moment.BarsCount);
            Check(ui.Banner.CurrentSubtitle.StartsWith("지하 ") && ui.Banner.CurrentSubtitle.EndsWith("m"), "region depth subtitle '" + ui.Banner.CurrentSubtitle + "'");
            Check(app.LastSaveReason == "area", "autosave on area " + app.LastSaveReason);
            Check(game.Bases.Count(b => b.active) >= 2, "cavern base active");
            for (var i = 0; i < 70; i++) yield return null;
            yield return Capture("06-region-name");
            yield return Measure("cavern");
            yield return Capture("07-cavern");
            yield return OpenMapAndCapture(app, "08-map-cavern");
            int cavernCells = 0, cavernSeen = 0;
            for (var z = 0; z < game.MapDepth; z++)
            {
                for (var x = 0; x < game.MapWidth; x++)
                {
                    if (game.CellAt(x, z) != MapCell.Cavern) continue;
                    cavernCells++;
                    if (app.IsSeen(x, z)) cavernSeen++;
                }
            }
            Check(cavernSeen > 0 && cavernSeen < cavernCells, $"map cavern seen {cavernSeen}/{cavernCells}");
            var recordsBefore = app.DepthRecords;
            var deep = game.MaxDepth + 12f;
            Check(game.Hooks.TeleportToDepth(game.Balance.underground.cavern.id, deep), $"teleport to depth {deep:0}m");
            for (var i = 0; i < 90; i++) yield return null;
            Check(app.DepthRecords > recordsBefore && app.MaxDepth >= deep - 2f, $"depth record toast {app.DepthRecords} max {app.MaxDepth:0}m player {app.PlayerDepth:0}m");
            Check(ui.Depth.PulseCount > 0, "depth record pulse " + ui.Depth.PulseCount);
            Check(app.Ui.Depth.DepthLabel == $"지하 {Mathf.Round(app.PlayerDepth):0}m", "depth gauge follows " + app.Ui.Depth.DepthLabel);
            yield return Capture("08a-deep");
            var returnTarget = game.NearestBase;
            var returnsBefore = app.ReturnCount;
            Check(returnTarget != null && app.ReturnToBase(returnTarget), "return to base " + returnTarget?.name);
            for (var i = 0; i < 120 && app.ReturnCount == returnsBefore; i++) yield return null;
            for (var i = 0; i < 30 && ScreenFader.IsTransitioning; i++) yield return null;
            Check(app.ReturnCount > returnsBefore && returnTarget != null && Vector3.Distance(game.Player.Position, returnTarget.position) < 8f, $"returned near {returnTarget?.name} count={app.ReturnCount}");

            var cavernBase = game.Bases.Where(b => b.active).OrderByDescending(b => (b.position - game.World.startSpawn).sqrMagnitude).First();
            Check(game.Hooks.TeleportToBase(cavernBase.id), "teleport to " + cavernBase.name);
            for (var i = 0; i < 20; i++) yield return null;
            Check(game.Focus != null && game.Focus.kind == InteractKind.Shop, "shop focus at cavern base");
            yield return Capture("09-cavern-base");
            game.Hooks.TeleportToStart();
            for (var i = 0; i < 20; i++) yield return null;
            Check(app.LastSaveReason == "base", "autosave on arriving start base " + app.LastSaveReason);
            game.Hooks.TeleportToBase(cavernBase.id);
            for (var i = 0; i < 20; i++) yield return null;
            var shopWatch = System.Diagnostics.Stopwatch.StartNew();
            ui.OpenShop(new UgShopSource(game));
            Canvas.ForceUpdateCanvases();
            var shopMs = shopWatch.Elapsed.TotalMilliseconds;
            yield return null;
            yield return null;
            Log($"shop open {shopMs:0.0}ms next frame {FrameStats.LastFrameMs:0.0}ms");
            Check(shopMs < 33.0, $"shop open under 33ms ({shopMs:0.0}ms)");
            Check(ui.Shop.BagText.Contains(ui.Hud.WeightText), $"shop weight matches hud ('{ui.Shop.BagText}' / '{ui.Hud.WeightText}')");
            yield return Capture("10-shop");
            var before = game.Progress.Money;
            Check(ui.Shop.Press(ShopView.SellAllButton), "sell");
            Check(game.Progress.Money >= before && game.Bag.Weight <= 0.0001f, $"sold money {before} -> {game.Progress.Money}");
            game.Hooks.SetMoney(game.Progress.Money + 5000);
            ui.Shop.Refresh();
            var first = ui.Shop.Entries.FirstOrDefault(e => e.State == ShopEntryState.Available);
            shopWatch.Restart();
            Check(first.Id != null && ui.Shop.Press(ShopView.BuyButtonPrefix + first.Id), "buy " + first.Title);
            Canvas.ForceUpdateCanvases();
            Log($"shop buy total {shopWatch.Elapsed.TotalMilliseconds:0.0}ms purchase {ui.Shop.LastActionMs:0.0}ms refresh {ui.Shop.LastRefreshMs:0.0}ms");
            yield return null;
            Check(ui.Toasts.Count > 0 && ui.Toasts.LastTitle.Length > 0, "purchase toast '" + ui.Toasts.LastTitle + "'");
            Check(ui.Toasts.LastIcon.Length > 0, "purchase toast icon '" + ui.Toasts.LastIcon + "'");
            Check(ui.Moment.FlashCount > 0, "purchase flash " + ui.Moment.FlashCount);
            Log("purchase detail '" + app.LastPurchaseDetail + "'");
            Check(ui.Shop.Entries.Count(e => UiSkin.Icon(e.Icon) != null) == ui.Shop.Entries.Count, $"shop icons {ui.Shop.Entries.Count(e => UiSkin.Icon(e.Icon) != null)}/{ui.Shop.Entries.Count} missing " + string.Join(",", ui.Shop.Entries.Where(e => UiSkin.Icon(e.Icon) == null).Select(e => e.Id + "=" + e.Icon)));
            yield return Capture("11-shop-bought");
            ui.CloseShop();
            yield return null;
            Check(app.LastSaveReason == "shop", "autosave on shop close");

            game.Hooks.SetGearTier("shop", 1);
            Check(app.OpenPortableShop() && ui.Shop.SellOnly && !ui.Shop.ElevatorShown, "portable shop sell only");
            yield return null;
            ui.CloseShop();
            yield return null;
            game.Hooks.SetGearTier("detector", 1);
            for (var i = 0; i < 40; i++) yield return null;
            Log($"detector hits {app.DetectedCount}");
            game.Hooks.SetGearTier("elevator", 1);
            game.Hooks.TeleportToBase(cavernBase.id);
            for (var i = 0; i < 20; i++) yield return null;
            Check(app.ElevatorAvailable, "elevator available with two bases");
            app.OpenElevator();
            yield return null;
            Check(ui.IsElevatorOpen && ui.Elevator.StopCount >= 2, "elevator stops " + ui.Elevator.StopCount);
            yield return Capture("11a-elevator");
            var startBase = game.Bases.Where(b => b.id != cavernBase.id && b.sector == game.Sector).OrderBy(b => (b.position - game.World.startSpawn).sqrMagnitude).FirstOrDefault();
            Check(startBase != null && app.Travel(startBase.id) && !ui.IsElevatorOpen, "elevator travel to " + startBase?.name);
            for (var i = 0; i < 20; i++) yield return null;
            Check(startBase != null && Vector3.Distance(game.Player.Position, startBase.position) < 8f, "arrived " + startBase?.name);

            ui.OpenPause();
            yield return Capture("12-pause");
            ui.ClosePause();

            Check(!ui.IsTitleOpen, "no title in auto run");
            app.TriggerEnding();
            yield return null;
            Check(ui.IsEndingOpen && app.EndingCount == 1, "ending open");
            for (var i = 0; i < 30; i++) yield return null;
            Check(ui.Ending.LitCount > 0 || ui.Ending.OpenCount == 0, $"ending light spreading {ui.Ending.LitCount}/{ui.Ending.OpenCount}");
            ui.Ending.Skip();
            for (var i = 0; i < 70; i++) yield return null;
            Check(ui.Ending.StatsShown && ui.Ending.LitCount == ui.Ending.OpenCount, $"ending stats lit {ui.Ending.LitCount}/{ui.Ending.OpenCount}");
            Check(ui.Ending.StatsText.Contains("가장 깊이") && ui.Ending.StatsText.Contains("판 덩어리"), "ending record");
            Check(ui.Ending.ShadeAlpha >= HudConfig.Current.endingShadeAlpha - 0.01f, $"ending text shade {ui.Ending.ShadeAlpha:0.00}");
            yield return Capture("12a-ending");
            Check(ui.Ending.Press(EndingView.TitleButton), "ending to title");
            yield return null;
            Check(!ui.IsEndingOpen && ui.IsTitleOpen, "title after ending");
            yield return Capture("12b-title");
            Check(ui.Title.Press(TitleView.ContinueButton), "title continue");
            yield return null;
            Check(!ui.IsTitleOpen && !UiFocus.IsAnyOpen, "title closed");
            app.TriggerEnding();
            yield return null;
            Check(ui.IsEndingOpen && app.EndingCount == 2, "second ending open");
            ui.Ending.Skip();
            yield return null;
            Check(ui.Ending.Press(EndingView.ContinueButton), "ending keep digging");
            for (var i = 0; i < 3; i++) yield return null;
            Check(!ui.IsEndingOpen && !UiFocus.IsAnyOpen && Time.timeScale > 0f && GameInput.Mine != null && GameInput.Mine.enabled, $"back to digging scale {Time.timeScale} mine {GameInput.Mine?.enabled}");
            var digTarget = game.Field.Chunks.FirstOrDefault(c => !c.IsBroken && game.Field.IsExposed(c) && (c.Position - game.Player.Position).sqrMagnitude < 25f);
            if (digTarget != null) game.Hooks.Strike(digTarget);
            Check(game == app.Game, "same game after keep digging");
            yield return Capture("12c-keep-digging");
            Check(app.Tips != null && app.Tips.Shown > 0, $"tips shown {app.Tips?.Shown} seen {string.Join(",", app.Tips?.Seen ?? new string[0])}");
            Check(ui.Pause.Controls.Contains("R 길게"), "pause controls list");
            Check(app.Save("smoke"), "save");
            Log($"save world {SaveStore.LastFileBytes}B {SaveStore.LastWriteMs:0.0}ms");
            var expect = new Expect
            {
                money = game.Progress.Money,
                tool = game.Progress.CurrentTool.id,
                bagTier = game.Progress.BagTier,
                dugCells = DugCells(game),
                bases = game.Bases.Count(b => b.active),
                playSeconds = PlayClock.Seconds,
                milestones = PlayClock.Milestones.Count,
                seen = app.SeenCount
            };
            File.WriteAllText(Path.Combine(outDir, "expect.json"), JsonUtility.ToJson(expect, true));
            Log("expect " + JsonUtility.ToJson(expect));
        }

        IEnumerator Stage2(UgApp app)
        {
            var game = app.Game;
            var expect = JsonUtility.FromJson<Expect>(File.ReadAllText(Path.Combine(outDir, "expect.json")));
            Check(app.StartedFromSave, "continued from save");
            Check(app.DugRestored, "dug restored");
            Check(game.Progress.Money == expect.money, $"money {game.Progress.Money} == {expect.money}");
            Check(game.Progress.CurrentTool.id == expect.tool, $"tool {game.Progress.CurrentTool.id} == {expect.tool}");
            Check(game.Progress.BagTier == expect.bagTier, $"bag tier {game.Progress.BagTier} == {expect.bagTier}");
            var dug = DugCells(game);
            Check(dug == expect.dugCells, $"dug cells {dug} == {expect.dugCells}");
            Check(game.CavernEntered, "cavern entered kept");
            Check(game.Bases.Count(b => b.active) == expect.bases, $"bases {game.Bases.Count(b => b.active)} == {expect.bases}");
            Check(PlayClock.Seconds >= expect.playSeconds - 0.5f, $"play time {PlayClock.Seconds:0.0} >= {expect.playSeconds:0.0}");
            Check(PlayClock.Milestones.Count == expect.milestones, $"milestones {PlayClock.Milestones.Count} == {expect.milestones}");
            Check(!app.Ui.Banner.Showing, "no banner on continue");
            Check(app.SeenRestored && app.SeenCount >= expect.seen, $"seen restored {app.SeenCount} >= {expect.seen}");
            yield return Capture("13-continued");
            yield return OpenMapAndCapture(app, "14-map-continued");

            app.Ui.OpenPause();
            yield return null;
            app.Ui.Pause.Press(PauseView.RestartButton);
            app.Ui.Pause.Press(PauseView.RestartButton);
            for (var i = 0; i < 10; i++) yield return null;
            Check(app.Game != null && app.Game != game && !app.StartedFromSave, "restart made new game");
            Check(!app.Game.CavernEntered && DugCells(app.Game) < expect.dugCells, "restart reset world");
            Check(!app.Ui.IsPaused && !UiFocus.IsAnyOpen, "restart closed menus");
            yield return Capture("15-restarted");
            var restarted = app.Game;
            app.Game.Hooks.SetMoney(777);
            app.OpenTitle();
            yield return null;
            Check(app.Ui.IsTitleOpen, "title for new game");
            app.Ui.Title.Press(TitleView.NewGameButton);
            app.Ui.Title.Press(TitleView.NewGameButton);
            for (var i = 0; i < 10; i++) yield return null;
            Check(app.Game != null && app.Game != restarted && app.Game.Progress.Money != 777 && !app.Ui.IsTitleOpen && !UiFocus.IsAnyOpen, $"title new game money {app.Game?.Progress.Money}");
            Check(app.Tips != null && app.Tips.HasSeen("mine"), "tips remembered across new game");
            yield return Capture("16-new-game");
        }

        static int DugCells(UgGame game)
        {
            var cells = new byte[game.MapWidth * game.MapDepth];
            game.CopyMap(cells);
            return cells.Count(c => c == (byte)MapCell.Dug);
        }

        IEnumerator OpenMapAndCapture(UgApp app, string name)
        {
            var ui = app.Ui;
            ui.CloseAll();
            var started = Time.realtimeSinceStartup;
            app.OpenMap();
            Log($"map open {(Time.realtimeSinceStartup - started) * 1000f:0.0}ms builds={app.MapBuildCount}");
            yield return null;
            Check(ui.IsMapOpen && !ui.Hud.AimVisible, "map open, aim hidden");
            Check(ui.Map.Legend.Contains("지하"), "map depth legend '" + ui.Map.Legend + "'");
            Check(UgGame.Instance.Zones.Count == 0 || ui.Map.ZoneLegend.Contains(UgGame.Instance.Zones[0].name), "map zone legend '" + ui.Map.ZoneLegend + "'");
            Check(ui.Map.IconPointCount > 0, "map icons " + ui.Map.IconPointCount);
            yield return Capture(name);
            ui.CloseMap();
            yield return null;
        }

        IEnumerator Measure(string label)
        {
            for (var i = 0; i < 10; i++) yield return null;
            FrameStats.Reset();
            var end = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < end) yield return null;
            Log($"perf {label}: avg {FrameStats.AverageFps:0} fps {FrameStats.AverageFrameMs:0.0}ms worst {FrameStats.WorstFrameMsSinceReset:0.0}ms views {UgGame.Instance.Field.ViewCount}");
        }

        void Check(bool ok, string name)
        {
            if (!ok) failures++;
            Log((ok ? "ok   " : "FAIL ") + name);
        }

        static void Log(string message)
        {
            Debug.Log("[UgSmoke] " + message);
        }

        IEnumerator Capture(string name)
        {
            for (var i = 0; i < 3; i++) yield return null;
            if (OffscreenCapture.Preferred)
            {
                var ok = OffscreenCapture.Save(Path.Combine(outDir, name + ".png"));
                Log($"capture {name} offscreen {(ok ? "ok" : "failed " + OffscreenCapture.LastError)} {OffscreenCapture.LastMs:0.0}ms");
                yield break;
            }
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(outDir, name + ".png"), texture.EncodeToPNG());
            Destroy(texture);
        }
    }
}
