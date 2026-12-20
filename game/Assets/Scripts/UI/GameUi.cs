using System;
using Game.Systems;
using UnityEngine;

namespace Game.UI
{
    public sealed class GameUi : MonoBehaviour
    {
        public static GameUi Instance { get; private set; }

        public HudView Hud { get; private set; }
        public ShopView Shop { get; private set; }
        public MapView Map { get; private set; }
        public PauseView Pause { get; private set; }
        public FpsView Fps { get; private set; }
        public RegionBannerView Banner { get; private set; }
        public GlareView Glare { get; private set; }
        public DepthGaugeView Depth { get; private set; }
        public TitleView Title { get; private set; }
        public ToastView Toasts { get; private set; }
        public bool IsTitleOpen => Title != null && Title.IsOpen;
        public EndingView Ending { get; private set; }
        public bool IsEndingOpen => Ending != null && Ending.IsOpen;

        public bool IsShopOpen => Shop != null && Shop.IsOpen;
        public bool IsMapOpen => Map != null && Map.IsOpen;
        public bool IsPaused => Pause != null && Pause.IsOpen;

        public event Action MapRequested;
        public event Action RestartRequested;
        public event Action ShopClosed;

        public static GameUi Create(Transform parent)
        {
            var go = new GameObject("GameUi");
            go.transform.SetParent(parent, false);
            var ui = go.AddComponent<GameUi>();
            ui.Build();
            return ui;
        }

        void Build()
        {
            Instance = this;
            UiKit.EnsureEventSystem(transform);
            var hudCanvas = UiKit.CreateCanvas("HudCanvas", transform, 0);
            Hud = HudView.Create(hudCanvas.transform);
            Depth = DepthGaugeView.Create(hudCanvas.transform);
            Toasts = ToastView.Create(hudCanvas.transform);
            Banner = RegionBannerView.Create(hudCanvas.transform);
            Glare = GlareView.Create(hudCanvas.transform);
            Fps = FpsView.Create(hudCanvas.transform);
            var menuCanvas = UiKit.CreateCanvas("MenuCanvas", transform, 10);
            Shop = ShopView.Create(menuCanvas.transform);
            Shop.CloseRequested = CloseShop;
            Map = MapView.Create(menuCanvas.transform);
            var pauseCanvas = UiKit.CreateCanvas("PauseCanvas", transform, 20);
            Pause = PauseView.Create(pauseCanvas.transform);
            Pause.ResumeRequested = ClosePause;
            var endingCanvas = UiKit.CreateCanvas("EndingCanvas", transform, 35);
            Ending = EndingView.Create(endingCanvas.transform);
            var titleCanvas = UiKit.CreateCanvas("TitleCanvas", transform, 40);
            Title = TitleView.Create(titleCanvas.transform);
            Pause.RestartRequested = () =>
            {
                CloseAll();
                RestartRequested?.Invoke();
            };
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void OpenShop(IShopSource source)
        {
            if (IsPaused || IsMapOpen || ScreenFader.IsTransitioning) return;
            Shop.Open(source);
            UiFocus.Open(Shop, false);
        }

        public void CloseShop()
        {
            if (!IsShopOpen) return;
            Shop.Close();
            UiFocus.Close(Shop);
            ShopClosed?.Invoke();
        }

        public void OpenMap(Rect worldBounds, Texture terrain, System.Collections.Generic.IReadOnlyList<MapPoint> points)
        {
            if (IsPaused || IsShopOpen) return;
            Map.Open(worldBounds, terrain, points);
            UiFocus.Open(Map, false);
        }

        public void CloseMap()
        {
            if (!IsMapOpen) return;
            Map.Close();
            UiFocus.Close(Map);
        }

        public void OpenPause()
        {
            Pause.Open();
            UiFocus.Open(Pause, true);
        }

        public void ClosePause()
        {
            if (!IsPaused) return;
            Pause.Close();
            UiFocus.Close(Pause);
        }

        public void OpenTitle(bool saveExists, string info)
        {
            CloseAll();
            Title.Open(saveExists, info);
            UiFocus.Open(Title, true);
        }

        public void CloseTitle()
        {
            if (!IsTitleOpen) return;
            Title.Close();
            UiFocus.Close(Title);
        }

        public void OpenEnding(int width, int height, byte[] cells, float[] order, EndingStats stats)
        {
            CloseAll();
            Ending.Play(width, height, cells, order, stats);
            UiFocus.Open(Ending, true);
        }

        public void CloseEnding()
        {
            if (!IsEndingOpen) return;
            Ending.Close();
            UiFocus.Close(Ending);
        }

        public void CloseAll()
        {
            CloseShop();
            CloseMap();
            ClosePause();
        }

        void Update()
        {
            if (GameInput.WasPressed(GameInput.ToggleFps)) GameSettings.ShowFps = !GameSettings.ShowFps;
            if (IsTitleOpen) return;
            if (IsEndingOpen)
            {
                if (!Ending.StatsShown && (GameInput.WasPressed(GameInput.Pause) || GameInput.WasPressed(GameInput.MenuClose))) Ending.Skip();
                return;
            }

            if (GameInput.WasPressed(GameInput.Pause))
            {
                if (IsPaused) ClosePause();
                else if (IsShopOpen) CloseShop();
                else if (IsMapOpen) CloseMap();
                else if (!ScreenFader.IsTransitioning) OpenPause();
                return;
            }

            if (IsPaused) return;

            if (IsShopOpen && Time.frameCount != Shop.OpenedFrame && GameInput.WasPressed(GameInput.MenuClose))
            {
                CloseShop();
                return;
            }

            if (GameInput.WasPressed(GameInput.MapToggle))
            {
                if (IsMapOpen) CloseMap();
                else if (!IsShopOpen && !ScreenFader.IsTransitioning) MapRequested?.Invoke();
                return;
            }

        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus) UiFocus.Apply();
        }
    }
}
