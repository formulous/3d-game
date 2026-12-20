using System;
using System.Collections.Generic;
using Game.Systems;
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
        Image promptBacking;
        Text locationText;
        RectTransform aimRoot;
        CompassView compass;
        float messageUntil;
        Text gainText;
        Text pickupText;
        double targetMoney;
        double shownMoney;
        bool moneySet;
        double gainSum;
        float gainLast = -10f;
        Text weightText;
        Color pickupColor = Color.white;
        float pickupLast = -10f;
        float shownBag;

        public static readonly Color BagHaloColor = new Color(0f, 0f, 0f, 0.55f);
        public static readonly Color BagRimColor = new Color(0.92f, 0.92f, 0.92f, 0.95f);
        public static readonly Color BagBackColor = new Color(0.56f, 0.57f, 0.60f, 1f);
        public const float GainWindow = 0.6f;
        public const float GainHold = 1.6f;
        public static int MoneyDecimals = 0;

        public static string FormatMoney(double money)
        {
            return MoneyDecimals > 0 ? money.ToString("N" + MoneyDecimals) + "원" : Math.Floor(money + 0.0001).ToString("N0") + "원";
        }

        public float BagRatio { get; private set; }
        public bool BagFull { get; private set; }
        public double Money { get; private set; }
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
            UiKit.Backing("TopLeftBacking", root, new Vector2(0f, 1f), new Vector2(230f, -80f), new Vector2(620f, 210f));
            UiKit.Place(moneyText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -32f), new Vector2(600f, 56f));
            gainText = UiKit.Outlined(UiKit.Text("MoneyGain", root, "", 30, TextAnchor.UpperLeft, new Color(1f, 0.86f, 0.45f, 1f)));
            UiKit.Place(gainText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(340f, -38f), new Vector2(400f, 44f));
            toolText = UiKit.Outlined(UiKit.Text("Tool", root, "", 30, TextAnchor.UpperLeft, UiKit.SubTextColor));
            UiKit.Place(toolText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -90f), new Vector2(600f, 44f));

            bagRoot = UiKit.Place(UiKit.Rect("Bag", root), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-48f + UiSprites.BagPad, 72f - UiSprites.BagPad), new Vector2(UiSprites.BagWidth, UiSprites.BagHeight));
            var halo = UiKit.Image("Halo", bagRoot, BagHaloColor, UiSprites.BagHalo);
            UiKit.Stretch(halo.rectTransform);
            var rim = UiKit.Image("Rim", bagRoot, BagRimColor, UiSprites.BagRim);
            UiKit.Stretch(rim.rectTransform);
            var back = UiKit.Image("Silhouette", bagRoot, BagBackColor, UiSprites.Bag);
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
            weightText = UiKit.Outlined(UiKit.Text("Weight", root, "", 26, TextAnchor.LowerRight, UiKit.SubTextColor));
            UiKit.Place(weightText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-190f, 76f), new Vector2(300f, 36f));
            pickupText = UiKit.Outlined(UiKit.Text("Pickup", root, "", 32, TextAnchor.LowerRight, UiKit.TextColor));
            UiKit.Place(pickupText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-190f, 120f), new Vector2(420f, 44f));

            compass = CompassView.Create(root);
            locationText = UiKit.Outlined(UiKit.Text("Location", root, "", 30, TextAnchor.UpperCenter, UiKit.TextColor));
            UiKit.Place(locationText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(700f, 44f));

            var aim = UiKit.Place(UiKit.Rect("Aim", root), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            aimRoot = aim;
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
            promptBacking = UiKit.Backing("PromptBacking", root, new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(380f, 80f));
            promptBacking.enabled = false;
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

        public void SetMoney(double money)
        {
            Money = money;
            if (moneySet && money > targetMoney + 0.00001)
            {
                if (Time.unscaledTime - gainLast > GainWindow + GainHold) gainSum = 0;
                gainSum += money - targetMoney;
                gainLast = Time.unscaledTime;
                gainText.text = "+" + FormatMoney(gainSum);
            }
            targetMoney = money;
            if (!moneySet || money < shownMoney)
            {
                shownMoney = money;
                SetMoneyText(money);
            }
            moneySet = true;
        }

        void SetMoneyText(double value)
        {
            moneyText.text = "돈 " + FormatMoney(value);
            var x = 40f + Mathf.Max(260f, moneyText.preferredWidth + 24f);
            if (!Mathf.Approximately(gainText.rectTransform.anchoredPosition.x, x)) gainText.rectTransform.anchoredPosition = new Vector2(x, -38f);
        }

        Image pickupIcon;

        public bool PickupIconShown => pickupIcon != null && pickupIcon.enabled && pickupIcon.sprite != null;

        public void NoteOre(string oreName, Color color, string oreId = null)
        {
            oreName = oreName ?? "";
            pickupColor = Color.Lerp(color, Color.white, 0.35f);
            pickupLast = Time.unscaledTime;
            pickupText.text = "+" + oreName;
            var icon = UiSkin.Icon(string.IsNullOrEmpty(oreId) ? null : "ore_" + oreId);
            if (pickupIcon == null)
            {
                pickupIcon = UiKit.Image("PickupIcon", pickupText.transform.parent, Color.white);
                pickupIcon.preserveAspect = true;
            }
            pickupIcon.sprite = icon;
            var width = pickupText.preferredWidth;
            UiKit.Place(pickupIcon.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-190f - width - 8f, 118f), new Vector2(48f, 48f));
        }

        Image returnRing;
        Text returnText;

        public float ReturnProgress { get; private set; }
        public string ReturnLabel => returnText != null && returnText.enabled ? returnText.text : "";

        public void SetReturn(float progress, string label)
        {
            if (returnRing == null)
            {
                var ringBack = UiKit.Image("ReturnBack", transform, new Color(0f, 0f, 0f, 0.35f), UiSprites.Ring);
                UiKit.Place(ringBack.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
                ringBack.raycastTarget = false;
                returnRing = UiKit.Image("ReturnRing", ringBack.transform, UiKit.TextColor, UiSprites.Ring);
                UiKit.Stretch(returnRing.rectTransform);
                returnRing.type = Image.Type.Filled;
                returnRing.fillMethod = Image.FillMethod.Radial360;
                returnRing.fillOrigin = (int)Image.Origin360.Top;
                returnRing.fillClockwise = true;
                returnText = UiKit.Outlined(UiKit.Text("ReturnText", ringBack.transform, "", 28, TextAnchor.UpperCenter, UiKit.TextColor));
                UiKit.Place(returnText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(700f, 40f));
            }
            ReturnProgress = Mathf.Clamp01(progress);
            var shown = ReturnProgress > 0f;
            var back = returnRing.transform.parent.gameObject;
            if (back.activeSelf != shown) back.SetActive(shown);
            if (!shown) return;
            returnRing.fillAmount = ReturnProgress;
            returnText.text = label ?? "";
        }

        public string WeightText => weightText.text;

        public string MoneyText => moneyText.text;
        public string PickupText => pickupText.enabled ? pickupText.text : "";

        public void SetTool(string label)
        {
            ToolLabel = label ?? "";
            toolText.text = ToolLabel;
        }

        public void SetBag(float weight, float limit)
        {
            BagRatio = limit > 0f ? Mathf.Clamp01(weight / limit) : 0f;
            BagFull = limit > 0f && weight >= limit - 0.0001f;
            if (BagRatio < shownBag) shownBag = BagRatio;
            weightText.text = UiFormat.Weight(weight, limit);
            bagFullText.enabled = BagFull && HudConfig.Current.bagFullText;
            weightText.color = BagFull ? HudConfig.Current.WeightFullColor : UiKit.SubTextColor;
            bagFullText.color = HudConfig.Current.WeightFullColor;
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
        public string Location => locationText.text;
        public bool AimVisible => aimRoot.gameObject.activeSelf;
        public bool CompassVisible => compass.gameObject.activeSelf;
        bool compassWanted = true;
        public CompassView Compass => compass;

        public void SetLocation(string location)
        {
            location = location ?? "";
            if (locationText.text != location) locationText.text = location;
        }

        public void SetCompass(bool visible, float yaw, Vector3 position, IReadOnlyList<CompassMarker> markers)
        {
            compassWanted = visible;
            if (visible) compass.SetView(yaw, position, markers);
        }

        public void SetPrompt(string prompt)
        {
            prompt = prompt ?? "";
            if (promptText.text != prompt) promptText.text = prompt;
            var show = prompt.Length > 0;
            if (promptBacking != null && promptBacking.enabled != show) promptBacking.enabled = show;
        }

        public void ShowMessage(string message, float seconds = 2f)
        {
            messageText.text = message;
            messageUntil = Time.unscaledTime + seconds;
        }

        void Update()
        {
            var menuOpen = UiFocus.IsAnyOpen;
            if (aimRoot.gameObject.activeSelf == menuOpen) aimRoot.gameObject.SetActive(!menuOpen);
            if (promptText.enabled == menuOpen) promptText.enabled = !menuOpen;
            if (messageText.enabled == menuOpen) messageText.enabled = !menuOpen;
            if (locationText.enabled == menuOpen) locationText.enabled = !menuOpen;
            var compassShown = compassWanted && !menuOpen;
            if (compass.gameObject.activeSelf != compassShown) compass.gameObject.SetActive(compassShown);
            if (messageText.text.Length > 0 && Time.unscaledTime > messageUntil) messageText.text = "";
            TickGains(menuOpen);
            if (BagFull && HudConfig.Current.bagFullPulse)
            {
                var pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 8f);
                bagRoot.localScale = new Vector3(pulse, pulse, 1f);
            }
            else if (bagRoot.localScale != Vector3.one)
            {
                bagRoot.localScale = Vector3.one;
            }
        }

        void TickGains(bool menuOpen)
        {
            var now = Time.unscaledTime;
            if (shownMoney != targetMoney)
            {
                var step = Math.Max(Math.Abs(targetMoney - shownMoney) * Time.unscaledDeltaTime * 6.0, Time.unscaledDeltaTime * 2.0);
                shownMoney = Math.Abs(targetMoney - shownMoney) <= step ? targetMoney : shownMoney + Math.Sign(targetMoney - shownMoney) * step;
                SetMoneyText(shownMoney);
            }
            gainText.enabled = now - gainLast < GainWindow + GainHold;
            if (gainText.enabled) gainText.color = new Color(1f, 0.86f, 0.45f, Fade(now - gainLast));
            pickupText.enabled = !menuOpen && now - pickupLast < GainWindow + GainHold;
            if (pickupText.enabled) pickupText.color = new Color(pickupColor.r, pickupColor.g, pickupColor.b, Fade(now - pickupLast));
            if (pickupIcon != null)
            {
                pickupIcon.enabled = pickupText.enabled && pickupIcon.sprite != null;
                if (pickupIcon.enabled) pickupIcon.color = new Color(1f, 1f, 1f, Fade(now - pickupLast));
            }
            if (!Mathf.Approximately(shownBag, BagRatio))
            {
                shownBag = Mathf.MoveTowards(shownBag, BagRatio, Time.unscaledDeltaTime * 1.5f);
                bagFill.fillAmount = UiSprites.BagFill(shownBag);
            }
            else if (!Mathf.Approximately(bagFill.fillAmount, UiSprites.BagFill(shownBag)))
            {
                bagFill.fillAmount = UiSprites.BagFill(shownBag);
            }
        }

        static float Fade(float age)
        {
            return age < GainWindow + GainHold - 0.5f ? 1f : Mathf.Clamp01((GainWindow + GainHold - age) / 0.5f);
        }
    }
}
