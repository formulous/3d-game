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
    public sealed class M1Smoke : MonoBehaviour
    {
        public const string Arg = "-m1Smoke";
        public const string OutArg = "-m1SmokeOut";
        public const string StageArg = "-m1SmokeStage";

        [Serializable]
        sealed class Expect
        {
            public int money;
            public string tool;
            public int bagTier;
            public string location;
            public float playSeconds;
            public int milestones;
        }

        string outDir;
        int failures;

        public static bool Active => Array.IndexOf(Environment.GetCommandLineArgs(), Arg) >= 0;

        static string ArgValue(string name, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : fallback;
        }

        IEnumerator Start()
        {
            outDir = ArgValue(OutArg, Path.Combine(Application.persistentDataPath, "m1smoke"));
            Directory.CreateDirectory(outDir);
            UiFocus.ControlsCursor = false;
            var stage = ArgValue(StageArg, "1");
            var app = GetComponent<M1App>();
            while (app.Game == null) yield return null;
            for (var i = 0; i < 30; i++) yield return null;
            Log($"stage {stage} save={SaveStore.FilePath} enabled={SaveStore.Enabled} fromSave={app.StartedFromSave}");
            if (stage == "2") yield return Stage2(app);
            else yield return Stage1(app);
            Log(failures == 0 ? "RESULT PASS" : $"RESULT FAIL {failures}");
            Application.Quit(failures == 0 ? 0 : 1);
        }

        IEnumerator Stage1(M1App app)
        {
            var game = app.Game;
            var ui = app.Ui;
            Check(!app.StartedFromSave, "new game");
            Check(ui.Hud.Location == game.Location.name && game.Location.kind == LocationKind.Outside, "start outside: " + game.Location.name);
            Check(ui.Hud.CompassVisible, "compass visible outside");
            yield return Measure("outside idle");
            yield return Capture("01-start");

            var mine = game.Sites.Where(s => s.kind == SiteKind.Mine && s.tierLabel == "1").OrderBy(s => (s.position - game.Player.Position).sqrMagnitude).FirstOrDefault();
            Check(mine != null, "tier1 mine exists");
            if (mine == null) yield break;
            game.Hooks.TeleportToEntrance(mine.id);
            for (var i = 0; i < 30; i++) yield return null;
            var focus = game.Focus;
            Log($"focus at entrance: {(focus != null ? focus.kind + " " + focus.prompt : "none")}, hud prompt '{ui.Hud.Prompt}'");
            yield return Capture("02-entrance");

            Check(app.EnterMine(mine.id), "enter request");
            Check(!ui.Hud.AimVisible || ScreenFader.IsTransitioning, "aim hidden in transition");
            while (ScreenFader.IsTransitioning) yield return null;
            Log($"enter swap {ScreenFader.LastSwapMs:0}ms total {ScreenFader.LastTotalMs:0}ms");
            Check(game.Location.kind == LocationKind.Mine && game.Location.mineId == mine.id, "inside mine");
            Check(!ui.Hud.CompassVisible, "compass hidden in mine");
            Check(app.LastSaveReason == "mine-enter", "autosave on enter");
            yield return Measure("mine idle");
            yield return Capture("03-mine");

            var room = game.Hooks.Room(mine.id);
            var deadline = Time.realtimeSinceStartup + 40f;
            while (game.Bag.Weight <= 0f && Time.realtimeSinceStartup < deadline)
            {
                var target = room.Chunks.FirstOrDefault(c => !c.IsBroken && c.mineral.value > 0 && c.mineral.hardness <= game.Progress.CurrentTool.grade);
                if (target == null) break;
                for (var hit = 0; hit < 60 && !target.IsBroken; hit++)
                {
                    game.Hooks.Strike(target);
                    yield return null;
                }
                for (var i = 0; i < 30; i++) yield return null;
                game.Hooks.CollectAll();
            }
            Check(game.Bag.Weight > 0f, $"mined {game.Bag.Weight}kg");

            yield return OpenMapAndCapture(ui, "04-map-in-mine");

            Check(app.ExitMine(), "exit request");
            while (ScreenFader.IsTransitioning) yield return null;
            Log($"exit swap {ScreenFader.LastSwapMs:0}ms total {ScreenFader.LastTotalMs:0}ms");
            Check(game.Location.kind == LocationKind.Outside, "back outside");
            Check(app.LastSaveReason == "mine-exit", "autosave on exit");

            game.Hooks.TeleportToVillage();
            for (var i = 0; i < 30; i++) yield return null;
            Log($"after village teleport: location={game.Location.name} lastSave={app.LastSaveReason}");
            yield return OpenMapAndCapture(ui, "05-map-outside");

            ui.OpenShop(new M1ShopSource(game));
            yield return null;
            yield return Capture("06-shop");
            Check(ui.Shop.Press(ShopView.SellAllButton), "sell");
            game.Hooks.SetMoney(game.Progress.Money + 5000);
            ui.Shop.Refresh();
            var first = ui.Shop.Entries.FirstOrDefault(e => e.State == ShopEntryState.Available);
            Check(first.Id != null && ui.Shop.Press(ShopView.BuyButtonPrefix + first.Id), "buy " + first.Title);
            yield return Capture("07-shop-bought");
            ui.CloseShop();
            yield return null;
            Check(app.LastSaveReason == "shop", "autosave on shop close");
            Check(PlayClock.Milestones.Count >= 2, "milestones " + PlayClock.Milestones.Count);

            ui.OpenPause();
            yield return Capture("08-pause");
            ui.ClosePause();

            Check(app.Save("smoke"), "save");
            var expect = new Expect
            {
                money = game.Progress.Money,
                tool = game.Progress.CurrentTool.id,
                bagTier = game.Progress.BagTier,
                location = game.Location.name,
                playSeconds = PlayClock.Seconds,
                milestones = PlayClock.Milestones.Count
            };
            File.WriteAllText(Path.Combine(outDir, "expect.json"), JsonUtility.ToJson(expect, true));
            Log("expect " + JsonUtility.ToJson(expect));
        }

        IEnumerator Stage2(M1App app)
        {
            var game = app.Game;
            var expect = JsonUtility.FromJson<Expect>(File.ReadAllText(Path.Combine(outDir, "expect.json")));
            Check(app.StartedFromSave, "continued from save");
            Check(game.Progress.Money == expect.money, $"money {game.Progress.Money} == {expect.money}");
            Check(game.Progress.CurrentTool.id == expect.tool, $"tool {game.Progress.CurrentTool.id} == {expect.tool}");
            Check(game.Progress.BagTier == expect.bagTier, $"bag tier {game.Progress.BagTier} == {expect.bagTier}");
            Check(game.Location.name == expect.location, $"location {game.Location.name} == {expect.location}");
            Check(PlayClock.Seconds >= expect.playSeconds - 0.5f, $"play time {PlayClock.Seconds:0.0} >= {expect.playSeconds:0.0}");
            Check(PlayClock.Milestones.Count == expect.milestones, $"milestones {PlayClock.Milestones.Count} == {expect.milestones}");
            yield return Capture("09-continued");

            app.Ui.OpenPause();
            yield return null;
            app.Ui.Pause.Press(PauseView.RestartButton);
            app.Ui.Pause.Press(PauseView.RestartButton);
            for (var i = 0; i < 10; i++) yield return null;
            Check(app.Game != null && app.Game != game && !app.StartedFromSave, "restart made new game");
            Check(app.Game.Progress.Money != expect.money || expect.money == 0, "restart reset money " + app.Game.Progress.Money);
            Check(!app.Ui.IsPaused && !UiFocus.IsAnyOpen, "restart closed menus");
            yield return Capture("10-restarted");
        }

        IEnumerator OpenMapAndCapture(GameUi ui, string name)
        {
            ui.CloseAll();
            M1App.Instance.OpenMap();
            yield return null;
            Check(ui.IsMapOpen && !ui.Hud.AimVisible, "map open, aim hidden");
            Log($"map points {ui.Map.PointCount}");
            yield return Capture(name);
            ui.CloseMap();
            yield return null;
        }

        IEnumerator Measure(string label)
        {
            FrameStats.Reset();
            var end = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < end) yield return null;
            Log($"perf {label}: avg {FrameStats.AverageFps:0} fps {FrameStats.AverageFrameMs:0.0}ms worst {FrameStats.WorstFrameMsSinceReset:0.0}ms");
        }

        void Check(bool ok, string name)
        {
            if (!ok) failures++;
            Log((ok ? "ok   " : "FAIL ") + name);
        }

        static void Log(string message)
        {
            Debug.Log("[M1Smoke] " + message);
        }

        IEnumerator Capture(string name)
        {
            for (var i = 0; i < 3; i++) yield return null;
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(outDir, name + ".png"), texture.EncodeToPNG());
            Destroy(texture);
        }
    }
}
