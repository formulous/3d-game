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
            ui.Hud.SetMoney(source.Money);
            ui.Hud.SetTool("곡괭이 2단계");
            ui.Hud.SetBag(source.BagWeight, source.BagLimit);
            ui.Hud.SetAim(AimDisplay.Breakable);
            ui.Hud.SetPrompt("E  판매대");
            yield return Capture(outDir, "hud");

            ui.Hud.SetBag(source.BagLimit, source.BagLimit);
            ui.Hud.SetAim(AimDisplay.TooHard);
            ui.Hud.SetPrompt("");
            ui.Hud.ShowMessage("가방이 가득 차서 못 주움", 10f);
            yield return Capture(outDir, "hud-full");

            ui.OpenShop(source);
            yield return Capture(outDir, "shop");
            ui.Shop.Press(ShopView.SellAllButton);
            ui.Shop.Press(ShopView.BuyButtonPrefix + "pickaxe");
            yield return Capture(outDir, "shop-after");
            ui.CloseShop();

            ui.OpenPause();
            yield return Capture(outDir, "pause");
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

            public int Money => money;
            public float BagWeight => bag;
            public float BagLimit => 50f;
            public int BagValue => (int)(bag * 12f);
            public bool CanRegenerate => true;

            public IReadOnlyList<ShopEntry> GetEntries()
            {
                return new List<ShopEntry>
                {
                    new ShopEntry { Id = "pickaxe", Title = pickaxeTier >= 3 ? "곡괭이" : $"곡괭이 {pickaxeTier + 1}단계", Detail = "등급 3 · 속도 2.0", Price = 500, State = pickaxeTier >= 3 ? ShopEntryState.Maxed : money >= 500 ? ShopEntryState.Available : ShopEntryState.NotEnoughMoney },
                    new ShopEntry { Id = "drill", Title = "드릴 1단계", Detail = "범위 5 · 연속", Price = 1500, State = pickaxeTier >= 3 ? (money >= 1500 ? ShopEntryState.Available : ShopEntryState.NotEnoughMoney) : ShopEntryState.Locked, Reason = pickaxeTier >= 3 ? "" : "곡괭이 3단계 필요" },
                    new ShopEntry { Id = "bag", Title = "가방 2단계", Detail = "한도 80kg", Price = 300, State = money >= 300 ? ShopEntryState.Available : ShopEntryState.NotEnoughMoney }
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

            public ShopResult Regenerate()
            {
                return ShopResult.Ok("광맥이 되살아남");
            }
        }
    }
}
