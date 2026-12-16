using Game.Gameplay;
using Game.Systems;
using Game.UI;
using UnityEngine;

namespace Game.App
{
    public sealed class M0App : MonoBehaviour
    {
        public static M0App Instance { get; private set; }

        public M0Game Game { get; private set; }
        public GameUi Ui { get; private set; }

        M0ShopSource shop;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            GameBootstrap.Initialized -= OnBoot;
            GameBootstrap.Initialized += OnBoot;
        }

        static void OnBoot(GameBootstrap bootstrap)
        {
            if (UiPreview.Active) return;
            if (bootstrap.GetComponent<M0App>() == null) bootstrap.gameObject.AddComponent<M0App>();
        }

        void Start()
        {
            Instance = this;
            Ui = GameUi.Create(transform);
            Game = M0Game.StartGame();
            shop = new M0ShopSource(Game);
            Game.CounterOpenRequested += OpenShop;
            Game.CounterExited += CloseShop;
            Game.Bag.Changed += RefreshBag;
            Game.Progress.MoneyChanged += RefreshMoney;
            Game.Progress.ToolChanged += RefreshTool;
            Game.OffersChanged += RefreshShop;
            Game.PickupRejected += OnPickupRejected;
            Ui.DebugRegenerateRequested += OnDebugRegenerate;
            RefreshBag();
            RefreshMoney();
            RefreshTool();
            UiFocus.Apply();
            if (M0Smoke.Active) gameObject.AddComponent<M0Smoke>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Game == null) return;
            Game.CounterOpenRequested -= OpenShop;
            Game.CounterExited -= CloseShop;
            Game.Bag.Changed -= RefreshBag;
            Game.Progress.MoneyChanged -= RefreshMoney;
            Game.Progress.ToolChanged -= RefreshTool;
            Game.OffersChanged -= RefreshShop;
            Game.PickupRejected -= OnPickupRejected;
        }

        void Update()
        {
            if (Game == null) return;
            Ui.Hud.SetAim(Map(Game.Aim));
            Ui.Hud.SetPrompt(Game.AtCounter && !UiFocus.IsAnyOpen ? "E  판매대" : "");
        }

        void OpenShop()
        {
            Ui.OpenShop(shop);
        }

        void CloseShop()
        {
            Ui.CloseShop();
        }

        void RefreshBag()
        {
            Ui.Hud.SetBag(Game.Bag.Weight, Game.Bag.Capacity);
            RefreshShop();
        }

        void RefreshMoney()
        {
            Ui.Hud.SetMoney(Game.Progress.Money);
        }

        void RefreshTool()
        {
            var tool = Game.Progress.CurrentTool;
            Ui.Hud.SetTool(tool != null ? $"{tool.name} {tool.tier}단계" : "");
        }

        void RefreshShop()
        {
            if (Ui.IsShopOpen) Ui.Shop.Refresh();
        }

        void OnDebugRegenerate()
        {
            if (Game.RegenerateRoom()) Ui.Hud.ShowMessage("광맥 재생성(디버그)", 1.5f);
        }

        void OnPickupRejected()
        {
            Ui.Hud.ShowMessage("가방이 가득 차서 못 주움", 1f);
        }

        static AimDisplay Map(AimState aim)
        {
            switch (aim)
            {
                case AimState.Breakable:
                    return AimDisplay.Breakable;
                case AimState.TooHard:
                    return AimDisplay.TooHard;
                default:
                    return AimDisplay.None;
            }
        }
    }
}
