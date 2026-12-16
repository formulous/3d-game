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
                new CompassMarker { Label = "마을", Kind = MarkerKind.Town, Position = new Vector3(0f, 0f, 0f) },
                new CompassMarker { Label = "잿빛 갱도", Kind = MarkerKind.Mine, Position = new Vector3(60f, 0f, 140f) },
                new CompassMarker { Label = "막힌 굴", Kind = MarkerKind.Blocked, Position = new Vector3(-150f, 0f, 40f) },
                new CompassMarker { Label = "벌집 광산", Kind = MarkerKind.Mine, Position = new Vector3(70f, 0f, 150f) },
                new CompassMarker { Label = "석영 동굴", Kind = MarkerKind.Mine, Position = new Vector3(50f, 0f, -120f) },
                new CompassMarker { Label = "은 광산", Kind = MarkerKind.Mine, Position = new Vector3(80f, 0f, -150f) },
                new CompassMarker { Label = "깊은 광산", Kind = MarkerKind.Mine, Position = new Vector3(-60f, 0f, -170f) }
            };
            var playerPos = new Vector3(20f, 0f, 30f);
            ui.Hud.SetMoney(source.Money);
            ui.Hud.SetTool("곡괭이 2단계");
            ui.Hud.SetBag(source.BagWeight, source.BagLimit);
            ui.Hud.SetAim(AimDisplay.Breakable);
            ui.Hud.SetPrompt("E  잿빛 갱도 들어가기");
            ui.Hud.SetLocation("들판");
            ui.Hud.SetCompass(true, 20f, playerPos, markers);
            yield return Capture(outDir, "hud");

            ui.Hud.SetBag(source.BagLimit, source.BagLimit);
            ui.Hud.SetAim(AimDisplay.TooHard);
            ui.Hud.SetPrompt("");
            ui.Hud.SetLocation("잿빛 갱도");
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
                new MapPoint { Id = "town", Name = "마을", Kind = MarkerKind.Town, Position = Vector3.zero },
                new MapPoint { Id = "m1", Name = "잿빛 갱도", Detail = "구리 · 철", Kind = MarkerKind.Mine, Position = new Vector3(60f, 0f, 140f) },
                new MapPoint { Id = "b1", Name = "막힌 굴", Detail = "2단계 암벽", Kind = MarkerKind.Blocked, Position = new Vector3(-150f, 0f, 40f) }
            };
            var bounds = new Rect(-200f, -200f, 400f, 400f);
            var terrain = MapView.BuildTerrainTexture(bounds, (x, z) => Mathf.PerlinNoise(x * 0.01f + 10f, z * 0.01f + 10f) * 30f, 0f, 30f);
            ui.OpenMap(bounds, terrain, points);
            ui.Map.SetPlayer(playerPos, 20f);
            yield return Capture(outDir, "map");
            ui.CloseMap();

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
            yield return new WaitForEndOfFrame();
            var path = Path.Combine(dir, name + ".png");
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

            public string Title => "마을 상점";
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
