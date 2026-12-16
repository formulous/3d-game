using System;
using System.Collections.Generic;
using Game.Systems;
using UnityEngine;

namespace Game.Gameplay
{
    [Serializable]
    public sealed class FieldSave
    {
        public string id;
        public bool discovered;
        public string[] seen;
        public string removed;
    }

    [Serializable]
    public sealed class PurchaseRecord
    {
        public float time;
        public string label;
    }

    [Serializable]
    public sealed class M1Save
    {
        public int version = 1;
        public int dataVersion;
        public int money;
        public string[] toolFamilies;
        public int[] toolTiers;
        public int bagTier;
        public string[] bagIds;
        public int[] bagCounts;
        public string location = "";
        public Vector3 playerPosition;
        public float yaw;
        public float pitch;
        public float playTime;
        public float plugOpenedAt = -1f;
        public FieldSave[] fields;
        public PurchaseRecord[] purchases;
    }

    public sealed class M1Options
    {
        public int seed;
        public string balanceJson;
        public M1Save save;
    }

    public enum LocationKind
    {
        Outside,
        Mine
    }

    public sealed class LocationInfo
    {
        public LocationKind kind;
        public string mineId = "";
        public string name = "";
    }

    public enum InteractKind
    {
        Shop,
        MineEntrance,
        MineExit
    }

    public sealed class Interactable
    {
        public InteractKind kind;
        public string id;
        public string prompt;
        public Vector3 position;
    }

    public enum SiteKind
    {
        Village,
        Mine,
        Plug
    }

    public sealed class SiteInfo
    {
        public string id;
        public string name;
        public SiteKind kind;
        public Vector3 position;
        public bool discovered;
        public string tierLabel = "";
        public List<string> seen = new List<string>();
    }

    public sealed class MineInfo
    {
        readonly Mine mine;

        internal MineInfo(Mine mine)
        {
            this.mine = mine;
        }

        public string id => mine.Def.id;
        public string name => mine.Def.name;
        public string tierLabel => mine.Def.tierLabel;
        public int tier => mine.Def.tierLabel != null && mine.Def.tierLabel.Contains("2") ? 2 : 1;
        public Vector3 entrance => mine.Entrance;
        public bool discovered => mine.Discovered;
        public IReadOnlyCollection<string> seen => mine.Seen;
        public int oreLeft => mine.IsBuilt ? mine.Room.MineralChunksLeft : -1;
        public int oreTotal => mine.IsBuilt ? mine.Room.MineralChunksTotal : -1;
    }

    public sealed class M1Hooks
    {
        readonly M1Game game;

        internal M1Hooks(M1Game game)
        {
            this.game = game;
        }

        public CaveRoom PlugRoom => game.World.Plug;

        public void SetMoney(int amount)
        {
            game.Progress.SetMoney(amount);
        }

        public void SetToolTier(string family, int tier)
        {
            game.Progress.SetToolTier(family, tier);
        }

        public void SetBagTier(int tier)
        {
            game.Progress.SetBagTier(tier);
        }

        public HitResult Strike(Chunk chunk)
        {
            var tool = game.Progress.CurrentTool;
            if (chunk == null || chunk.IsBroken || chunk.IsFalling || tool == null) return HitResult.Bounce;
            var normal = (game.Player.EyePosition - chunk.Position).normalized;
            var result = game.Mining.Apply(chunk, tool, chunk.Position + normal * (chunk.Room.ChunkSize * 0.5f), normal);
            if (result == HitResult.Break) chunk.Room.SolveCollapse(tool.grade);
            return result;
        }

        public bool StrikeAimed()
        {
            return game.Mining.ImpactNow();
        }

        public int CollectAll()
        {
            return game.ActivePieces.CollectAll(game.Bag);
        }

        public CaveRoom Room(string mineId)
        {
            var mine = game.FindMine(mineId);
            if (mine == null) return null;
            game.EnsureBuilt(mine);
            return mine.Room;
        }

        public void RegenerateMine(string mineId)
        {
            var mine = game.FindMine(mineId);
            if (mine == null || !mine.IsBuilt) return;
            mine.Room.Regenerate();
            if (game.Location.mineId == mineId)
            {
                game.Player.Teleport(mine.SpawnPoint, 0f, 0f);
                mine.Pieces.MoveOutOf(mine.Room, mine.SpawnPoint);
            }
        }

        public void RegenerateCurrentMine()
        {
            if (game.Location.kind == LocationKind.Mine) RegenerateMine(game.Location.mineId);
        }

        public void TeleportToEntrance(string mineId)
        {
            var mine = game.FindMine(mineId);
            if (mine == null) return;
            if (game.Location.kind == LocationKind.Mine) game.ExitMine();
            game.Player.Teleport(mine.Entrance + new Vector3(0f, 0.2f, -3f), 0f, 0f);
        }

        public void TeleportToVillage()
        {
            if (game.Location.kind == LocationKind.Mine) game.ExitMine();
            game.Player.Teleport(game.World.ShopPosition + new Vector3(0f, 0.2f, 1.5f), 180f, 0f);
        }
    }

    public sealed class M1Game : MonoBehaviour
    {
        public static M1Game Instance { get; private set; }
        public static event Action<M1Game> Started;

        static readonly Color SkyColor = new Color(0.62f, 0.66f, 0.72f);
        static readonly Color CaveColor = new Color(0.05f, 0.05f, 0.06f);

        readonly List<Mine> mines = new List<Mine>();
        readonly List<MineInfo> mineInfos = new List<MineInfo>();
        readonly List<SiteInfo> sites = new List<SiteInfo>();
        readonly List<CaveRoom> activeRooms = new List<CaveRoom>();
        readonly List<PurchaseRecord> purchases = new List<PurchaseRecord>();
        readonly Interactable shopPoint = new Interactable { kind = InteractKind.Shop, id = "shop", prompt = "가게" };
        readonly Interactable exitPoint = new Interactable { kind = InteractKind.MineExit, prompt = "밖으로 나가기" };
        readonly List<Interactable> entrancePoints = new List<Interactable>();
        Transform world;
        Feel feel;
        Effects effects;
        Mine currentMine;
        SiteInfo plugSite;
        float rejectCooldown;
        bool wasAtShop;
        bool inTown;
        Light sun;

        public event Action LocationChanged;
        public event Action TownEntered;
        public event Action ShopExited;
        public event Action<Interactable> InteractRequested;
        public event Action PickupRejected;
        public event Action OffersChanged;
        public event Action SitesChanged;
        public event Action PlugOpened;
        public event Action<SiteInfo> MineDiscovered;
        public event Action<MineInfo> MineInfoChanged;
        public event Action<HitReport> ChunkHit;
        public event Action<int> Collapsed;

        public BalanceData Balance { get; private set; }
        public Bag Bag { get; private set; }
        public Progression Progress { get; private set; }
        public Outside World { get; private set; }
        public PlayerController Player { get; private set; }
        public MiningTool Mining { get; private set; }
        public M1Hooks Hooks { get; private set; }
        public Feel Feel => feel;
        public LocationInfo Location { get; } = new LocationInfo();
        public Interactable Focus { get; private set; }
        public IReadOnlyList<MineInfo> Mines => mineInfos;
        public IReadOnlyList<SiteInfo> Sites => sites;
        public IReadOnlyList<PurchaseRecord> Purchases => purchases;
        public IReadOnlyList<CaveRoom> ActiveRooms => activeRooms;
        public OrePieces ActivePieces => currentMine != null ? currentMine.Pieces : World.Pieces;
        public float PlayTime { get; private set; }
        public float PlugOpenedAt { get; private set; } = -1f;
        public float LastBuildMs { get; private set; }

        public AimState Aim => Mining.Aim.state;
        public AimInfo AimInfo => Mining.Aim;
        public bool AtShop => Focus != null && Focus.kind == InteractKind.Shop;
        public Vector3 VillagePosition => World.VillagePosition;
        public float VillageRadius => Balance.world.villageRadius;
        public Vector3 PlugPosition => World.Shape.PlugCenter;
        public Vector3 WorldCenter => Vector3.zero;
        public float WorldRadius => Balance.world.radius;
        public Rect WorldBounds => new Rect(-Balance.world.radius, -Balance.world.radius, Balance.world.radius * 2f, Balance.world.radius * 2f);
        public float HeightMin => World.HeightMin;
        public float HeightMax => World.HeightMax;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            Started = null;
        }

        public static M1Game StartGame(M1Options options = null)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("M1Game");
            var game = go.AddComponent<M1Game>();
            Instance = game;
            game.Build(options ?? new M1Options());
            Started?.Invoke(game);
            return game;
        }

        public float HeightAt(float x, float z)
        {
            return World.Shape.HeightAt(x, z);
        }

        public string MineralName(string id)
        {
            var mineral = Balance.FindMineral(id);
            return mineral != null ? mineral.name : id;
        }

        public Mine FindMine(string id)
        {
            foreach (var mine in mines)
            {
                if (mine.Def.id == id) return mine;
            }
            return null;
        }

        public static int DataVersion(BalanceData data)
        {
            unchecked
            {
                int hash = data.minerals.Length * 7 + data.world.plug.width * 3 + data.world.plug.height * 5 + data.world.plug.depth * 11 + data.world.plug.seed;
                foreach (var mine in data.mines)
                {
                    hash = hash * 31 + mine.width * 31 + mine.height * 17 + mine.depth * 13 + mine.seed;
                    hash = hash * 31 + (mine.shape != null ? mine.shape.Length : 0) + (mine.seals != null ? mine.seals.Length : 0);
                }
                return hash;
            }
        }

        void Build(M1Options options)
        {
            Balance = BalanceData.LoadM1(options.balanceJson);
            if (options.seed != 0) Balance.world.seed = options.seed;
            world = new GameObject("M1World").transform;
            feel = new Feel(Balance.feel);
            effects = new Effects(world, Balance.feel);
            Bag = new Bag();
            Progress = new Progression(Balance, Bag);
            World = new Outside(Balance, world, effects, feel);

            var village = World.VillagePosition;
            var spawn = World.ShopPosition + new Vector3(0f, 0.2f, 5f);
            Player = new PlayerController(Balance.player, world, spawn, 0f);
            World.Pieces.BindPlayer(Player.Collider);
            feel.Bind(Player.ShakePivot);
            Mining = new MiningTool(Balance, Progress, Player, () => activeRooms, effects, feel);
            Hooks = new M1Hooks(this);
            EnsureLight();

            sites.Add(new SiteInfo { id = "village", name = "마을", kind = SiteKind.Village, position = village, discovered = true });
            shopPoint.position = World.ShopPosition;
            for (int i = 0; i < Balance.mines.Length; i++)
            {
                var def = Balance.mines[i];
                var mine = new Mine(def, i, World.EntrancePosition(def), Balance);
                mine.SeenChanged += OnSeenChanged;
                mines.Add(mine);
                mineInfos.Add(new MineInfo(mine));
                sites.Add(new SiteInfo { id = def.id, name = def.name, kind = SiteKind.Mine, position = mine.Entrance, tierLabel = def.tierLabel });
                entrancePoints.Add(new Interactable { kind = InteractKind.MineEntrance, id = def.id, prompt = def.name + " 들어가기", position = mine.Entrance });
            }
            plugSite = new SiteInfo { id = Balance.world.plug.id, name = Balance.world.plug.name, kind = SiteKind.Plug, position = World.Shape.PlugCenter };
            sites.Add(plugSite);

            Progress.OffersChanged += () => OffersChanged?.Invoke();
            Progress.ToolChanged += OnToolChanged;
            Hook(World.Plug);

            if (options.save != null) Restore(options.save);
            ApplyLocation();
        }

        void Hook(CaveRoom room)
        {
            room.Hit += report => ChunkHit?.Invoke(report);
            room.Collapsed += count => Collapsed?.Invoke(count);
        }

        void EnsureLight()
        {
            foreach (var existing in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (existing.type == LightType.Directional)
                {
                    sun = existing;
                    return;
                }
            }
            var go = new GameObject("M1Light");
            go.transform.SetParent(world, false);
            go.transform.rotation = Quaternion.Euler(52f, 32f, 0f);
            sun = go.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
        }

        void OnToolChanged()
        {
            int grade = Progress.CurrentTool.grade;
            foreach (var room in activeRooms) room.SolveCollapse(grade);
        }

        void OnSeenChanged(Mine mine)
        {
            var site = sites[mine.Index + 1];
            site.seen.Clear();
            foreach (var mineral in Balance.minerals)
            {
                if (mineral.DropsOre && mine.HasSeen(mineral.id)) site.seen.Add(mineral.name);
            }
            MineInfoChanged?.Invoke(mineInfos[mine.Index]);
            SitesChanged?.Invoke();
        }

        internal void EnsureBuilt(Mine mine)
        {
            if (mine.IsBuilt) return;
            mine.Build(world, effects, feel, Player.Collider, Progress.CurrentTool.grade);
            LastBuildMs = mine.BuildMs;
            Hook(mine.Room);
            if (currentMine != mine) mine.Root.gameObject.SetActive(false);
        }

        public void EnterMine(string mineId)
        {
            var mine = FindMine(mineId);
            if (mine == null || currentMine == mine) return;
            if (currentMine != null) LeaveCurrent();
            EnsureBuilt(mine);
            float regen = Balance.world.regenMinutes;
            if (regen > 0f && mine.leftAt >= 0f && PlayTime - mine.leftAt >= regen * 60f) mine.Room.Regenerate();
            currentMine = mine;
            Discover(mine);
            mine.Room.SolveCollapse(Progress.CurrentTool.grade);
            Player.Teleport(mine.SpawnPoint, 0f, 0f);
            ApplyLocation();
        }

        public void ExitMine()
        {
            if (currentMine == null) return;
            var mine = currentMine;
            LeaveCurrent();
            Player.Teleport(mine.Entrance + new Vector3(0f, 0.2f, -3f), 180f, 0f);
            ApplyLocation();
        }

        void LeaveCurrent()
        {
            currentMine.leftAt = PlayTime;
            currentMine.Root.gameObject.SetActive(false);
            currentMine = null;
        }

        void ApplyLocation()
        {
            feel.Cancel();
            activeRooms.Clear();
            bool inside = currentMine != null;
            World.Root.gameObject.SetActive(!inside);
            if (inside)
            {
                currentMine.Root.gameObject.SetActive(true);
                activeRooms.Add(currentMine.Room);
                exitPoint.id = currentMine.Def.id;
                exitPoint.position = currentMine.ExitPoint;
                Player.FallLimit = currentMine.SpawnPoint.y - 12f;
            }
            else
            {
                activeRooms.Add(World.Plug);
                Player.FallLimit = Balance.world.waterLevel - 20f;
            }
            Player.Camera.backgroundColor = inside ? CaveColor : SkyColor;
            Player.Camera.farClipPlane = inside ? 250f : 1200f;
            Physics.SyncTransforms();
            UpdateLocationName(true);
        }

        void UpdateLocationName(bool force)
        {
            LocationKind kind = currentMine != null ? LocationKind.Mine : LocationKind.Outside;
            string id = currentMine != null ? currentMine.Def.id : "";
            string name;
            bool town = false;
            if (currentMine != null)
            {
                name = currentMine.Def.name;
            }
            else
            {
                var p = Player.Position;
                var v = World.VillagePosition;
                var plug = World.Shape.PlugCenter;
                town = Flat(p, v) <= Balance.world.villageRadius;
                name = town ? "마을" : Flat(p, plug) <= 22f ? Balance.world.plug.name : "들판";
            }
            bool changed = force || kind != Location.kind || id != Location.mineId || name != Location.name;
            Location.kind = kind;
            Location.mineId = id;
            Location.name = name;
            bool entered = town && !inTown;
            inTown = town;
            if (changed) LocationChanged?.Invoke();
            if (entered) TownEntered?.Invoke();
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        void Discover(Mine mine)
        {
            if (mine.Discovered) return;
            mine.Discovered = true;
            var site = sites[mine.Index + 1];
            site.discovered = true;
            MineDiscovered?.Invoke(site);
            MineInfoChanged?.Invoke(mineInfos[mine.Index]);
            SitesChanged?.Invoke();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            PlayTime += dt;
            Player.Tick(dt);
            Mining.Tick(dt);
            for (int i = 0; i < activeRooms.Count; i++) activeRooms[i].Tick(dt);
            if (ActivePieces.Tick(dt, Player.ChestPosition, Bag))
            {
                if (rejectCooldown <= 0f)
                {
                    rejectCooldown = 0.5f;
                    PickupRejected?.Invoke();
                }
            }
            rejectCooldown -= dt;
            TickOutside();
            TickFocus();
            UpdateLocationName(false);
            feel.Tick(Time.unscaledDeltaTime);
        }

        void TickOutside()
        {
            if (currentMine != null) return;
            var p = Player.Position;
            float radius = Balance.world.discoverRadius;
            foreach (var mine in mines)
            {
                if (!mine.Discovered && Flat(p, mine.Entrance) <= radius) Discover(mine);
            }
            if (!plugSite.discovered && Flat(p, plugSite.position) <= radius)
            {
                plugSite.discovered = true;
                SitesChanged?.Invoke();
            }
            if (PlugOpenedAt < 0f && World.Shape.NorthOfRidge(p.x, p.z) && Flat(p, plugSite.position) > Balance.world.plug.depth * 0.5f + 1f)
            {
                PlugOpenedAt = PlayTime;
                PlugOpened?.Invoke();
            }
        }

        void TickFocus()
        {
            Interactable focus = null;
            var p = Player.Position;
            float reach = Balance.world.interactRadius;
            if (currentMine != null)
            {
                if ((p - exitPoint.position).sqrMagnitude <= reach * reach && Facing(exitPoint.position)) focus = exitPoint;
            }
            else
            {
                if ((p - shopPoint.position).sqrMagnitude <= Balance.world.shopRadius * Balance.world.shopRadius) focus = shopPoint;
                for (int i = 0; i < entrancePoints.Count && focus == null; i++)
                {
                    if ((p - entrancePoints[i].position).sqrMagnitude <= reach * reach && Facing(entrancePoints[i].position)) focus = entrancePoints[i];
                }
            }
            Focus = focus;
            bool atShop = AtShop;
            if (wasAtShop && !atShop) ShopExited?.Invoke();
            wasAtShop = atShop;
            if (focus != null && GameInput.WasPressed(GameInput.Interact)) InteractRequested?.Invoke(focus);
        }

        bool Facing(Vector3 point)
        {
            var to = point - Player.Position;
            to.y = 0f;
            var forward = Player.Forward;
            forward.y = 0f;
            if (to.sqrMagnitude < 0.0001f || forward.sqrMagnitude < 0.0001f) return true;
            return Vector3.Dot(to.normalized, forward.normalized) >= Balance.world.interactFacing;
        }

        public int SellAll()
        {
            return Progress.Sell(Bag);
        }

        public IReadOnlyList<UpgradeOffer> GetOffers()
        {
            return Progress.GetOffers();
        }

        public PurchaseResult TryPurchase(string id)
        {
            var offer = Progress.FindOffer(id);
            var result = Progress.TryPurchase(id);
            if (result == PurchaseResult.Success && offer != null)
            {
                purchases.Add(new PurchaseRecord { time = PlayTime, label = offer.label });
            }
            return result;
        }

        public M1Save ExportState()
        {
            var save = new M1Save
            {
                dataVersion = DataVersion(Balance),
                money = Progress.Money,
                bagTier = Progress.BagTier,
                location = Location.mineId,
                playerPosition = Player.Position,
                yaw = Player.Yaw,
                pitch = Player.Pitch,
                playTime = PlayTime,
                plugOpenedAt = PlugOpenedAt,
                purchases = purchases.ToArray()
            };
            var families = Progress.Families;
            save.toolFamilies = new string[families.Count];
            save.toolTiers = new int[families.Count];
            for (int i = 0; i < families.Count; i++)
            {
                save.toolFamilies[i] = families[i];
                save.toolTiers[i] = Progress.OwnedTier(families[i]);
            }
            var ids = new List<string>();
            var counts = new List<int>();
            foreach (var mineral in Balance.minerals)
            {
                int count = Bag.CountOf(mineral.id);
                if (count <= 0) continue;
                ids.Add(mineral.id);
                counts.Add(count);
            }
            save.bagIds = ids.ToArray();
            save.bagCounts = counts.ToArray();

            var fields = new List<FieldSave>();
            foreach (var mine in mines)
            {
                var seen = new List<string>();
                foreach (var mineral in Balance.minerals)
                {
                    if (mine.HasSeen(mineral.id)) seen.Add(mineral.id);
                }
                fields.Add(new FieldSave
                {
                    id = mine.Def.id,
                    discovered = mine.Discovered,
                    seen = seen.ToArray(),
                    removed = mine.IsBuilt ? mine.Room.ExportRemoved() : mine.pendingRemoved ?? ""
                });
            }
            fields.Add(new FieldSave { id = plugSite.id, discovered = plugSite.discovered, seen = new string[0], removed = World.Plug.ExportRemoved() });
            save.fields = fields.ToArray();
            return save;
        }

        void Restore(M1Save save)
        {
            Progress.SetMoney(save.money);
            if (save.toolFamilies != null && save.toolTiers != null)
            {
                for (int i = 0; i < save.toolFamilies.Length && i < save.toolTiers.Length; i++)
                {
                    Progress.SetToolTier(save.toolFamilies[i], save.toolTiers[i]);
                }
            }
            if (Progress.CurrentTool == null) Progress.SetToolTier(Progress.Families[0], 1);
            Progress.SetBagTier(save.bagTier);
            if (save.bagIds != null && save.bagCounts != null)
            {
                for (int i = 0; i < save.bagIds.Length && i < save.bagCounts.Length; i++)
                {
                    Bag.Restore(Balance.FindMineral(save.bagIds[i]), save.bagCounts[i]);
                }
            }
            PlayTime = save.playTime;
            PlugOpenedAt = save.plugOpenedAt;
            purchases.Clear();
            if (save.purchases != null) purchases.AddRange(save.purchases);

            bool sameData = save.dataVersion == DataVersion(Balance);
            int grade = Progress.CurrentTool.grade;
            if (save.fields != null)
            {
                foreach (var field in save.fields)
                {
                    if (field.id == plugSite.id)
                    {
                        plugSite.discovered = field.discovered;
                        if (sameData) World.Plug.ImportRemoved(field.removed, grade);
                        continue;
                    }
                    var mine = FindMine(field.id);
                    if (mine == null) continue;
                    if (sameData) mine.pendingRemoved = field.removed;
                    if (field.seen != null)
                    {
                        foreach (var id in field.seen) mine.AddSeen(id);
                    }
                    if (field.discovered)
                    {
                        mine.Discovered = true;
                        sites[mine.Index + 1].discovered = true;
                    }
                }
            }

            var target = FindMine(save.location);
            if (target != null)
            {
                EnsureBuilt(target);
                currentMine = target;
                target.Root.gameObject.SetActive(true);
                Player.Teleport(sameData ? save.playerPosition : target.SpawnPoint, save.yaw, save.pitch);
            }
            else
            {
                var p = save.playerPosition;
                var flat = new Vector2(p.x - WorldCenter.x, p.z - WorldCenter.z);
                bool lost = !string.IsNullOrEmpty(save.location) || float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) || flat.magnitude > WorldRadius;
                if (lost)
                {
                    Player.Teleport(World.ShopPosition + new Vector3(0f, 0.2f, 1.5f), 180f, 0f);
                }
                else
                {
                    float ground = World.Shape.HeightAt(p.x, p.z);
                    if (p.y < ground + 0.1f || p.y > ground + 60f) p.y = ground + 0.2f;
                    Player.Teleport(p, save.yaw, save.pitch);
                }
            }
        }

        public void Shutdown()
        {
            if (feel != null) feel.Cancel();
            if (Mining != null) Mining.Dispose();
            if (Player != null) Player.Dispose();
            if (world != null) Destroy(world.gameObject);
            if (Instance == this) Instance = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
