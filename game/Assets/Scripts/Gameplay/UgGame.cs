using System;
using System.Collections.Generic;
using Game.Systems;
using UnityEngine;

namespace Game.Gameplay
{
    [Serializable]
    public sealed class PurchaseRecord
    {
        public float time;
        public string label;
    }

    public enum InteractKind
    {
        Shop
    }

    public sealed class Interactable
    {
        public InteractKind kind;
        public string id;
        public string prompt;
        public Vector3 position;
    }

    [Serializable]
    public sealed class UgSave
    {
        public int version = 2;
        public int dataVersion;
        public int seed;
        public int money;
        public float change;
        public string[] toolFamilies;
        public int[] toolTiers;
        public int bagTier;
        public string[] bagIds;
        public int[] bagCounts;
        public Vector3 playerPosition;
        public float yaw;
        public float pitch;
        public float playTime;
        public float wallFoundAt = -1f;
        public float wallOpenedAt = -1f;
        public float areaEnteredAt = -1f;
        public bool hasCavernBase;
        public Vector3 cavernBase;
        public PurchaseRecord[] purchases;
        public float maxDepth;
        public int chunksBroken;
        public int moneyEarned;
        public float heartstoneAt = -1f;
        public string[] seenOres;
        public int sector;
        public float floorOpenedAt = -1f;
        public bool reachedDeeper;
        public float deeperWallFoundAt = -1f;
        public float deeperWallOpenedAt = -1f;
        public float deeperAreaEnteredAt = -1f;
        public bool hasDeeperBase;
        public Vector3 deeperBase;
        public string[] gearIds;
        public int[] gearTiers;
    }

    public struct DetectHit
    {
        public Vector3 position;
        public MineralDef mineral;
    }

    public sealed class UgOptions
    {
        public int seed;
        public string balanceJson;
        public UgSave save;
        public byte[] dug;
    }

    public sealed class BaseInfo
    {
        public string id;
        public string name;
        public Vector3 position;
        public bool active;
        public int sector;
        internal bool inside;
    }

    public sealed class AreaInfo
    {
        public string id;
        public string name;
        public string subtitle = "";
        public int depth;
    }

    public sealed class ZoneInfo
    {
        public string id;
        public string name;
        public int top;
        public int limit;
        public bool entered;
    }

    public enum MapCell : byte
    {
        Rock = 0,
        Dug = 1,
        Cavern = 2,
        Solid = 3,
        StrongWall = 4
    }

    public sealed class UgHooks
    {
        readonly UgGame game;

        internal UgHooks(UgGame game)
        {
            this.game = game;
        }

        public CaveRoom Field => game.Field;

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
            return game.Pieces.CollectAll(game.Bag);
        }

        public void TeleportToStart()
        {
            game.Player.Teleport(game.World.startSpawn, game.World.startYaw, 0f);
        }

        public bool TeleportToBase(string id)
        {
            foreach (var info in game.Bases)
            {
                if (info.id != id || !info.active) continue;
                game.Player.Teleport(game.StandNear(info.position), 0f, 0f);
                return true;
            }
            return false;
        }

        public int Dig(Vector3Int from, Vector3Int to)
        {
            int removed = 0;
            var world = game.World;
            if (from.y <= 0) from.y = world.zoneFloor;
            if (to.y <= 0) to.y = world.zoneFloor;
            int steps = Mathf.Max(Mathf.Abs(to.x - from.x), Mathf.Max(Mathf.Abs(to.y - from.y), Mathf.Abs(to.z - from.z)));
            for (int i = 0; i <= steps; i++)
            {
                float t = steps == 0 ? 0f : (float)i / steps;
                int x = Mathf.RoundToInt(Mathf.Lerp(from.x, to.x, t));
                int y = Mathf.RoundToInt(Mathf.Lerp(from.y, to.y, t));
                int z = Mathf.RoundToInt(Mathf.Lerp(from.z, to.z, t));
                if (x < 0 || z < 0 || x >= world.width || z >= world.depth || !world.open[x, z]) continue;
                for (int dy = 0; dy < 2; dy++)
                {
                    if (game.Field.RemoveSilently(new Vector3Int(x, y + dy, z))) removed++;
                }
            }
            game.Field.SettleSilently(game.Progress.CurrentTool.grade);
            return removed;
        }

        public Vector3Int StartColumn()
        {
            var room = game.World.startRoom;
            return new Vector3Int(room.xMin + room.width / 2, game.World.zoneFloor, room.yMin + room.height / 2);
        }

        Vector3 Stand(int x, int y, int z)
        {
            float cs = game.World.cellSize;
            return new Vector3((x + 0.5f) * cs, y * cs + 0.1f, (z + 0.5f) * cs);
        }

        public void TeleportToStrongWall()
        {
            var start = StartColumn();
            int z = game.World.wallBand.yMin - 1;
            Dig(start, new Vector3Int(start.x, start.y, z));
            game.Player.Teleport(Stand(start.x, start.y, z), 0f, 0f);
        }

        public void OpenStrongWall()
        {
            var start = StartColumn();
            Dig(start, new Vector3Int(start.x, start.y, game.World.wallBand.yMax - 1));
        }

        public void TeleportToCavern()
        {
            OpenStrongWall();
            var start = StartColumn();
            int z = game.World.wallBand.yMax + 3;
            game.Player.Teleport(Stand(start.x, game.World.surface[start.x, z], z), 0f, 0f);
        }

        public bool TeleportToDepth(string areaId, float depthMeters)
        {
            var world = game.World;
            var start = StartColumn();
            int x = start.x;
            int z = start.z - world.startRoom.height - 2;
            if (areaId == game.Ug.cavern.id)
            {
                OpenStrongWall();
                z = world.wallBand.yMax + 12;
            }
            else if (areaId != game.Ug.firstAreaId) return false;
            if (z < 0 || z >= world.depth || !world.open[x, z]) return false;
            int y = Mathf.Clamp(Mathf.RoundToInt(world.HeightOfDepth(depthMeters) / world.cellSize), world.ground[x, z], world.ceil[x, z] - 2);
            int top = Mathf.Min(world.ceil[x, z] - 1, Mathf.Max(y + 1, world.surface[x, z]));
            Dig(new Vector3Int(x, y, z), new Vector3Int(x, y, z));
            game.Player.Teleport(Stand(x, y, z), 0f, 0f);
            return top >= y;
        }

        public void SetGearTier(string id, int tier)
        {
            game.Progress.SetGearTier(id, tier);
        }

        public bool EnterSector(int index)
        {
            return game.EnterSectorForTest(index);
        }

        public bool TeleportToHeartstone()
        {
            if (!game.World.HasHeart) return false;
            var c = game.World.heartCell;
            game.Player.Teleport(game.StandPoint(c.x + 1, c.y, c.z), -90f, 20f);
            return true;
        }

        public List<UpgradeOffer> ShopEntries(string baseId)
        {
            return game.OffersAt(baseId);
        }
    }

    public sealed class UgGame : MonoBehaviour
    {
        public const int DugFormat = 3;
        const int DugHeader = 12;

        static readonly int ModeId = Shader.PropertyToID("_UgMode");
        static readonly int LampId = Shader.PropertyToID("_UgLamp");
        static readonly int LampColorId = Shader.PropertyToID("_UgLampColor");
        static readonly int CavernId = Shader.PropertyToID("_UgCavern");
        static readonly int CavernColorId = Shader.PropertyToID("_UgCavernColor");
        static readonly int SpillId = Shader.PropertyToID("_UgSpill");
        static readonly int SpillColorId = Shader.PropertyToID("_UgSpillColor");
        static readonly int LeakId = Shader.PropertyToID("_UgLeak");
        static readonly int LeakSpanId = Shader.PropertyToID("_UgLeakSpan");
        static readonly int ShaftsId = Shader.PropertyToID("_UgShafts");
        static readonly int ShaftCountId = Shader.PropertyToID("_UgShaftCount");
        readonly Vector4[] shaftBuffer = new Vector4[8];

        public static UgGame Instance { get; private set; }
        public static event Action<UgGame> Started;

        readonly List<BaseInfo> bases = new List<BaseInfo>();
        readonly List<CaveRoom> rooms = new List<CaveRoom>();
        readonly List<PurchaseRecord> purchases = new List<PurchaseRecord>();
        readonly List<ZoneInfo> zones = new List<ZoneInfo>();
        readonly HashSet<string> seenOres = new HashSet<string>();
        readonly HashSet<string> limitsReached = new HashSet<string>();
        readonly Interactable shopPoint = new Interactable { kind = InteractKind.Shop, prompt = "가게" };
        Transform root;
        Feel feel;
        Effects effects;
        byte[] map;
        int[] dugLow;
        int[] dugCount;
        sealed class SectorState
        {
            public UgDef def;
            public byte[] dug;
            public int solid;
            public float wallFoundAt = -1f;
            public float wallOpenedAt = -1f;
            public float cavernEnteredAt = -1f;
            public float floorOpenedAt = -1f;
            public bool reached;
            public BaseInfo startBase;
            public BaseInfo cavernBase;
            public AreaInfo first;
            public AreaInfo cavern;
        }

        SectorState[] sectors;
        int sectorIndex;
        int baseSeed;
        readonly Dictionary<int, UgWorld> worldCache = new Dictionary<int, UgWorld>();
        System.Threading.Tasks.Task<UgWorld> warmTask;
        int warmIndex = -1;

        public float SectorLoadMs { get; private set; }
        public float SectorWorldMs { get; private set; }

        UgWorld WorldFor(int index)
        {
            if (worldCache.TryGetValue(index, out var cached)) return cached;
            UgWorld made = null;
            if (warmTask != null && warmIndex == index)
            {
                try
                {
                    made = warmTask.Result;
                }
                catch (Exception)
                {
                    made = null;
                }
                warmTask = null;
                warmIndex = -1;
            }
            var def = sectors[index].def;
            if (made == null) made = UgLayout.Generate(Balance, def, baseSeed + index * 7919 + def.seedOffset);
            worldCache[index] = made;
            return made;
        }

        void Warm()
        {
            if (warmTask != null)
            {
                if (!warmTask.IsCompleted) return;
                if (warmTask.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && !worldCache.ContainsKey(warmIndex)) worldCache[warmIndex] = warmTask.Result;
                else if (warmTask.IsFaulted) warmFailed = true;
                warmTask = null;
                warmIndex = -1;
            }
            if (warmFailed) return;
            for (int i = 0; i < sectors.Length; i++)
            {
                if (worldCache.ContainsKey(i)) continue;
                var def = sectors[i].def;
                var data = Balance;
                int seed = baseSeed + i * 7919 + def.seedOffset;
                warmIndex = i;
                warmTask = System.Threading.Tasks.Task.Run(() => UgLayout.Generate(data, def, seed));
                return;
            }
        }

        bool warmFailed;
        Transform sectorRoot;
        float lampScale = 1f;
        SectorState S => sectors[sectorIndex];
        Vector3 spillPosition;
        float spillPower;
        float rejectCooldown;
        bool wasAtShop;
        int depthMark;

        public event Action BasesChanged;
        public event Action<BaseInfo> BaseEntered;
        public event Action ShopExited;
        public event Action<Interactable> InteractRequested;
        public event Action PickupRejected;
        public event Action<MineralDef> PiecePicked;
        public event Action OffersChanged;
        public event Action StrongWallFound;
        public event Action StrongWallOpened;
        public event Action<AreaInfo> AreaEntered;
        public event Action<int, int> MapCellChanged;
        public event Action<HitReport> ChunkHit;
        public event Action<int> Collapsed;
        public event Action<int> DepthRecord;
        public event Action<float> Landed;
        public event Action<Vector3> PlayerStruck;
        public event Action<MineralDef> NewOreFound;
        public event Action<string> LimitReached;
        public event Action HeartstoneMined;
        public event Action MapSectorChanged;
        public event Action StrongFloorOpened;
        public event Action<string> GateOpened;
        public event Action<BreachInfo> Breached;
        public event Action<Vector3, Vector3, float> ChargePlanted;
        public event Action<int, int> CollapseCombo;
        public event Action<int, int, Vector3> HeartStage;
        public int HeartStageNow => heartStage;
        int heartStage;
        float heartPulse;
        float heartEndIn = -1f;

        public event Action<Vector3, float, int> ChunksLanded;
        public event Action<DiscoveryInfo> Discovered;

        public struct DiscoveryInfo
        {
            public string id;
            public string name;
            public Vector3 point;
            public int index;
            public int total;
        }

        public int DiscoveryCount { get; private set; }
        public int DiscoveryTotal => discoveries.Count;

        sealed class Discovery
        {
            public string id;
            public string name;
            public Vector3 point;
            public float range;
            public float body;
            public bool found;
            public Vector4 glow;
            public float glowRange;
            public float lit = 0.3f;
        }

        readonly List<Discovery> discoveries = new List<Discovery>();
        float discoveryTimer;
        float comboAt = -100f;
        int comboChain;
        int comboTotal;

        void BuildDiscoveries()
        {
            discoveries.Clear();
            DiscoveryCount = 0;
            float cs = World.cellSize;
            foreach (var geode in World.geodes)
            {
                discoveries.Add(new Discovery { id = "geode", name = Ug.geodeName, point = new Vector3((geode.x + 0.5f) * cs, (geode.y + 1.5f) * cs, (geode.z + 0.5f) * cs), range = Ug.geodeRadius + 5f });
            }
            foreach (var pocket in World.pockets)
            {
                discoveries.Add(new Discovery { id = pocket.id, name = pocket.name, point = new Vector3((pocket.cell.x + 0.5f) * cs, (pocket.cell.y + 0.5f) * cs, (pocket.cell.z + 0.5f) * cs), range = pocket.radius + 5f, body = pocket.open ? 0f : pocket.radius + 1.4f, glowRange = pocket.radius + 5f, glow = pocket.def != null && pocket.def.glow != null && pocket.def.glow.Length >= 3 ? new Vector4(pocket.def.glow[0], pocket.def.glow[1], pocket.def.glow[2], 1f) : Vector4.zero });
                if (!pocket.open || pocket.def == null || pocket.def.props == null) continue;
                var prng = new System.Random(pocket.cell.x * 73856093 ^ pocket.cell.y * 19349663 ^ pocket.cell.z * 83492791);
                float floorY = (pocket.cell.y - Mathf.FloorToInt(pocket.radius)) * cs;
                for (int k = 0; k < pocket.def.props.Length; k++)
                {
                    float angle = (float)prng.NextDouble() * Mathf.PI * 2f;
                    float far = Mathf.Max(0f, pocket.radius - 0.9f) * (k == 0 ? 0.3f : 0.5f + 0.5f * (float)prng.NextDouble());
                    var at = new Vector3((pocket.cell.x + 0.5f) * cs + Mathf.Cos(angle) * far, floorY, (pocket.cell.z + 0.5f) * cs + Mathf.Sin(angle) * far);
                    var prop = UgShell.Prop("Props/" + pocket.def.props[k], sectorRoot, at, (float)prng.NextDouble() * 360f, Vector3.zero);
                    if (prop != null) prop.localScale = Vector3.one * pocket.def.propScale * (k == 0 ? 1f : 0.8f + 0.5f * (float)prng.NextDouble());
                }
            }
        }

        void TickDiscoveries(float dt)
        {
            discoveryTimer -= dt;
            if (discoveryTimer > 0f || discoveries.Count == 0) return;
            discoveryTimer = 0.25f;
            var eye = Player.EyePosition;
            for (int i = 0; i < discoveries.Count; i++)
            {
                var d = discoveries[i];
                if (d.found || (d.point - eye).sqrMagnitude > d.range * d.range) continue;
                if (Physics.Linecast(eye, d.point, out var block, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && (block.point - d.point).magnitude > d.body) continue;
                d.found = true;
                DiscoveryCount++;
                Discovered?.Invoke(new DiscoveryInfo { id = d.id, name = d.name, point = d.point, index = DiscoveryCount, total = discoveries.Count });
            }
        }

        void OnCollapsed(int count)
        {
            Collapsed?.Invoke(count);
            var f = Balance.feel;
            if (PlayTime - comboAt > f.comboWindow)
            {
                comboChain = 0;
                comboTotal = 0;
            }
            comboAt = PlayTime;
            comboChain++;
            comboTotal += count;
            if (count >= f.bigCollapse)
            {
                feel.Slow(f.bigCollapseSlow, f.bigCollapseSlowScale);
                feel.AddTrauma(f.bigCollapseShake);
                Pieces.Surge(f.surgeSeconds, f.surgeMagnet);
            }
            if (comboTotal >= f.bigCollapse || comboChain >= 2) CollapseCombo?.Invoke(comboChain, comboTotal);
        }

        void OnHeavyLanded(Vector3 point, float height, int count)
        {
            var f = Balance.feel;
            float near = 1f - Mathf.Clamp01((point - Player.Position).magnitude / Mathf.Max(1f, f.heavyFallRange));
            feel.AddTrauma(f.heavyFallShake * near * Mathf.Clamp01(height / 30f + 0.4f));
            ChunksLanded?.Invoke(point, height, count);
        }

        public struct BreachInfo
        {
            public Vector3 point;
            public Vector3 normal;
            public string nextAreaId;
            public bool floor;
            public int cleared;
        }


        public BalanceData Balance { get; private set; }
        public UgWorld World { get; private set; }
        public CaveRoom Field { get; private set; }
        public OrePieces Pieces { get; private set; }
        public Bag Bag { get; private set; }
        public Progression Progress { get; private set; }
        public PlayerController Player { get; private set; }
        public MiningTool Mining { get; private set; }
        public UgHooks Hooks { get; private set; }
        public Feel Feel => feel;
        public Interactable Focus { get; private set; }
        public IReadOnlyList<BaseInfo> Bases => bases;
        public IReadOnlyList<PurchaseRecord> Purchases => purchases;
        public IReadOnlyList<ZoneInfo> Zones => zones;
        public float PlayTime { get; private set; }
        public float StrongWallFoundAt => sectors[0].wallFoundAt;
        public float StrongWallOpenedAt => sectors[0].wallOpenedAt;
        public float AreaEnteredAt => sectors[0].cavernEnteredAt;
        public float StrongFloorOpenedAt => sectors[0].floorOpenedAt;
        public float WallFoundAt => S.wallFoundAt;
        public float WallOpenedAt => S.wallOpenedAt;
        public float CavernEnteredAt => S.cavernEnteredAt;
        public bool InCavern => CurrentArea == S.cavern;
        public UgDef Ug => S.def;
        public int Sector => sectorIndex;
        public int SectorCount => sectors.Length;
        public bool HasPortableShop => Progress.GearTier("shop") > 0;
        public int DetectorTier => Progress.GearTier("detector");
        public bool HasElevator => Progress.GearTier("elevator") > 0;
        public Vector3 HeartstonePosition => World.HasHeart ? Field.CellCenter(World.heartCell) : Vector3.zero;
        public float HeartstoneAt { get; private set; } = -1f;
        public bool CavernEntered => AreaEnteredAt >= 0f;
        public bool DugRestored { get; private set; } = true;
        public AreaInfo CurrentArea { get; private set; }
        public float Brightness01 { get; private set; }
        public int DataVersion { get; private set; }
        public float BuildMs { get; private set; }
        public int ShellQuads { get; private set; }
        public float MaxDepth { get; private set; }
        public int GoalDepth => GoalDepthValue;
        int GoalDepthValue;
        public float PlayerDepth => World.DepthOf(Player.Position.y);
        public int ChunksBroken => Field.BrokenCount + brokenBefore;
        public int MoneyEarned => Progress.Earned;
        public float LastFallHeight => Player.LastFallHeight;
        public bool IsLandingSlow => Player.IsLandingSlow;
        public float LastPushedAt { get; private set; } = -1f;
        public float ReturnHoldSeconds => Balance.player.returnHoldSeconds;
        int brokenBefore;

        public AimState Aim => Mining.Aim.state;
        public AimInfo AimInfo => Mining.Aim;
        public bool AtShop => Focus != null && Focus.kind == InteractKind.Shop;

        public Vector3 MapOrigin => Vector3.zero;
        public float MapCellSize => World.cellSize;
        public int MapWidth => World.width;
        public int MapDepth => World.depth;
        public int MapVersion { get; private set; }

        public BaseInfo NearestBase
        {
            get
            {
                var s = S;
                if (World != null && Player != null && s.cavernBase != null && s.cavernBase.active && Player.Position.z > World.wallBand.yMax * World.cellSize) return s.cavernBase;
                if (s.startBase != null && s.startBase.active) return s.startBase;
                BaseInfo best = null;
                float bestDist = float.MaxValue;
                var p = Player.Position;
                foreach (var info in bases)
                {
                    if (!info.active) continue;
                    float dist = (info.position - p).sqrMagnitude;
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        best = info;
                    }
                }
                return best;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            Started = null;
        }

        public static UgGame StartGame(UgOptions options = null)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("UgGame");
            var game = go.AddComponent<UgGame>();
            Instance = game;
            game.Build(options ?? new UgOptions());
            Started?.Invoke(game);
            return game;
        }

        public string MineralName(string id)
        {
            var mineral = Balance.FindMineral(id);
            return mineral != null ? mineral.name : id;
        }

        void Build(UgOptions options)
        {
            float t0 = Time.realtimeSinceStartup;
            Balance = BalanceData.LoadUg(options.balanceJson);
            ChunkLook.Enabled = true;
            var first = Balance.underground;
            GoalDepthValue = first.goalDepth;
            baseSeed = options.seed != 0 ? options.seed : options.save != null && options.save.seed != 0 ? options.save.seed : first.seed;
            var defs = new List<UgDef> { first };
            if (Balance.deeper != null && Balance.deeper.veins != null && Balance.deeper.veins.Length > 0) defs.Add(Balance.deeper);
            sectors = new SectorState[defs.Count];
            for (int i = 0; i < defs.Count; i++)
            {
                var def = defs[i];
                var state = new SectorState { def = def };
                state.first = new AreaInfo { id = def.firstAreaId, name = def.firstAreaName, subtitle = def.firstAreaSubtitle ?? "", depth = def.firstAreaDepth };
                state.cavern = new AreaInfo { id = def.cavern.id, name = def.cavern.name, subtitle = def.cavern.subtitle ?? "", depth = def.firstAreaDepth };
                zones.Add(new ZoneInfo { id = state.first.id, name = state.first.name, top = def.firstAreaDepth, limit = def.firstAreaDepth + def.digDepth });
                zones.Add(new ZoneInfo { id = state.cavern.id, name = state.cavern.name, top = def.firstAreaDepth, limit = def.firstAreaDepth + def.cavern.drop + def.cavern.digDepth });
                sectors[i] = state;
            }
            sectors[0].reached = true;
            zones[0].entered = true;
            CurrentArea = sectors[0].first;
            DataVersion = ComputeDataVersion();

            root = new GameObject("UgWorld").transform;
            feel = new Feel(Balance.feel);
            effects = new Effects(root, Balance.feel);
            Bag = new Bag();
            Progress = new Progression(Balance, Bag);
            Progress.AreaLock = AreaLock;
            Pieces = new OrePieces(Balance.pickup, root);
            Pieces.Picked += OnPicked;
            Player = new PlayerController(Balance.player, root, Vector3.zero, 0f);
            Player.Camera.backgroundColor = Color.black;
            Player.Camera.farClipPlane = 300f;
            Player.Landed += OnLanded;
            Pieces.BindPlayer(Player.Collider);
            feel.Bind(Player.ShakePivot);
            Mining = new MiningTool(Balance, Progress, Player, () => rooms, effects, feel);
            Mining.ChargePlanted += (point, normal, fuse) => ChargePlanted?.Invoke(point, normal, fuse);
            Hooks = new UgHooks(this);
            Progress.OffersChanged += () => OffersChanged?.Invoke();
            Progress.ToolChanged += () =>
            {
                if (Field != null) Field.SolveCollapse(Progress.CurrentTool.grade, true);
                if (Field != null) CheckGateReady();
            };
            Progress.GearChanged += ApplyGear;

            int startSector = 0;
            bool restored = false;
            if (options.save != null)
            {
                startSector = RestoreState(options.save, options.dug);
                restored = DugRestored;
            }
            LoadSector(startSector);
            if (restored && ValidStand(options.save.playerPosition)) Player.Teleport(options.save.playerPosition, options.save.yaw, options.save.pitch);
            else Player.Teleport(World.startSpawn, World.startYaw, 0f);
            MaxDepth = PlayerDepth;
            if (restored) MaxDepth = Mathf.Max(MaxDepth, options.save.maxDepth);
            depthMark = Mathf.FloorToInt(MaxDepth / 10f) * 10;
            ApplyGear();
            if (NextGate(out _, out string gateLabel, out bool gateOpen) && gateOpen) gatesReady.Add(sectorIndex + ":" + gateLabel);
            foreach (var info in bases) info.inside = info.active && InRange(info, Ug.baseArriveRadius);
            UpdateArea(false);
            Brightness01 = TargetBrightness();
            PushShader();
            Physics.SyncTransforms();
            BuildMs = (Time.realtimeSinceStartup - t0) * 1000f;
        }

        void ApplyGear()
        {
            Player.SpeedScale = Progress.GearValue("boots", 1f);
            Pieces.MagnetScale = Progress.GearValue("magnet", 1f);
            lampScale = Progress.GearValue("lamp", 1f);
            if (sectorRoot != null && (baseProps == null || (Progress.GearTier("elevator") > 0) != hadLift))
            {
                hadLift = Progress.GearTier("elevator") > 0;
                SpawnBaseProps();
            }
        }

        void LoadSector(int index)
        {
            if (sectorRoot != null)
            {
                sectorRoot.gameObject.SetActive(false);
                Destroy(sectorRoot.gameObject);
            }
            rooms.Clear();
            Pieces.Clear();
            sectorIndex = index;
            var s = S;
            var ug = s.def;
            float loadStart = Time.realtimeSinceStartup;
            World = WorldFor(index);
            float worldMs = (Time.realtimeSinceStartup - loadStart) * 1000f;
            sectorRoot = new GameObject("Sector" + index).transform;
            sectorRoot.SetParent(root, false);
            var shape = new FieldShape
            {
                ground = World.ground,
                ceil = World.ceil,
                hole = World.hole,
                traceMineral = World.traceMineral,
                traceLevel = World.traceLevel,
                traceStrong = ug.traceStrong,
                traceWeak = ug.traceWeak
            };
            Field = new CaveRoom("underground", Balance, _ => World.layout, World.seed, Vector3.zero, World.cellSize, ug.overhangLimit, false, sectorRoot, effects, Pieces, feel, shape);
            rooms.Add(Field);
            int solid = Field.SolidCount;
            ShellQuads = UgShell.Build(sectorRoot, World, ug.firstAreaId, ug.cavern.id);
            UgShell.Shafts(sectorRoot, World);
            Array.Clear(shaftBuffer, 0, shaftBuffer.Length);
            for (int i = 0; i < shaftBuffer.Length; i++)
            {
                if (i >= World.shafts.Count) break;
                var shaft = World.shafts[i];
                shaftBuffer[i] = new Vector4(shaft.x * World.cellSize, shaft.y * World.cellSize, shaft.z * World.cellSize, shaft.w);
            }
            map = new byte[World.width * World.depth];
            dugLow = new int[World.width * World.depth];
            dugCount = new int[World.width * World.depth];
            Field.Hit += OnHit;
            Field.Collapsed += OnCollapsed;
            Field.HeavyLanded += OnHeavyLanded;
            BuildDiscoveries();
            heartStage = 0;
            if (World.HasHeart && HeartstoneAt < 0f)
            {
                var hc = World.heartCell;
                discoveries.Add(new Discovery { id = "heartroom", name = Balance.feel.heartRoomName, point = new Vector3((hc.x + 0.5f) * World.cellSize, (hc.y + 0.5f) * World.cellSize, (hc.z + 0.5f) * World.cellSize), range = World.pitRadius + 5f, body = 1.2f });
            }
            Field.FallerCheck = FallerHitsPlayer;
            if (s.dug != null && s.dug.Length > 0)
            {
                bool ok = s.solid == solid;
                if (ok)
                {
                    Field.CellOpened += NoteDug;
                    int at = 0;
                    ok = Field.ImportBroken(s.dug, ref at, Progress.CurrentTool.grade);
                    Field.CellOpened -= NoteDug;
                    NoteRemoved();
                }
                if (!ok) DugRestored = false;
            }
            s.dug = null;
            s.solid = solid;
            RebuildMap();
            Field.CellOpened += OnCellOpened;

            if (s.startBase == null)
            {
                s.startBase = new BaseInfo { id = ug.startBaseId, name = ug.startBaseName, sector = index };
                bases.Add(s.startBase);
            }
            s.startBase.position = World.counterPosition;
            if (s.wallOpenedAt >= 0f && s.cavernBase == null) AddCavernBase(s, index, FindBaseSpot(World.wallBand.xMin + World.wallBand.width / 2));
            foreach (var info in bases)
            {
                info.active = info.sector == index;
                info.inside = false;
            }
            SpawnBaseProps();
            heartProp = null;
            glows.Clear();
            glowColors.Clear();
            heartGlow = -1;
            PlaceCrystals();
            if (World.HasHeart && HeartstoneAt < 0f && Field.IsSolid(World.heartCell))
            {
                var c = World.heartCell;
                heartGlow = glows.Count;
                glows.Add(new Vector4((c.x + 0.5f) * World.cellSize, (c.y + 0.5f) * World.cellSize + 0.8f, (c.z + 0.5f) * World.cellSize, 14f));
                glowColors.Add(new Vector4(2.2f, 0.7f, 0.2f, 1f));
                heartProp = UgShell.Prop("Props/heartstone", sectorRoot, new Vector3((c.x + 0.5f) * World.cellSize, c.y * World.cellSize, (c.z + 0.5f) * World.cellSize), 0f, Vector3.zero);
            }
            if (s.wallOpenedAt >= 0f && s.cavernBase != null)
            {
                spillPosition = new Vector3(s.cavernBase.position.x, s.cavernBase.position.y + 1f, (World.wallBand.yMax - 0.5f) * World.cellSize);
                spillPower = 0.7f;
            }
            else
            {
                spillPower = 0f;
            }
            MapVersion++;
            SectorWorldMs = worldMs;
            SectorLoadMs = (Time.realtimeSinceStartup - loadStart) * 1000f;
        }

        Transform heartProp;
        static readonly int GlowsId = Shader.PropertyToID("_LookGlows");
        static readonly int GlowColorsId = Shader.PropertyToID("_LookGlowColors");
        static readonly int GlowCountId = Shader.PropertyToID("_LookGlowCount");
        readonly List<Vector4> glows = new List<Vector4>();
        readonly List<Vector4> glowColors = new List<Vector4>();
        readonly Vector4[] glowBuffer = new Vector4[8];
        readonly Vector4[] glowColorBuffer = new Vector4[8];
        readonly List<int> glowOrder = new List<int>();
        int heartGlow = -1;

        readonly List<Vector4> allGlows = new List<Vector4>();
        readonly List<Vector4> allGlowColors = new List<Vector4>();

        void PushGlows()
        {
            if (heartGlow >= 0 && HeartstoneAt >= 0f)
            {
                glows.RemoveAt(heartGlow);
                glowColors.RemoveAt(heartGlow);
                heartGlow = -1;
            }
            var eye = Player.EyePosition;
            allGlows.Clear();
            allGlowColors.Clear();
            allGlows.AddRange(glows);
            allGlowColors.AddRange(glowColors);
            if (heartGlow >= 0 && heartGlow < allGlowColors.Count)
            {
                heartPulse = Mathf.MoveTowards(heartPulse, 0f, Time.deltaTime * 1.5f);
                float beat = 1f + heartStage * 0.35f + heartPulse * 1.5f + Mathf.Sin(Time.time * (2f + heartStage)) * 0.12f * (1 + heartStage);
                allGlowColors[heartGlow] = glowColors[heartGlow] * beat;
                var g = allGlows[heartGlow];
                g.w += heartStage * 2f;
                allGlows[heartGlow] = g;
            }
            allGlows.AddRange(baseGlows);
            allGlowColors.AddRange(baseGlowColors);
            float dt = Time.deltaTime;
            for (int i = 0; i < discoveries.Count; i++)
            {
                var d = discoveries[i];
                if (d.glow.w <= 0f) continue;
                d.lit = Mathf.MoveTowards(d.lit, d.found ? 1f : 0.3f, dt * 1.6f);
                if ((d.point - eye).sqrMagnitude > 60f * 60f) continue;
                allGlows.Add(new Vector4(d.point.x, d.point.y, d.point.z, d.glowRange));
                allGlowColors.Add(new Vector4(d.glow.x * d.lit, d.glow.y * d.lit, d.glow.z * d.lit, 1f));
            }
            glowOrder.Clear();
            for (int i = 0; i < allGlows.Count; i++) glowOrder.Add(i);
            if (glowOrder.Count > 8) glowOrder.Sort((a, b) => ((Vector3)allGlows[a] - eye).sqrMagnitude.CompareTo(((Vector3)allGlows[b] - eye).sqrMagnitude));
            int count = Mathf.Min(8, glowOrder.Count);
            for (int i = 0; i < 8; i++)
            {
                glowBuffer[i] = i < count ? allGlows[glowOrder[i]] : Vector4.zero;
                glowColorBuffer[i] = i < count ? allGlowColors[glowOrder[i]] : Vector4.zero;
            }
            Shader.SetGlobalVectorArray(GlowsId, glowBuffer);
            Shader.SetGlobalVectorArray(GlowColorsId, glowColorBuffer);
            Shader.SetGlobalFloat(GlowCountId, count);
        }

        void PlaceCrystals()
        {
            if (S.def.firstAreaId != "crystal") return;
            string[] kinds = { "warm", "pink", "violet" };
            Vector4[] colors = { new Vector4(1.6f, 0.9f, 0.3f, 1f), new Vector4(1.5f, 0.5f, 1.0f, 1f), new Vector4(0.9f, 0.55f, 1.5f, 1f) };
            var rng = new System.Random(World.seed * 31 + 7);
            var spots = new List<Vector3>();
            var room = World.startRoom;
            float cs = World.cellSize;
            float floor = World.zoneFloor * cs;
            spots.Add(new Vector3((room.xMin + 0.6f) * cs, floor, (room.yMin + 0.6f) * cs));
            spots.Add(new Vector3((room.xMax - 0.6f) * cs, floor, (room.yMax - 0.6f) * cs));
            spots.Add(new Vector3((room.xMin + 0.6f) * cs, floor, (room.yMax - 0.6f) * cs));
            int tries = 0;
            while (spots.Count < 16 && tries++ < 400)
            {
                int x = rng.Next(World.cavern.xMin + 2, World.cavern.xMax - 2);
                int z = rng.Next(World.cavern.yMin + 2, World.cavern.yMax - 2);
                if (!World.open[x, z] || World.kind[x, z] != UgColumn.CavernAir || World.hole[x, z]) continue;
                var spot = new Vector3((x + 0.5f) * cs, World.surface[x, z] * cs, (z + 0.5f) * cs);
                bool near = false;
                foreach (var other in spots) near |= (other - spot).sqrMagnitude < 14f * 14f;
                if (!near) spots.Add(spot);
            }
            Vector4[] giantColors = { new Vector4(2.4f, 1.3f, 0.45f, 1f), new Vector4(2.2f, 0.7f, 1.5f, 1f), new Vector4(1.3f, 0.8f, 2.2f, 1f) };
            foreach (var geode in World.geodes)
            {
                int kind = rng.Next(kinds.Length);
                var center = new Vector3((geode.x + 0.5f) * cs, geode.y * cs, (geode.z + 0.5f) * cs);
                int giants = rng.Next(1, 3);
                for (int k = 0; k < giants; k++)
                {
                    float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                    var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (Balance.deeper.geodeRadius - 1.3f);
                    var giant = UgShell.Prop("Props/crystal_giant_" + kinds[(kind + k) % kinds.Length], sectorRoot, center + offset, (float)rng.NextDouble() * 360f, Vector3.zero);
                    if (giant != null) giant.localScale = Vector3.one * 0.7f;
                }
                int small = rng.Next(3, 6);
                for (int k = 0; k < small; k++)
                {
                    var offset = new Vector3((float)rng.NextDouble() * 5f - 2.5f, 0f, (float)rng.NextDouble() * 5f - 2.5f);
                    var prop = UgShell.Prop("Props/crystal_" + kinds[rng.Next(kinds.Length)], sectorRoot, center + offset, (float)rng.NextDouble() * 360f, Vector3.zero);
                    if (prop != null) prop.localScale = Vector3.one * (0.6f + (float)rng.NextDouble() * 1.2f);
                }
                glows.Add(new Vector4(center.x, center.y + 1.5f, center.z, 12f));
                glowColors.Add(giantColors[kind]);
            }
            for (int i = 0; i < spots.Count; i++)
            {
                int kind = rng.Next(kinds.Length);
                int n = rng.Next(3, 6);
                for (int k = 0; k < n; k++)
                {
                    var offset = new Vector3((float)rng.NextDouble() * 1.6f - 0.8f, 0f, (float)rng.NextDouble() * 1.6f - 0.8f);
                    var prop = UgShell.Prop("Props/crystal_" + kinds[kind], sectorRoot, spots[i] + offset, (float)rng.NextDouble() * 360f, Vector3.zero);
                    if (prop == null) return;
                    prop.localScale = Vector3.one * (0.6f + (float)rng.NextDouble() * 1.2f);
                    prop.localRotation = Quaternion.Euler((float)rng.NextDouble() * 24f - 12f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 24f - 12f);
                }
                glows.Add(new Vector4(spots[i].x, spots[i].y + 0.7f, spots[i].z, 6f));
                glowColors.Add(colors[kind]);
            }
        }
        ZoneLook look;
        bool hadLift;
        Transform baseProps;

        void SpawnBaseProps()
        {
            if (baseProps != null) Destroy(baseProps.gameObject);
            baseProps = new GameObject("Bases").transform;
            baseProps.SetParent(sectorRoot, false);
            var s = S;
            bool lift = Progress.GearTier("elevator") > 0;
            baseGlows.Clear();
            baseGlowColors.Clear();
            PlaceBase(s.startBase.position, World.startSpawn, lift, s.first.id);
            if (s.cavernBase != null) PlaceBase(s.cavernBase.position, s.cavernBase.position + Vector3.forward, lift, s.cavern.id);
        }

        readonly List<Vector4> baseGlows = new List<Vector4>();
        readonly List<Vector4> baseGlowColors = new List<Vector4>();

        void PlaceBase(Vector3 position, Vector3 customer, bool lift, string areaId)
        {
            string counter = areaId == "first" ? "counter_first" : areaId == "crystal" ? "counter_crystal" : areaId == "deep" ? "counter_deep" : "counter";
            string lantern = areaId == "crystal" ? "lantern_crystal" : areaId == "deep" ? "lantern_deep" : "lantern";
            var root = UgShell.Counter(baseProps, position, customer, lift, counter, lantern);
            if (areaId == "crystal")
            {
                UgShell.Prop("Props/crystal_violet", root, new Vector3(-1.4f, 0f, 0.9f), 40f, Vector3.zero);
                UgShell.Prop("Props/crystal_violet", root, new Vector3(1.9f, 0f, 1.1f), 200f, Vector3.zero);
                baseGlows.Add(new Vector4(position.x, position.y + 1.2f, position.z, 7f));
                baseGlowColors.Add(new Vector4(0.5f, 0.9f, 1.3f, 1f));
            }
            else if (areaId == "deep")
            {
                baseGlows.Add(new Vector4(position.x, position.y + 1.2f, position.z, 7f));
                baseGlowColors.Add(new Vector4(1.6f, 0.6f, 0.2f, 1f));
            }
        }

        void SwitchSector(int index)
        {
            var bytes = new List<byte>(4096);
            Field.ExportBroken(bytes);
            S.dug = bytes.ToArray();
            brokenBefore += Field.BrokenCount;
            LoadSector(index);
            S.reached = true;
            BasesChanged?.Invoke();
            OffersChanged?.Invoke();
            MapSectorChanged?.Invoke();
        }

        void Descend()
        {
            SwitchSector(sectorIndex + 1);
            var spawn = World.startSpawn + Vector3.up * Mathf.Max(0f, (World.digHeight - 2.5f) * World.cellSize);
            Player.Teleport(spawn, World.startYaw, 10f);
            effects.Dust(spawn, Color.white, 60, 1.6f);
            feel.AddTrauma(0.5f);
            Physics.SyncTransforms();
        }

        internal bool EnterSectorForTest(int index)
        {
            if (index < 0 || index >= sectors.Length) return false;
            if (index != sectorIndex) SwitchSector(index);
            Player.Teleport(World.startSpawn, World.startYaw, 0f);
            Physics.SyncTransforms();
            return true;
        }

        readonly HashSet<string> gatesReady = new HashSet<string>();
        public event Action<string> GateReady;

        public bool NextGate(out Vector3 position, out string label, out bool breakable)
        {
            position = Vector3.zero;
            label = "";
            breakable = false;
            if (World == null || Player == null) return false;
            var s = S;
            var p = Player.Position;
            float cs = World.cellSize;
            int index;
            if (s.wallOpenedAt < 0f)
            {
                index = World.wallIndex;
                position = new Vector3(Mathf.Clamp(p.x, (World.wallBand.xMin + 1) * cs, (World.wallBand.xMax - 1) * cs), p.y, World.wallBand.yMin * cs);
            }
            else if (sectorIndex + 1 < sectors.Length && s.floorOpenedAt < 0f && World.pitRadius > 0)
            {
                index = World.plateIndex;
                position = new Vector3((World.pitCenter.x + 0.5f) * cs, World.plateTop * cs, (World.pitCenter.y + 0.5f) * cs);
            }
            else if (World.HasHeart && HeartstoneAt < 0f)
            {
                index = World.heartIndex;
                position = Field.CellCenter(World.heartCell);
            }
            else
            {
                return false;
            }
            if (index < 0) return false;
            var mineral = Balance.minerals[index];
            label = mineral.name;
            breakable = MiningRules.CanBreak(Progress.CurrentTool.grade, mineral.hardness);
            return true;
        }

        void CheckGateReady()
        {
            if (!NextGate(out _, out string label, out bool breakable) || !breakable) return;
            if (gatesReady.Add(sectorIndex + ":" + label)) GateReady?.Invoke(label);
        }

        public List<BaseInfo> TravelTargets()
        {
            var list = new List<BaseInfo>();
            foreach (var info in bases)
            {
                if (sectors[info.sector].reached) list.Add(info);
            }
            return list;
        }

        BaseInfo FindBase(string id)
        {
            foreach (var info in bases)
            {
                if (info.id == id) return info;
            }
            return null;
        }

        public bool CanTravel(string baseId)
        {
            var target = FindBase(baseId);
            return HasElevator && target != null && sectors[target.sector].reached && Focus != null && Focus.id != baseId;
        }

        public bool TravelTo(string baseId)
        {
            if (!CanTravel(baseId)) return false;
            var target = FindBase(baseId);
            if (target.sector != sectorIndex) SwitchSector(target.sector);
            var spot = StandNear(target.position);
            var look = target.position - spot;
            Player.Teleport(spot, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, 0f);
            Physics.SyncTransforms();
            return true;
        }

        public void Detect(List<DetectHit> hits)
        {
            hits.Clear();
            float range = Progress.GearValue("detector", 0f);
            if (range <= 0f) return;
            var p = Player.Position;
            foreach (var vein in World.veins)
            {
                var mineral = Field.MineralAt(vein.center);
                if (mineral == null || !mineral.IsOre) continue;
                var center = Field.CellCenter(vein.center);
                if ((center - p).sqrMagnitude > range * range) continue;
                hits.Add(new DetectHit { position = center, mineral = mineral });
            }
        }

        int ComputeDataVersion()
        {
            unchecked
            {
                uint hash = 2166136261;
                string text = JsonUtility.ToJson(Balance);
                foreach (char c in text) hash = (hash ^ c) * 16777619;
                hash = (hash ^ (uint)baseSeed) * 16777619;
                hash = (hash ^ (uint)UgLayout.Revision) * 16777619;
                return (int)hash;
            }
        }

        string AreaLock(string area)
        {
            string here = Focus != null ? Focus.id : NearestBase != null ? NearestBase.id : "";
            return here == area ? null : AreaLockName(area);
        }

        void OnPicked(MineralDef mineral)
        {
            if (mineral.IsOre) effects.Pickup(Player.ChestPosition + Player.Camera.transform.forward * 0.5f, mineral.Color);
            if (mineral.IsOre && seenOres.Add(mineral.id)) NewOreFound?.Invoke(mineral);
            PiecePicked?.Invoke(mineral);
        }

        void OnHit(HitReport report)
        {
            if (report.chunk != null && report.chunk.mineral.goal && HeartstoneAt < 0f && report.result != HitResult.Bounce)
            {
                var f = Balance.feel;
                int stages = Mathf.Max(1, f.heartStages);
                bool broke = report.result == HitResult.Break;
                int stage = broke ? stages : Mathf.Clamp(Mathf.FloorToInt((1f - report.chunk.durability / Mathf.Max(0.0001f, report.chunk.mineral.durability)) * stages + 0.01f), 0, stages - 1);
                if (stage > heartStage)
                {
                    heartStage = stage;
                    heartPulse = 1f;
                    var at = report.chunk.Position;
                    feel.AddTrauma(f.heartShake * stage / stages);
                    if (broke) effects.Sparks(at, (Player.EyePosition - at).normalized, 30 + stage * 10);
                    else effects.SmallSparks(at, (Player.EyePosition - at).normalized, 6 + stage * 4);
                    effects.Dust(at, report.chunk.color, broke ? 20 : 4 + stage * 2, 0.8f);
                    var gem = string.IsNullOrEmpty(f.heartGem) ? null : Balance.FindMineral(f.heartGem);
                    if (gem != null)
                    {
                        for (int i = 0; i < f.heartGems; i++)
                        {
                            var dir = ((Player.EyePosition - at).normalized + UnityEngine.Random.insideUnitSphere * 0.8f + Vector3.up * 0.6f).normalized;
                            Pieces.Spawn(gem, at + dir * 0.7f, dir * (3f + UnityEngine.Random.value * 2f));
                        }
                    }
                    HeartStage?.Invoke(stage, stages, at);
                }
                if (broke)
                {
                    HeartstoneAt = PlayTime;
                    if (heartProp != null) heartProp.gameObject.SetActive(false);
                    feel.Slow(f.heartSlow, f.heartSlowScale);
                    heartEndIn = Mathf.Max(0.01f, f.heartSlow * Mathf.Clamp(f.heartSlowScale, 0.05f, 1f));
                }
            }
            ChunkHit?.Invoke(report);
        }

        void OnLanded(float height)
        {
            var def = Balance.player;
            if (height >= def.landSlowFrom)
            {
                Player.SlowFor(Mathf.Min(def.landSlowMax, (height - def.landSlowFrom) * def.landSlowPerMeter + 0.15f));
                feel.AddTrauma(Mathf.Min(0.9f, height * def.landShakePerMeter));
            }
            Landed?.Invoke(height);
        }

        bool FallerHitsPlayer(Vector3 position, float size)
        {
            var p = Player.Position;
            float dx = position.x - p.x;
            float dz = position.z - p.z;
            float reach = size * 0.5f + Balance.player.radius;
            if (Mathf.Abs(dx) > reach || Mathf.Abs(dz) > reach) return false;
            if (position.y - size * 0.5f > p.y + Balance.player.height || position.y + size * 0.5f < p.y) return false;
            var away = new Vector3(-dx, 0f, -dz);
            if (away.sqrMagnitude < 0.01f) away = -Player.Forward;
            away.y = 0f;
            Player.Push(away.normalized * Balance.player.struckPush);
            feel.AddTrauma(0.5f);
            LastPushedAt = PlayTime;
            PlayerStruck?.Invoke(position);
            return true;
        }

        public bool Free(int x, int y, int z)
        {
            if (x < 0 || z < 0 || x >= World.width || z >= World.depth || !World.open[x, z]) return false;
            if (y < World.ground[x, z] || y >= World.ceil[x, z]) return false;
            return !Field.IsSolid(new Vector3Int(x, y, z));
        }

        public bool Standable(int x, int y, int z)
        {
            if (!Free(x, y, z) || !Free(x, y + 1, z)) return false;
            return y == World.ground[x, z] || Field.IsSolid(new Vector3Int(x, y - 1, z));
        }

        public int StandY(int x, int z, int from)
        {
            if (x < 0 || z < 0 || x >= World.width || z >= World.depth || !World.open[x, z]) return -1;
            for (int y = Mathf.Min(from, World.ceil[x, z] - 2); y >= World.ground[x, z]; y--)
            {
                if (Standable(x, y, z)) return y;
            }
            return -1;
        }

        public bool Passable(int x, int z)
        {
            if (x < 0 || z < 0 || x >= World.width || z >= World.depth || !World.open[x, z]) return false;
            return StandY(x, z, World.ceil[x, z]) >= 0;
        }

        public Vector3 StandPoint(int x, int y, int z)
        {
            float cs = World.cellSize;
            return new Vector3((x + 0.5f) * cs, y * cs + 0.1f, (z + 0.5f) * cs);
        }

        public float AreaLimitDepth(string areaId)
        {
            foreach (var zone in zones)
            {
                if (zone.id == areaId) return zone.limit;
            }
            return 0f;
        }

        bool DugInto(int x, int z)
        {
            if (x < 0 || z < 0 || x >= World.width || z >= World.depth) return false;
            var kind = World.kind[x, z];
            return (kind == UgColumn.Zone || kind == UgColumn.Wall) && dugCount[z * World.width + x] > 0;
        }

        MapCell ComputeCell(int x, int z)
        {
            if (!World.open[x, z]) return MapCell.Solid;
            var kind = World.kind[x, z];
            int index = z * World.width + x;
            if (kind == UgColumn.Zone) return dugCount[index] > 0 || World.startRoom.Contains(new Vector2Int(x, z)) ? MapCell.Dug : MapCell.Rock;
            if (kind == UgColumn.Wall)
            {
                if (dugCount[index] > 0) return MapCell.Dug;
                return DugInto(x - 1, z) || DugInto(x + 1, z) || DugInto(x, z - 1) || DugInto(x, z + 1) ? MapCell.StrongWall : MapCell.Rock;
            }
            if (kind == UgColumn.CavernAir) return MapCell.Cavern;
            return dugCount[index] > 0 ? MapCell.Cavern : MapCell.Rock;
        }

        void RebuildMap()
        {
            for (int z = 0; z < World.depth; z++)
            {
                for (int x = 0; x < World.width; x++) map[z * World.width + x] = (byte)ComputeCell(x, z);
            }
            MapVersion++;
        }

        bool RefreshCell(int x, int z)
        {
            if (x < 0 || z < 0 || x >= World.width || z >= World.depth) return false;
            byte value = (byte)ComputeCell(x, z);
            int index = z * World.width + x;
            if (map[index] == value) return false;
            map[index] = value;
            MapVersion++;
            MapCellChanged?.Invoke(x, z);
            return value == (byte)MapCell.StrongWall;
        }

        public MapCell CellAt(int x, int z)
        {
            if (x < 0 || z < 0 || x >= World.width || z >= World.depth) return MapCell.Solid;
            return (MapCell)map[z * World.width + x];
        }

        public void CopyMap(byte[] buffer)
        {
            Array.Copy(map, buffer, Mathf.Min(map.Length, buffer.Length));
        }

        public void CopyMapDepth(float[] meters)
        {
            int n = Mathf.Min(meters.Length, dugLow.Length);
            for (int i = 0; i < n; i++)
            {
                meters[i] = dugCount[i] > 0 ? World.DepthOf(dugLow[i] * World.cellSize) : 0f;
            }
        }

        public bool MapCellOf(Vector3 position, out int x, out int z)
        {
            x = Mathf.FloorToInt(position.x / World.cellSize);
            z = Mathf.FloorToInt(position.z / World.cellSize);
            return x >= 0 && z >= 0 && x < World.width && z < World.depth;
        }

        void NoteDug(Vector3Int cell)
        {
            int index = cell.z * World.width + cell.x;
            if (dugCount[index] == 0 || cell.y < dugLow[index])
            {
                dugLow[index] = cell.y;
                MapVersion++;
            }
            dugCount[index]++;
        }

        void OnCellOpened(Vector3Int cell)
        {
            NoteDug(cell);
            var s = S;
            bool wall = RefreshCell(cell.x, cell.z);
            wall |= RefreshCell(cell.x - 1, cell.z);
            wall |= RefreshCell(cell.x + 1, cell.z);
            wall |= RefreshCell(cell.x, cell.z - 1);
            wall |= RefreshCell(cell.x, cell.z + 1);
            if (wall && s.wallFoundAt < 0f)
            {
                s.wallFoundAt = PlayTime;
                StrongWallFound?.Invoke();
            }
            if (s.wallOpenedAt < 0f && World.kind[cell.x, cell.z] == UgColumn.Wall && cell.z == World.wallBand.yMax - 1) OpenWall(cell);
            if (s.floorOpenedAt < 0f && World.hole[cell.x, cell.z] && cell.y == World.cavernLimit)
            {
                s.floorOpenedAt = PlayTime;
                var at = Field.CellCenter(cell);
                effects.Dust(at, Color.white, 90, 1.6f);
                effects.Sparks(at, Vector3.up, 40);
                feel.AddTrauma(0.7f);
                int cleared = 0;
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int x = cell.x + dx;
                        int z = cell.z + dz;
                        if (x < 0 || z < 0 || x >= World.width || z >= World.depth || !World.hole[x, z]) continue;
                        for (int y = World.cavernLimit; y < World.plateTop; y++)
                        {
                            if (Field.Burst(new Vector3Int(x, y, z), Vector3.down)) cleared++;
                        }
                    }
                }
                StrongFloorOpened?.Invoke();
                Breached?.Invoke(new BreachInfo { point = at, normal = Vector3.up, nextAreaId = sectorIndex + 1 < sectors.Length ? sectors[sectorIndex + 1].first.id : null, floor = true, cleared = cleared });
                if (sectorIndex + 1 < sectors.Length) GateOpened?.Invoke(sectors[sectorIndex + 1].first.id);
            }
        }

        void OpenWall(Vector3Int cell)
        {
            var s = S;
            s.wallOpenedAt = PlayTime;
            if (s.wallFoundAt < 0f) s.wallFoundAt = PlayTime;
            var breach = Field.CellCenter(cell);
            if (s.cavernBase == null)
            {
                AddCavernBase(s, sectorIndex, FindBaseSpot(cell.x));
                SpawnBaseProps();
                BasesChanged?.Invoke();
                OffersChanged?.Invoke();
            }
            spillPosition = breach;
            spillPower = 2.2f;
            effects.Dust(breach + Vector3.forward * 0.8f, Color.white, 70, 1.3f);
            effects.Sparks(breach, Vector3.back, 30);
            feel.AddTrauma(0.45f);
            int cleared = 0;
            int emptyRows = 0;
            int zEnd = Mathf.Min(World.depth, World.wallBand.yMax + 14);
            for (int z = World.wallBand.yMin; z < zEnd && emptyRows < 2; z++)
            {
                int row = 0;
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        var c = new Vector3Int(cell.x + dx, cell.y + dy, z);
                        if (c.y < World.zoneLimit) continue;
                        if (z < World.wallBand.yMax && (c.x < World.wallBand.xMin || c.x >= World.wallBand.xMax || World.kind[c.x, z] != UgColumn.Wall)) continue;
                        if (Field.Burst(c, Vector3.forward)) row++;
                    }
                }
                cleared += row;
                if (z >= World.wallBand.yMax) emptyRows = row == 0 ? emptyRows + 1 : 0;
            }
            if (cleared > 0) Field.SolveCollapse(Progress.CurrentTool.grade, true);
            StrongWallOpened?.Invoke();
            Breached?.Invoke(new BreachInfo { point = breach, normal = Vector3.back, nextAreaId = s.cavern.id, floor = false, cleared = cleared });
            GateOpened?.Invoke(s.cavern.id);
        }

        Vector3 FindBaseSpot(int breachX)
        {
            int z = World.wallBand.yMax + 2;
            int offset = Mathf.Max(1, Mathf.RoundToInt(Ug.cavern.baseOffset));
            int[] tries = { offset, -offset, offset + 1, -offset - 1, offset - 1, 1 - offset, offset + 2, -offset - 2 };
            foreach (int dx in tries)
            {
                int x = breachX + dx;
                if (x < 0 || x >= World.width || World.kind[x, z] != UgColumn.CavernAir) continue;
                int y = StandY(x, z, World.ceil[x, z]);
                if (y >= 0) return World.ColumnFloor(x, z);
            }
            return World.ColumnFloor(Mathf.Clamp(breachX, World.wallBand.xMin + 4, World.wallBand.xMax - 5), z);
        }

        void AddCavernBase(SectorState s, int sector, Vector3 position)
        {
            if (s.cavernBase != null) return;
            s.cavernBase = new BaseInfo { id = s.def.cavern.id, name = s.def.cavernBaseName, position = position, active = sector == sectorIndex, sector = sector };
            bases.Add(s.cavernBase);
        }

        bool InRange(BaseInfo info, float radius)
        {
            var p = Player.Position;
            float dx = p.x - info.position.x;
            float dz = p.z - info.position.z;
            return dx * dx + dz * dz <= radius * radius && Mathf.Abs(p.y - info.position.y) < 4f;
        }

        internal Vector3 StandNear(Vector3 basePosition)
        {
            int bx = Mathf.FloorToInt(basePosition.x / World.cellSize);
            int bz = Mathf.FloorToInt(basePosition.z / World.cellSize);
            int by = Mathf.RoundToInt(basePosition.y / World.cellSize);
            for (int r = 1; r <= 4; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                        for (int dy = 0; dy <= 2; dy++)
                        {
                            if (Standable(bx + dx, by + dy, bz + dz)) return StandPoint(bx + dx, by + dy, bz + dz);
                            if (dy > 0 && Standable(bx + dx, by - dy, bz + dz)) return StandPoint(bx + dx, by - dy, bz + dz);
                        }
                    }
                }
            }
            return basePosition + Vector3.up * 1.2f;
        }

        public bool CanReturnToBase
        {
            get
            {
                var info = NearestBase;
                return info != null && !InRange(info, Ug.baseArriveRadius);
            }
        }

        public BaseInfo ReturnToNearestBase()
        {
            var info = NearestBase;
            if (info == null) return null;
            var spot = StandNear(info.position);
            var look = info.position - spot;
            Player.Teleport(spot, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, 0f);
            return info;
        }

        float TargetBrightness()
        {
            float edge = World.wallBand.yMax * World.cellSize;
            return UgLayout.Smooth(edge - 2f, edge + 4f, Player.Position.z);
        }

        void UpdateArea(bool notify)
        {
            var s = S;
            bool inCavern = Player.Position.z > World.wallBand.yMax * World.cellSize + 0.5f;
            CurrentArea = inCavern ? s.cavern : s.first;
            var zone = zones[sectorIndex * 2 + (inCavern ? 1 : 0)];
            if (zone.entered) return;
            zone.entered = true;
            if (inCavern) s.cavernEnteredAt = PlayTime;
            if (notify) AreaEntered?.Invoke(CurrentArea);
        }

        void UpdateDepth()
        {
            float depth = PlayerDepth;
            if (Player.IsGrounded && depth > MaxDepth)
            {
                MaxDepth = depth;
                int mark = Mathf.FloorToInt(MaxDepth / 10f) * 10;
                if (mark > depthMark)
                {
                    depthMark = mark;
                    DepthRecord?.Invoke(mark);
                }
            }
            if (!Player.IsGrounded || !MapCellOf(Player.Position, out int x, out int z) || !World.open[x, z]) return;
            if (Player.Position.y > World.ground[x, z] * World.cellSize + 0.3f) return;
            if (limitsReached.Add(CurrentArea.id)) LimitReached?.Invoke(CurrentArea.id);
        }

        void PushShader()
        {
            var ug = Ug;
            var eye = Player.EyePosition;
            float dim = 1f - 0.7f * Brightness01;
            Shader.SetGlobalFloat(ModeId, 1f);
            Shader.SetGlobalVector(LampId, new Vector4(eye.x, eye.y + 0.15f, eye.z, ug.lampRange * lampScale));
            var lamp = ug.lampTint != null && ug.lampTint.Length >= 3 ? new Vector3(ug.lampTint[0], ug.lampTint[1], ug.lampTint[2]) : new Vector3(1f, 0.95f, 0.86f);
            Shader.SetGlobalVector(LampColorId, new Vector4(lamp.x * dim, lamp.y * dim, lamp.z * dim, ug.lampDark));
            Shader.SetGlobalVector(CavernId, new Vector4(World.wallBand.yMax * World.cellSize, ug.cavern.light, ug.cavern.haze, ug.cavern.hazeTone));
            var tint = ug.cavern.tint != null && ug.cavern.tint.Length >= 3 ? new Vector4(ug.cavern.tint[0] * 1.2f, ug.cavern.tint[1] * 1.2f, ug.cavern.tint[2] * 1.2f, 1f) : new Vector4(0.95f, 0.98f, 1.05f, 1f);
            Shader.SetGlobalVector(CavernColorId, tint);
            Shader.SetGlobalVector(SpillId, new Vector4(spillPosition.x, spillPosition.y, spillPosition.z, 11f));
            Shader.SetGlobalVector(SpillColorId, new Vector4(spillPower, spillPower, spillPower * 1.05f, 1f));
            Shader.SetGlobalVector(LeakId, new Vector4(World.wallBand.yMin * World.cellSize, ug.wall.leakRange, ug.wall.leakLight, ug.wall.thickness * World.cellSize));
            Shader.SetGlobalVector(LeakSpanId, new Vector4(World.wallBand.xMin * World.cellSize, World.wallBand.xMax * World.cellSize, ug.wall.leakCurve, 0f));
            if (look == null) look = new ZoneLook();
            look.Tick(CurrentArea.id, Time.deltaTime, dim);
            PushGlows();
            Warm();
            if (heartEndIn > 0f)
            {
                heartEndIn -= Time.deltaTime;
                if (heartEndIn <= 0f) HeartstoneMined?.Invoke();
            }
            TickDiscoveries(Time.deltaTime);
            Shader.SetGlobalVectorArray(ShaftsId, shaftBuffer);
            Shader.SetGlobalFloat(ShaftCountId, Mathf.Min(shaftBuffer.Length, World.shafts.Count));
        }

        void Update()
        {
            float dt = Time.deltaTime;
            PlayTime += dt;
            Player.Tick(dt);
            Mining.Tick(dt);
            Field.Tick(dt);
            if (Pieces.Tick(dt, Player.ChestPosition, Bag))
            {
                if (rejectCooldown <= 0f)
                {
                    rejectCooldown = 0.5f;
                    PickupRejected?.Invoke();
                }
            }
            rejectCooldown -= dt;
            TickBases();
            UpdateArea(true);
            UpdateDepth();
            Brightness01 = Mathf.MoveTowards(Brightness01, TargetBrightness(), dt * 2.5f);
            if (S.wallOpenedAt >= 0f) spillPower = Mathf.MoveTowards(spillPower, 0.7f, dt * 1.2f);
            if (Player.Position.y < -1.5f * World.cellSize)
            {
                if (sectorIndex + 1 < sectors.Length) Descend();
                else if (Player.Position.y < -20f) ReturnToNearestBase();
            }
            PushShader();
            feel.Tick(Time.unscaledDeltaTime);
        }

        void TickBases()
        {
            var ug = Ug;
            Interactable focus = null;
            float best = float.MaxValue;
            foreach (var info in bases)
            {
                if (!info.active) continue;
                bool inside = InRange(info, ug.baseArriveRadius);
                if (inside && !info.inside) BaseEntered?.Invoke(info);
                info.inside = inside;
                if (!InRange(info, ug.baseRadius)) continue;
                float dist = (info.position - Player.Position).sqrMagnitude;
                if (dist >= best) continue;
                best = dist;
                shopPoint.id = info.id;
                shopPoint.position = info.position;
                focus = shopPoint;
            }
            Focus = focus;
            bool atShop = AtShop;
            if (wasAtShop && !atShop) ShopExited?.Invoke();
            wasAtShop = atShop;
            if (focus != null && GameInput.WasPressed(GameInput.Interact)) InteractRequested?.Invoke(focus);
        }

        public int SellAll()
        {
            return Progress.Sell(Bag);
        }

        public IReadOnlyList<UpgradeOffer> GetOffers()
        {
            return Progress.GetOffers();
        }

        public List<UpgradeOffer> OffersAt(string baseId)
        {
            var keep = Progress.AreaLock;
            Progress.AreaLock = area => area == baseId ? null : AreaLockName(area);
            var offers = Progress.GetOffers();
            Progress.AreaLock = keep;
            return offers;
        }

        string AreaLockName(string area)
        {
            foreach (var s in sectors)
            {
                if (s.def.startBaseId == area) return s.def.startBaseName + "에서 판매";
                if (s.def.cavern.id == area) return s.def.cavernBaseName + "에서 판매";
            }
            return "다른 구역의 거점에서 판매";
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

        public UgSave ExportState()
        {
            var save = new UgSave
            {
                dataVersion = DataVersion,
                seed = baseSeed,
                money = Progress.Money,
                change = Progress.Change,
                bagTier = Progress.BagTier,
                playerPosition = Player.Position,
                yaw = Player.Yaw,
                pitch = Player.Pitch,
                playTime = PlayTime,
                wallFoundAt = StrongWallFoundAt,
                wallOpenedAt = StrongWallOpenedAt,
                areaEnteredAt = AreaEnteredAt,
                hasCavernBase = sectors[0].cavernBase != null,
                cavernBase = sectors[0].cavernBase != null ? sectors[0].cavernBase.position : Vector3.zero,
                sector = sectorIndex,
                floorOpenedAt = sectors[0].floorOpenedAt,
                purchases = purchases.ToArray(),
                maxDepth = MaxDepth,
                chunksBroken = ChunksBroken,
                moneyEarned = Progress.Earned,
                heartstoneAt = HeartstoneAt
            };
            if (sectors.Length > 1)
            {
                var deep = sectors[1];
                save.reachedDeeper = deep.reached;
                save.deeperWallFoundAt = deep.wallFoundAt;
                save.deeperWallOpenedAt = deep.wallOpenedAt;
                save.deeperAreaEnteredAt = deep.cavernEnteredAt;
                save.hasDeeperBase = deep.cavernBase != null;
                save.deeperBase = deep.cavernBase != null ? deep.cavernBase.position : Vector3.zero;
            }
            var gears = Progress.GearIds;
            save.gearIds = new string[gears.Count];
            save.gearTiers = new int[gears.Count];
            for (int i = 0; i < gears.Count; i++)
            {
                save.gearIds[i] = gears[i];
                save.gearTiers[i] = Progress.GearTier(gears[i]);
            }
            save.seenOres = new string[seenOres.Count];
            seenOres.CopyTo(save.seenOres);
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
            return save;
        }

        public byte[] ExportDug()
        {
            var bytes = new List<byte>(4096);
            AddInt(bytes, DugFormat);
            AddInt(bytes, DataVersion);
            AddInt(bytes, sectors.Length);
            var block = new List<byte>(4096);
            for (int i = 0; i < sectors.Length; i++)
            {
                block.Clear();
                if (i == sectorIndex) Field.ExportBroken(block);
                else if (sectors[i].dug != null) block.AddRange(sectors[i].dug);
                AddInt(bytes, block.Count > 0 ? sectors[i].solid : 0);
                AddInt(bytes, block.Count);
                bytes.AddRange(block);
            }
            return bytes.ToArray();
        }

        static void AddInt(List<byte> bytes, int value)
        {
            bytes.Add((byte)value);
            bytes.Add((byte)(value >> 8));
            bytes.Add((byte)(value >> 16));
            bytes.Add((byte)(value >> 24));
        }

        static void WriteInt(byte[] bytes, int at, int value)
        {
            bytes[at] = (byte)value;
            bytes[at + 1] = (byte)(value >> 8);
            bytes[at + 2] = (byte)(value >> 16);
            bytes[at + 3] = (byte)(value >> 24);
        }

        static int ReadInt(byte[] bytes, int at)
        {
            return bytes[at] | (bytes[at + 1] << 8) | (bytes[at + 2] << 16) | (bytes[at + 3] << 24);
        }

        int RestoreState(UgSave save, byte[] dug)
        {
            Progress.SetMoney(save.money);
            Progress.SetEarned(save.moneyEarned);
            if (save.toolFamilies != null && save.toolTiers != null)
            {
                for (int i = 0; i < save.toolFamilies.Length && i < save.toolTiers.Length; i++)
                {
                    Progress.SetToolTier(save.toolFamilies[i], save.toolTiers[i]);
                }
            }
            Progress.SetBagTier(save.bagTier);
            if (save.gearIds != null && save.gearTiers != null)
            {
                for (int i = 0; i < save.gearIds.Length && i < save.gearTiers.Length; i++) Progress.SetGearTier(save.gearIds[i], save.gearTiers[i]);
            }
            if (save.bagIds != null && save.bagCounts != null)
            {
                for (int i = 0; i < save.bagIds.Length && i < save.bagCounts.Length; i++)
                {
                    Bag.Restore(Balance.FindMineral(save.bagIds[i]), save.bagCounts[i]);
                }
            }
            PlayTime = Mathf.Max(0f, save.playTime);
            purchases.Clear();
            if (save.purchases != null) purchases.AddRange(save.purchases);
            if (save.seenOres != null)
            {
                foreach (var id in save.seenOres) seenOres.Add(id);
            }
            brokenBefore = Mathf.Max(0, save.chunksBroken);
            HeartstoneAt = save.heartstoneAt;

            bool dugOk = false;
            if (dug == null || dug.Length == 0)
            {
                dugOk = save.wallFoundAt < 0f && save.wallOpenedAt < 0f && save.sector == 0 && !save.reachedDeeper && save.dataVersion == DataVersion;
            }
            else if (dug.Length >= DugHeader && ReadInt(dug, 0) == DugFormat && ReadInt(dug, 4) == DataVersion && save.dataVersion == DataVersion && ReadInt(dug, 8) == sectors.Length)
            {
                int at = DugHeader;
                dugOk = true;
                for (int i = 0; i < sectors.Length && dugOk; i++)
                {
                    if (at + 8 > dug.Length)
                    {
                        dugOk = false;
                        break;
                    }
                    int solid = ReadInt(dug, at);
                    int length = ReadInt(dug, at + 4);
                    at += 8;
                    if (length < 0 || at + length > dug.Length)
                    {
                        dugOk = false;
                        break;
                    }
                    sectors[i].solid = solid;
                    sectors[i].dug = new byte[length];
                    Array.Copy(dug, at, sectors[i].dug, 0, length);
                    at += length;
                }
            }
            DugRestored = dugOk;
            if (!dugOk)
            {
                foreach (var s in sectors) s.dug = null;
                return 0;
            }

            var a = sectors[0];
            a.wallFoundAt = save.wallFoundAt;
            a.wallOpenedAt = save.wallOpenedAt;
            a.cavernEnteredAt = save.areaEnteredAt;
            a.floorOpenedAt = save.floorOpenedAt;
            if (a.cavernEnteredAt >= 0f) zones[1].entered = true;
            if (a.wallOpenedAt >= 0f && save.hasCavernBase) AddCavernBase(a, 0, save.cavernBase);
            if (sectors.Length > 1 && save.reachedDeeper)
            {
                var b = sectors[1];
                b.reached = true;
                zones[2].entered = true;
                b.wallFoundAt = save.deeperWallFoundAt;
                b.wallOpenedAt = save.deeperWallOpenedAt;
                b.cavernEnteredAt = save.deeperAreaEnteredAt;
                if (b.cavernEnteredAt >= 0f) zones[3].entered = true;
                b.startBase = new BaseInfo { id = b.def.startBaseId, name = b.def.startBaseName, sector = 1 };
                bases.Add(b.startBase);
                if (b.wallOpenedAt >= 0f && save.hasDeeperBase) AddCavernBase(b, 1, save.deeperBase);
            }
            int sector = Mathf.Clamp(save.sector, 0, sectors.Length - 1);
            return sectors[sector].reached ? sector : 0;
        }

        void NoteRemoved()
        {
            Array.Clear(dugCount, 0, dugCount.Length);
            var layout = World.layout;
            for (int x = 0; x < World.width; x++)
            {
                for (int z = 0; z < World.depth; z++)
                {
                    if (!World.open[x, z]) continue;
                    int top = Mathf.Min(World.height, World.ceil[x, z]);
                    for (int y = World.ground[x, z]; y < top; y++)
                    {
                        if (layout[x, y, z] < 0 || Field.IsSolid(new Vector3Int(x, y, z))) continue;
                        int index = z * World.width + x;
                        if (dugCount[index] == 0) dugLow[index] = y;
                        dugCount[index]++;
                    }
                }
            }
        }

        public bool ValidStand(Vector3 p)
        {
            if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z)) return false;
            if (!MapCellOf(p, out int x, out int z) || !World.open[x, z]) return false;
            int y0 = Mathf.FloorToInt((p.y + 0.3f) / World.cellSize);
            int y1 = Mathf.FloorToInt((p.y + Balance.player.height - 0.1f) / World.cellSize);
            for (int y = y0; y <= y1; y++)
            {
                if (!Free(x, y, z)) return false;
            }
            return true;
        }

        public void ForceEnding()
        {
            if (HeartstoneAt >= 0f) return;
            HeartstoneAt = PlayTime;
            HeartstoneMined?.Invoke();
        }

        public void Shutdown()
        {
            ChunkLook.Enabled = false;
            if (feel != null) feel.Cancel();
            if (Mining != null) Mining.Dispose();
            if (Player != null) Player.Dispose();
            if (root != null) Destroy(root.gameObject);
            Shader.SetGlobalFloat(ModeId, 0f);
            ZoneLook.Reset();
            Shader.SetGlobalFloat(GlowCountId, 0f);
            if (Instance == this) Instance = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                Shader.SetGlobalFloat(ModeId, 0f);
            }
        }
    }
}
