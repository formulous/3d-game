using System;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public struct EndingStats
    {
        public float PlaySeconds;
        public int ChunksBroken;
        public float MaxDepth;
        public int MoneyEarned;
    }

    public sealed class EndingView : MonoBehaviour
    {
        public const float SpreadSeconds = 6f;
        public const float StatsDelay = 0.8f;
        public const string ContinueButton = "Button_EndingContinue";
        public const string TitleButton = "Button_EndingTitle";
        static readonly Color32 Dark = new Color32(6, 6, 9, 255);
        static readonly Color32 Rock = new Color32(26, 24, 28, 255);

        RawImage mapImage;
        Texture2D texture;
        Color32[] pixels;
        float[] order;
        bool[] open;
        Color32[] lit;
        int litCount;
        int openCount;
        float started;
        bool statsShown;
        CanvasGroup statsGroup;
        Image backdrop;
        Image shade;
        static float TextShadeWidth => Mathf.Clamp01(HudConfig.Current.endingShadeWidth);
        static float TextShadeAlpha => Mathf.Clamp01(HudConfig.Current.endingShadeAlpha);
        public float ShadeAlpha => shade != null ? shade.color.a : 0f;
        Text headline;
        Text statsText;

        public bool IsOpen => gameObject.activeSelf;
        public float Progress { get; private set; }
        public int LitCount => litCount;
        public int OpenCount => openCount;
        public bool StatsShown => statsShown;
        public string StatsText => statsText.text;
        public Action ContinueRequested;
        public Action TitleRequested;

        public static EndingView Create(Transform canvas)
        {
            var root = UiKit.Stretch(UiKit.Rect("Ending", canvas));
            var view = root.gameObject.AddComponent<EndingView>();
            view.Build(root);
            root.gameObject.SetActive(false);
            return view;
        }

        void Build(RectTransform root)
        {
            var back = UiKit.Image("Back", root, new Color(0.01f, 0.01f, 0.015f, 1f));
            back.raycastTarget = true;
            UiKit.Stretch(back.rectTransform);
            var art = UiSkin.EndingBackdrop;
            if (art != null)
            {
                backdrop = UiKit.Image("Backdrop", root, new Color(1f, 1f, 1f, 0f), art);
                UiKit.Stretch(backdrop.rectTransform);
            }
            shade = UiKit.Image("TextShade", root, new Color(0f, 0f, 0f, 0f), UiSprites.FadeRight);
            shade.rectTransform.anchorMin = new Vector2(0f, 0f);
            shade.rectTransform.anchorMax = new Vector2(TextShadeWidth, 1f);
            shade.rectTransform.offsetMin = Vector2.zero;
            shade.rectTransform.offsetMax = Vector2.zero;
            var mapGo = new GameObject("Map", typeof(RectTransform), typeof(RawImage));
            mapGo.transform.SetParent(root, false);
            mapImage = mapGo.GetComponent<RawImage>();
            mapImage.raycastTarget = false;
            UiKit.Place(mapImage.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(300f, 0f), new Vector2(860f, 860f));

            headline = UiKit.Outlined(UiKit.Text("Headline", root, "심장석을 캤음", 72, TextAnchor.MiddleLeft, new Color(1f, 0.86f, 0.55f, 1f)));
            UiKit.Place(headline.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-860f, 300f), new Vector2(760f, 100f));

            var stats = UiKit.Place(UiKit.Rect("Stats", root), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(-860f, 220f), new Vector2(700f, 600f));
            statsGroup = stats.gameObject.AddComponent<CanvasGroup>();
            UiKit.Vertical(stats.gameObject, 18f, new RectOffset(0, 0, 0, 0)).childAlignment = TextAnchor.UpperLeft;
            statsText = UiKit.Text("Record", stats, "", 36, TextAnchor.UpperLeft, UiKit.TextColor);
            statsText.lineSpacing = 1.25f;
            UiKit.Layout(statsText, preferredHeight: 300f);
            var cont = UiKit.Button(ContinueButton, stats, "계속 파기", () => ContinueRequested?.Invoke(), 32);
            UiKit.Layout(cont, preferredHeight: 72f);
            var title = UiKit.Button(TitleButton, stats, "제목으로", () => TitleRequested?.Invoke(), 32);
            UiKit.Layout(title, preferredHeight: 72f);
        }

        public void Play(int width, int height, byte[] cells, float[] cellOrder, EndingStats stats)
        {
            if (texture == null || texture.width != width || texture.height != height)
            {
                if (texture != null) Destroy(texture);
                texture = new Texture2D(Mathf.Max(1, width), Mathf.Max(1, height), TextureFormat.RGBA32, false);
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
            }
            var count = width * height;
            pixels = new Color32[count];
            order = new float[count];
            open = new bool[count];
            lit = new Color32[count];
            openCount = 0;
            for (var i = 0; i < count; i++)
            {
                var c = cells != null && i < cells.Length ? cells[i] : MapView.CellRock;
                open[i] = c == MapView.CellDug || c == MapView.CellCavern || c == MapView.CellWall;
                order[i] = cellOrder != null && i < cellOrder.Length ? Mathf.Clamp01(cellOrder[i]) : 1f;
                pixels[i] = open[i] ? Rock : Dark;
                if (!open[i]) continue;
                openCount++;
                var warm = 1f - order[i] * 0.45f;
                lit[i] = c == MapView.CellCavern
                    ? new Color32((byte)(200 * warm), (byte)(180 * warm), (byte)(140 * warm), 255)
                    : new Color32((byte)(255 * warm), (byte)(205 * warm), (byte)(110 * warm), 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            mapImage.texture = texture;
            var aspect = height > 0 ? (float)width / height : 1f;
            mapImage.rectTransform.sizeDelta = aspect >= 1f ? new Vector2(860f, 860f / aspect) : new Vector2(860f * aspect, 860f);
            statsText.text = Format(stats);
            statsGroup.alpha = 0f;
            statsGroup.interactable = false;
            statsGroup.blocksRaycasts = false;
            statsShown = false;
            if (backdrop != null) backdrop.color = new Color(1f, 1f, 1f, 0f);
            if (shade != null) shade.color = new Color(0f, 0f, 0f, 0f);
            mapImage.color = Color.white;
            litCount = 0;
            Progress = 0f;
            started = Time.unscaledTime;
            gameObject.SetActive(true);
        }

        public static string Format(EndingStats stats)
        {
            return $"플레이 시간   {FormatTime(stats.PlaySeconds)}\n판 덩어리     {stats.ChunksBroken:N0}개\n가장 깊이     지하 {stats.MaxDepth:0}m\n번 돈         {stats.MoneyEarned:N0}";
        }

        static string FormatTime(float seconds)
        {
            var total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            var h = total / 3600;
            var m = total / 60 % 60;
            var s = total % 60;
            return h > 0 ? $"{h}시간 {m:00}분 {s:00}초" : $"{m}분 {s:00}초";
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        public bool Press(string buttonName)
        {
            return IsOpen && UiKit.Press(transform, buttonName);
        }

        public void Skip()
        {
            started = Time.unscaledTime - SpreadSeconds - StatsDelay - 1f;
        }

        void Update()
        {
            if (pixels == null) return;
            var age = Time.unscaledTime - started;
            var progress = Mathf.Clamp01(age / SpreadSeconds);
            if (progress > Progress || litCount < openCount)
            {
                Progress = progress;
                var eased = 1f - (1f - progress) * (1f - progress);
                var changed = false;
                for (var i = 0; i < pixels.Length; i++)
                {
                    if (!open[i] || pixels[i].Equals(lit[i])) continue;
                    if (order[i] > eased) continue;
                    pixels[i] = lit[i];
                    litCount++;
                    changed = true;
                }
                if (changed)
                {
                    texture.SetPixels32(pixels);
                    texture.Apply();
                }
            }
            if (!statsShown && age >= SpreadSeconds + StatsDelay)
            {
                statsShown = true;
                statsGroup.interactable = true;
                statsGroup.blocksRaycasts = true;
            }
            if (statsShown && statsGroup.alpha < 1f)
            {
                statsGroup.alpha = Mathf.MoveTowards(statsGroup.alpha, 1f, Time.unscaledDeltaTime * 2f);
                if (backdrop != null) backdrop.color = new Color(1f, 1f, 1f, statsGroup.alpha);
                if (shade != null) shade.color = new Color(0f, 0f, 0f, statsGroup.alpha * TextShadeAlpha);
                mapImage.color = new Color(1f, 1f, 1f, 1f - statsGroup.alpha);
            }
        }

        void OnDestroy()
        {
            if (texture != null) Destroy(texture);
        }
    }
}
