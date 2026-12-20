using System;
using System.Collections.Generic;
using System.IO;
using Game.Gameplay;
using Game.Systems;
using Game.UI;
using UnityEngine;

namespace Game.App
{
    public sealed class UgApp : MonoBehaviour
    {
        public const float PeriodicSaveSeconds = 120f;
        public const string SaveKind = "ug";

        public static UgApp Instance { get; private set; }

        public UgGame Game { get; private set; }
        public GameUi Ui { get; private set; }
        public bool StartedFromSave { get; private set; }
        public bool DugRestored { get; private set; }
        public string LastSaveReason { get; private set; } = "";
        public int MapBuildCount { get; private set; }

        UgShopSource shop;
        Texture2D mapTexture;
        byte[] mapCells;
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
            var hadFile = SaveStore.Enabled && File.Exists(SaveStore.FilePath);
            var file = SaveStore.Load();
            if (hadFile && file == null) Debug.Log("[UgApp] new game (old save ignored)");
            Launch(file);
            UiFocus.Apply();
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
            if (file != null && !string.IsNullOrEmpty(file.game))
            {
                try
                {
                    save = JsonUtility.FromJson<UgSave>(file.game);
                    dug = SaveStore.WorldOf(file);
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
        }

        void RefreshAll()
        {
            RefreshBag();
            RefreshMoney();
            RefreshTool();
            RefreshMarkers();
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
                PlayClock.Mark(Game.Purchases[purchasesSeen].label);
                purchasesSeen++;
            }
            RefreshMarkers();
            Ui.Hud.SetCompass(markers.Count > 0, Game.Player.Yaw, Game.Player.Position, markers);
            if (Ui.IsMapOpen) Ui.Map.SetPlayer(Game.Player.Position, Game.Player.Yaw);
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

        void OnInteract(Interactable target)
        {
            if (target == null || UiFocus.IsAnyOpen) return;
            if (target.kind == InteractKind.Shop) Ui.OpenShop(shop);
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
            if (!string.IsNullOrEmpty(name)) Ui.Banner.Show(name);
            PlayClock.Mark($"{(string.IsNullOrEmpty(name) ? "공동" : name)} 진입");
            Save("area");
        }

        void OnPiecePicked(MineralDef mineral)
        {
            if (mineral != null) Ui.Hud.NotePickup(mineral.weight, mineral.Value);
        }

        void OnApplicationQuit()
        {
            Save("quit");
        }

        public bool Save(string reason)
        {
            if (Game == null) return false;
            LastSaveReason = reason;
            return SaveStore.Write(JsonUtility.ToJson(Game.ExportState()), Game.ExportDug(), reason);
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
            if (mapCells == null || mapCells.Length != width * depth) mapCells = new byte[width * depth];
            if (mapVersion != Game.MapVersion || mapTexture == null)
            {
                Game.CopyMap(mapCells);
                mapTexture = MapView.BuildCellTexture(width, depth, mapCells, mapTexture);
                mapVersion = Game.MapVersion;
                MapBuildCount++;
            }
            var extent = MapView.OpenExtent(width, depth, mapCells);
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

        void RefreshMoney()
        {
            Ui.Hud.SetMoney(Game.Progress.Money);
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
