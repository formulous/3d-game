using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Game.UI
{
    public static class UiKit
    {
        public static readonly Color PanelColor = new Color(0.08f, 0.08f, 0.08f, 0.9f);
        public static readonly Color DimColor = new Color(0f, 0f, 0f, 0.55f);
        public static readonly Color ButtonColor = new Color(0.28f, 0.28f, 0.28f, 1f);
        public static readonly Color ButtonDisabledColor = new Color(0.16f, 0.16f, 0.16f, 1f);
        public static readonly Color TextColor = new Color(0.95f, 0.95f, 0.95f, 1f);
        public static readonly Color SubTextColor = new Color(0.62f, 0.62f, 0.62f, 1f);
        public static readonly Color SilhouetteColor = new Color(0.32f, 0.32f, 0.32f, 0.85f);

        static readonly string[] FontNames = { "Apple SD Gothic Neo", "AppleSDGothicNeo-Regular", "Malgun Gothic", "Noto Sans CJK KR", "Arial" };
        static Font font;

        public static Font Font
        {
            get
            {
                if (font == null)
                {
                    font = Font.CreateDynamicFontFromOSFont(FontNames, 32);
                    if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }
                return font;
            }
        }

        public static Canvas CreateCanvas(string name, Transform parent, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static void EnsureEventSystem(Transform parent)
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            go.transform.SetParent(parent, false);
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Image(string name, Transform parent, Color color, Sprite sprite = null)
        {
            var rt = Rect(name, parent);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        public static Text Text(string name, Transform parent, string value, int size, TextAnchor alignment, Color color)
        {
            var rt = Rect(name, parent);
            var text = rt.gameObject.AddComponent<Text>();
            text.font = Font;
            text.text = value;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        public static readonly Color BackingColor = new Color(0f, 0.02f, 0.04f, 0.72f);

        public static Text Outlined(Text text)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 1f);
            outline.effectDistance = new Vector2(2f, -2f);
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
            shadow.effectDistance = new Vector2(3f, -4f);
            return text;
        }

        public static Image Backing(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var image = Image(name, parent, BackingColor, UiSprites.Backing);
            Place(image.rectTransform, anchor, new Vector2(0.5f, 0.5f), position, size);
            image.transform.SetAsFirstSibling();
            return image;
        }

        public static Image Panel(string name, Transform parent)
        {
            if (!UiSkin.Enabled) return Image(name, parent, PanelColor);
            var image = Image(name, parent, Color.white, UiSkin.Panel);
            image.type = UnityEngine.UI.Image.Type.Sliced;
            return image;
        }

        public static Button Button(string name, Transform parent, string label, Action onClick, int fontSize = 30)
        {
            var skinned = UiSkin.Enabled;
            var image = Image(name, parent, Color.white, skinned ? UiSkin.Button : null);
            if (skinned) image.type = UnityEngine.UI.Image.Type.Sliced;
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            var colors = button.colors;
            if (skinned)
            {
                colors.normalColor = new Color(0.82f, 0.82f, 0.82f, 1f);
                colors.highlightedColor = new Color(1f, 0.95f, 0.85f, 1f);
                colors.pressedColor = new Color(0.65f, 0.6f, 0.55f, 1f);
                colors.selectedColor = colors.normalColor;
                colors.disabledColor = new Color(0.42f, 0.42f, 0.42f, 1f);
            }
            else
            {
                colors.normalColor = ButtonColor;
                colors.highlightedColor = new Color(0.4f, 0.4f, 0.4f, 1f);
                colors.pressedColor = new Color(0.55f, 0.55f, 0.55f, 1f);
                colors.selectedColor = ButtonColor;
                colors.disabledColor = ButtonDisabledColor;
            }
            button.colors = colors;
            var text = Text("Label", image.transform, label, fontSize, TextAnchor.MiddleCenter, TextColor);
            Stretch(text.rectTransform);
            if (onClick != null) button.onClick.AddListener(() => onClick());
            return button;
        }

        public static void SetInteractable(Button button, bool interactable)
        {
            button.interactable = interactable;
            var text = button.GetComponentInChildren<Text>();
            if (text != null) text.color = interactable ? TextColor : new Color(0.45f, 0.45f, 0.45f, 1f);
        }

        public static void SetLabel(Button button, string label)
        {
            var text = button.GetComponentInChildren<Text>();
            if (text != null) text.text = label;
        }

        public static Slider Slider(string name, Transform parent, float min, float max, float value, Action<float> onChanged)
        {
            var root = Rect(name, parent);
            var background = Image("Background", root, new Color(0.2f, 0.2f, 0.2f, 1f));
            var bgRect = Stretch(background.rectTransform);
            bgRect.anchorMin = new Vector2(0f, 0.35f);
            bgRect.anchorMax = new Vector2(1f, 0.65f);

            var fillArea = Rect("Fill Area", root);
            Stretch(fillArea);
            fillArea.anchorMin = new Vector2(0f, 0.35f);
            fillArea.anchorMax = new Vector2(1f, 0.65f);
            var fill = Image("Fill", fillArea, new Color(0.75f, 0.75f, 0.75f, 1f));
            Stretch(fill.rectTransform);

            var handleArea = Rect("Handle Slide Area", root);
            Stretch(handleArea);
            handleArea.anchorMin = new Vector2(0f, 0.15f);
            handleArea.anchorMax = new Vector2(1f, 0.85f);
            var handle = Image("Handle", handleArea, Color.white);
            handle.raycastTarget = true;
            handle.rectTransform.sizeDelta = new Vector2(18f, 0f);

            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.SetValueWithoutNotify(value);
            if (onChanged != null) slider.onValueChanged.AddListener(v => onChanged(v));
            return slider;
        }

        public static VerticalLayoutGroup Vertical(GameObject go, float spacing, RectOffset padding)
        {
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = padding;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        public static HorizontalLayoutGroup Horizontal(GameObject go, float spacing)
        {
            var layout = go.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            return layout;
        }

        public static LayoutElement Layout(Component target, float preferredWidth = -1f, float preferredHeight = -1f, float flexibleWidth = -1f)
        {
            var element = target.gameObject.GetComponent<LayoutElement>();
            if (element == null) element = target.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = preferredWidth;
            element.preferredHeight = preferredHeight;
            element.flexibleWidth = flexibleWidth;
            return element;
        }

        public static bool Press(Transform root, string buttonName)
        {
            foreach (var button in root.GetComponentsInChildren<Button>(false))
            {
                if (button.name != buttonName) continue;
                if (!button.interactable) return false;
                button.onClick.Invoke();
                return true;
            }
            return false;
        }
    }
}
