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
    public sealed class M0Smoke : MonoBehaviour
    {
        public const string Arg = "-m0Smoke";
        public const string OutArg = "-m0SmokeOut";

        string outDir;
        int failures;

        public static bool Active => Array.IndexOf(Environment.GetCommandLineArgs(), Arg) >= 0;

        IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, OutArg);
            outDir = index >= 0 && index + 1 < args.Length ? args[index + 1] : Path.Combine(Application.persistentDataPath, "smoke");
            Directory.CreateDirectory(outDir);
            UiFocus.ControlsCursor = false;

            var app = GetComponent<M0App>();
            while (app.Game == null) yield return null;
            var game = app.Game;
            var ui = app.Ui;
            for (var i = 0; i < 30; i++) yield return null;
            yield return Capture("01-start");
            Check(ui.Hud.Money == game.Progress.Money, "hud money");
            Check(ui.Hud.ToolLabel.Contains(game.Progress.CurrentTool.name), "hud tool");

            var hard = game.Room.Chunks.Where(c => !c.IsBroken && c.mineral.value > 0 && c.mineral.hardness > game.Progress.CurrentTool.grade)
                .OrderBy(c => (c.Position - game.Player.EyePosition).sqrMagnitude).FirstOrDefault();
            if (hard != null)
            {
                game.Player.Teleport(hard.Position + Vector3.back * 2f - Vector3.up * 1.2f, 0f, 0f);
                yield return null;
                game.Player.LookAt(hard.Position);
                for (var i = 0; i < 10; i++) yield return null;
                Log($"aim at hard chunk: game={game.Aim} hud={ui.Hud.Aim}");
                yield return Capture("02-aim-hard");
            }

            var deadline = Time.realtimeSinceStartup + 90f;
            while (game.Bag.Fill01 < 1f && Time.realtimeSinceStartup < deadline)
            {
                var target = game.Room.Chunks.Where(c => !c.IsBroken && !c.IsFalling && c.mineral.value > 0 && c.mineral.hardness <= game.Progress.CurrentTool.grade).FirstOrDefault();
                if (target == null)
                {
                    game.RegenerateRoom();
                    yield return null;
                    continue;
                }
                for (var hit = 0; hit < 60 && !target.IsBroken; hit++)
                {
                    game.Hooks.Strike(target);
                    yield return null;
                }
                for (var i = 0; i < 20; i++) yield return null;
                game.Hooks.CollectAll();
            }
            for (var i = 0; i < 10; i++) yield return null;
            Log($"bag {game.Bag.Weight}/{game.Bag.Capacity} hud ratio={ui.Hud.BagRatio} full={ui.Hud.BagFull}");
            Check(ui.Hud.BagFull, "bag full shown");
            yield return Capture("03-bag-full");

            ui.OpenShop(new M0ShopSource(game));
            yield return Capture("04-shop");
            var before = game.Progress.Money;
            Check(ui.Shop.Press(ShopView.SellAllButton), "press sell");
            Check(game.Progress.Money > before && game.Bag.Weight == 0f, "sold");
            yield return Capture("05-sold");

            var pickaxe = Progression.ToolOfferPrefix + "pickaxe";
            var drill = Progression.ToolOfferPrefix + "drill";
            Log("offers: " + string.Join(" | ", ui.Shop.Entries.Select(e => $"{e.Id}:{e.Title}:{e.Price}:{e.State}:{e.Reason}")));
            Check(ui.Shop.Entries.Any(e => e.Id == drill && e.State == ShopEntryState.Locked), "drill locked at start");

            var bought = 0;
            for (var n = 0; n < 20 && ui.Shop.Press(ShopView.BuyButtonPrefix + pickaxe); n++) bought++;
            Log($"pickaxe bought with sale money: {bought}");
            yield return Capture("06-after-first-upgrade");

            game.Hooks.SetMoney(1000000);
            yield return null;
            for (var n = 0; n < 20 && ui.Shop.Press(ShopView.BuyButtonPrefix + pickaxe); n++) bought++;
            yield return null;
            Check(ui.Shop.Entries.Any(e => e.Id == drill && e.State == ShopEntryState.Available), "drill available after pickaxe max");
            yield return Capture("07-drill-available");
            Check(ui.Shop.Press(ShopView.BuyButtonPrefix + drill), "buy drill");
            yield return null;
            yield return Capture("08-drill-bought");
            ui.CloseShop();
            yield return null;
            Check(ui.Hud.ToolLabel.Contains(game.Progress.CurrentTool.name) && game.Progress.CurrentTool.family == "drill", "hud shows drill");
            Check(!UiFocus.IsAnyOpen && GameInput.Player.enabled, "shop closed, player input back");

            ui.OpenPause();
            yield return null;
            Check(Time.timeScale == 0f, "paused timescale");
            yield return Capture("09-pause");
            ui.ClosePause();
            yield return null;
            Check(Time.timeScale == GameTime.NormalScale, "resume timescale");

            Log(failures == 0 ? "RESULT PASS" : $"RESULT FAIL {failures}");
            Application.Quit(failures == 0 ? 0 : 1);
        }

        void Check(bool ok, string name)
        {
            if (!ok) failures++;
            Log((ok ? "ok   " : "FAIL ") + name);
        }

        static void Log(string message)
        {
            Debug.Log("[M0Smoke] " + message);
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
