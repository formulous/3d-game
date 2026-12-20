using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class Chunk
    {
        public Vector3Int cell;
        public MineralDef mineral;
        public float durability;

        public bool IsBroken { get; internal set; }
        public bool IsFalling { get; internal set; }
        public Vector3 Position { get; internal set; }
        public CaveRoom Room { get; internal set; }
        public bool HasView => view != null;
        public MineralDef Trace => trace;

        internal Transform view;
        internal MeshRenderer renderer;
        internal Collider collider;
        internal Color color;
        internal MineralDef trace;
        internal float traceAmount;
        internal int index;
        internal int squashAxis;
        internal float squashT;
        internal float shiverT;
        internal bool animating;
        internal float fallDelay;
        internal float fallSpeed;
        internal bool struck;
        internal bool art;
        internal bool aimed;
        internal float baseScale;
        internal Vector3 tumble;
    }

    public struct HitReport
    {
        public Chunk chunk;
        public HitResult result;
    }

    public sealed class FieldShape
    {
        public int[,] ground;
        public int[,] ceil;
        public bool[,] hole;
        public sbyte[,,] traceMineral;
        public byte[,,] traceLevel;
        public float traceStrong = 0.1f;
        public float traceWeak = 0.04f;
    }

    public sealed class CaveRoom
    {
        const int WindowThreshold = 60000;

        readonly BalanceData data;
        readonly Func<int, int[,,]> source;
        readonly Effects fx;
        readonly OrePieces pieces;
        readonly Feel feel;
        readonly Transform chunkRoot;
        readonly List<Chunk> chunks = new List<Chunk>();
        readonly List<Chunk> animating = new List<Chunk>();
        readonly List<Chunk> fallers = new List<Chunk>();
        readonly HashSet<string> seen = new HashSet<string>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly float size;
        readonly Vector3 origin;
        readonly int overhangLimit;
        readonly bool openBoundary;
        readonly FieldShape shape;
        bool dirty;
        bool anyDug;
        Vector3Int dugMin;
        Vector3Int dugMax;
        Vector3Int dirtyMin;
        Vector3Int dirtyMax;
        int[,,] layout;
        bool[,,] removed;
        readonly Dictionary<int, Chunk> live = new Dictionary<int, Chunk>();
        bool[,,] present;
        bool[,,] anchor;
        int generation;
        int width;
        int height;
        int depth;
        bool silent;

        public event Action Changed;
        public event Action<HitReport> Hit;
        public event Action<int> Collapsed;
        public event Action<Vector3, float, int> HeavyLanded;
        public event Action<MineralDef> MineralSeen;
        public event Action<Chunk> Revealed;
        public event Action<Vector3Int> CellOpened;

        public string Id { get; }
        public IReadOnlyList<Chunk> Chunks => chunks;
        public IReadOnlyCollection<string> SeenMinerals => seen;
        public int Seed { get; }
        public int Width => width;
        public int Height => height;
        public int Depth => depth;
        public int MineralChunksLeft { get; private set; }
        public int MineralChunksTotal { get; private set; }
        public int FallingCount => fallers.Count + waveQueue.Count;
        public int ViewCount { get; private set; }
        public int SolidCount { get; private set; }
        public int BrokenCount { get; private set; }
        public Func<Vector3, float, bool> FallerCheck;
        public float ChunkSize => size;
        public Vector3 Origin => origin;
        internal OrePieces Pieces => pieces;

        internal CaveRoom(string id, BalanceData data, Func<int, int[,,]> source, int seed, Vector3 origin, float chunkSize, int overhangLimit, bool openBoundary, Transform parent, Effects fx, OrePieces pieces, Feel feel, FieldShape shape = null)
        {
            this.shape = shape;
            Id = id;
            this.data = data;
            this.source = source;
            this.fx = fx;
            this.pieces = pieces;
            this.feel = feel;
            this.origin = origin;
            this.overhangLimit = overhangLimit;
            this.openBoundary = openBoundary;
            Seed = seed;
            size = chunkSize;
            chunkRoot = new GameObject("Chunks").transform;
            chunkRoot.SetParent(parent, false);
            Generate();
        }

        void Generate()
        {
            layout = source(generation);
            generation++;
            width = layout.GetLength(0);
            height = layout.GetLength(1);
            depth = layout.GetLength(2);
            removed = new bool[width, height, depth];
            live.Clear();
            bool small = CellCount <= WindowThreshold;
            if (small)
            {
                present = new bool[width, height, depth];
                anchor = new bool[width, height, depth];
            }
            MineralChunksLeft = 0;
            SolidCount = 0;
            BrokenCount = 0;
            anyDug = false;
            dirty = false;
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int z = 0; z < depth; z++)
                    {
                        int index = layout[x, y, z];
                        if (index == RoomLayout.Empty) continue;
                        SolidCount++;
                        if (data.minerals[index].IsOre) MineralChunksLeft++;
                        if (small) Materialize(x, y, z);
                    }
                }
            }
            MineralChunksTotal = MineralChunksLeft;
            RevealExposed();
        }

        int Key(int x, int y, int z)
        {
            return (z * height + y) * width + x;
        }

        bool Solid(int x, int y, int z)
        {
            return layout[x, y, z] != RoomLayout.Empty && !removed[x, y, z];
        }

        public bool IsSolid(Vector3Int c)
        {
            return InBounds(c) && Solid(c.x, c.y, c.z);
        }

        public MineralDef MineralAt(Vector3Int c)
        {
            return IsSolid(c) ? data.minerals[layout[c.x, c.y, c.z]] : null;
        }

        Chunk Materialize(int x, int y, int z)
        {
            int key = Key(x, y, z);
            if (live.TryGetValue(key, out var chunk)) return chunk;
            var cell = new Vector3Int(x, y, z);
            var mineral = data.minerals[layout[x, y, z]];
            chunk = new Chunk
            {
                cell = cell,
                mineral = mineral,
                durability = mineral.durability,
                Position = CellCenter(cell),
                Room = this,
                index = chunks.Count
            };
            live[key] = chunk;
            chunks.Add(chunk);
            return chunk;
        }

        void Forget(Chunk chunk)
        {
            int last = chunks.Count - 1;
            if (chunk.index >= 0 && chunk.index <= last && chunks[chunk.index] == chunk)
            {
                var moved = chunks[last];
                chunks[chunk.index] = moved;
                moved.index = chunk.index;
                chunks.RemoveAt(last);
            }
            chunk.index = -1;
        }

        void Detach(Chunk chunk)
        {
            var c = chunk.cell;
            removed[c.x, c.y, c.z] = true;
            live.Remove(Key(c.x, c.y, c.z));
            SolidCount--;
        }

        void RevealExposed()
        {
            var offsets = SupportSolver.NeighborOffsets;
            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < depth; z++)
                {
                    int y0 = shape == null ? 0 : Mathf.Max(0, shape.ground[x, z]);
                    int y1 = shape == null ? height : Mathf.Min(height, shape.ceil[x, z]);
                    for (int y = y0; y < y1; y++)
                    {
                        if (!Solid(x, y, z)) continue;
                        var cell = new Vector3Int(x, y, z);
                        bool exposed = false;
                        for (int i = 0; i < offsets.Count && !exposed; i++) exposed = IsOpenCell(cell + offsets[i]);
                        if (!exposed && ChunkLook.Enabled)
                        {
                            for (int i = 0; i < EdgeDirs.Length && !exposed; i++) exposed = IsOpenCell(cell + EdgeDirs[i]);
                        }
                        if (!exposed) continue;
                        var chunk = Materialize(x, y, z);
                        if (chunk.view == null) EnsureView(chunk);
                    }
                }
            }
        }

        void EnsureView(Chunk chunk)
        {
            if (chunk.view != null) return;
            var cell = chunk.cell;
            int hash = cell.x * 73856093 ^ cell.y * 19349663 ^ cell.z * 83492791;
            float shade = 0.94f + 0.03f * (Mathf.Abs(hash) % 5);
            var color = chunk.mineral.Color * shade;
            color.a = 1f;
            var look = ChunkLook.For(chunk.mineral);
            GameObject go;
            if (look != null && look.mesh != null && look.material != null)
            {
                go = new GameObject(chunk.mineral.id);
                go.transform.SetParent(chunkRoot, false);
                go.transform.localPosition = chunk.Position;
                go.transform.localScale = Vector3.one * size;
                go.AddComponent<MeshFilter>().sharedMesh = look.mesh;
                chunk.renderer = go.AddComponent<MeshRenderer>();
                chunk.renderer.sharedMaterial = look.material;
                chunk.renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.AddComponent<BoxCollider>().size = Vector3.one;
                chunk.art = true;
                chunk.baseScale = size;
            }
            else
            {
                go = Graybox.Box(chunk.mineral.id, chunkRoot, chunk.Position, Vector3.one * (size * 0.97f), color, true, shape == null);
                chunk.renderer = go.GetComponent<MeshRenderer>();
                chunk.baseScale = size * 0.97f;
                if (chunk.mineral.HasFleck) chunk.renderer.sharedMaterial = Graybox.Get(color, chunk.mineral.FleckColor, chunk.mineral.fleckAmount);
            }
            chunk.view = go.transform;
            if (!chunk.mineral.IsOre && shape != null && shape.traceLevel != null && shape.traceLevel[cell.x, cell.y, cell.z] > 0)
            {
                var trace = data.minerals[shape.traceMineral[cell.x, cell.y, cell.z]];
                float amount = shape.traceLevel[cell.x, cell.y, cell.z] >= 2 ? shape.traceStrong : shape.traceWeak;
                chunk.trace = trace;
                chunk.traceAmount = amount;
                if (!chunk.art) chunk.renderer.sharedMaterial = Graybox.Get(color, trace.Color, amount);
            }
            chunk.collider = go.GetComponent<Collider>();
            chunk.color = color;
            ViewCount++;
            if (chunk.art || chunk.durability < chunk.mineral.durability) ApplyDamageTint(chunk);
            if (seen.Add(chunk.mineral.id)) MineralSeen?.Invoke(chunk.mineral);
            Revealed?.Invoke(chunk);
        }

        void DestroyView(Chunk chunk)
        {
            if (chunk.view == null) return;
            UnityEngine.Object.Destroy(chunk.view.gameObject);
            chunk.view = null;
            chunk.renderer = null;
            chunk.collider = null;
            ViewCount--;
        }

        void RevealAround(Vector3Int cell)
        {
            var offsets = SupportSolver.NeighborOffsets;
            for (int i = 0; i < offsets.Count; i++)
            {
                var chunk = ChunkAt(cell + offsets[i]);
                if (chunk == null) continue;
                if (chunk.view == null) EnsureView(chunk);
                else if (chunk.art && !chunk.IsBroken) ApplyDamageTint(chunk);
            }
            if (!ChunkLook.Enabled) return;
            for (int i = 0; i < EdgeDirs.Length; i++)
            {
                var chunk = ChunkAt(cell + EdgeDirs[i]);
                if (chunk != null && chunk.view == null) EnsureView(chunk);
            }
        }

        static readonly Vector3Int[] EdgeDirs =
        {
            new Vector3Int(1, 1, 0), new Vector3Int(1, -1, 0), new Vector3Int(-1, 1, 0), new Vector3Int(-1, -1, 0),
            new Vector3Int(1, 0, 1), new Vector3Int(1, 0, -1), new Vector3Int(-1, 0, 1), new Vector3Int(-1, 0, -1),
            new Vector3Int(0, 1, 1), new Vector3Int(0, 1, -1), new Vector3Int(0, -1, 1), new Vector3Int(0, -1, -1)
        };

        static readonly Vector3Int[] OpenDirs = { new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };
        static readonly int OpenId = Shader.PropertyToID("_Open");

        int OpenMask(Chunk chunk)
        {
            if (chunk.IsFalling) return 63;
            int mask = 0;
            for (int i = 0; i < 6; i++)
            {
                if (IsOpenCell(chunk.cell + OpenDirs[i])) mask |= 1 << i;
            }
            return mask;
        }

        public Vector3 CellCenter(Vector3Int cell)
        {
            return origin + new Vector3(cell.x + 0.5f, cell.y + 0.5f, cell.z + 0.5f) * size;
        }

        public bool InBounds(Vector3Int c)
        {
            return c.x >= 0 && c.y >= 0 && c.z >= 0 && c.x < width && c.y < height && c.z < depth;
        }

        public Vector3Int CellAt(Vector3 point)
        {
            var local = (point - origin) / size;
            return new Vector3Int(Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.y), Mathf.FloorToInt(local.z));
        }

        public Chunk ChunkAt(Vector3Int cell)
        {
            return IsSolid(cell) ? Materialize(cell.x, cell.y, cell.z) : null;
        }

        public Chunk ChunkAtPoint(Vector3 point)
        {
            return ChunkAt(CellAt(point));
        }

        public bool IsOpenCell(Vector3Int cell)
        {
            if (InBounds(cell))
            {
                if (Solid(cell.x, cell.y, cell.z)) return false;
                return shape == null || (cell.y >= shape.ground[cell.x, cell.z] && cell.y < shape.ceil[cell.x, cell.z]);
            }
            if (shape != null && shape.hole != null && cell.y < 0 && cell.x >= 0 && cell.z >= 0 && cell.x < width && cell.z < depth) return shape.hole[cell.x, cell.z];
            return openBoundary && cell.y >= 0;
        }

        public bool IsExposed(Chunk chunk)
        {
            var offsets = SupportSolver.NeighborOffsets;
            for (int i = 0; i < offsets.Count; i++)
            {
                if (IsOpenCell(chunk.cell + offsets[i])) return true;
            }
            return false;
        }

        public void ChunksNear(Vector3 point, float radius, int max, Chunk first, List<Chunk> result)
        {
            result.Clear();
            if (first != null) result.Add(first);
            if (max <= 1 || radius <= 0f) return;
            var min = CellAt(point - Vector3.one * radius);
            var maxCell = CellAt(point + Vector3.one * radius);
            float r2 = radius * radius;
            int start = first != null ? 1 : 0;
            for (int x = min.x; x <= maxCell.x; x++)
            {
                for (int y = min.y; y <= maxCell.y; y++)
                {
                    for (int z = min.z; z <= maxCell.z; z++)
                    {
                        var chunk = ChunkAt(new Vector3Int(x, y, z));
                        if (chunk == null || chunk == first) continue;
                        float dist = (chunk.Position - point).sqrMagnitude;
                        if (dist > r2) continue;
                        int at = result.Count;
                        while (at > start && (result[at - 1].Position - point).sqrMagnitude > dist) at--;
                        result.Insert(at, chunk);
                    }
                }
            }
            if (result.Count > max) result.RemoveRange(max, result.Count - max);
        }

        internal HitResult Strike(Chunk chunk, ToolDef tool, Vector3 point, Vector3 normal)
        {
            float power = tool.power;
            if (chunk.mineral.goal && data.feel.heartStages > 1) power = Mathf.Min(power, chunk.mineral.durability / data.feel.heartStages * 1.001f);
            var result = MiningRules.Resolve(tool.grade, chunk.mineral.hardness, power, ref chunk.durability);
            var f = data.feel;
            EnsureView(chunk);
            switch (result)
            {
                case HitResult.Bounce:
                    fx.Sparks(point, normal, f.sparksBounce);
                    chunk.shiverT = 1f;
                    Animate(chunk);
                    break;
                case HitResult.Damage:
                    fx.Chips(point, normal, chunk.color, f.chipsHit);
                    chunk.squashAxis = DominantAxis(normal);
                    chunk.squashT = 1f;
                    Animate(chunk);
                    ApplyDamageTint(chunk);
                    break;
                case HitResult.Break:
                    fx.Chips(point, normal, chunk.color, f.chipsBreak);
                    Shatter(chunk, chunk.Position, normal);
                    break;
            }
            Hit?.Invoke(new HitReport { chunk = chunk, result = result });
            if (result == HitResult.Break) Changed?.Invoke();
            return result;
        }

        void ApplyDamageTint(Chunk chunk)
        {
            if (chunk.renderer == null) return;
            float damage = 1f - chunk.durability / Mathf.Max(0.0001f, chunk.mineral.durability);
            if (chunk.art)
            {
                block.Clear();
                bool any = true;
                block.SetFloat(OpenId, OpenMask(chunk));
                if (chunk.trace != null)
                {
                    var c = chunk.trace.Color;
                    block.SetColor(Graybox.SpeckColorId, new Color(c.r, c.g, c.b, chunk.traceAmount * 3.3f));
                    any = true;
                }
                if (damage > 0.001f)
                {
                    block.SetFloat(ChunkLook.DamageId, Mathf.Clamp01(0.2f + damage * 0.8f));
                    any = true;
                }
                if (chunk.aimed)
                {
                    block.SetFloat(ChunkLook.AimId, 1f);
                    any = true;
                }
                if (chunk.IsFalling)
                {
                    block.SetVector(ChunkLook.AnchorId, new Vector4(chunk.Position.x, chunk.Position.y, chunk.Position.z, 1f));
                    any = true;
                }
                chunk.renderer.SetPropertyBlock(any ? block : null);
                return;
            }
            var tint = chunk.color * (1f - data.feel.damageDarken * damage);
            if (chunk.aimed) tint *= 1.25f;
            tint.a = 1f;
            block.Clear();
            block.SetColor(Graybox.BaseColorId, tint);
            chunk.renderer.SetPropertyBlock(block);
        }

        internal void SetAim(Chunk chunk, bool aimed)
        {
            if (chunk == null || chunk.aimed == aimed) return;
            chunk.aimed = aimed;
            if (chunk.view != null && !chunk.IsBroken) ApplyDamageTint(chunk);
        }

        internal bool Burst(Vector3Int cell, Vector3 outward)
        {
            var chunk = ChunkAt(cell);
            if (chunk == null || chunk.IsBroken) return false;
            Shatter(chunk, chunk.Position, outward);
            return true;
        }

        void Shatter(Chunk chunk, Vector3 position, Vector3 outward)
        {
            bool wasInGrid = !chunk.IsFalling;
            if (wasInGrid)
            {
                Detach(chunk);
                MarkDirty(chunk.cell);
            }
            Forget(chunk);
            BrokenCount++;
            chunk.IsBroken = true;
            chunk.IsFalling = false;
            if (chunk.mineral.IsOre) MineralChunksLeft--;
            fx.Dust(position, chunk.color, data.feel.dustBreak, size * 0.35f);
            float burst = data.pickup.burstSpeed;
            for (int i = 0; i < chunk.mineral.pieces; i++)
            {
                var offset = UnityEngine.Random.insideUnitSphere * (size * 0.28f);
                var velocity = (outward * 0.9f + UnityEngine.Random.insideUnitSphere + Vector3.up * 0.6f) * burst;
                pieces.Spawn(chunk.mineral.Drop, position + offset, velocity);
            }
            DestroyView(chunk);
            if (wasInGrid)
            {
                RevealAround(chunk.cell);
                CellOpened?.Invoke(chunk.cell);
            }
        }

        void ExtendDug(Vector3Int cell)
        {
            if (!anyDug)
            {
                anyDug = true;
                dugMin = cell;
                dugMax = cell;
                return;
            }
            dugMin = Vector3Int.Min(dugMin, cell);
            dugMax = Vector3Int.Max(dugMax, cell);
        }

        void MarkDirty(Vector3Int cell)
        {
            ExtendDug(cell);
            if (!dirty)
            {
                dirty = true;
                dirtyMin = cell;
                dirtyMax = cell;
                return;
            }
            dirtyMin = Vector3Int.Min(dirtyMin, cell);
            dirtyMax = Vector3Int.Max(dirtyMax, cell);
        }

        public int GroundLevel(int x, int z)
        {
            return shape == null ? 0 : shape.ground[x, z];
        }

        public int CeilLevel(int x, int z)
        {
            return shape == null ? height : shape.ceil[x, z];
        }

        List<Vector3Int> FindLooseWindow(int grade, Vector3Int min, Vector3Int max, List<Vector3Int> result, bool coreOnly)
        {
            int margin = overhangLimit * 2 + 2;
            int x0 = Mathf.Max(0, min.x - margin);
            int x1 = Mathf.Min(width - 1, max.x + margin);
            int z0 = Mathf.Max(0, min.z - margin);
            int z1 = Mathf.Min(depth - 1, max.z + margin);
            int w = x1 - x0 + 1;
            int d = z1 - z0 + 1;
            int high = 0;
            for (int gx = x0; gx <= x1; gx++)
            {
                for (int gz = z0; gz <= z1; gz++)
                {
                    if (GroundLevel(gx, gz) >= height) continue;
                    int top = CeilLevel(gx, gz);
                    if (top > high) high = top;
                }
            }
            if (high == 0) return result;
            int y0 = Mathf.Max(0, min.y - margin);
            int y1 = Mathf.Min(height - 1, high);
            if (y1 < y0) return result;
            int h = y1 - y0 + 1;
            var localPresent = new bool[w, h, d];
            var localAnchor = new bool[w, h, d];
            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < d; z++)
                {
                    int gx = x0 + x;
                    int gz = z0 + z;
                    bool border = (x == 0 && x0 > 0) || (x == w - 1 && x1 < width - 1) || (z == 0 && z0 > 0) || (z == d - 1 && z1 < depth - 1);
                    int ground = GroundLevel(gx, gz);
                    for (int y = 0; y < h; y++)
                    {
                        int gy = y0 + y;
                        if (gy < ground)
                        {
                            localPresent[x, y, z] = true;
                            localAnchor[x, y, z] = true;
                            continue;
                        }
                        if (!Solid(gx, gy, gz)) continue;
                        localPresent[x, y, z] = true;
                        localAnchor[x, y, z] = border || (y == 0 && y0 > 0) || !MiningRules.CanBreak(grade, data.minerals[layout[gx, gy, gz]].hardness);
                    }
                }
            }
            var loose = SupportSolver.FindUnsupported(localPresent, localAnchor, overhangLimit);
            for (int i = 0; i < loose.Count; i++)
            {
                var c = new Vector3Int(loose[i].x + x0, loose[i].y + y0, loose[i].z + z0);
                if (coreOnly && (c.x < min.x || c.x > max.x || c.z < min.z || c.z > max.z)) continue;
                result.Add(c);
            }
            return result;
        }

        List<Vector3Int> FindLooseTiled(int grade)
        {
            const int Step = 40;
            var result = new List<Vector3Int>();
            if (!anyDug) return result;
            int margin = overhangLimit * 2 + 2;
            int x0 = Mathf.Max(0, dugMin.x - margin);
            int x1 = Mathf.Min(width - 1, dugMax.x + margin);
            int z0 = Mathf.Max(0, dugMin.z - margin);
            int z1 = Mathf.Min(depth - 1, dugMax.z + margin);
            for (int x = x0; x <= x1; x += Step)
            {
                for (int z = z0; z <= z1; z += Step)
                {
                    FindLooseWindow(grade, new Vector3Int(x, dugMin.y, z), new Vector3Int(Mathf.Min(x1, x + Step - 1), dugMax.y, Mathf.Min(z1, z + Step - 1)), result, true);
                }
            }
            return result;
        }

        readonly Queue<Vector3Int> waveQueue = new Queue<Vector3Int>();
        readonly HashSet<Vector3Int> waveSet = new HashSet<Vector3Int>();
        readonly List<Vector3Int> waveDone = new List<Vector3Int>();
        public float MaxCollapseFindMs { get; private set; }
        public float MaxCollapseApplyMs { get; private set; }
        public int PendingCollapse => waveQueue.Count;

        void ApplyWave(int budget)
        {
            float t0 = Time.realtimeSinceStartup;
            var f = data.feel;
            waveDone.Clear();
            while (budget-- > 0 && waveQueue.Count > 0)
            {
                var c = waveQueue.Dequeue();
                waveSet.Remove(c);
                if (!IsSolid(c)) continue;
                ExtendDug(c);
                var chunk = Materialize(c.x, c.y, c.z);
                if (chunk == null || chunk.IsBroken || chunk.IsFalling) continue;
                Detach(chunk);
                EnsureView(chunk);
                chunk.IsFalling = true;
                ApplyDamageTint(chunk);
                chunk.fallDelay = f.collapseShudder + UnityEngine.Random.value * 0.08f;
                chunk.fallSpeed = 0f;
                chunk.tumble = UnityEngine.Random.insideUnitSphere * 140f;
                chunk.squashT = 0f;
                chunk.shiverT = 0f;
                fallers.Add(chunk);
                waveDone.Add(c);
            }
            foreach (var c in waveDone) RevealAround(c);
            foreach (var c in waveDone) CellOpened?.Invoke(c);
            Changed?.Invoke();
            float ms = (Time.realtimeSinceStartup - t0) * 1000f;
            if (ms > MaxCollapseApplyMs) MaxCollapseApplyMs = ms;
        }

        internal int SolveCollapse(int grade, bool full = false)
        {
            float solveStart = Time.realtimeSinceStartup;
            List<Vector3Int> loose;
            if (CellCount > WindowThreshold)
            {
                if (full)
                {
                    loose = FindLooseTiled(grade);
                }
                else
                {
                    if (!dirty) return 0;
                    loose = FindLooseWindow(grade, dirtyMin, dirtyMax, new List<Vector3Int>(), false);
                }
            }
            else
            {
                for (int x = 0; x < width; x++)
                {
                    for (int z = 0; z < depth; z++)
                    {
                        int ground = GroundLevel(x, z);
                        for (int y = 0; y < height; y++)
                        {
                            bool solid = Solid(x, y, z);
                            bool bedrock = y < ground;
                            present[x, y, z] = bedrock || solid;
                            anchor[x, y, z] = bedrock || (solid && !MiningRules.CanBreak(grade, data.minerals[layout[x, y, z]].hardness));
                        }
                    }
                }
                loose = SupportSolver.FindUnsupported(present, anchor, overhangLimit);
            }
            dirty = false;
            if (waveSet.Count > 0) loose.RemoveAll(c => waveSet.Contains(c));
            if (loose.Count == 0) return 0;
            float findMs = (Time.realtimeSinceStartup - solveStart) * 1000f;
            if (findMs > MaxCollapseFindMs) MaxCollapseFindMs = findMs;
            int batch = Mathf.Max(20, data.feel.collapseBatch);
            if (!silent && loose.Count > batch)
            {
                loose.Sort((a, b) => a.y.CompareTo(b.y));
                foreach (var c in loose)
                {
                    waveQueue.Enqueue(c);
                    waveSet.Add(c);
                }
                int total = loose.Count;
                ApplyWave(batch);
                Collapsed?.Invoke(total);
                return total;
            }
            int minY = int.MaxValue;
            foreach (var c in loose)
            {
                if (c.y < minY) minY = c.y;
            }
            var f = data.feel;
            foreach (var c in loose)
            {
                ExtendDug(c);
                if (silent)
                {
                    RemoveCell(c.x, c.y, c.z);
                    CellOpened?.Invoke(c);
                    continue;
                }
                var chunk = Materialize(c.x, c.y, c.z);
                Detach(chunk);
                EnsureView(chunk);
                chunk.IsFalling = true;
                ApplyDamageTint(chunk);
                chunk.fallDelay = f.collapseShudder + (c.y - minY) * f.collapseDelayPerLevel + UnityEngine.Random.value * 0.04f;
                chunk.fallSpeed = 0f;
                chunk.tumble = UnityEngine.Random.insideUnitSphere * 140f;
                chunk.squashT = 0f;
                chunk.shiverT = 0f;
                fallers.Add(chunk);
            }
            foreach (var c in loose) RevealAround(c);
            if (!silent)
            {
                foreach (var c in loose) CellOpened?.Invoke(c);
                Collapsed?.Invoke(loose.Count);
            }
            Changed?.Invoke();
            float applyMs = (Time.realtimeSinceStartup - solveStart) * 1000f - findMs;
            if (!silent && applyMs > MaxCollapseApplyMs) MaxCollapseApplyMs = applyMs;
            return loose.Count;
        }

        internal void Tick(float dt)
        {
            if (waveQueue.Count > 0) ApplyWave(Mathf.Max(20, data.feel.collapseBatch));
            TickAnimations(dt);
            TickFallers(dt);
        }

        void Animate(Chunk chunk)
        {
            if (chunk.animating) return;
            chunk.animating = true;
            animating.Add(chunk);
        }

        void TickAnimations(float dt)
        {
            var f = data.feel;
            for (int i = animating.Count - 1; i >= 0; i--)
            {
                var chunk = animating[i];
                if (chunk.view == null || chunk.IsFalling)
                {
                    chunk.animating = false;
                    animating.RemoveAt(i);
                    continue;
                }
                chunk.squashT = Mathf.Max(0f, chunk.squashT - dt / Mathf.Max(0.01f, f.squashTime));
                chunk.shiverT = Mathf.Max(0f, chunk.shiverT - dt / 0.12f);
                float k = f.squashAmount * chunk.squashT * Mathf.Cos((1f - chunk.squashT) * Mathf.PI * 1.5f);
                var scale = Vector3.one * (1f + k * 0.4f);
                scale[chunk.squashAxis] = 1f - k;
                chunk.view.localScale = scale * chunk.baseScale;
                chunk.view.localPosition = chunk.Position + UnityEngine.Random.insideUnitSphere * (0.035f * chunk.shiverT);
                if (chunk.squashT <= 0f && chunk.shiverT <= 0f)
                {
                    chunk.view.localScale = Vector3.one * chunk.baseScale;
                    chunk.view.localPosition = chunk.Position;
                    chunk.animating = false;
                    animating.RemoveAt(i);
                }
            }
        }

        void TickFallers(float dt)
        {
            if (fallers.Count == 0) return;
            var f = data.feel;
            int landed = 0;
            int heavy = 0;
            float heavyHeight = 0f;
            var heavyPoint = Vector3.zero;
            for (int i = fallers.Count - 1; i >= 0; i--)
            {
                var chunk = fallers[i];
                if (chunk.fallDelay > 0f)
                {
                    chunk.fallDelay -= dt;
                    chunk.view.localPosition = chunk.Position + UnityEngine.Random.insideUnitSphere * 0.03f;
                    if (chunk.fallDelay <= 0f)
                    {
                        chunk.struck = false;
                        chunk.collider.enabled = false;
                        chunk.view.localPosition = chunk.Position;
                    }
                    continue;
                }
                chunk.fallSpeed += f.fallGravity * dt;
                var p = chunk.view.localPosition;
                p.y -= chunk.fallSpeed * dt;
                float rest = origin.y + RestHeight(chunk.cell) + size * 0.5f;
                if (p.y <= rest)
                {
                    p.y = rest;
                    float fell = chunk.Position.y - rest;
                    if (fell >= f.heavyFall)
                    {
                        heavy++;
                        if (fell > heavyHeight)
                        {
                            heavyHeight = fell;
                            heavyPoint = p;
                        }
                    }
                    fx.Chips(p, Vector3.up, chunk.color, f.chipsBreak / 2);
                    Shatter(chunk, p, Vector3.up * 0.3f);
                    fallers.RemoveAt(i);
                    landed++;
                    continue;
                }
                chunk.view.localPosition = p;
                chunk.view.Rotate(chunk.tumble * dt, Space.World);
                if (!chunk.struck && FallerCheck != null && FallerCheck(p, size)) chunk.struck = true;
            }
            if (landed > 0)
            {
                feel.AddTrauma(Mathf.Min(f.shakeCollapseMax, f.shakeCollapsePerChunk * landed));
                if (heavy > 0)
                {
                    fx.Dust(heavyPoint, Color.white, Mathf.Min(60, 12 + heavy * 4), 1.2f);
                    HeavyLanded?.Invoke(heavyPoint, heavyHeight, heavy);
                }
                Changed?.Invoke();
            }
        }

        float RestHeight(Vector3Int cell)
        {
            int ground = GroundLevel(cell.x, cell.z);
            for (int y = Mathf.Min(cell.y, height) - 1; y >= ground; y--)
            {
                if (Solid(cell.x, y, cell.z)) return (y + 1) * size;
            }
            return ground * size;
        }

        internal void Regenerate()
        {
            foreach (var chunk in chunks)
            {
                DestroyView(chunk);
                chunk.IsBroken = true;
                chunk.IsFalling = false;
                chunk.animating = false;
                chunk.index = -1;
            }
            chunks.Clear();
            animating.Clear();
            fallers.Clear();
            waveQueue.Clear();
            waveSet.Clear();
            ViewCount = 0;
            Generate();
            Changed?.Invoke();
        }

        public int CellCount => width * height * depth;

        public string ExportRemoved()
        {
            var bytes = new byte[(CellCount + 7) / 8];
            bool any = false;
            int index = 0;
            for (int z = 0; z < depth; z++)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++, index++)
                    {
                        if (layout[x, y, z] == RoomLayout.Empty || !removed[x, y, z]) continue;
                        bytes[index >> 3] |= (byte)(1 << (index & 7));
                        any = true;
                    }
                }
            }
            return any ? Convert.ToBase64String(bytes) : "";
        }

        internal bool ImportRemoved(string encoded, int grade)
        {
            if (string.IsNullOrEmpty(encoded)) return true;
            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(encoded);
            }
            catch (FormatException)
            {
                return false;
            }
            if (bytes.Length != (CellCount + 7) / 8) return false;
            int index = 0;
            for (int z = 0; z < depth; z++)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++, index++)
                    {
                        if ((bytes[index >> 3] & (1 << (index & 7))) == 0) continue;
                        RemoveCell(x, y, z);
                    }
                }
            }
            silent = true;
            SolveCollapse(grade);
            silent = false;
            RevealExposed();
            Changed?.Invoke();
            return true;
        }

        bool RemoveCell(int x, int y, int z)
        {
            if (!Solid(x, y, z)) return false;
            removed[x, y, z] = true;
            SolidCount--;
            if (data.minerals[layout[x, y, z]].IsOre) MineralChunksLeft--;
            if (live.TryGetValue(Key(x, y, z), out var chunk))
            {
                live.Remove(Key(x, y, z));
                chunk.IsBroken = true;
                DestroyView(chunk);
                Forget(chunk);
            }
            return true;
        }

        static void WriteRun(List<byte> bytes, int run)
        {
            uint value = (uint)run;
            while (value >= 0x80)
            {
                bytes.Add((byte)(value | 0x80));
                value >>= 7;
            }
            bytes.Add((byte)value);
        }

        public void ExportBroken(List<byte> bytes)
        {
            bool state = false;
            int run = 0;
            for (int z = 0; z < depth; z++)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (layout[x, y, z] == RoomLayout.Empty) continue;
                        bool gone = removed[x, y, z];
                        if (gone == state)
                        {
                            run++;
                            continue;
                        }
                        WriteRun(bytes, run);
                        state = gone;
                        run = 1;
                    }
                }
            }
            WriteRun(bytes, run);
        }

        internal bool ImportBroken(byte[] bytes, ref int at, int grade)
        {
            bool state = false;
            int run = -1;
            for (int z = 0; z < depth; z++)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (layout[x, y, z] == RoomLayout.Empty) continue;
                        while (run <= 0)
                        {
                            if (run == 0) state = !state;
                            if (at >= bytes.Length) return false;
                            uint value = 0;
                            int shift = 0;
                            while (true)
                            {
                                if (at >= bytes.Length || shift > 28) return false;
                                byte b = bytes[at++];
                                value |= (uint)(b & 0x7F) << shift;
                                if ((b & 0x80) == 0) break;
                                shift += 7;
                            }
                            run = (int)value;
                        }
                        run--;
                        if (!state) continue;
                        if (RemoveCell(x, y, z)) ExtendDug(new Vector3Int(x, y, z));
                    }
                }
            }
            silent = true;
            SolveCollapse(grade, true);
            silent = false;
            RevealExposed();
            Changed?.Invoke();
            return true;
        }

        internal bool RemoveSilently(Vector3Int cell)
        {
            if (!InBounds(cell) || !RemoveCell(cell.x, cell.y, cell.z)) return false;
            MarkDirty(cell);
            RevealAround(cell);
            CellOpened?.Invoke(cell);
            return true;
        }

        internal int SettleSilently(int grade)
        {
            silent = true;
            int count = SolveCollapse(grade);
            silent = false;
            return count;
        }

        static int DominantAxis(Vector3 v)
        {
            float ax = Mathf.Abs(v.x);
            float ay = Mathf.Abs(v.y);
            float az = Mathf.Abs(v.z);
            if (ax >= ay && ax >= az) return 0;
            return ay >= az ? 1 : 2;
        }
    }
}
