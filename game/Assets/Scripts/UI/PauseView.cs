using Game.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed class PauseView : MonoBehaviour
    {
        public const string ResumeButton = "Button_Resume";
        public const string FpsButton = "Button_ToggleFps";
        public const string QuitButton = "Button_Quit";
        public const string SensitivitySlider = "Slider_Sensitivity";

        Slider sensitivity;
        Text sensitivityValue;
        Button fpsButton;

        public bool IsOpen => gameObject.activeSelf;
        public System.Action ResumeRequested;

        public static PauseView Create(Transform canvas)
        {
            var root = UiKit.Stretch(UiKit.Rect("Pause", canvas));
            var view = root.gameObject.AddComponent<PauseView>();
            view.Build(root);
            root.gameObject.SetActive(false);
            return view;
        }

        void Build(RectTransform root)
        {
            var dim = UiKit.Image("Dim", root, UiKit.DimColor);
            dim.raycastTarget = true;
            UiKit.Stretch(dim.rectTransform);

            var panel = UiKit.Image("Panel", root, UiKit.PanelColor);
            panel.raycastTarget = true;
            UiKit.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 620f));
            UiKit.Vertical(panel.gameObject, 20f, new RectOffset(56, 56, 40, 40));

            var title = UiKit.Text("Title", panel.transform, "일시정지", 48, TextAnchor.MiddleCenter, UiKit.TextColor);
            UiKit.Layout(title, preferredHeight: 70f);

            var resume = UiKit.Button(ResumeButton, panel.transform, "계속", () => ResumeRequested?.Invoke());
            UiKit.Layout(resume, preferredHeight: 70f);

            var sensRow = UiKit.Rect("SensitivityRow", panel.transform);
            UiKit.Horizontal(sensRow.gameObject, 16f);
            UiKit.Layout(sensRow, preferredHeight: 60f);
            var sensLabel = UiKit.Text("Label", sensRow, "마우스 감도", 30, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(sensLabel, preferredWidth: 180f);
            sensitivity = UiKit.Slider(SensitivitySlider, sensRow, GameSettings.MinSensitivity, GameSettings.MaxSensitivity, GameSettings.MouseSensitivity, SetSensitivity);
            UiKit.Layout(sensitivity, flexibleWidth: 1f);
            sensitivityValue = UiKit.Text("Value", sensRow, "", 30, TextAnchor.MiddleRight, UiKit.TextColor);
            UiKit.Layout(sensitivityValue, preferredWidth: 90f);

            fpsButton = UiKit.Button(FpsButton, panel.transform, "", () => GameSettings.ShowFps = !GameSettings.ShowFps);
            UiKit.Layout(fpsButton, preferredHeight: 70f);

            var quit = UiKit.Button(QuitButton, panel.transform, "게임 종료", Quit);
            UiKit.Layout(quit, preferredHeight: 70f);

            var hint = UiKit.Text("Hint", panel.transform, "ESC 계속  ·  F3 FPS 표시", 26, TextAnchor.MiddleCenter, UiKit.SubTextColor);
            UiKit.Layout(hint, preferredHeight: 40f);

            GameSettings.Changed += RefreshLabels;
            RefreshLabels();
        }

        void OnDestroy()
        {
            GameSettings.Changed -= RefreshLabels;
        }

        public void Open()
        {
            sensitivity.SetValueWithoutNotify(GameSettings.MouseSensitivity);
            RefreshLabels();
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

        public void SetSensitivity(float value)
        {
            GameSettings.MouseSensitivity = value;
        }

        void RefreshLabels()
        {
            if (sensitivityValue != null) sensitivityValue.text = GameSettings.MouseSensitivity.ToString("0.00");
            if (fpsButton != null) UiKit.SetLabel(fpsButton, GameSettings.ShowFps ? "FPS 표시: 켬" : "FPS 표시: 끔");
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }
    }
}
