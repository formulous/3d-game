using System;
using System.Collections.Generic;
using Game.Gameplay;
using Game.Systems;
using Game.UI;
using UnityEngine;

namespace Game.App
{
    public sealed class M1App : MonoBehaviour
    {
        public const float PeriodicSaveSeconds = 120f;

        public const string LegacyArg = "-m1Legacy";

        public static M1App Instance { get; private set; }

        public static bool Selected
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                foreach (var name in new[] { LegacyArg, M1Smoke.Arg, "-m1Autoplay", "-m1SaveTest" })
                {
                    if (Array.IndexOf(args, name) >= 0) return true;
                }
                return false;
            }
        }

        public M1Game Game { get; private set; }
        public GameUi Ui { get; private set; }
        public bool StartedFromSave { get; private set; }
        public string LastSaveReason { get; private set; } = "";

        M1ShopSource shop;
        Texture2D terrain;
        Rect terrainBounds;
        float nextPeriodicSave;
        readonly List<CompassMarker> markers = new List<CompassMarker>();
        bool markersDirty = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            GameBootstrap.Initialized -= OnBoot;
            GameBootstrap.Initialized += OnBoot;
        }

        static void OnBoot(GameBootstrap bootstrap)
        {
            if (UiPreview.Active || M0App.Selected || !Selected) return;
            if (bootstrap.GetComponent<M1App>() == null) bootstrap.gameObject.AddComponent<M1App>();
        }

        void Start()
        {
            Instance = this;
            Ui = GameUi.Create(transform);
            Ui.MapRequested += OpenMap;
            Ui.DebugRegenerateRequested += OnDebugRegenerate;
            Ui.RestartRequested += Restart;
            Ui.ShopClosed += OnShopClosed;
            ScreenFader.TransitionFinished += OnTransitionFinished;
            Launch(SaveStore.Load());
            UiFocus.Apply();
            if (M1Smoke.Active) gameObject.AddComponent<M1Smoke>();
        }

        void OnDestroy()
        {
            ScreenFader.TransitionFinished -= OnTransitionFinished;
            Unbind();
            if (Instance == this) Instance = null;
        }

        void Launch(SaveFile file)
        {
            M1Save save = null;
            if (file != null && !string.IsNullOrEmpty(file.game))
            {
                try
                {
                    save = JsonUtility.FromJson<M1Save>(file.game);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[M1App] save parse failed: " + e.Message);
                }
            }
            try
            {
                Game = M1Game.StartGame(new M1Options { save = save });
            }
            catch (Exception e)
            {
                if (save == null) throw;
                Debug.LogWarning("[M1App] restore failed, starting new: " + e);
                save = null;
                if (M1Game.Instance != null) M1Game.Instance.Shutdown();
                Game = M1Game.StartGame(new M1Options());
            }
            StartedFromSave = save != null;
            if (StartedFromSave) PlayClock.Restore(file.playSeconds, file.milestones);
            else PlayClock.Reset();
            PlayClock.Running = true;
            Debug.Log(StartedFromSave ? $"[M1App] continued {PlayClock.Format(PlayClock.Seconds)} from {SaveStore.FilePath}" : "[M1App] new game");
            if (!StartedFromSave) PlayClock.Mark("새 게임 시작");
            shop = new M1ShopSource(Game);
            Bind();
            RefreshAll();
            nextPeriodicSave = Time.unscaledTime + PeriodicSaveSeconds;
        }

        void Bind()
        {
            Game.InteractRequested += OnInteract;
            Game.ShopExited += CloseShop;
            Game.TownEntered += OnTownEntered;
            Game.LocationChanged += RefreshLocation;
            Game.SitesChanged += MarkMarkersDirty;
            Game.MineDiscovered += OnMineDiscovered;
            Game.PlugOpened += OnPlugOpened;
            Game.Bag.Changed += RefreshBag;
            Game.Progress.MoneyChanged += RefreshMoney;
            Game.Progress.ToolChanged += RefreshTool;
            Game.OffersChanged += RefreshShop;
            Game.PickupRejected += OnPickupRejected;
        }

        void Unbind()
        {
            if (Game == null) return;
            Game.InteractRequested -= OnInteract;
            Game.ShopExited -= CloseShop;
            Game.TownEntered -= OnTownEntered;
            Game.LocationChanged -= RefreshLocation;
            Game.SitesChanged -= MarkMarkersDirty;
            Game.MineDiscovered -= OnMineDiscovered;
            Game.PlugOpened -= OnPlugOpened;
            Game.Bag.Changed -= RefreshBag;
            Game.Progress.MoneyChanged -= RefreshMoney;
            Game.Progress.ToolChanged -= RefreshTool;
            Game.OffersChanged -= RefreshShop;
            Game.PickupRejected -= OnPickupRejected;
        }

        void RefreshAll()
        {
            RefreshBag();
            RefreshMoney();
            RefreshTool();
            RefreshLocation();
            markersDirty = true;
        }

        void Update()
        {
            if (Game == null) return;
            Ui.Hud.SetAim(MapAim(Game.Aim));
            var focus = Game.Focus;
            Ui.Hud.SetPrompt(focus != null && !string.IsNullOrEmpty(focus.prompt) ? "E  " + focus.prompt : "");

            var outside = Game.Location.kind == LocationKind.Outside;
            if (markersDirty) RebuildMarkers();
            Ui.Hud.SetCompass(outside, Game.Player.Yaw, Game.Player.Position, markers);
            if (Ui.IsMapOpen) Ui.Map.SetPlayer(MapPlayerPosition(), Game.Player.Yaw);

            if (Time.unscaledTime >= nextPeriodicSave && !ScreenFader.IsTransitioning)
            {
                Save("periodic");
                nextPeriodicSave = Time.unscaledTime + PeriodicSaveSeconds;
            }
        }

        Vector3 MapPlayerPosition()
        {
            if (Game.Location.kind == LocationKind.Outside) return Game.Player.Position;
            foreach (var site in Game.Sites)
            {
                if (site.kind == SiteKind.Mine && site.id == Game.Location.mineId) return site.position;
            }
            return Game.Player.Position;
        }

        void MarkMarkersDirty()
        {
            markersDirty = true;
        }

        void RebuildMarkers()
        {
            markersDirty = false;
            markers.Clear();
            foreach (var site in Game.Sites)
            {
                if (site.kind != SiteKind.Village && !site.discovered) continue;
                markers.Add(new CompassMarker { Label = site.name, Kind = MapKind(site.kind), Position = site.position });
            }
        }

        public bool EnterMine(string mineId)
        {
            return ScreenFader.Run("enter " + mineId, () => Game.EnterMine(mineId));
        }

        public bool ExitMine()
        {
            return ScreenFader.Run("exit " + Game.Location.mineId, () => Game.ExitMine());
        }

        void OnInteract(Interactable target)
        {
            if (target == null || UiFocus.IsAnyOpen) return;
            switch (target.kind)
            {
                case InteractKind.Shop:
                    Ui.OpenShop(shop);
                    break;
                case InteractKind.MineEntrance:
                    EnterMine(target.id);
                    break;
                case InteractKind.MineExit:
                    ExitMine();
                    break;
            }
        }

        void OnTransitionFinished(string label, float swapMs)
        {
            Save(label.StartsWith("enter") ? "mine-enter" : "mine-exit");
        }

        void OnTownEntered()
        {
            Save("town");
        }

        void OnShopClosed()
        {
            Save("shop");
        }

        void OnMineDiscovered(SiteInfo site)
        {
            markersDirty = true;
            if (site != null) PlayClock.Mark($"{site.name} 발견");
        }

        void OnPlugOpened()
        {
            PlayClock.Mark("막힌 굴 통과");
            Save("plug");
        }

        void OnApplicationQuit()
        {
            Save("quit");
        }

        public bool Save(string reason)
        {
            if (Game == null) return false;
            LastSaveReason = reason;
            return SaveStore.Write(JsonUtility.ToJson(Game.ExportState()), reason);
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
            var bounds = Game.WorldBounds;
            if (terrain == null || terrainBounds != bounds)
            {
                terrainBounds = bounds;
                if (terrain != null) Destroy(terrain);
                terrain = MapView.BuildTerrainTexture(bounds, (x, z) => Game.HeightAt(x, z), Game.HeightMin, Game.HeightMax);
            }
            var points = new List<MapPoint>();
            foreach (var site in Game.Sites)
            {
                if (site.kind != SiteKind.Village && !site.discovered) continue;
                points.Add(new MapPoint { Id = site.id, Name = site.name, Detail = SiteDetail(site), Kind = MapKind(site.kind), Position = site.position });
            }
            Ui.OpenMap(bounds, terrain, points);
            Ui.Map.SetPlayer(MapPlayerPosition(), Game.Player.Yaw);
        }

        static string SiteDetail(SiteInfo site)
        {
            switch (site.kind)
            {
                case SiteKind.Mine:
                    var tier = string.IsNullOrEmpty(site.tierLabel) ? "" : site.tierLabel + "단계";
                    var seen = site.seen != null && site.seen.Count > 0 ? string.Join(" · ", site.seen) : "본 광물 없음";
                    return string.IsNullOrEmpty(tier) ? seen : tier + "  " + seen;
                case SiteKind.Plug:
                    return "단단한 암벽";
                default:
                    return "";
            }
        }

        void OnDebugRegenerate()
        {
            if (Game.Location.kind != LocationKind.Mine) return;
            Game.Hooks.RegenerateCurrentMine();
            Ui.Hud.ShowMessage("광맥 재생성(디버그)", 1.5f);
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

        void RefreshMoney()
        {
            Ui.Hud.SetMoney(Game.Progress.Money);
        }

        void RefreshTool()
        {
            var tool = Game.Progress.CurrentTool;
            Ui.Hud.SetTool(tool != null ? $"{tool.name} {tool.tier}단계" : "");
        }

        void RefreshLocation()
        {
            Ui.Hud.SetLocation(Game.Location.name);
        }

        void RefreshShop()
        {
            if (Ui.IsShopOpen) Ui.Shop.Refresh();
        }

        void OnPickupRejected()
        {
            Ui.Hud.ShowMessage("가방이 가득 차서 못 주움", 1f);
        }

        static MarkerKind MapKind(SiteKind kind)
        {
            switch (kind)
            {
                case SiteKind.Village:
                    return MarkerKind.Base;
                case SiteKind.Plug:
                    return MarkerKind.Wall;
                default:
                    return MarkerKind.Region;
            }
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
