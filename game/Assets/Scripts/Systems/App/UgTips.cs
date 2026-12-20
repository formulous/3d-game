using System;
using System.Collections.Generic;
using System.IO;
using Game.Gameplay;
using Game.Systems;
using Game.UI;
using UnityEngine;

namespace Game.App
{
    public sealed class UgTips : MonoBehaviour
    {
        public const string FileName = "tips.json";
        public const float Gap = 1.5f;
        public const float StartDelay = 2.5f;
        public const float BagFull = 0.95f;
        public const float ReturnDistance = 25f;

        [Serializable]
        sealed class TipsFile
        {
            public List<string> seen = new List<string>();
        }

        static readonly Dictionary<string, string> Texts = new Dictionary<string, string>
        {
            { "mine", "왼쪽 클릭을 누르고 있으면 앞의 돌을 캠  ·  WASD 이동 · Space 점프" },
            { "pickup", "깨진 조각은 다가가면 가방에 들어옴" },
            { "bag", "가방이 가득 참 — 판매대로 가서 E로 팔기 (R 길게: 거점으로 귀환)" },
            { "shop", "판매대: 광물을 팔고 더 좋은 도구를 삼  ·  E 닫기" },
            { "buy", "도구를 샀음 — 전에 튕기던 돌도 이제 깨짐" },
            { "bounce", "튕김 = 더 강한 도구가 필요함 (판매대에서 구매)" },
            { "return", "R을 길게 누르면 거점으로 돌아감" },
            { "map", "Tab: 지도  ·  나침반 표시가 거점·관문 방향" },
            { "gear:elevator", "승강기: 판매대 아래쪽 '승강기' 버튼으로 거점 사이 이동" },
            { "gear:shop", "휴대 판매대: B로 어디서든 판매대 열기" },
            { "gear:detector", "탐지기: 가까운 광석이 나침반에 표시됨" },
        };

        UgApp app;
        UgGame game;
        TipsFile file = new TipsFile();
        readonly Queue<string> queue = new Queue<string>();
        float startedAt;
        float nextAt;
        Vector3 home;
        int purchasesSeen;

        public int Shown { get; private set; }
        public IReadOnlyList<string> Seen => file.seen;
        public static string PathFor(string savePath) => Path.Combine(Path.GetDirectoryName(savePath) ?? "", FileName);
        public static string FilePath => PathFor(SaveStore.FilePath);
        public static string TextOf(string id) => Texts.TryGetValue(id, out var t) ? t : "";

        public void Bind(UgApp owner, UgGame target)
        {
            Unbind();
            app = owner;
            game = target;
            if (game == null) return;
            Load();
            startedAt = Time.unscaledTime;
            nextAt = startedAt + StartDelay;
            home = game.Player != null ? game.Player.Position : Vector3.zero;
            purchasesSeen = game.Purchases.Count;
            game.ChunkHit += OnHit;
            game.PiecePicked += OnPicked;
            Want("mine");
        }

        public void Unbind()
        {
            if (game == null) return;
            game.ChunkHit -= OnHit;
            game.PiecePicked -= OnPicked;
            game = null;
            queue.Clear();
        }

        void OnDestroy()
        {
            Unbind();
        }

        void Load()
        {
            file = new TipsFile();
            if (!SaveStore.Enabled) return;
            try
            {
                if (File.Exists(FilePath)) file = JsonUtility.FromJson<TipsFile>(File.ReadAllText(FilePath)) ?? new TipsFile();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UgTips] load failed: " + e.Message);
                file = new TipsFile();
            }
        }

        void Store()
        {
            if (!SaveStore.Enabled) return;
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(file));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UgTips] save failed: " + e.Message);
            }
        }

        public bool HasSeen(string id) => file.seen.Contains(id);

        public void Want(string id)
        {
            if (HasSeen(id) || queue.Contains(id) || !Texts.ContainsKey(id)) return;
            queue.Enqueue(id);
        }

        void OnHit(HitReport report)
        {
            if (report.result == HitResult.Bounce) Want("bounce");
        }

        void OnPicked(MineralDef mineral)
        {
            Want("pickup");
        }

        void Update()
        {
            if (game == null || app == null) return;
            if (app.Ui.IsShopOpen) Want("shop");
            if (game.Bag != null && game.Bag.Fill01 >= BagFull) Want("bag");
            if (purchasesSeen < game.Purchases.Count)
            {
                purchasesSeen = game.Purchases.Count;
                Want("buy");
            }
            if (game.HasElevator) Want("gear:elevator");
            if (game.HasPortableShop) Want("gear:shop");
            if (game.DetectorTier > 0) Want("gear:detector");
            if (game.Progress.Money > 0) Want("map");
            if (game.Player != null && (game.Player.Position - home).magnitude > ReturnDistance) Want("return");
            if (queue.Count == 0 || Time.unscaledTime < nextAt || UiFocus.IsAnyOpen || app.Ui.Hint.Showing) return;
            var next = queue.Dequeue();
            if (HasSeen(next)) return;
            file.seen.Add(next);
            Store();
            Shown++;
            app.Ui.Hint.Show(Texts[next]);
            nextAt = Time.unscaledTime + HintView.DefaultSeconds + Gap;
            Debug.Log("[UgTips] " + next);
        }

        public static void ResetFile()
        {
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UgTips] reset failed: " + e.Message);
            }
        }
    }
}
