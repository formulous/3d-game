using System;
using System.Collections.Generic;
using System.IO;
using Game.Gameplay;
using Game.Systems;
using Game.Systems.Audio;
using Game.UI;
using UnityEngine;

namespace Game.App
{
    public sealed class UgApp : MonoBehaviour
    {
        public const float PeriodicSaveSeconds = 120f;
        public const string SaveKind = "ug";
        public const float RevealRadius = 9f;
        public const float MapRefreshSeconds = 0.5f;
        public const float GlareHigh = 0.5f;
        public const float GlareReset = 0.15f;
        public const float FallbackGoalDepth = 300f;
        public const float ReturnHoldSeconds = 1.2f;
        public const float ReturnMinDistance = 6f;
        static readonly DepthZone[] FallbackZones =
        {
            new DepthZone { Name = "첫 굴", Top = 30f, Limit = 50f },
            new DepthZone { Name = "울림 공동", Top = 50f, Limit = 110f },
            new DepthZone { Name = "수정 동공", Top = 110f, Limit = 200f },
            new DepthZone { Name = "심층", Top = 200f, Limit = 300f },
        };

        public static UgApp Instance { get; private set; }

        public UgGame Game { get; private set; }
        public GameUi Ui { get; private set; }
        public bool StartedFromSave { get; private set; }
        public bool DugRestored { get; private set; }
        public string LastSaveReason { get; private set; } = "";
        public int MapBuildCount { get; private set; }
        public int SeenCount { get; private set; }
        public float LastSaveMs { get; private set; }
        public float LastShopOpenMs { get; private set; }
        public bool SeenRestored { get; private set; }

        UgShopSource shop;
        Texture2D mapTexture;
        byte[] mapCells;
        byte[] viewCells;
        byte[] seen;
        int seenVersion;
        int builtSeenVersion = -1;
        int lastRevealX = int.MinValue;
        int lastRevealZ = int.MinValue;
        float lastMapBuild;
        bool glareArmed;
        int mapVersion = -1;
        float nextPeriodicSave;
        int purchasesSeen;
        readonly List<CompassMarker> markers = new List<CompassMarker>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            GameBootstrap.Initialized -= OnBoot;
            GameBootstrap.Initialized += OnBoot;
        }

        static void OnBoot(GameBootstrap bootstrap)
        {
            if (UiPreview.Active || M0App.Selected) return;
            if (bootstrap.GetComponent<UgApp>() == null) bootstrap.gameObject.AddComponent<UgApp>();
        }

        void Start()
        {
            Instance = this;
            SaveStore.Kind = SaveKind;
            Ui = GameUi.Create(transform);
            Ui.MapRequested += OpenMap;
            Ui.RestartRequested += Restart;
            Ui.ShopClosed += OnShopClosed;
            Ui.Title.ContinueRequested = CloseTitle;
            Ui.Title.NewGameRequested = () =>
            {
                var inProgress = StartedFromSave || PlayClock.Seconds > 1f;
                CloseTitle();
                if (inProgress) Restart();
            };
            Ui.Ending.ContinueRequested = () => Ui.CloseEnding();
            Ui.Ending.TitleRequested = () =>
            {
                Ui.CloseEnding();
                OpenTitle();
            };
            Ui.Title.QuitRequested = () =>
            {
                Save("quit");
                Application.Quit();
            };
            var hadFile = SaveStore.Enabled && File.Exists(SaveStore.FilePath);
            var file = SaveStore.Load();
            if (hadFile && file == null) Debug.Log("[UgApp] new game (old save ignored)");
            Launch(file);
            SaveStore.Warmup();
            Sfx.Prewarm();
            var shopWarm = Ui.Shop.Prewarm(shop);
            Debug.Log($"[UgApp] warmup save {SaveStore.WarmupMs:0.0}ms shop {shopWarm:0.0}ms");
            UiFocus.Apply();
            if (!GameSettings.IsAutoRun) OpenTitle();
            if (UgSmoke.Active) gameObject.AddComponent<UgSmoke>();
        }

        void OnDestroy()
        {
            Unbind();
            if (mapTexture != null) Destroy(mapTexture);
            if (Instance == this) Instance = null;
        }

        void Launch(SaveFile file)
        {
            UgSave save = null;
            byte[] dug = null;
            byte[] savedSeen = null;
            if (file != null && !string.IsNullOrEmpty(file.game))
            {
                try
                {
                    save = JsonUtility.FromJson<UgSave>(file.game);
                    dug = SaveStore.WorldOf(file);
                    savedSeen = SaveStore.SeenOf(file);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[UgApp] save parse failed: " + e.Message);
                    save = null;
                    dug = null;
                }
            }
            try
            {
                if (UgGame.Instance != null)
                {
                    save = null;
                    Game = UgGame.Instance;
                }
                else Game = UgGame.StartGame(new UgOptions { save = save, dug = dug });
            }
            catch (Exception e)
            {
                if (save == null) throw;
                Debug.LogWarning("[UgApp] restore failed, starting new: " + e);
                save = null;
                if (UgGame.Instance != null) UgGame.Instance.Shutdown();
                Game = UgGame.StartGame(new UgOptions());
            }
            StartedFromSave = save != null;
            DugRestored = StartedFromSave && Game.DugRestored;
            if (StartedFromSave) PlayClock.Restore(file.playSeconds, file.milestones);
            else PlayClock.Reset();
            PlayClock.Running = true;
            if (StartedFromSave) Debug.Log($"[UgApp] continued {PlayClock.Format(PlayClock.Seconds)} dug={(DugRestored ? "restored" : "dropped")} from {SaveStore.FilePath}");
            else
            {
                Debug.Log("[UgApp] new game");
                PlayClock.Mark("새 게임 시작");
            }
            shop = new UgShopSource(Game);
            mapVersion = -1;
            MaxDepth = 0f;
            recordTens = -1;
            lastMoney = int.MinValue;
            ChunksBroken = 0;
            MoneyEarned = 0;
            ResetSeen(StartedFromSave ? savedSeen : null);
            glareArmed = Game.Brightness01 < GlareReset;
            purchasesSeen = Game.Purchases.Count;
            Bind();
            RefreshAll();
            nextPeriodicSave = Time.unscaledTime + PeriodicSaveSeconds;
        }

        void Bind()
        {
            Game.InteractRequested += OnInteract;
            Game.ShopExited += CloseShop;
            Game.BaseEntered += OnBaseEntered;
            Game.BasesChanged += RefreshMarkers;
            Game.StrongWallFound += OnStrongWallFound;
            Game.StrongWallOpened += OnStrongWallOpened;
            Game.AreaEntered += OnAreaEntered;
            Game.PiecePicked += OnPiecePicked;
            Game.Bag.Changed += RefreshBag;
            Game.Progress.MoneyChanged += RefreshMoney;
            Game.Progress.ToolChanged += RefreshTool;
            Game.OffersChanged += RefreshShop;
            Game.PickupRejected += OnPickupRejected;
            Game.ChunkHit += OnChunkHit;
            Game.Collapsed += OnCollapsed;
        }

        void Unbind()
        {
            if (Game == null) return;
            Game.InteractRequested -= OnInteract;
            Game.ShopExited -= CloseShop;
            Game.BaseEntered -= OnBaseEntered;
            Game.BasesChanged -= RefreshMarkers;
            Game.StrongWallFound -= OnStrongWallFound;
            Game.StrongWallOpened -= OnStrongWallOpened;
            Game.AreaEntered -= OnAreaEntered;
            Game.PiecePicked -= OnPiecePicked;
            Game.Bag.Changed -= RefreshBag;
            Game.Progress.MoneyChanged -= RefreshMoney;
            Game.Progress.ToolChanged -= RefreshTool;
            Game.OffersChanged -= RefreshShop;
            Game.PickupRejected -= OnPickupRejected;
            Game.ChunkHit -= OnChunkHit;
            Game.Collapsed -= OnCollapsed;
        }

        public int ChunksBroken { get; private set; }
        public int MoneyEarned { get; private set; }
        public int EndingCount { get; private set; }

        public void TriggerEnding()
        {
            if (Game == null || Ui.IsEndingOpen) return;
            var width = Game.MapWidth;
            var depth = Game.MapDepth;
            var cells = new byte[width * depth];
            Game.CopyMap(cells);
            var order = new float[cells.Length];
            Game.MapCellOf(Game.Player.Position, out var px, out var pz);
            var far = 1f;
            for (var z = 0; z < depth; z++)
            {
                for (var x = 0; x < width; x++)
                {
                    var i = z * width + x;
                    if (cells[i] == MapView.CellRock || cells[i] == MapView.CellSolid) continue;
                    var d = Mathf.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
                    order[i] = d;
                    if (d > far) far = d;
                }
            }
            for (var i = 0; i < order.Length; i++) order[i] /= far;
            var stats = new EndingStats
            {
                PlaySeconds = PlayClock.Seconds,
                ChunksBroken = ChunksBroken,
                MaxDepth = Mathf.Max(MaxDepth, PlayerDepth),
                MoneyEarned = MoneyEarned,
            };
            EndingCount++;
            PlayClock.Mark("심장석");
            Ui.OpenEnding(width, depth, cells, order, stats);
            Sfx.Play(SfxKind.Ending);
            Save("ending");
            Debug.Log("[UgApp] ending " + EndingView.Format(stats).Replace("\n", " / "));
        }

        void OnChunkHit(HitReport report)
        {
            if (report.result == HitResult.Break) ChunksBroken++;
            switch (report.result)
            {
                case HitResult.Bounce:
                    Sfx.Play(SfxKind.Bounce, 0.7f);
                    break;
                case HitResult.Break:
                    Sfx.Play(SfxKind.Break, 0.9f, UnityEngine.Random.Range(0.92f, 1.08f));
                    break;
                default:
                    Sfx.Play(SfxKind.Hit, 0.8f, UnityEngine.Random.Range(0.94f, 1.06f));
                    break;
            }
        }

        void OnCollapsed(int count)
        {
            if (count > 0) Sfx.Play(SfxKind.Collapse, Mathf.Clamp(0.4f + count * 0.03f, 0.4f, 1f));
        }

        void RefreshAll()
        {
            RefreshBag();
            RefreshMoney();
            RefreshTool();
            RefreshMarkers();
            RefreshDepthZones();
            Ui.Hud.SetLocation("");
        }

        void Update()
        {
            if (Game == null) return;
            Ui.Hud.SetAim(MapAim(Game.Aim));
            var focus = Game.Focus;
            Ui.Hud.SetPrompt(focus != null && !string.IsNullOrEmpty(focus.prompt) ? "E  " + focus.prompt : "");
            while (purchasesSeen < Game.Purchases.Count)
            {
                var label = Game.Purchases[purchasesSeen].label;
                PlayClock.Mark(label);
                purchasesSeen++;
                Sfx.Play(SfxKind.Buy);
                Ui.Toasts.Show(ToastKind.Purchase, label, PurchaseDetail());
            }
            RefreshMarkers();
            Ui.Hud.SetCompass(markers.Count > 0, Game.Player.Yaw, Game.Player.Position, markers);
            Reveal();
            TickGlare();
            TickDepth();
            TickReturn();
            if (Ui.IsMapOpen)
            {
                if ((seenVersion != builtSeenVersion || mapVersion != Game.MapVersion) && Time.unscaledTime - lastMapBuild >= MapRefreshSeconds) BuildMapTexture();
                Ui.Map.SetPlayer(Game.Player.Position, Game.Player.Yaw);
            }
            if (Time.unscaledTime >= nextPeriodicSave)
            {
                Save("periodic");
                nextPeriodicSave = Time.unscaledTime + PeriodicSaveSeconds;
            }
        }

        void RefreshMarkers()
        {
            markers.Clear();
            var nearest = Game != null ? Game.NearestBase : null;
            if (nearest == null) return;
            markers.Add(new CompassMarker { Label = nearest.name, Kind = MarkerKind.Base, Position = nearest.position });
        }

        public void OpenTitle()
        {
            var inProgress = StartedFromSave || PlayClock.Seconds > 1f;
            var info = inProgress ? $"기록: 가장 깊이 지하 {MaxDepthText()}  ·  플레이 {PlayClock.Format(PlayClock.Seconds)}" : "";
            Ui.OpenTitle(inProgress, info);
        }

        string MaxDepthText()
        {
            var area = Game != null ? Game.CurrentArea : null;
            var depth = Mathf.Max(MaxDepth, area != null ? area.depth : 0);
            return $"{depth:0}m";
        }

        public void CloseTitle()
        {
            Ui.CloseTitle();
        }

        void OnInteract(Interactable target)
        {
            if (target == null || UiFocus.IsAnyOpen) return;
            if (target.kind != InteractKind.Shop) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Ui.OpenShop(shop);
            Canvas.ForceUpdateCanvases();
            LastShopOpenMs = (float)watch.Elapsed.TotalMilliseconds;
            Debug.Log($"[UgApp] shop open {LastShopOpenMs:0.0}ms");
        }

        void OnBaseEntered(BaseInfo info)
        {
            Save("base");
        }

        void OnShopClosed()
        {
            Save("shop");
        }

        void OnStrongWallFound()
        {
            PlayClock.Mark("강한 벽 발견");
        }

        void OnStrongWallOpened()
        {
            PlayClock.Mark("강한 벽 통과");
            Save("wall");
        }

        void OnAreaEntered(AreaInfo area)
        {
            var name = area != null ? area.name : "";
            if (!string.IsNullOrEmpty(name)) Ui.Banner.Show(name, DepthText(area));
            Sfx.Play(SfxKind.Area, 0.8f);
            PlayClock.Mark($"{(string.IsNullOrEmpty(name) ? "공동" : name)} 진입");
            Save("area");
        }

        public static string DepthText(AreaInfo area)
        {
            return area != null && area.depth > 0 ? $"지하 {area.depth}m" : "";
        }

        void OnPiecePicked(MineralDef mineral)
        {
            if (mineral != null && mineral.tier > 0) Ui.Hud.NoteOre(mineral.name, mineral.Color, mineral.id);
            Sfx.Play(SfxKind.Pickup, mineral != null && mineral.tier > 0 ? 0.7f : 0.35f);
        }

        void OnApplicationQuit()
        {
            Save("quit");
        }

        public bool Save(string reason)
        {
            if (Game == null) return false;
            LastSaveReason = reason;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var state = JsonUtility.ToJson(Game.ExportState());
            var stateMs = watch.Elapsed.TotalMilliseconds;
            var dug = Game.ExportDug();
            var exportMs = watch.Elapsed.TotalMilliseconds;
            var ok = SaveStore.Write(state, dug, seen, reason);
            LastSaveMs = (float)watch.Elapsed.TotalMilliseconds;
            Debug.Log($"[UgApp] save {reason} total {LastSaveMs:0.0}ms state {stateMs:0.0}ms dug {exportMs - stateMs:0.0}ms write {LastSaveMs - exportMs:0.0}ms");
            return ok;
        }

        void ResetSeen(byte[] restored)
        {
            var length = Game.MapWidth * Game.MapDepth;
            SeenRestored = restored != null && restored.Length == length;
            seen = SeenRestored ? restored : new byte[length];
            SeenCount = 0;
            for (var i = 0; i < seen.Length; i++) if (seen[i] != 0) SeenCount++;
            seenVersion++;
            builtSeenVersion = -1;
            lastRevealX = int.MinValue;
            lastRevealZ = int.MinValue;
        }

        void Reveal()
        {
            if (seen == null || !Game.MapCellOf(Game.Player.Position, out var cx, out var cz)) return;
            if (cx == lastRevealX && cz == lastRevealZ) return;
            lastRevealX = cx;
            lastRevealZ = cz;
            var width = Game.MapWidth;
            var depth = Game.MapDepth;
            var radius = Mathf.CeilToInt(RevealRadius / Game.MapCellSize);
            var radiusSq = radius * radius;
            var changed = false;
            for (var z = Mathf.Max(0, cz - radius); z <= Mathf.Min(depth - 1, cz + radius); z++)
            {
                var dz = z - cz;
                for (var x = Mathf.Max(0, cx - radius); x <= Mathf.Min(width - 1, cx + radius); x++)
                {
                    var dx = x - cx;
                    if (dx * dx + dz * dz > radiusSq) continue;
                    var index = z * width + x;
                    if (seen[index] != 0) continue;
                    seen[index] = 1;
                    SeenCount++;
                    changed = true;
                }
            }
            if (changed) seenVersion++;
        }

        public bool IsSeen(int x, int z)
        {
            if (seen == null || x < 0 || z < 0 || x >= Game.MapWidth || z >= Game.MapDepth) return false;
            return seen[z * Game.MapWidth + x] != 0;
        }

        public float PlayerDepth { get; private set; }
        public float MaxDepth { get; private set; }

        void RefreshDepthZones()
        {
            Ui.Depth.SetGoal(FallbackGoalDepth);
            Ui.Depth.SetZones(FallbackZones);
        }

        public const int RecordStep = 10;
        int recordTens = -1;

        public int DepthRecords { get; private set; }

        void TickDepth()
        {
            var area = Game.CurrentArea;
            PlayerDepth = area != null ? area.depth : 0f;
            if (PlayerDepth > MaxDepth) MaxDepth = PlayerDepth;
            Ui.Depth.SetDepth(PlayerDepth, MaxDepth);
            var tens = Mathf.FloorToInt(MaxDepth / RecordStep);
            if (recordTens < 0) recordTens = tens;
            else if (tens > recordTens)
            {
                recordTens = tens;
                DepthRecords++;
                Ui.Toasts.Show(ToastKind.Record, $"깊이 기록  지하 {tens * RecordStep}m", $"심장석까지 {Mathf.Max(0f, FallbackGoalDepth - tens * RecordStep):0}m");
                Sfx.Play(SfxKind.Record, 0.8f);
            }
        }

        string PurchaseDetail()
        {
            var tool = Game.Progress.CurrentTool;
            return tool != null ? $"지금 도구: {tool.name} {tool.tier}단계" : "";
        }

        float returnHold;
        bool returnLatched;

        public int ReturnCount { get; private set; }

        void TickReturn()
        {
            var held = !UiFocus.IsAnyOpen && !ScreenFader.IsTransitioning && GameInput.IsHeld(GameInput.ReturnBase);
            if (!held)
            {
                returnLatched = false;
                if (returnHold > 0f)
                {
                    returnHold = 0f;
                    Ui.Hud.SetReturn(0f, "");
                }
                return;
            }
            if (returnLatched) return;
            var target = Game.NearestBase;
            if (target == null || Vector3.Distance(target.position, Game.Player.Position) < ReturnMinDistance)
            {
                returnLatched = true;
                Ui.Hud.ShowMessage(target == null ? "돌아갈 거점이 없음" : "이미 거점 가까이 있음", 1.2f);
                return;
            }
            returnHold += Time.unscaledDeltaTime;
            Ui.Hud.SetReturn(returnHold / ReturnHoldSeconds, $"{target.name}(으)로 귀환");
            if (returnHold < ReturnHoldSeconds) return;
            returnHold = 0f;
            returnLatched = true;
            Ui.Hud.SetReturn(0f, "");
            ReturnToBase(target);
        }

        public bool ReturnToBase(BaseInfo target)
        {
            if (target == null) return false;
            var id = target.id;
            var label = target.name;
            void Swap()
            {
                if (Game == null || !Game.Hooks.TeleportToBase(id)) return;
                ReturnCount++;
                Sfx.Play(SfxKind.Return, 0.7f);
                PlayClock.Mark($"{label} 귀환");
                Debug.Log($"[UgApp] return to base {id}");
            }
            if (!ScreenFader.Run("return", Swap)) Swap();
            return true;
        }

        void TickGlare()
        {
            var brightness = Game.Brightness01;
            if (brightness < GlareReset) glareArmed = true;
            else if (glareArmed && brightness >= GlareHigh)
            {
                glareArmed = false;
                Ui.Glare.Flash();
            }
        }

        void BuildMapTexture()
        {
            var width = Game.MapWidth;
            var depth = Game.MapDepth;
            if (mapCells == null || mapCells.Length != width * depth)
            {
                mapCells = new byte[width * depth];
                viewCells = new byte[width * depth];
            }
            Game.CopyMap(mapCells);
            for (var i = 0; i < mapCells.Length; i++)
            {
                var cell = mapCells[i];
                viewCells[i] = cell == MapView.CellCavern && seen[i] == 0 ? MapView.CellRock : cell;
            }
            mapTexture = MapView.BuildCellTexture(width, depth, viewCells, mapTexture);
            mapVersion = Game.MapVersion;
            builtSeenVersion = seenVersion;
            lastMapBuild = Time.unscaledTime;
            MapBuildCount++;
        }

        void Restart()
        {
            Ui.CloseAll();
            Unbind();
            SaveStore.Delete();
            Game.Shutdown();
            Game = null;
            Launch(null);
            Save("restart");
        }

        public void OpenMap()
        {
            var width = Game.MapWidth;
            var depth = Game.MapDepth;
            if (mapVersion != Game.MapVersion || builtSeenVersion != seenVersion || mapTexture == null || mapCells == null || mapCells.Length != width * depth) BuildMapTexture();
            var extent = MapView.OpenExtent(width, depth, viewCells);
            var square = MapView.SquareAround(new Rect(extent.x, extent.y, extent.width, extent.height), 8f, 40f);
            Ui.Map.TextureUv = new Rect(square.x / width, square.y / depth, square.width / width, square.height / depth);
            var size = Game.MapCellSize;
            var origin = Game.MapOrigin;
            var bounds = new Rect(origin.x + square.x * size, origin.z + square.y * size, square.width * size, square.height * size);
            var points = new List<MapPoint>();
            foreach (var info in Game.Bases)
            {
                if (!info.active) continue;
                points.Add(new MapPoint { Id = info.id, Name = info.name, Kind = MarkerKind.Base, Position = info.position });
            }
            Ui.OpenMap(bounds, mapTexture, points);
            Ui.Map.SetLegend($"진할수록 깊은 곳  ·  지금 지하 {PlayerDepth:0}m  ·  가장 깊이 {MaxDepth:0}m");
            Ui.Map.SetPlayer(Game.Player.Position, Game.Player.Yaw);
        }

        void CloseShop()
        {
            Ui.CloseShop();
        }

        void RefreshBag()
        {
            Ui.Hud.SetBag(Game.Bag.Weight, Game.Bag.Capacity);
            RefreshShop();
        }

        int lastMoney = int.MinValue;

        void RefreshMoney()
        {
            var money = Game.Progress.Money;
            if (lastMoney != int.MinValue && money > lastMoney)
            {
                MoneyEarned += money - lastMoney;
                if (Ui.IsShopOpen) Sfx.Play(SfxKind.Sell);
            }
            lastMoney = money;
            Ui.Hud.SetMoney(money);
        }

        void RefreshTool()
        {
            var tool = Game.Progress.CurrentTool;
            Ui.Hud.SetTool(tool != null ? $"{tool.name} {tool.tier}단계" : "");
        }

        void RefreshShop()
        {
            if (Ui.IsShopOpen) Ui.Shop.Refresh();
        }

        void OnPickupRejected()
        {
            Ui.Hud.ShowMessage("가방이 가득 차서 못 주움", 1f);
        }

        static AimDisplay MapAim(AimState aim)
        {
            switch (aim)
            {
                case AimState.Breakable:
                    return AimDisplay.Breakable;
                case AimState.TooHard:
                    return AimDisplay.TooHard;
                default:
                    return AimDisplay.None;
            }
        }
    }
}
