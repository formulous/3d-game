using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Game.Systems;
using UnityEngine;

namespace Game.UI
{
    public sealed class UiPreview : MonoBehaviour
    {
        public const string Arg = "-uiPreview";
        public const string OutArg = "-uiPreviewOut";

        public static bool Active => Array.IndexOf(Environment.GetCommandLineArgs(), Arg) >= 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (!Active) return;
            var go = new GameObject("UiPreview");
            DontDestroyOnLoad(go);
            go.AddComponent<UiPreview>();
        }

        IEnumerator Start()
        {
            UiFocus.ControlsCursor = false;
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, OutArg);
            var outDir = index >= 0 && index + 1 < args.Length ? args[index + 1] : Application.persistentDataPath;
            Directory.CreateDirectory(outDir);

            var ui = GameUi.Instance != null ? GameUi.Instance : GameUi.Create(transform);
            var source = new FakeShop();
            var showFps = GameSettings.ShowFps;
            GameSettings.ShowFps = true;
            var markers = new List<CompassMarker>
            {
                new CompassMarker { Label = "시작 방 판매대", Kind = MarkerKind.Base, Position = new Vector3(-30f, 0f, -18f) }
            };
            var playerPos = new Vector3(20f, 0f, 30f);
            ui.Hud.SetMoney(source.Money);
            ui.Hud.SetTool("곡괭이 2단계");
            ui.Hud.SetBag(source.BagWeight, source.BagLimit);
            ui.Hud.SetAim(AimDisplay.Breakable);
            ui.Hud.SetPrompt("");
            ui.Hud.SetLocation("");
            ui.Hud.SetCompass(true, 20f, playerPos, markers);
            ui.Hud.NoteOre("구리", new Color(0.85f, 0.45f, 0.2f), "copper");
            yield return null;
            ui.Hud.NoteOre("구리", new Color(0.85f, 0.45f, 0.2f), "copper");
            yield return Capture(outDir, "hud");

            ui.Banner.Show("울림 공동", "지하 40m");
            ui.Hud.SetCompass(true, 200f, playerPos, markers);
            for (var i = 0; i < 70; i++) yield return null;
            yield return Capture(outDir, "hud-region");

            ui.Hud.SetBag(source.BagLimit, source.BagLimit);
            ui.Hud.SetAim(AimDisplay.TooHard);
            ui.Hud.SetCompass(false, 0f, Vector3.zero, null);
            ui.Hud.ShowMessage("가방이 가득 차서 못 주움", 10f);
            yield return Capture(outDir, "hud-full");

            ui.OpenShop(source);
            yield return Capture(outDir, "shop");
            ui.Shop.Press(ShopView.SellAllButton);
            ui.Shop.Press(ShopView.BuyButtonPrefix + "pickaxe");
            yield return Capture(outDir, "shop-after");
            ui.CloseShop();

            var points = new List<MapPoint>
            {
                new MapPoint { Id = "base0", Name = "시작 방", Kind = MarkerKind.Base, Position = new Vector3(0f, 0f, 0f) },
                new MapPoint { Id = "base1", Name = "공동 입구", Kind = MarkerKind.Base, Position = new Vector3(36f, 0f, 30f) },
                new MapPoint { Id = "wall", Name = "강한 벽", Kind = MarkerKind.Wall, Position = new Vector3(33f, 0f, 22f) }
            };
            var grid = 128;
            var cells = new byte[grid * grid];
            for (var z = -2; z <= 2; z++) for (var x = -2; x <= 2; x++) cells[(64 + z) * grid + 64 + x] = MapView.CellDug;
            for (var t = 0; t < 34; t++) cells[(64 + t / 2) * grid + 64 + t] = MapView.CellDug;
            for (var t = 0; t < 20; t++) cells[(64 - t) * grid + 62] = MapView.CellDug;
            for (var t = 0; t < 14; t++) cells[64 * grid + 64 - t] = MapView.CellDug;
            cells[(64 + 17) * grid + 98] = MapView.CellWall;
            for (var z = 0; z < 40; z++) for (var x = 0; x < 50; x++)
            {
                var dx = x - 25f; var dz = z - 20f;
                if (dx * dx / 625f + dz * dz / 400f < 1f) cells[(78 + z) * grid + 77 + x] = MapView.CellCavern;
            }
            var extent = MapView.OpenExtent(grid, grid, cells);
            var square = MapView.SquareAround(new Rect(extent.x, extent.y, extent.width, extent.height), 6f, 32f);
            ui.Map.TextureUv = new Rect(square.x / grid, square.y / grid, square.width / grid, square.height / grid);
            var bounds = new Rect(square.x - 64f, square.y - 64f, square.width, square.height);
            var terrain = MapView.BuildCellTexture(grid, grid, cells);
            ui.OpenMap(bounds, terrain, points);
            ui.Map.SetPlayer(new Vector3(20f, 0f, 9f), 60f);
            yield return Capture(outDir, "map");
            ui.CloseMap();

            ui.Depth.SetDepth(64f, 112f);
            ui.Toasts.Show(ToastKind.Purchase, "곡괭이 3단계", "지금 도구: 곡괭이 3단계");
            ui.Toasts.Show(ToastKind.Record, "깊이 기록  지하 110m", "심장석까지 190m");
            for (var i = 0; i < 20; i++) yield return null;
            yield return Capture(outDir, "hud-depth-toasts");

            ui.OpenElevator(new List<ElevatorStop>
            {
                new ElevatorStop { Id = "start", Name = "시작 방", Depth = 30f, Available = true },
                new ElevatorStop { Id = "cavern", Name = "울림 공동 거점", Depth = 52f, Current = true, Available = true },
                new ElevatorStop { Id = "crystal", Name = "수정 동공 거점", Depth = 140f, Available = false, Reason = "아직 못 감" }
            });
            yield return Capture(outDir, "elevator");
            ui.CloseElevator();

            ui.OpenShop(source, true);
            yield return Capture(outDir, "shop-portable");
            ui.CloseShop();

            ui.OpenEnding(grid, grid, cells, null, new EndingStats { PlaySeconds = 9123f, ChunksBroken = 48210, MaxDepth = 300f, MoneyEarned = 1284500 });
            for (var i = 0; i < 40; i++) yield return null;
            yield return Capture(outDir, "ending-spread");
            ui.Ending.Skip();
            for (var i = 0; i < 90; i++) yield return null;
            yield return Capture(outDir, "ending-stats");
            ui.CloseEnding();

            ui.OpenTitle(true, "기록: 가장 깊이 지하 112m  ·  플레이 0:12:34");
            yield return Capture(outDir, "title");
            ui.CloseTitle();

            PlayClock.Restore(754f, new[]
            {
                new Milestone { seconds = 95f, label = "곡괭이 2단계" },
                new Milestone { seconds = 300f, label = "가방 2단계" },
                new Milestone { seconds = 610f, label = "곡괭이 3단계" }
            });
            ui.OpenPause();
            yield return Capture(outDir, "pause");
            ui.Pause.Press(PauseView.RestartButton);
            yield return Capture(outDir, "pause-restart-armed");
            ui.ClosePause();

            GameSettings.ShowFps = showFps;
            Debug.Log("[UiPreview] done " + outDir);
            Application.Quit();
        }

        static IEnumerator Capture(string dir, string name)
        {
            for (var i = 0; i < 5; i++) yield return null;
            var path = Path.Combine(dir, name + ".png");
            if (OffscreenCapture.Preferred)
            {
                var ok = OffscreenCapture.Save(path);
                Debug.Log($"[UiPreview] captured offscreen {(ok ? "ok" : "failed")} {path}");
                yield break;
            }
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Destroy(texture);
            Debug.Log("[UiPreview] captured " + path);
        }

        sealed class FakeShop : IShopSource
        {
            int money = 340;
            float bag = 36f;
            int pickaxeTier = 2;

            public string Title => "판매대";
            public int Money => money;
            public float BagWeight => bag;
            public float BagLimit => 50f;
            public int BagValue => (int)(bag * 12f);

            public IReadOnlyList<ShopEntry> GetEntries()
            {
                var pickMax = pickaxeTier >= 5;
                return new List<ShopEntry>
                {
                    new ShopEntry
                    {
                        Id = "pickaxe", Section = "도구", Title = pickMax ? "곡괭이" : $"곡괭이 {pickaxeTier + 1}단계", Current = $"현재 {pickaxeTier} / 5단계",
                        Changes = new[] { $"등급 {pickaxeTier} → {pickaxeTier + 1}", "속도 1.4 → 1.8회/초" }, Unlocks = "새로 깰 수 있음: 은, 청석",
                        Price = 500, State = pickMax ? ShopEntryState.Maxed : money >= 500 ? ShopEntryState.Available : ShopEntryState.NotEnoughMoney
                    },
                    new ShopEntry
                    {
                        Id = "drill", Section = "도구", Title = "착암 드릴 1단계", Current = "미보유",
                        Changes = new[] { "등급 3", "초당 10회", "한 번에 5덩어리" }, Price = 1500, State = ShopEntryState.Locked, Reason = "곡괭이 4단계 필요"
                    },
                    new ShopEntry
                    {
                        Id = "bag", Section = "가방", Title = "가방 2단계", Current = "현재 1 / 4단계",
                        Changes = new[] { "한도 50 → 80kg" }, Price = 300, State = money >= 300 ? ShopEntryState.Available : ShopEntryState.NotEnoughMoney
                    }
                };
            }

            public ShopResult SellAll()
            {
                var earned = BagValue;
                money += earned;
                bag = 0f;
                return ShopResult.Ok($"{earned:N0} 벌었음");
            }

            public ShopResult Purchase(string id)
            {
                if (id == "pickaxe" && money >= 500)
                {
                    money -= 500;
                    pickaxeTier++;
                    return ShopResult.Ok("구매함");
                }
                return ShopResult.Fail("살 수 없음");
            }
        }
    }
}
