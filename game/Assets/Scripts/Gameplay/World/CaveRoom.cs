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

        internal Transform view;
        internal MeshRenderer renderer;
        internal Collider collider;
        internal Color color;
        internal int squashAxis;
        internal float squashT;
        internal float shiverT;
        internal bool animating;
        internal float fallDelay;
        internal float fallSpeed;
        internal Vector3 tumble;
    }

    public struct HitReport
    {
        public Chunk chunk;
        public HitResult result;
    }

    public sealed class CaveRoom
    {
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
        int[,,] layout;
        Chunk[,,] grid;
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
        public event Action<MineralDef> MineralSeen;

        public string Id { get; }
        public IReadOnlyList<Chunk> Chunks => chunks;
        public IReadOnlyCollection<string> SeenMinerals => seen;
        public int Seed { get; }
        public int Width => width;
        public int Height => height;
        public int Depth => depth;
        public int MineralChunksLeft { get; private set; }
        public int MineralChunksTotal { get; private set; }
        public int FallingCount => fallers.Count;
        public int ViewCount { get; private set; }
        public float ChunkSize => size;
        public Vector3 Origin => origin;
        internal OrePieces Pieces => pieces;

        internal CaveRoom(string id, BalanceData data, Func<int, int[,,]> source, int seed, Vector3 origin, float chunkSize, int overhangLimit, bool openBoundary, Transform parent, Effects fx, OrePieces pieces, Feel feel)
        {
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
            grid = new Chunk[width, height, depth];
            present = new bool[width, height, depth];
            anchor = new bool[width, height, depth];
            MineralChunksLeft = 0;
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int z = 0; z < depth; z++)
                    {
                        int index = layout[x, y, z];
                        if (index == RoomLayout.Empty) continue;
                        var cell = new Vector3Int(x, y, z);
                        var mineral = data.minerals[index];
                        var chunk = new Chunk
                        {
                            cell = cell,
                            mineral = mineral,
                            durability = mineral.durability,
                            Position = CellCenter(cell),
                            Room = this
                        };
                        grid[x, y, z] = chunk;
                        chunks.Add(chunk);
                        if (mineral.DropsOre) MineralChunksLeft++;
                    }
                }
            }
            MineralChunksTotal = MineralChunksLeft;
            RevealExposed();
        }

        void RevealExposed()
        {
            for (int i = 0; i < chunks.Count; i++)
            {
                var chunk = chunks[i];
                if (!chunk.IsBroken && !chunk.IsFalling && chunk.view == null && IsExposed(chunk)) EnsureView(chunk);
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
            var go = Graybox.Box(chunk.mineral.id, chunkRoot, chunk.Position, Vector3.one * (size * 0.97f), color, true, true);
            chunk.view = go.transform;
            chunk.renderer = go.GetComponent<MeshRenderer>();
            chunk.collider = go.GetComponent<Collider>();
            chunk.color = color;
            ViewCount++;
            if (chunk.durability < chunk.mineral.durability) ApplyDamageTint(chunk);
            if (seen.Add(chunk.mineral.id)) MineralSeen?.Invoke(chunk.mineral);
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
                if (chunk != null && chunk.view == null) EnsureView(chunk);
            }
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
            return InBounds(cell) ? grid[cell.x, cell.y, cell.z] : null;
        }

        public Chunk ChunkAtPoint(Vector3 point)
        {
            return ChunkAt(CellAt(point));
        }

        public bool IsOpenCell(Vector3Int cell)
        {
            if (InBounds(cell)) return grid[cell.x, cell.y, cell.z] == null;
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
            var result = MiningRules.Resolve(tool.grade, chunk.mineral.hardness, tool.power, ref chunk.durability);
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
            float damage = 1f - chunk.durability / Mathf.Max(0.0001f, chunk.mineral.durability);
            var tint = chunk.color * (1f - data.feel.damageDarken * damage);
            tint.a = 1f;
            block.SetColor(Graybox.BaseColorId, tint);
            chunk.renderer.SetPropertyBlock(block);
        }

        void Shatter(Chunk chunk, Vector3 position, Vector3 outward)
        {
            bool wasInGrid = !chunk.IsFalling;
            if (wasInGrid) grid[chunk.cell.x, chunk.cell.y, chunk.cell.z] = null;
            chunk.IsBroken = true;
            chunk.IsFalling = false;
            if (chunk.mineral.DropsOre) MineralChunksLeft--;
            fx.Dust(position, chunk.color, data.feel.dustBreak, size * 0.35f);
            float burst = data.pickup.burstSpeed;
            for (int i = 0; i < chunk.mineral.pieces; i++)
            {
                var offset = UnityEngine.Random.insideUnitSphere * (size * 0.28f);
                var velocity = (outward * 0.9f + UnityEngine.Random.insideUnitSphere + Vector3.up * 0.6f) * burst;
                pieces.Spawn(chunk.mineral, position + offset, velocity);
            }
            DestroyView(chunk);
            if (wasInGrid) RevealAround(chunk.cell);
        }

        internal int SolveCollapse(int grade)
        {
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int z = 0; z < depth; z++)
                    {
                        var chunk = grid[x, y, z];
                        present[x, y, z] = chunk != null;
                        anchor[x, y, z] = chunk != null && !MiningRules.CanBreak(grade, chunk.mineral.hardness);
                    }
                }
            }
            var loose = SupportSolver.FindUnsupported(present, anchor, overhangLimit);
            if (loose.Count == 0) return 0;
            int minY = int.MaxValue;
            foreach (var c in loose)
            {
                if (c.y < minY) minY = c.y;
            }
            var f = data.feel;
            foreach (var c in loose)
            {
                var chunk = grid[c.x, c.y, c.z];
                grid[c.x, c.y, c.z] = null;
                if (silent)
                {
                    chunk.IsBroken = true;
                    if (chunk.mineral.DropsOre) MineralChunksLeft--;
                    DestroyView(chunk);
                    continue;
                }
                EnsureView(chunk);
                chunk.IsFalling = true;
                chunk.fallDelay = f.collapseShudder + (c.y - minY) * f.collapseDelayPerLevel + UnityEngine.Random.value * 0.04f;
                chunk.fallSpeed = 0f;
                chunk.tumble = UnityEngine.Random.insideUnitSphere * 140f;
                chunk.squashT = 0f;
                chunk.shiverT = 0f;
                fallers.Add(chunk);
            }
            foreach (var c in loose) RevealAround(c);
            if (!silent) Collapsed?.Invoke(loose.Count);
            Changed?.Invoke();
            return loose.Count;
        }

        internal void Tick(float dt)
        {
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
            float baseScale = size * 0.97f;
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
                chunk.view.localScale = scale * baseScale;
                chunk.view.localPosition = chunk.Position + UnityEngine.Random.insideUnitSphere * (0.035f * chunk.shiverT);
                if (chunk.squashT <= 0f && chunk.shiverT <= 0f)
                {
                    chunk.view.localScale = Vector3.one * baseScale;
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
            for (int i = fallers.Count - 1; i >= 0; i--)
            {
                var chunk = fallers[i];
                if (chunk.fallDelay > 0f)
                {
                    chunk.fallDelay -= dt;
                    chunk.view.localPosition = chunk.Position + UnityEngine.Random.insideUnitSphere * 0.03f;
                    if (chunk.fallDelay <= 0f)
                    {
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
                    fx.Chips(p, Vector3.up, chunk.color, f.chipsBreak / 2);
                    Shatter(chunk, p, Vector3.up * 0.3f);
                    fallers.RemoveAt(i);
                    landed++;
                    continue;
                }
                chunk.view.localPosition = p;
                chunk.view.Rotate(chunk.tumble * dt, Space.World);
            }
            if (landed > 0)
            {
                feel.AddTrauma(Mathf.Min(f.shakeCollapseMax, f.shakeCollapsePerChunk * landed));
                Changed?.Invoke();
            }
        }

        float RestHeight(Vector3Int cell)
        {
            for (int y = Mathf.Min(cell.y, height) - 1; y >= 0; y--)
            {
                if (grid[cell.x, y, cell.z] != null) return (y + 1) * size;
            }
            return 0f;
        }

        internal void Regenerate()
        {
            foreach (var chunk in chunks)
            {
                DestroyView(chunk);
                chunk.IsBroken = true;
                chunk.IsFalling = false;
                chunk.animating = false;
            }
            chunks.Clear();
            animating.Clear();
            fallers.Clear();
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
                        if (layout[x, y, z] == RoomLayout.Empty || grid[x, y, z] != null) continue;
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
                        var chunk = grid[x, y, z];
                        if (chunk == null) continue;
                        grid[x, y, z] = null;
                        chunk.IsBroken = true;
                        if (chunk.mineral.DropsOre) MineralChunksLeft--;
                        DestroyView(chunk);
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
