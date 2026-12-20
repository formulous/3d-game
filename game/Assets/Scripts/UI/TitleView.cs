using System;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed class TitleView : MonoBehaviour
    {
        public const string GameTitle = "더 깊이";
        public const string Tagline = "지하 300m, 심장석을 향해 파 내려감";
        public const string ContinueButton = "Button_Continue";
        public const string NewGameButton = "Button_NewGame";
        public const string QuitButton = "Button_TitleQuit";

        Button continueButton;
        Button newButton;
        Text infoText;
        bool hasSave;
        bool newArmed;

        public bool IsOpen => gameObject.activeSelf;
        public Action ContinueRequested;
        public Action NewGameRequested;
        public Action QuitRequested;
        public Action SettingsRequested;
        public const string SettingsButton = "Button_TitleSettings";

        public static TitleView Create(Transform canvas)
        {
            var root = UiKit.Stretch(UiKit.Rect("Title", canvas));
            var view = root.gameObject.AddComponent<TitleView>();
            view.Build(root);
            root.gameObject.SetActive(false);
            return view;
        }

        void Build(RectTransform root)
        {
            var dim = UiKit.Image("Dim", root, new Color(0.02f, 0.02f, 0.03f, 0.82f));
            dim.raycastTarget = true;
            UiKit.Stretch(dim.rectTransform);
            var backdrop = UiSkin.TitleBackdrop;
            if (backdrop != null)
            {
                var art = UiKit.Image("Backdrop", root, Color.white, backdrop);
                UiKit.Stretch(art.rectTransform);
                art.preserveAspect = false;
            }

            var title = UiKit.Outlined(UiKit.Text("GameTitle", root, GameTitle, 140, TextAnchor.MiddleCenter, UiKit.TextColor));
            UiKit.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(1400f, 180f));
            var line = UiKit.Image("Line", root, UiSkin.Enabled ? UiSkin.Highlight : new Color(1f, 1f, 1f, 0.5f));
            UiKit.Place(line.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 240f), new Vector2(560f, 2f));
            var tagline = UiKit.Text("Tagline", root, Tagline, 34, TextAnchor.MiddleCenter, UiKit.SubTextColor);
            UiKit.Place(tagline.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(1400f, 50f));

            var menu = UiKit.Place(UiKit.Rect("Menu", root), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(520f, 400f));
            UiKit.Vertical(menu.gameObject, 18f, new RectOffset(0, 0, 0, 0));
            continueButton = UiKit.Button(ContinueButton, menu, "이어하기", () => ContinueRequested?.Invoke(), 34);
            UiKit.Layout(continueButton, preferredHeight: 76f);
            newButton = UiKit.Button(NewGameButton, menu, "새 게임", PressNew, 34);
            UiKit.Layout(newButton, preferredHeight: 76f);
            var settings = UiKit.Button(SettingsButton, menu, "설정", () => SettingsRequested?.Invoke(), 34);
            UiKit.Layout(settings, preferredHeight: 76f);
            var quit = UiKit.Button(QuitButton, menu, "종료", () => QuitRequested?.Invoke(), 34);
            UiKit.Layout(quit, preferredHeight: 76f);

            infoText = UiKit.Outlined(UiKit.Text("Info", root, "", 26, TextAnchor.MiddleCenter, UiKit.TextColor));
            UiKit.Place(infoText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1400f, 40f));
        }

        public string Info => infoText != null ? infoText.text : "";

        public void Open(bool saveExists, string info)
        {
            hasSave = saveExists;
            newArmed = false;
            continueButton.gameObject.SetActive(hasSave);
            infoText.text = info ?? "";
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

        void PressNew()
        {
            if (hasSave && !newArmed)
            {
                newArmed = true;
                RefreshLabels();
                return;
            }
            NewGameRequested?.Invoke();
        }

        void RefreshLabels()
        {
            UiKit.SetLabel(newButton, newArmed ? "저장을 지우고 새로 시작" : "새 게임");
        }
    }
}
