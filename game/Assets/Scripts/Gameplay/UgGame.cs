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
            if (areaId == game.Balance.underground.cavern.id)
            {
                OpenStrongWall();
                z = world.wallBand.yMax + 12;
            }
            else if (areaId != game.Balance.underground.firstAreaId) return false;
            if (z < 0 || z >= world.depth || !world.open[x, z]) return false;
            int y = Mathf.Clamp(Mathf.RoundToInt(world.HeightOfDepth(depthMeters) / world.cellSize), world.ground[x, z], world.ceil[x, z] - 2);
            int top = Mathf.Min(world.ceil[x, z] - 1, Mathf.Max(y + 1, world.surface[x, z]));
            Dig(new Vector3Int(x, y, z), new Vector3Int(x, y, z));
            game.Player.Teleport(Stand(x, y, z), 0f, 0f);
            return top >= y;
        }

        public List<UpgradeOffer> ShopEntries(string baseId)
        {
            return game.OffersAt(baseId);
        }
    }

    public sealed class UgGame : MonoBehaviour
    {
        public const int DugFormat = 2;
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
        BaseInfo cavernBase;
        AreaInfo firstArea;
        AreaInfo cavernArea;
        Vector3 spillPosition;
        float spillPower;
        float rejectCooldown;
        bool wasAtShop;
        int initialSolid;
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
        public float StrongWallFoundAt { get; private set; } = -1f;
        public float StrongWallOpenedAt { get; private set; } = -1f;
        public float AreaEnteredAt { get; private set; } = -1f;
        public float HeartstoneAt { get; private set; } = -1f;
        public bool CavernEntered => AreaEnteredAt >= 0f;
        public bool DugRestored { get; private set; } = true;
        public AreaInfo CurrentArea { get; private set; }
        public float Brightness01 { get; private set; }
        public int DataVersion { get; private set; }
        public float BuildMs { get; private set; }
        public int ShellQuads { get; private set; }
        public float MaxDepth { get; private set; }
        public int GoalDepth => Balance.underground.goalDepth;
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
            int seed = options.seed != 0 ? options.seed : options.save != null && options.save.seed != 0 ? options.save.seed : Balance.underground.seed;
            World = UgLayout.Generate(Balance, seed);
            var ug = Balance.underground;
            root = new GameObject("UgWorld").transform;
            feel = new Feel(Balance.feel);
            effects = new Effects(root, Balance.feel);
            Bag = new Bag();
            Progress = new Progression(Balance, Bag);
            Progress.AreaLock = AreaLock;
            Pieces = new OrePieces(Balance.pickup, root);
            Pieces.Picked += OnPicked;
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
            Field = new CaveRoom("underground", Balance, _ => World.layout, seed, Vector3.zero, World.cellSize, ug.overhangLimit, false, root, effects, Pieces, feel, shape);
            rooms.Add(Field);
            initialSolid = Field.SolidCount;
            ShellQuads = UgShell.Build(root, World);
            UgShell.Shafts(root, World);
            for (int i = 0; i < shaftBuffer.Length; i++)
            {
                if (i >= World.shafts.Count) break;
                var shaft = World.shafts[i];
                shaftBuffer[i] = new Vector4(shaft.x * World.cellSize, shaft.y * World.cellSize, shaft.z * World.cellSize, shaft.w);
            }
            DataVersion = ComputeDataVersion();

            firstArea = new AreaInfo { id = ug.firstAreaId, name = ug.firstAreaName, subtitle = ug.firstAreaSubtitle ?? "", depth = ug.firstAreaDepth };
            cavernArea = new AreaInfo { id = ug.cavern.id, name = ug.cavern.name, subtitle = ug.cavern.subtitle ?? "", depth = ug.firstAreaDepth };
            CurrentArea = firstArea;
            zones.Add(new ZoneInfo { id = firstArea.id, name = firstArea.name, top = ug.firstAreaDepth, limit = Mathf.RoundToInt(World.DepthOf(World.zoneLimit * World.cellSize)), entered = true });
            zones.Add(new ZoneInfo { id = cavernArea.id, name = cavernArea.name, top = ug.firstAreaDepth, limit = Mathf.RoundToInt(World.DepthOf(World.cavernLimit * World.cellSize)) });
            if (ug.zonesAhead != null)
            {
                foreach (var z in ug.zonesAhead) zones.Add(new ZoneInfo { id = z.id, name = z.name, top = z.top, limit = z.limit });
            }
            bases.Add(new BaseInfo { id = "start", name = ug.startBaseName, position = World.counterPosition, active = true });
            UgShell.Counter(root, World.counterPosition);

            Player = new PlayerController(Balance.player, root, World.startSpawn, World.startYaw);
            Player.Camera.backgroundColor = Color.black;
            Player.Camera.farClipPlane = 300f;
            Player.Landed += OnLanded;
            Pieces.BindPlayer(Player.Collider);
            feel.Bind(Player.ShakePivot);
            Mining = new MiningTool(Balance, Progress, Player, () => rooms, effects, feel);
            Hooks = new UgHooks(this);
            MaxDepth = PlayerDepth;
            depthMark = Mathf.FloorToInt(MaxDepth / 10f) * 10;

            map = new byte[World.width * World.depth];
            dugLow = new int[World.width * World.depth];
            dugCount = new int[World.width * World.depth];
            Progress.OffersChanged += () => OffersChanged?.Invoke();
            Progress.ToolChanged += () => Field.SolveCollapse(Progress.CurrentTool.grade, true);
            Field.Hit += OnHit;
            Field.Collapsed += count => Collapsed?.Invoke(count);
            Field.FallerCheck = FallerHitsPlayer;

            if (options.save != null) Restore(options.save, options.dug);
            RebuildMap();
            Field.CellOpened += OnCellOpened;
            foreach (var info in bases) info.inside = InRange(info, ug.baseArriveRadius);
            UpdateArea(false);
            Brightness01 = TargetBrightness();
            PushShader();
            Physics.SyncTransforms();
            BuildMs = (Time.realtimeSinceStartup - t0) * 1000f;
        }

        int ComputeDataVersion()
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (int value in World.layout)
                {
                    hash = (hash ^ (uint)(value + 2)) * 16777619;
                }
                hash = (hash ^ (uint)initialSolid) * 16777619;
                return (int)hash;
            }
        }

        string AreaLock(string area)
        {
            string here = Focus != null ? Focus.id : NearestBase != null ? NearestBase.id : "";
            if (here == area) return null;
            foreach (var info in bases)
            {
                if (info.id == area) return info.name + "에서 판매";
            }
            if (area == Balance.underground.cavern.id) return Balance.underground.cavernBaseName + "에서 판매";
            return "다른 구역의 거점에서 판매";
        }

        void OnPicked(MineralDef mineral)
        {
            if (mineral.IsOre && seenOres.Add(mineral.id)) NewOreFound?.Invoke(mineral);
            PiecePicked?.Invoke(mineral);
        }

        void OnHit(HitReport report)
        {
            if (report.result == HitResult.Break && report.chunk.mineral.goal && HeartstoneAt < 0f)
            {
                HeartstoneAt = PlayTime;
                HeartstoneMined?.Invoke();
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
            bool wall = RefreshCell(cell.x, cell.z);
            wall |= RefreshCell(cell.x - 1, cell.z);
            wall |= RefreshCell(cell.x + 1, cell.z);
            wall |= RefreshCell(cell.x, cell.z - 1);
            wall |= RefreshCell(cell.x, cell.z + 1);
            if (wall && StrongWallFoundAt < 0f)
            {
                StrongWallFoundAt = PlayTime;
                StrongWallFound?.Invoke();
            }
            if (StrongWallOpenedAt < 0f && World.kind[cell.x, cell.z] == UgColumn.Wall && cell.z == World.wallBand.yMax - 1) OpenWall(cell);
        }

        void OpenWall(Vector3Int cell)
        {
            StrongWallOpenedAt = PlayTime;
            if (StrongWallFoundAt < 0f) StrongWallFoundAt = PlayTime;
            var breach = Field.CellCenter(cell);
            PlaceCavernBase(FindBaseSpot(cell.x));
            spillPosition = breach;
            spillPower = 2.2f;
            effects.Dust(breach + Vector3.forward * 0.8f, Color.white, 70, 1.3f);
            effects.Sparks(breach, Vector3.back, 30);
            feel.AddTrauma(0.45f);
            StrongWallOpened?.Invoke();
        }

        Vector3 FindBaseSpot(int breachX)
        {
            int z = World.wallBand.yMax + 2;
            int offset = Mathf.Max(1, Mathf.RoundToInt(Balance.underground.cavern.baseOffset));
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

        void PlaceCavernBase(Vector3 position)
        {
            if (cavernBase != null) return;
            cavernBase = new BaseInfo { id = Balance.underground.cavern.id, name = Balance.underground.cavernBaseName, position = position, active = true };
            bases.Add(cavernBase);
            UgShell.Counter(root, position);
            BasesChanged?.Invoke();
            OffersChanged?.Invoke();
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
                return info != null && !InRange(info, Balance.underground.baseArriveRadius);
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
            bool inCavern = Player.Position.z > World.wallBand.yMax * World.cellSize + 0.5f;
            CurrentArea = inCavern ? cavernArea : firstArea;
            if (!inCavern || AreaEnteredAt >= 0f) return;
            AreaEnteredAt = PlayTime;
            zones[1].entered = true;
            if (notify) AreaEntered?.Invoke(cavernArea);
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
            var ug = Balance.underground;
            var eye = Player.EyePosition;
            float dim = 1f - 0.7f * Brightness01;
            Shader.SetGlobalFloat(ModeId, 1f);
            Shader.SetGlobalVector(LampId, new Vector4(eye.x, eye.y + 0.15f, eye.z, ug.lampRange));
            Shader.SetGlobalVector(LampColorId, new Vector4(1f * dim, 0.95f * dim, 0.86f * dim, ug.lampDark));
            Shader.SetGlobalVector(CavernId, new Vector4(World.wallBand.yMax * World.cellSize, ug.cavern.light, ug.cavern.haze, ug.cavern.hazeTone));
            Shader.SetGlobalVector(CavernColorId, new Vector4(0.95f, 0.98f, 1.05f, 1f));
            Shader.SetGlobalVector(SpillId, new Vector4(spillPosition.x, spillPosition.y, spillPosition.z, 11f));
            Shader.SetGlobalVector(SpillColorId, new Vector4(spillPower, spillPower, spillPower * 1.05f, 1f));
            Shader.SetGlobalVector(LeakId, new Vector4(World.wallBand.yMin * World.cellSize, ug.wall.leakRange, ug.wall.leakLight, ug.wall.thickness * World.cellSize));
            Shader.SetGlobalVector(LeakSpanId, new Vector4(World.wallBand.xMin * World.cellSize, World.wallBand.xMax * World.cellSize, ug.wall.leakCurve, 0f));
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
            if (StrongWallOpenedAt >= 0f) spillPower = Mathf.MoveTowards(spillPower, 0.7f, dt * 1.2f);
            PushShader();
            feel.Tick(Time.unscaledDeltaTime);
        }

        void TickBases()
        {
            var ug = Balance.underground;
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
            foreach (var info in bases)
            {
                if (info.id == area) return info.name + "에서 판매";
            }
            return area == Balance.underground.cavern.id ? Balance.underground.cavernBaseName + "에서 판매" : "다른 구역의 거점에서 판매";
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
                seed = World.seed,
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
                hasCavernBase = cavernBase != null,
                cavernBase = cavernBase != null ? cavernBase.position : Vector3.zero,
                purchases = purchases.ToArray(),
                maxDepth = MaxDepth,
                chunksBroken = ChunksBroken,
                moneyEarned = Progress.Earned,
                heartstoneAt = HeartstoneAt
            };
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
            for (int i = 0; i < DugHeader; i++) bytes.Add(0);
            Field.ExportBroken(bytes);
            var result = bytes.ToArray();
            WriteInt(result, 0, DugFormat);
            WriteInt(result, 4, DataVersion);
            WriteInt(result, 8, initialSolid);
            return result;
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

        void Restore(UgSave save, byte[] dug)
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
                dugOk = save.wallFoundAt < 0f && save.wallOpenedAt < 0f && save.dataVersion == DataVersion;
            }
            else if (save.version == 2 && dug.Length > DugHeader && ReadInt(dug, 0) == DugFormat && ReadInt(dug, 4) == DataVersion && ReadInt(dug, 8) == initialSolid && save.dataVersion == DataVersion)
            {
                Field.CellOpened += NoteDug;
                int at = DugHeader;
                dugOk = Field.ImportBroken(dug, ref at, Progress.CurrentTool.grade);
                Field.CellOpened -= NoteDug;
                NoteRemoved();
            }
            DugRestored = dugOk;
            if (!dugOk)
            {
                Player.Teleport(World.startSpawn, World.startYaw, 0f);
                return;
            }

            MaxDepth = Mathf.Max(MaxDepth, save.maxDepth);
            depthMark = Mathf.FloorToInt(MaxDepth / 10f) * 10;
            StrongWallFoundAt = save.wallFoundAt;
            StrongWallOpenedAt = save.wallOpenedAt;
            AreaEnteredAt = save.areaEnteredAt;
            if (AreaEnteredAt >= 0f) zones[1].entered = true;
            if (StrongWallOpenedAt >= 0f)
            {
                var spot = save.hasCavernBase ? save.cavernBase : FindBaseSpot(World.wallBand.xMin + World.wallBand.width / 2);
                PlaceCavernBase(spot);
                spillPosition = new Vector3(spot.x, spot.y + 1f, (World.wallBand.yMax - 0.5f) * World.cellSize);
                spillPower = 0.7f;
            }
            if (ValidStand(save.playerPosition)) Player.Teleport(save.playerPosition, save.yaw, save.pitch);
            else Player.Teleport(World.startSpawn, World.startYaw, 0f);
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
