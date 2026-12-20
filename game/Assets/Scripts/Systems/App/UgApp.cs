using System;
using System.Collections;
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
        public const float ReturnMinDistance = 6f;
        public const float DefaultReturnHoldSeconds = 1.2f;

        public static UgApp Instance { get; private set; }

        public UgGame Game { get; private set; }
        public GameUi Ui { get; private set; }
        public ZoneLook Look { get; private set; }
        public FxPlayer Fx { get; private set; }
        public UgFx FxBinding { get; private set; }
        public UgToolView ToolView { get; private set; }
        public UgTips Tips { get; private set; }
        public UgScatter Scatter { get; private set; }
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
        float[] mapDepths;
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
        public IReadOnlyList<CompassMarker> Markers => markers;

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
            Look = ZoneLook.Create(transform);
            Fx = FxPlayer.Create(transform);
            FxBinding = gameObject.AddComponent<UgFx>();
            Scatter = gameObject.AddComponent<UgScatter>();
            ToolView = gameObject.AddComponent<UgToolView>();
            gameObject.AddComponent<UgRenderBudget>();
            Tips = gameObject.AddComponent<UgTips>();
            Ui.MapRequested += OpenMap;
            Ui.RestartRequested += Restart;
            Ui.ShopClosed += OnShopClosed;
            Ui.Title.ContinueRequested = CloseTitle;
            Ui.Title.NewGameRequested = () =>
            {
                var inProgress = InProgress;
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
            if (SaveStore.LastIgnoredVersion > 0)
            {
                OldSaveVersion = SaveStore.LastIgnoredVersion;
                OldSavePlaySeconds = SaveStore.LastIgnoredPlaySeconds;
            }
            Launch(file);
            SaveStore.Warmup();
            Sfx.Prewarm();
            var shopWarm = Ui.Shop.Prewarm(shop);
            Debug.Log($"[UgApp] warmup save {SaveStore.WarmupMs:0.0}ms shop {shopWarm:0.0}ms");
            UiFocus.Apply();
            if (!GameSettings.IsAutoRun) OpenTitle();
            if (UgSmoke.Active) gameObject.AddComponent<UgSmoke>();
            if (UgShowcase.Active) gameObject.AddComponent<UgShowcase>();
            if (UgTour.Active) gameObject.AddComponent<UgTour>();
            if (UgFilm.Active) gameObject.AddComponent<UgFilm>();
        }

        void OnDestroy()
        {
            Unbind();
            if (mapTexture != null) Destroy(mapTexture);
            if (Instance == this) Instance = null;
        }

        public static readonly int CurrentGameVersion = new UgSave().version;
        public int OldSaveVersion { get; private set; }
        public float OldSavePlaySeconds { get; private set; }

        public string OldSaveNotice => OldSaveVersion > 0 ? $"이전 버전 저장이라 새 게임으로 시작함 (이전 플레이 {PlayClock.Format(OldSavePlaySeconds)})" : "";

        int launchMoney;
        int launchPurchases;

        public bool InProgress => StartedFromSave || PlayClock.Seconds > 1f || (Game != null && (Game.Progress.Money != launchMoney || Game.Purchases.Count != launchPurchases || Game.MaxDepth > launchDepth + 1f));
        float launchDepth;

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
                    if (save != null && save.version < CurrentGameVersion)
                    {
                        OldSaveVersion = Math.Max(1, save.version);
                        OldSavePlaySeconds = file.playSeconds;
                        Debug.Log($"[UgApp] old save structure v{save.version} dropped, new game");
                        save = null;
                        file = null;
                    }
                    else
                    {
                        dug = SaveStore.WorldOf(file);
                        savedSeen = SaveStore.SeenOf(file);
                    }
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
            launchMoney = Game.Progress.Money;
            launchPurchases = Game.Purchases.Count;
            launchDepth = Game.MaxDepth;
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
            lastMoney = int.MinValue;
            ResetSeen(StartedFromSave ? savedSeen : null);
            seenSector = Game.Sector;
            glareArmed = Game.Brightness01 < GlareReset;
            purchasesSeen = Game.Purchases.Count;
            Bind();
            RefreshAll();
            if (Look != null) Look.SetZone(Game.CurrentArea != null ? Game.CurrentArea.id : "", true);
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
            Game.DepthRecord += OnDepthRecord;
            Game.NewOreFound += OnNewOre;
            Game.Landed += OnLanded;
            Game.PlayerStruck += OnPlayerStruck;
            Game.LimitReached += OnLimitReached;
            Game.HeartstoneMined += TriggerEnding;
            Game.MapSectorChanged += OnSectorChanged;
            Game.StrongFloorOpened += OnStrongFloorOpened;
            knownGrade = Game.Progress.CurrentTool != null ? Game.Progress.CurrentTool.grade : 0;
            Game.GateOpened += OnGateOpened;
            Game.GateReady += OnGateReady;
            FxBinding.Bind(Game, Fx);
            ToolView.Bind(Game);
            if (!GameSettings.IsAutoRun || UgSmoke.Active) Tips.Bind(this, Game);
            Game.Discovered += OnDiscovered;
            Game.HeartStage += OnHeartStage;
            Game.CollapseCombo += OnCombo;
            Game.ChunksLanded += OnLanded;
            Scatter.Bind(Game);
            Ui.Shop.ElevatorRequested = OpenElevator;
            Ui.Elevator.TravelRequested = id => Travel(id);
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
            Game.DepthRecord -= OnDepthRecord;
            Game.NewOreFound -= OnNewOre;
            Game.Landed -= OnLanded;
            Game.PlayerStruck -= OnPlayerStruck;
            Game.LimitReached -= OnLimitReached;
            Game.HeartstoneMined -= TriggerEnding;
            Game.MapSectorChanged -= OnSectorChanged;
            Game.StrongFloorOpened -= OnStrongFloorOpened;
            Game.GateOpened -= OnGateOpened;
            Game.GateReady -= OnGateReady;
            FxBinding.Unbind();
            Scatter.Unbind();
            ToolView.Unbind();
            Tips.Unbind();
            Game.Discovered -= OnDiscovered;
            Game.HeartStage -= OnHeartStage;
            Game.CollapseCombo -= OnCombo;
            Game.ChunksLanded -= OnLanded;
        }

        public int ChunksBroken => Game != null ? Game.ChunksBroken : 0;
        public int MoneyEarned => Game != null ? Game.MoneyEarned : 0;
        public int EndingCount { get; private set; }
        public const string AutoplayArg = "-ugAutoplay";
        public const float BotEndingSeconds = 3f;

        IEnumerator CloseEndingForBot()
        {
            yield return new WaitForSecondsRealtime(BotEndingSeconds);
            if (Ui.IsEndingOpen) Ui.CloseEnding();
            Debug.Log("[UgApp] ending closed for autoplay");
        }

        public void TriggerEnding()
        {
            if (Game == null || Ui.IsEndingOpen) return;
            var width = Game.MapWidth;
            var depth = Game.MapDepth;
            var cells = new byte[width * depth];
            Game.CopyMap(cells);
            var order = EndingOrder(width, depth, cells);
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
            if (Array.IndexOf(Environment.GetCommandLineArgs(), AutoplayArg) >= 0) StartCoroutine(CloseEndingForBot());
            Sfx.Play(SfxKind.Ending);
            Save("ending");
            Debug.Log("[UgApp] ending " + EndingView.Format(stats).Replace("\n", " / "));
        }

        float[] EndingOrder(int width, int depth, byte[] cells)
        {
            var order = new float[cells.Length];
            var depths = new float[cells.Length];
            Game.CopyMapDepth(depths);
            Game.MapCellOf(Game.Player.Position, out var px, out var pz);
            var shallow = float.MaxValue;
            var deep = 0f;
            var far = 1f;
            for (var i = 0; i < depths.Length; i++)
            {
                if (depths[i] <= 0f) continue;
                shallow = Mathf.Min(shallow, depths[i]);
                deep = Mathf.Max(deep, depths[i]);
            }
            for (var z = 0; z < depth; z++)
            {
                for (var x = 0; x < width; x++)
                {
                    var d = Mathf.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
                    if (d > far) far = d;
                }
            }
            var span = Mathf.Max(1f, deep - shallow);
            for (var z = 0; z < depth; z++)
            {
                for (var x = 0; x < width; x++)
                {
                    var i = z * width + x;
                    var byDepth = depths[i] > 0f ? 1f - (depths[i] - shallow) / span : 1f;
                    var byDistance = Mathf.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz)) / far;
                    order[i] = Mathf.Clamp01(0.6f * byDepth + 0.4f * byDistance);
                }
            }
            return order;
        }

        public static float ToolPitch(string family)
        {
            switch (family)
            {
                case "drill": return 1.45f;
                case "charge": return 0.62f;
                default: return 1f;
            }
        }

        public static float ToolVolume(string family)
        {
            switch (family)
            {
                case "drill": return 0.45f;
                case "charge": return 1f;
                default: return 0.85f;
            }
        }

        public static float PickupPitch(MineralDef mineral)
        {
            if (mineral == null || mineral.tier <= 0) return 0.9f;
            return Mathf.Min(1.6f, 1f + (mineral.tier - 1) * 0.09f);
        }

        public const float CollapseGap = 0.22f;
        int pendingCollapse;
        float lastCollapseSfx = -100f;
        int lastChargeFrame = -1;
        public int CollapseSfxCount { get; private set; }
        public int CollapseMerged { get; private set; }

        void OnChunkHit(HitReport report)
        {
            var family = Game.Progress.CurrentTool != null ? Game.Progress.CurrentTool.family : "pickaxe";
            var pitch = ToolPitch(family);
            var volume = ToolVolume(family);
            switch (report.result)
            {
                case HitResult.Bounce:
                    Sfx.Play(SfxKind.Bounce, 0.7f, pitch > 1f ? 1.2f : 1f);
                    break;
                case HitResult.Break:
                    if (family == "charge")
                    {
                        if (lastChargeFrame == Time.frameCount) break;
                        lastChargeFrame = Time.frameCount;
                        Sfx.Play(SfxKind.Collapse, 0.9f, 0.7f);
                    }
                    Sfx.Play(SfxKind.Break, 0.9f * volume, pitch * UnityEngine.Random.Range(0.92f, 1.08f));
                    break;
                default:
                    Sfx.Play(SfxKind.Hit, 0.8f * volume, pitch * UnityEngine.Random.Range(0.94f, 1.06f));
                    break;
            }
        }

        void OnCollapsed(int count)
        {
            if (count <= 0) return;
            if (pendingCollapse > 0) CollapseMerged++;
            pendingCollapse += count;
            FlushCollapse();
        }

        void FlushCollapse()
        {
            if (pendingCollapse <= 0 || Time.unscaledTime - lastCollapseSfx < CollapseGap) return;
            var count = pendingCollapse;
            pendingCollapse = 0;
            lastCollapseSfx = Time.unscaledTime;
            CollapseSfxCount++;
            Sfx.Play(SfxKind.Collapse, Mathf.Clamp(0.4f + count * 0.03f, 0.4f, 1f), Mathf.Lerp(1.05f, 0.8f, Mathf.Clamp01(count / 40f)));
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

        public static float LastUpdateMs { get; private set; }
        readonly System.Diagnostics.Stopwatch updateWatch = new System.Diagnostics.Stopwatch();

        void Update()
        {
            if (Game == null) return;
            updateWatch.Restart();
            FlushCollapse();
            UpdateApp();
            LastUpdateMs = (float)updateWatch.Elapsed.TotalMilliseconds;
        }

        void UpdateApp()
        {
            Ui.Hud.SetAim(MapAim(Game.Aim));
            var focus = Game.Focus;
            Ui.Hud.SetPrompt(focus != null && !string.IsNullOrEmpty(focus.prompt) ? "E  " + focus.prompt : "");
            while (purchasesSeen < Game.Purchases.Count)
            {
                var label = Game.Purchases[purchasesSeen].label;
                PlayClock.Mark(label);
                purchasesSeen++;
                Sfx.Play(SfxKind.Buy);
                var icon = Time.frameCount - UgShopSource.LastPurchaseFrame <= 2 ? UiSkin.Icon(UgShopSource.LastPurchaseIcon) : null;
                var unlocked = NewlyBreakable();
                var detail = PurchaseDetail();
                if (unlocked.Length > 0) detail = (detail.Length > 0 ? detail + "  ·  " : "") + "이제 캘 수 있음: " + unlocked;
                Ui.Toasts.Show(ToastKind.Purchase, label, detail, icon);
                LastPurchaseDetail = detail;
                Ui.Moment.Flash(unlocked.Length > 0 ? new Color(1f, 0.82f, 0.4f) : new Color(1f, 0.95f, 0.85f));
                if (unlocked.Length > 0) Sfx.Play(SfxKind.Record, 0.7f, 1.25f);
            }
            TickDetect();
            if (GameInput.WasPressed(GameInput.PortableShop)) OpenPortableShop();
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
            if (Game == null) return;
            var nearest = Game.NearestBase;
            if (nearest != null) markers.Add(new CompassMarker { Label = nearest.name, Kind = MarkerKind.Base, Position = nearest.position });
            var heart = Game.HeartstonePosition;
            var hasGate = Game.NextGate(out var gatePosition, out var gateLabel, out var gateBreakable);
            if (hasGate && (heart == Vector3.zero || (gatePosition - heart).sqrMagnitude > 1f))
            {
                markers.Add(new CompassMarker { Label = GateMarkerLabel(gateLabel, gateBreakable), Kind = MarkerKind.Gate, Position = gatePosition, Tint = gateBreakable ? UiSkin.Good : UiSkin.Blocked });
            }
            if (heart != Vector3.zero) markers.Add(new CompassMarker { Label = "심장석", Kind = MarkerKind.Gate, Position = heart, Tint = HeartTint });
            foreach (var hit in detected) markers.Add(new CompassMarker { Label = hit.mineral.name, Kind = MarkerKind.Ore, Position = hit.position, Tint = hit.mineral.Color });
        }

        public static string GateMarkerLabel(string label, bool breakable)
        {
            return breakable ? label + " · 뚫을 수 있음" : label + " · 더 강한 도구 필요";
        }

        public int GateReadyCount { get; private set; }

        void OnGateReady(string label)
        {
            GateReadyCount++;
            Sfx.Play(SfxKind.Record, 0.8f);
            Ui.Toasts.Show(ToastKind.Unlock, label + " 뚫기 가능", "나침반 표시를 따라가 볼 것");
            RefreshMarkers();
        }

        public static readonly Color HeartTint = new Color(1f, 0.45f, 0.25f, 1f);
        public const float DetectSeconds = 0.5f;
        public const int DetectShown = 3;
        readonly List<DetectHit> detectBuffer = new List<DetectHit>();
        readonly List<DetectHit> detected = new List<DetectHit>();
        float nextDetect;
        public int DetectedCount => detected.Count;
        readonly Dictionary<int, byte[]> sectorSeen = new Dictionary<int, byte[]>();
        int seenSector;
        public int SectorChanges { get; private set; }

        void TickDetect()
        {
            if (Time.unscaledTime < nextDetect) return;
            nextDetect = Time.unscaledTime + DetectSeconds;
            detected.Clear();
            if (Game.DetectorTier <= 0) return;
            Game.Detect(detectBuffer);
            var p = Game.Player.Position;
            detectBuffer.Sort((a, b) => (a.position - p).sqrMagnitude.CompareTo((b.position - p).sqrMagnitude));
            for (var i = 0; i < detectBuffer.Count && detected.Count < DetectShown; i++) detected.Add(detectBuffer[i]);
        }

        public bool ElevatorAvailable => Game != null && Game.HasElevator && Game.TravelTargets().Count > 1;

        public void OpenElevator()
        {
            if (Game == null || !Game.HasElevator) return;
            var here = Game.Focus != null ? Game.Focus.id : "";
            var stops = new List<ElevatorStop>();
            foreach (var info in Game.TravelTargets())
            {
                var current = info.id == here;
                var available = Game.CanTravel(info.id);
                stops.Add(new ElevatorStop
                {
                    Id = info.id,
                    Name = info.name,
                    Depth = Game.World.DepthOf(info.position.y),
                    Current = current,
                    Available = available,
                    Reason = current || available ? "" : "못 감",
                });
            }
            Ui.CloseShop();
            Ui.OpenElevator(stops);
        }

        public bool Travel(string baseId)
        {
            if (Game == null || !Game.TravelTo(baseId)) return false;
            Ui.CloseElevator();
            Sfx.Play(SfxKind.Return);
            RefreshMarkers();
            Save("travel");
            return true;
        }

        public bool OpenPortableShop()
        {
            if (Game == null || UiFocus.IsAnyOpen) return false;
            if (!Game.HasPortableShop)
            {
                Ui.Hud.ShowMessage("휴대 판매대가 없음. 판매대에서 살 수 있음", 1.5f);
                return false;
            }
            Ui.OpenShop(shop, true);
            return Ui.IsShopOpen;
        }

        void OnSectorChanged()
        {
            if (seen != null) sectorSeen[seenSector] = seen;
            seenSector = Game.Sector;
            sectorSeen.TryGetValue(seenSector, out var restored);
            ResetSeen(restored);
            mapDepths = null;
            detected.Clear();
            nextDetect = 0f;
            SectorChanges++;
            RefreshDepthZones();
            RefreshMarkers();
            if (Look != null && Game.CurrentArea != null) Look.SetZone(Game.CurrentArea.id);
        }

        void OnStrongFloorOpened()
        {
            PlayClock.Mark("강한 바닥 통과");
            BreachMoment(ZoneName(Game.Sector * 2 + 2), ZoneDepth(Game.Sector * 2 + 2));
            Ui.Toasts.Show(ToastKind.Unlock, "아래로 가는 길이 열림", "");
            Save("floor");
        }

        void OnGateOpened(string areaId)
        {
            var name = "";
            foreach (var zone in Game.Zones) if (zone.id == areaId) name = zone.name;
            Ui.Toasts.Show(ToastKind.Unlock, "새 길이 열림", name);
        }

        public void OpenTitle()
        {
            var inProgress = InProgress;
            var info = inProgress ? $"기록: 가장 깊이 지하 {MaxDepthText()}  ·  플레이 {PlayClock.Format(PlayClock.Seconds)}" : "";
            if (!StartedFromSave && OldSaveVersion > 0 && PlayClock.Seconds < 60f) info = OldSaveNotice;
            Ui.OpenTitle(inProgress, info);
        }

        string MaxDepthText()
        {
            var depth = MaxDepth;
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
            Ui.OpenShop(shop, false, ElevatorAvailable);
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

        public const float BreachBannerSeconds = 12f;
        string breachBanner = "";
        float breachBannerAt = -100f;
        public int BreachMoments { get; private set; }

        void BreachMoment(string name, string subtitle)
        {
            BreachMoments++;
            Sfx.Play(SfxKind.Collapse, 1f, 0.72f);
            Sfx.Play(SfxKind.Area, 0.9f);
            Ui.Moment.Flash(new Color(1f, 0.9f, 0.7f));
            if (string.IsNullOrEmpty(name)) return;
            Ui.Banner.Show(name, subtitle);
            Ui.Moment.Bars();
            breachBanner = name;
            breachBannerAt = Time.unscaledTime;
        }

        string ZoneDepth(int index)
        {
            return index >= 0 && index < Game.Zones.Count ? $"지하 {Mathf.RoundToInt(Game.Zones[index].top)}m" : "";
        }

        string ZoneName(int index)
        {
            return index >= 0 && index < Game.Zones.Count ? Game.Zones[index].name : "";
        }

        void OnStrongWallOpened()
        {
            BreachMoment(ZoneName(Game.Sector * 2 + 1), ZoneDepth(Game.Sector * 2 + 1));
            PlayClock.Mark("강한 벽 통과");
            Save("wall");
        }

        void OnAreaEntered(AreaInfo area)
        {
            var name = area != null ? area.name : "";
            var repeated = name == breachBanner && Time.unscaledTime - breachBannerAt < BreachBannerSeconds;
            if (!string.IsNullOrEmpty(name) && !repeated)
            {
                Ui.Banner.Show(name, DepthText(area));
                Ui.Moment.Bars();
            }
            Sfx.Play(SfxKind.Area, 0.8f);
            if (Look != null && area != null) Look.SetZone(area.id);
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
            Sfx.Play(SfxKind.Pickup, mineral != null && mineral.tier > 0 ? 0.7f : 0.35f, PickupPitch(mineral));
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

        public float PlayerDepth => Game != null ? Game.PlayerDepth : 0f;
        public float MaxDepth => Game != null ? Game.MaxDepth : 0f;
        public int DepthRecords { get; private set; }

        void RefreshDepthZones()
        {
            Ui.Depth.SetGoal(Game.GoalDepth);
            var list = new List<DepthZone>();
            foreach (var zone in Game.Zones) list.Add(new DepthZone { Name = zone.name, Top = zone.top, Limit = zone.limit });
            Ui.Depth.SetZones(list);
        }

        void TickDepth()
        {
            Ui.Depth.SetDepth(PlayerDepth, MaxDepth);
        }

        readonly List<UgGame.DiscoveryInfo> discoveries = new List<UgGame.DiscoveryInfo>();
        public IReadOnlyList<UgGame.DiscoveryInfo> Discoveries => discoveries;
        public int ComboCount { get; private set; }
        public int LandedCount { get; private set; }

        void OnDiscovered(UgGame.DiscoveryInfo info)
        {
            discoveries.Add(info);
            var detail = info.total > 0 ? $"이 권역 발견 {info.index}/{info.total}" : "";
            Ui.Toasts.Show(ToastKind.Unlock, "발견: " + info.name, detail);
            Ui.Moment.Flash(new Color(0.85f, 0.95f, 1f));
            Sfx.Play(SfxKind.Record, 0.75f, 1.4f);
            PlayClock.Mark("발견: " + info.name);
            if (info.id == "heartroom") Ui.Moment.Bars();
        }

        public int HeartStages { get; private set; }

        void OnHeartStage(int stage, int stages, Vector3 point)
        {
            HeartStages++;
            var t = stages > 1 ? (stage - 1f) / (stages - 1f) : 1f;
            if (stage >= stages) Ui.Moment.Flash(new Color(1f, 0.95f, 0.85f));
            Sfx.Play(SfxKind.Record, Mathf.Lerp(0.6f, 1f, t), Mathf.Lerp(0.7f, 1.3f, t));
            if (stage < stages) Sfx.Play(SfxKind.Collapse, 0.5f + 0.1f * stage, Mathf.Lerp(0.55f, 0.85f, t));
            else
            {
                Ui.Moment.Bars();
                Sfx.Play(SfxKind.Land, 1f, 0.5f);
                PlayClock.Mark("심장석");
            }
        }

        void OnCombo(int chain, int total)
        {
            if (chain < 2) return;
            ComboCount++;
            Ui.Moment.Combo(chain, total);
            Sfx.Play(SfxKind.Record, 0.55f, Mathf.Min(1.8f, 0.9f + chain * 0.1f));
        }

        void OnLanded(Vector3 point, float height, int count)
        {
            LandedCount++;
            Sfx.Play(SfxKind.Land, Mathf.Clamp01(0.4f + height * 0.03f + count * 0.01f), Mathf.Lerp(0.95f, 0.6f, Mathf.Clamp01(count / 30f)));
            if (Fx != null) Fx.Play("collapse_curtain", point, Vector3.up, Color.gray, Color.gray, Mathf.Clamp(0.4f + count * 0.03f, 0.4f, 1.2f));
        }

        public const float RecordStreakSeconds = 25f;
        int recordStreak;
        float lastRecordAt = -100f;

        void OnDepthRecord(int mark)
        {
            DepthRecords++;
            Ui.Toasts.Show(ToastKind.Record, $"깊이 기록  지하 {mark}m", $"심장석까지 {Mathf.Max(0, Game.GoalDepth - mark)}m");
            recordStreak = Time.unscaledTime - lastRecordAt < RecordStreakSeconds ? recordStreak + 1 : 0;
            lastRecordAt = Time.unscaledTime;
            Sfx.Play(SfxKind.Record, 0.8f, 1f + Mathf.Min(0.35f, recordStreak * 0.05f));
            Ui.Depth.Pulse();
        }

        void OnNewOre(MineralDef mineral)
        {
            if (mineral == null) return;
            Ui.Toasts.Show(ToastKind.Unlock, "새 광물  " + mineral.name, $"값 {mineral.Value:N0}");
        }

        void OnLanded(float height)
        {
            if (height >= 1.5f) Sfx.Play(SfxKind.Land, Mathf.Clamp01(0.3f + height * 0.08f));
        }

        void OnPlayerStruck(Vector3 position)
        {
            Sfx.Play(SfxKind.Land, 0.6f, 0.8f);
        }

        void OnLimitReached(string areaId)
        {
            Ui.Hud.ShowMessage("이 아래는 깨지지 않는 암반임. 옆으로 길을 찾아야 함", 3f);
        }

        int knownGrade = -1;
        public string LastPurchaseDetail { get; private set; } = "";

        string NewlyBreakable()
        {
            var tool = Game.Progress.CurrentTool;
            var grade = tool != null ? tool.grade : 0;
            var before = knownGrade;
            knownGrade = Mathf.Max(knownGrade, grade);
            if (before < 0 || grade <= before) return "";
            var names = new List<string>();
            foreach (var mineral in Game.Balance.minerals)
            {
                if (mineral == null || !mineral.IsOre || mineral.goal) continue;
                if (mineral.hardness > before && mineral.hardness <= grade) names.Add(mineral.name);
                if (names.Count >= 4) break;
            }
            return string.Join("·", names);
        }

        string PurchaseDetail()
        {
            var tool = Game.Progress.CurrentTool;
            return tool != null ? $"지금 도구: {tool.name} {tool.tier}단계" : "";
        }

        float returnHold;
        bool returnLatched;

        public int ReturnCount { get; private set; }
        public float ReturnHoldSeconds => Game != null && Game.ReturnHoldSeconds > 0f ? Game.ReturnHoldSeconds : DefaultReturnHoldSeconds;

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
            if (target == null || !Game.CanReturnToBase)
            {
                returnLatched = true;
                Ui.Hud.ShowMessage(target == null ? "돌아갈 거점이 없음" : "이미 거점 가까이 있음", 1.2f);
                return;
            }
            var hold = ReturnHoldSeconds;
            returnHold += Time.unscaledDeltaTime;
            Ui.Hud.SetReturn(returnHold / hold, $"{target.name}(으)로 귀환");
            if (returnHold < hold) return;
            returnHold = 0f;
            returnLatched = true;
            Ui.Hud.SetReturn(0f, "");
            ReturnToBase(target);
        }

        public bool ReturnToBase(BaseInfo target)
        {
            if (target == null) return false;
            var label = target.name;
            void Swap()
            {
                if (Game == null || Game.ReturnToNearestBase() == null) return;
                ReturnCount++;
                Sfx.Play(SfxKind.Return, 0.7f);
                PlayClock.Mark($"{label} 귀환");
                Debug.Log($"[UgApp] return to base {label}");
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

        public static readonly Color[] DefaultZoneColors =
        {
            new Color(0.86f, 0.66f, 0.40f),
            new Color(0.42f, 0.78f, 0.72f),
            new Color(0.48f, 0.62f, 0.98f),
            new Color(0.96f, 0.46f, 0.28f),
        };

        Color ZoneColor(int index)
        {
            var zones = Game.Zones;
            var fallback = DefaultZoneColors[Mathf.Clamp(index, 0, DefaultZoneColors.Length - 1)];
            return index >= 0 && index < zones.Count ? HudConfig.Current.MapZoneColorFor(zones[index].id, fallback) : fallback;
        }

        Color MapZoneTint(float depth, byte cell)
        {
            var index = Game.Sector * 2 + (cell == MapView.CellCavern ? 1 : 0);
            var color = ZoneColor(index);
            var k = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(depth / Mathf.Max(1f, Game.GoalDepth)));
            return new Color(color.r * k, color.g * k, color.b * k, 1f);
        }

        string ZoneLegend()
        {
            var parts = new List<string>();
            var zones = Game.Zones;
            for (var i = 0; i < zones.Count; i++)
            {
                var hex = ColorUtility.ToHtmlStringRGB(ZoneColor(i));
                parts.Add($"<color=#{hex}>■</color> {zones[i].name}");
            }
            return string.Join("    ", parts);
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
            if (mapDepths == null || mapDepths.Length != mapCells.Length) mapDepths = new float[mapCells.Length];
            Game.CopyMapDepth(mapDepths);
            var shallow = float.MaxValue;
            var deep = 0f;
            for (var i = 0; i < mapDepths.Length; i++)
            {
                if (mapDepths[i] <= 0f || viewCells[i] == MapView.CellRock) continue;
                if (mapDepths[i] < shallow) shallow = mapDepths[i];
                if (mapDepths[i] > deep) deep = mapDepths[i];
            }
            if (shallow > deep) shallow = deep;
            mapTexture = MapView.BuildCellTexture(width, depth, viewCells, mapDepths, shallow, Mathf.Max(deep, shallow + 10f), MapZoneTint, mapTexture);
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
            OldSaveVersion = 0;
            discoveries.Clear();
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
            var lift = Game.HasElevator;
            foreach (var info in Game.Bases)
            {
                if (!info.active) continue;
                points.Add(new MapPoint { Id = info.id, Name = info.name, Detail = lift ? "승강기" : "", Kind = MarkerKind.Base, Position = info.position, Icon = lift ? "elevator" : "counter" });
            }
            var heart = Game.HeartstonePosition;
            if (Game.NextGate(out var gatePosition, out var gateLabel, out var gateBreakable) && (heart == Vector3.zero || (gatePosition - heart).sqrMagnitude > 1f))
            {
                points.Add(new MapPoint { Id = "gate", Name = gateLabel, Detail = gateBreakable ? "뚫을 수 있음" : "더 강한 도구 필요", Kind = MarkerKind.Gate, Position = gatePosition, Tint = gateBreakable ? UiSkin.Good : UiSkin.Blocked });
            }
            if (heart != Vector3.zero) points.Add(new MapPoint { Id = "heart", Name = "심장석", Kind = MarkerKind.Gate, Position = heart, Icon = "heartstone" });
            foreach (var found in discoveries) points.Add(new MapPoint { Id = "find:" + found.id + ":" + found.index, Name = found.name, Detail = "발견", Kind = MarkerKind.Ore, Position = found.point, Tint = new Color(0.85f, 0.95f, 1f) });
            Ui.OpenMap(bounds, mapTexture, points);
            Ui.Map.SetZoneLegend(ZoneLegend());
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
            if (lastMoney != int.MinValue && money > lastMoney && Ui.IsShopOpen) Sfx.Play(SfxKind.Sell);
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
