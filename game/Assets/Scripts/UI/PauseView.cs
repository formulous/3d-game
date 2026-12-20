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
        public const string RestartButton = "Button_Restart";
        public const string SensitivitySlider = "Slider_Sensitivity";
        public const string VolumeSlider = "Slider_Volume";

        Slider sensitivity;
        Text sensitivityValue;
        Slider volume;
        Text volumeValue;
        Button fpsButton;
        Button restartButton;
        Text clockText;
        Text timelineText;
        bool restartArmed;

        public bool IsOpen => gameObject.activeSelf;
        public const string ControlsList = "WASD 이동  ·  Space 점프  ·  Shift 달리기\n마우스 보기  ·  왼쪽 클릭(누르고 있기) 캐기\nE 판매대·상호작용·닫기  ·  Tab 지도\nR 길게 거점으로 귀환  ·  B 휴대 판매대(구매 후)\nEsc 일시정지  ·  F3 프레임 표시";
        Text controlsText;
        public string Controls => controlsText != null ? controlsText.text : "";
        public System.Action ResumeRequested;
        public System.Action RestartRequested;
        public System.Action SettingsRequested;
        public const string SettingsButton = "Button_PauseSettings";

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

            var panel = UiKit.Panel("Panel", root);
            panel.raycastTarget = true;
            UiKit.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 820f));
            var columns = UiKit.Horizontal(panel.gameObject, 48f);
            columns.padding = new RectOffset(56, 56, 40, 40);
            columns.childAlignment = TextAnchor.UpperLeft;

            var left = UiKit.Rect("Menu", panel.transform);
            UiKit.Vertical(left.gameObject, 20f, new RectOffset(0, 0, 0, 0));
            UiKit.Layout(left, preferredWidth: 640f);

            var right = UiKit.Rect("Record", panel.transform);
            UiKit.Vertical(right.gameObject, 12f, new RectOffset(0, 0, 0, 0)).childAlignment = TextAnchor.UpperLeft;
            UiKit.Layout(right, flexibleWidth: 1f);
            var recordTitle = UiKit.Text("RecordTitle", right, "플레이 기록", 36, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(recordTitle, preferredHeight: 70f);
            clockText = UiKit.Text("Clock", right, "", 32, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(clockText, preferredHeight: 48f);
            timelineText = UiKit.Text("Timeline", right, "", 26, TextAnchor.UpperLeft, UiKit.SubTextColor);
            UiKit.Layout(timelineText, preferredHeight: 270f);
            var controlsTitle = UiKit.Text("ControlsTitle", right, "조작", 36, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(controlsTitle, preferredHeight: 56f);
            controlsText = UiKit.Text("Controls", right, ControlsList, 24, TextAnchor.UpperLeft, UiKit.SubTextColor);
            UiKit.Layout(controlsText, preferredHeight: 260f);

            var menu = left;

            var title = UiKit.Text("Title", menu, "일시정지", 48, TextAnchor.MiddleCenter, UiKit.TextColor);
            UiKit.Layout(title, preferredHeight: 70f);

            var resume = UiKit.Button(ResumeButton, menu, "계속", () => ResumeRequested?.Invoke());
            UiKit.Layout(resume, preferredHeight: 70f);

            var sensRow = UiKit.Rect("SensitivityRow", menu);
            UiKit.Horizontal(sensRow.gameObject, 16f);
            UiKit.Layout(sensRow, preferredHeight: 60f);
            var sensLabel = UiKit.Text("Label", sensRow, "마우스 감도", 30, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(sensLabel, preferredWidth: 180f);
            sensitivity = UiKit.Slider(SensitivitySlider, sensRow, GameSettings.MinSensitivity, GameSettings.MaxSensitivity, GameSettings.MouseSensitivity, SetSensitivity);
            UiKit.Layout(sensitivity, flexibleWidth: 1f);
            sensitivityValue = UiKit.Text("Value", sensRow, "", 30, TextAnchor.MiddleRight, UiKit.TextColor);
            UiKit.Layout(sensitivityValue, preferredWidth: 90f);

            var volRow = UiKit.Rect("VolumeRow", menu);
            UiKit.Horizontal(volRow.gameObject, 16f);
            UiKit.Layout(volRow, preferredHeight: 60f);
            var volLabel = UiKit.Text("Label", volRow, "효과음", 30, TextAnchor.MiddleLeft, UiKit.TextColor);
            UiKit.Layout(volLabel, preferredWidth: 180f);
            volume = UiKit.Slider(VolumeSlider, volRow, 0f, 1f, GameSettings.Volume, v => GameSettings.Volume = v);
            UiKit.Layout(volume, flexibleWidth: 1f);
            volumeValue = UiKit.Text("Value", volRow, "", 30, TextAnchor.MiddleRight, UiKit.TextColor);
            UiKit.Layout(volumeValue, preferredWidth: 90f);


            var settings = UiKit.Button(SettingsButton, menu, "설정", () => SettingsRequested?.Invoke());
            UiKit.Layout(settings, preferredHeight: 70f);

            restartButton = UiKit.Button(RestartButton, menu, "", Restart);
            UiKit.Layout(restartButton, preferredHeight: 70f);

            var quit = UiKit.Button(QuitButton, menu, "저장하고 종료", Quit);
            UiKit.Layout(quit, preferredHeight: 70f);

            var hint = UiKit.Text("Hint", menu, "ESC 계속  ·  F3 FPS 표시", 26, TextAnchor.MiddleCenter, UiKit.SubTextColor);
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
            restartArmed = false;
            sensitivity.SetValueWithoutNotify(GameSettings.MouseSensitivity);
            volume.SetValueWithoutNotify(GameSettings.Volume);
            RefreshRecord();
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

        void Restart()
        {
            if (!restartArmed)
            {
                restartArmed = true;
                RefreshLabels();
                return;
            }
            restartArmed = false;
            RefreshLabels();
            RestartRequested?.Invoke();
        }

        void Update()
        {
            if (Time.frameCount % 15 == 0) clockText.text = "플레이 시간 " + PlayClock.Format(PlayClock.Seconds);
        }

        void RefreshRecord()
        {
            clockText.text = "플레이 시간 " + PlayClock.Format(PlayClock.Seconds);
            var lines = new System.Text.StringBuilder();
            var list = PlayClock.Milestones;
            var start = Mathf.Max(0, list.Count - 16);
            for (var i = start; i < list.Count; i++) lines.AppendLine($"{PlayClock.Format(list[i].seconds)}  {list[i].label}");
            timelineText.text = list.Count == 0 ? "아직 기록 없음" : lines.ToString();
        }

        public void SetSensitivity(float value)
        {
            GameSettings.MouseSensitivity = value;
        }

        void RefreshLabels()
        {
            if (sensitivityValue != null) sensitivityValue.text = GameSettings.MouseSensitivity.ToString("0.00");
            if (volumeValue != null) volumeValue.text = GameSettings.Volume <= 0f ? "끔" : $"{GameSettings.Volume * 100f:0}%";
            if (fpsButton != null) UiKit.SetLabel(fpsButton, GameSettings.ShowFps ? "FPS 표시: 켬" : "FPS 표시: 끔");
            if (restartButton != null) UiKit.SetLabel(restartButton, restartArmed ? "한 번 더 누르면 처음부터 시작" : "처음부터 다시");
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
