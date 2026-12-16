using Game.Systems;
using UnityEngine;

namespace Game.UI
{
    public sealed class GameUi : MonoBehaviour
    {
        public static GameUi Instance { get; private set; }

        public HudView Hud { get; private set; }
        public ShopView Shop { get; private set; }
        public PauseView Pause { get; private set; }
        public FpsView Fps { get; private set; }

        public bool IsShopOpen => Shop != null && Shop.IsOpen;
        public bool IsPaused => Pause != null && Pause.IsOpen;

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
            Fps = FpsView.Create(hudCanvas.transform);
            var menuCanvas = UiKit.CreateCanvas("MenuCanvas", transform, 10);
            Shop = ShopView.Create(menuCanvas.transform);
            Shop.CloseRequested = CloseShop;
            var pauseCanvas = UiKit.CreateCanvas("PauseCanvas", transform, 20);
            Pause = PauseView.Create(pauseCanvas.transform);
            Pause.ResumeRequested = ClosePause;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void OpenShop(IShopSource source)
        {
            if (IsPaused) return;
            Shop.Open(source);
            UiFocus.Open(Shop, false);
        }

        public void CloseShop()
        {
            if (!IsShopOpen) return;
            Shop.Close();
            UiFocus.Close(Shop);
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

        void Update()
        {
            if (GameInput.WasPressed(GameInput.ToggleFps)) GameSettings.ShowFps = !GameSettings.ShowFps;

            if (GameInput.WasPressed(GameInput.Pause))
            {
                if (IsPaused) ClosePause();
                else if (IsShopOpen) CloseShop();
                else OpenPause();
                return;
            }

            if (IsShopOpen && !IsPaused && Time.frameCount != Shop.OpenedFrame && GameInput.WasPressed(GameInput.MenuClose))
            {
                CloseShop();
            }
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus) UiFocus.Apply();
        }
    }
}
