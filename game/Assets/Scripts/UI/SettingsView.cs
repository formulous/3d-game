using System;
using Game.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed class SettingsView : MonoBehaviour
    {
        public const string SensitivitySlider = "Slider_SettingsSensitivity";
        public const string VolumeSlider = "Slider_SettingsVolume";
        public const string FullscreenButton = "Button_Fullscreen";
        public const string VSyncButton = "Button_VSync";
        public const string FpsButton = "Button_SettingsFps";
        public const string CloseButton = "Button_SettingsClose";

        Slider sensitivity;
        Slider volume;
        Text sensitivityValue;
        Text volumeValue;
        Button fullscreen;
        Button vsync;
        Button fps;

        public bool IsOpen => gameObject.activeSelf;
        public int OpenedFrame { get; private set; } = -1;
        public Action CloseRequested;

        public static SettingsView Create(Transform canvas)
        {
            var root = UiKit.Stretch(UiKit.Rect("Settings", canvas));
            var view = root.gameObject.AddComponent<SettingsView>();
            view.Build(root);
            root.gameObject.SetActive(false);
            return view;
        }

        void Build(RectTransform root)
        {
            var dim = UiKit.Image("Dim", root, UiKit.DimColor);
            dim.raycastTarget = true;
            UiKit.Stretch(dim.rectTransform);
            var panel = UiKit.Panel("Panel", root);
            panel.raycastTarget = true;
            UiKit.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 720f));
            UiKit.Vertical(panel.gameObject, 18f, new RectOffset(56, 56, 36, 36));
            var title = UiKit.Text("Title", panel.transform, "설정", 48, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(title, preferredHeight: 64f);
            sensitivity = Row(panel.transform, "마우스 감도", SensitivitySlider, GameSettings.MinSensitivity, GameSettings.MaxSensitivity, GameSettings.MouseSensitivity, v => GameSettings.MouseSensitivity = v, out sensitivityValue);
            volume = Row(panel.transform, "효과음", VolumeSlider, 0f, 1f, GameSettings.Volume, v => GameSettings.Volume = v, out volumeValue);
            fullscreen = UiKit.Button(FullscreenButton, panel.transform, "", () => GameSettings.Fullscreen = !GameSettings.Fullscreen);
            UiKit.Layout(fullscreen, preferredHeight: 64f);
            vsync = UiKit.Button(VSyncButton, panel.transform, "", () => GameSettings.VSync = !GameSettings.VSync);
            UiKit.Layout(vsync, preferredHeight: 64f);
            fps = UiKit.Button(FpsButton, panel.transform, "", () => GameSettings.ShowFps = !GameSettings.ShowFps);
            UiKit.Layout(fps, preferredHeight: 64f);
            var close = UiKit.Button(CloseButton, panel.transform, "닫기", () => CloseRequested?.Invoke());
            UiKit.Layout(close, preferredHeight: 64f);
            GameSettings.Changed += Refresh;
            Refresh();
        }

        static Slider Row(Transform parent, string label, string name, float min, float max, float value, Action<float> changed, out Text valueText)
        {
            var row = UiKit.Rect(name + "Row", parent);
            UiKit.Horizontal(row.gameObject, 16f);
            UiKit.Layout(row, preferredHeight: 60f);
            var text = UiKit.Text("Label", row, label, 30, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(text, preferredWidth: 200f);
            var slider = UiKit.Slider(name, row, min, max, value, changed);
            UiKit.Layout(slider, flexibleWidth: 1f);
            valueText = UiKit.Text("Value", row, "", 30, TextAnchor.MiddleRight, UiKit.TextColor);
            UiKit.Layout(valueText, preferredWidth: 100f);
            return slider;
        }

        void OnDestroy()
        {
            GameSettings.Changed -= Refresh;
        }

        public void Open()
        {
            sensitivity.SetValueWithoutNotify(GameSettings.MouseSensitivity);
            volume.SetValueWithoutNotify(GameSettings.Volume);
            Refresh();
            OpenedFrame = Time.frameCount;
            gameObject.SetActive(true);
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        public bool Press(string buttonName)
        {
            return IsOpen && UiKit.Press(transform, buttonName);
        }

        void Refresh()
        {
            if (sensitivityValue == null) return;
            sensitivityValue.text = GameSettings.MouseSensitivity.ToString("0.00");
            volumeValue.text = GameSettings.Volume <= 0f ? "끔" : $"{GameSettings.Volume * 100f:0}%";
            UiKit.SetLabel(fullscreen, GameSettings.Fullscreen ? "화면: 전체 화면" : "화면: 창");
            UiKit.SetLabel(vsync, GameSettings.VSync ? "수직동기: 켬" : $"수직동기: 끔 (최대 {GameSettings.NoVSyncFrameCap}fps)");
            UiKit.SetLabel(fps, GameSettings.ShowFps ? "FPS 표시: 켬" : "FPS 표시: 끔");
        }
    }
}
