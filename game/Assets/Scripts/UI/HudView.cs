using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public enum AimDisplay
    {
        None,
        Breakable,
        TooHard
    }

    public sealed class HudView : MonoBehaviour
    {
        Image bagFill;
        RectTransform bagRoot;
        Text bagFullText;
        Text moneyText;
        Text toolText;
        Image aimDot;
        Image aimRing;
        RectTransform aimCross;
        Text messageText;
        Text promptText;
        float messageUntil;

        public float BagRatio { get; private set; }
        public bool BagFull { get; private set; }
        public int Money { get; private set; }
        public string ToolLabel { get; private set; } = "";
        public AimDisplay Aim { get; private set; }

        public static HudView Create(Transform canvas)
        {
            var root = UiKit.Stretch(UiKit.Rect("Hud", canvas));
            var view = root.gameObject.AddComponent<HudView>();
            view.Build(root);
            return view;
        }

        void Build(RectTransform root)
        {
            moneyText = UiKit.Outlined(UiKit.Text("Money", root, "", 40, TextAnchor.UpperLeft, UiKit.TextColor));
            UiKit.Place(moneyText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -32f), new Vector2(600f, 56f));
            toolText = UiKit.Outlined(UiKit.Text("Tool", root, "", 30, TextAnchor.UpperLeft, UiKit.SubTextColor));
            UiKit.Place(toolText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -90f), new Vector2(600f, 44f));

            bagRoot = UiKit.Place(UiKit.Rect("Bag", root), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-48f, 72f), new Vector2(128f, 160f));
            var back = UiKit.Image("Silhouette", bagRoot, UiKit.SilhouetteColor, UiSprites.Bag);
            UiKit.Stretch(back.rectTransform);
            bagFill = UiKit.Image("Fill", bagRoot, Color.white, UiSprites.Bag);
            UiKit.Stretch(bagFill.rectTransform);
            bagFill.type = Image.Type.Filled;
            bagFill.fillMethod = Image.FillMethod.Vertical;
            bagFill.fillOrigin = (int)Image.OriginVertical.Bottom;
            bagFill.fillAmount = 0f;
            bagFullText = UiKit.Outlined(UiKit.Text("BagFull", root, "가방 가득 참", 32, TextAnchor.LowerRight, UiKit.TextColor));
            UiKit.Place(bagFullText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 24f), new Vector2(400f, 44f));
            bagFullText.enabled = false;

            var aim = UiKit.Place(UiKit.Rect("Aim", root), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            aimDot = UiKit.Image("Dot", aim, UiKit.TextColor, UiSprites.Dot);
            UiKit.Place(aimDot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 8f));
            aimRing = UiKit.Image("Ring", aim, UiKit.TextColor, UiSprites.Ring);
            UiKit.Place(aimRing.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f));
            aimCross = UiKit.Place(UiKit.Rect("Cross", aim), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));
            for (var i = 0; i < 2; i++)
            {
                var bar = UiKit.Image("Bar" + i, aimCross, UiKit.SubTextColor);
                UiKit.Place(bar.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 4f));
                bar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 45f : -45f);
            }

            messageText = UiKit.Outlined(UiKit.Text("Message", root, "", 34, TextAnchor.MiddleCenter, UiKit.TextColor));
            UiKit.Place(messageText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(1000f, 50f));

            promptText = UiKit.Outlined(UiKit.Text("Prompt", root, "", 32, TextAnchor.MiddleCenter, UiKit.TextColor));
            UiKit.Place(promptText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(800f, 46f));

            foreach (var graphic in aim.GetComponentsInChildren<Image>(true))
            {
                var outline = graphic.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.7f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);
            }

            SetMoney(0);
            SetTool("");
            SetBag(0f, 1f);
            SetAim(AimDisplay.None);
        }

        public void SetMoney(int money)
        {
            Money = money;
            moneyText.text = $"돈 {money:N0}";
        }

        public void SetTool(string label)
        {
            ToolLabel = label ?? "";
            toolText.text = ToolLabel;
        }

        public void SetBag(float weight, float limit)
        {
            BagRatio = limit > 0f ? Mathf.Clamp01(weight / limit) : 0f;
            BagFull = limit > 0f && weight >= limit - 0.0001f;
            bagFill.fillAmount = BagRatio;
            bagFullText.enabled = BagFull;
        }

        public void SetAim(AimDisplay aim)
        {
            Aim = aim;
            aimDot.enabled = aim != AimDisplay.TooHard;
            aimDot.color = aim == AimDisplay.None ? UiKit.SubTextColor : UiKit.TextColor;
            aimRing.enabled = aim == AimDisplay.Breakable;
            aimCross.gameObject.SetActive(aim == AimDisplay.TooHard);
        }

        public string Prompt => promptText.text;

        public void SetPrompt(string prompt)
        {
            prompt = prompt ?? "";
            if (promptText.text != prompt) promptText.text = prompt;
        }

        public void ShowMessage(string message, float seconds = 2f)
        {
            messageText.text = message;
            messageUntil = Time.unscaledTime + seconds;
        }

        void Update()
        {
            if (messageText.text.Length > 0 && Time.unscaledTime > messageUntil) messageText.text = "";
            if (BagFull)
            {
                var pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 8f);
                bagRoot.localScale = new Vector3(pulse, pulse, 1f);
                bagFullText.color = Color.Lerp(UiKit.SubTextColor, UiKit.TextColor, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f));
            }
            else if (bagRoot.localScale != Vector3.one)
            {
                bagRoot.localScale = Vector3.one;
            }
        }
    }
}
