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
        static readonly Color BedrockColor = new Color(0.17f, 0.17f, 0.18f);
        static readonly Color FloorColor = new Color(0.24f, 0.24f, 0.25f);
        static readonly Color CounterColor = new Color(0.85f, 0.85f, 0.85f);

        readonly BalanceData data;
        readonly RoomDef def;
        readonly Effects fx;
        readonly OrePieces pieces;
        readonly Feel feel;
        readonly Transform root;
        readonly Transform chunkRoot;
        readonly List<Chunk> chunks = new List<Chunk>();
        readonly List<Chunk> animating = new List<Chunk>();
        readonly List<Chunk> fallers = new List<Chunk>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly float size;
        readonly Vector3 origin;
        Chunk[,,] grid;
        bool[,,] present;
        bool[,,] anchor;
        int generation;

        public event Action Changed;
        public event Action<HitReport> Hit;
        public event Action<int> Collapsed;

        public IReadOnlyList<Chunk> Chunks => chunks;
        public int Seed { get; }
        public int MineralChunksLeft { get; private set; }
        public int MineralChunksTotal { get; private set; }
        public int FallingCount => fallers.Count;
        public Vector3 CounterPosition => def.counter;
        public float ChunkSize => size;

        internal CaveRoom(BalanceData data, int seed, Transform parent, Effects fx, OrePieces pieces, Feel feel)
        {
            this.data = data;
            this.fx = fx;
            this.pieces = pieces;
            this.feel = feel;
            def = data.room;
            Seed = seed;
            size = def.chunkSize;
            origin = new Vector3(-def.width * size * 0.5f, 0f, 0f);
            root = new GameObject("CaveRoom").transform;
            root.SetParent(parent, false);
            chunkRoot = new GameObject("Chunks").transform;
            chunkRoot.SetParent(root, false);
            BuildShell();
            Generate();
        }

        void BuildShell()
        {
            float w = def.width * size;
            float h = def.height * size;
            float d = def.depth * size;
            float t = 2f;
            Graybox.Box("Floor", root, new Vector3(0f, -t * 0.5f, d * 0.5f), new Vector3(w + t * 2f, t, d + t * 2f), FloorColor, true, false);
            Graybox.Box("Ceiling", root, new Vector3(0f, h + t * 0.5f, d * 0.5f), new Vector3(w + t * 2f, t, d + t * 2f), BedrockColor, true, false);
            Graybox.Box("WallFront", root, new Vector3(0f, h * 0.5f, -t * 0.5f), new Vector3(w + t * 2f, h, t), BedrockColor, true, false);
            Graybox.Box("WallBack", root, new Vector3(0f, h * 0.5f, d + t * 0.5f), new Vector3(w + t * 2f, h, t), BedrockColor, true, false);
            Graybox.Box("WallLeft", root, new Vector3(-w * 0.5f - t * 0.5f, h * 0.5f, d * 0.5f), new Vector3(t, h, d), BedrockColor, true, false);
            Graybox.Box("WallRight", root, new Vector3(w * 0.5f + t * 0.5f, h * 0.5f, d * 0.5f), new Vector3(t, h, d), BedrockColor, true, false);
            var c = def.counter;
            Graybox.Box("Counter", root, new Vector3(c.x, 0.5f, c.z), new Vector3(2f, 1f, 0.7f), CounterColor, true, true);
            Graybox.Box("CounterSign", root, new Vector3(c.x, 2.3f, c.z - 0.6f), new Vector3(1.4f, 0.7f, 0.1f), CounterColor, false, false);
            Graybox.Box("CounterPostL", root, new Vector3(c.x - 0.9f, 1.3f, c.z - 0.6f), new Vector3(0.1f, 2.6f, 0.1f), CounterColor, false, false);
            Graybox.Box("CounterPostR", root, new Vector3(c.x + 0.9f, 1.3f, c.z - 0.6f), new Vector3(0.1f, 2.6f, 0.1f), CounterColor, false, false);
        }

        void Generate()
        {
            var layout = RoomLayout.Generate(def, data.minerals, Seed + generation);
            generation++;
            grid = new Chunk[def.width, def.height, def.depth];
            present = new bool[def.width, def.height, def.depth];
            anchor = new bool[def.width, def.height, def.depth];
            MineralChunksLeft = 0;
            for (int x = 0; x < def.width; x++)
            {
                for (int y = 0; y < def.height; y++)
                {
                    for (int z = 0; z < def.depth; z++)
                    {
                        int index = layout[x, y, z];
                        if (index == RoomLayout.Empty) continue;
                        var chunk = CreateChunk(new Vector3Int(x, y, z), data.minerals[index]);
                        grid[x, y, z] = chunk;
                        chunks.Add(chunk);
                        if (chunk.mineral.DropsOre) MineralChunksLeft++;
                    }
                }
            }
            MineralChunksTotal = MineralChunksLeft;
        }

        Chunk CreateChunk(Vector3Int cell, MineralDef mineral)
        {
            int hash = cell.x * 73856093 ^ cell.y * 19349663 ^ cell.z * 83492791;
            float shade = 0.94f + 0.03f * (Mathf.Abs(hash) % 5);
            var color = mineral.Color * shade;
            color.a = 1f;
            var position = CellCenter(cell);
            var go = Graybox.Box(mineral.id, chunkRoot, position, Vector3.one * (size * 0.97f), color, true, true);
            return new Chunk
            {
                cell = cell,
                mineral = mineral,
                durability = mineral.durability,
                Position = position,
                view = go.transform,
                renderer = go.GetComponent<MeshRenderer>(),
                collider = go.GetComponent<Collider>(),
                color = color
            };
        }

        public Vector3 CellCenter(Vector3Int cell)
        {
            return origin + new Vector3(cell.x + 0.5f, cell.y + 0.5f, cell.z + 0.5f) * size;
        }

        public bool InBounds(Vector3Int c)
        {
            return c.x >= 0 && c.y >= 0 && c.z >= 0 && c.x < def.width && c.y < def.height && c.z < def.depth;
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

        public bool IsExposed(Chunk chunk)
        {
            var offsets = SupportSolver.NeighborOffsets;
            for (int i = 0; i < offsets.Count; i++)
            {
                var n = chunk.cell + offsets[i];
                if (n.y >= def.height || n.y < 0) continue;
                if (n.x < 0 || n.x >= def.width || n.z < 0 || n.z >= def.depth) continue;
                if (grid[n.x, n.y, n.z] == null) return true;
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
            for (int x = min.x; x <= maxCell.x; x++)
            {
                for (int y = min.y; y <= maxCell.y; y++)
                {
                    for (int z = min.z; z <= maxCell.z; z++)
                    {
                        var chunk = ChunkAt(new Vector3Int(x, y, z));
                        if (chunk == null || chunk == first) continue;
                        if ((chunk.Position - point).sqrMagnitude > r2) continue;
                        int start = first != null ? 1 : 0;
                        int at = result.Count;
                        float dist = (chunk.Position - point).sqrMagnitude;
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
                    float damage = 1f - chunk.durability / Mathf.Max(0.0001f, chunk.mineral.durability);
                    var tint = chunk.color * (1f - f.damageDarken * damage);
                    tint.a = 1f;
                    block.SetColor(Graybox.BaseColorId, tint);
                    chunk.renderer.SetPropertyBlock(block);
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

        void Shatter(Chunk chunk, Vector3 position, Vector3 outward)
        {
            if (!chunk.IsFalling) grid[chunk.cell.x, chunk.cell.y, chunk.cell.z] = null;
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
            if (chunk.view != null) UnityEngine.Object.Destroy(chunk.view.gameObject);
            chunk.view = null;
            chunk.renderer = null;
            chunk.collider = null;
        }

        internal int SolveCollapse(int grade)
        {
            for (int x = 0; x < def.width; x++)
            {
                for (int y = 0; y < def.height; y++)
                {
                    for (int z = 0; z < def.depth; z++)
                    {
                        var chunk = grid[x, y, z];
                        present[x, y, z] = chunk != null;
                        anchor[x, y, z] = chunk != null && !MiningRules.CanBreak(grade, chunk.mineral.hardness);
                    }
                }
            }
            var loose = SupportSolver.FindUnsupported(present, anchor, def.overhangLimit);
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
                chunk.IsFalling = true;
                chunk.fallDelay = f.collapseShudder + (c.y - minY) * f.collapseDelayPerLevel + UnityEngine.Random.value * 0.04f;
                chunk.fallSpeed = 0f;
                chunk.tumble = UnityEngine.Random.insideUnitSphere * 140f;
                chunk.squashT = 0f;
                chunk.shiverT = 0f;
                fallers.Add(chunk);
            }
            Collapsed?.Invoke(loose.Count);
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
                float rest = RestHeight(chunk.cell) + size * 0.5f;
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
            for (int y = Mathf.Min(cell.y, def.height) - 1; y >= 0; y--)
            {
                if (grid[cell.x, y, cell.z] != null) return (y + 1) * size;
            }
            return 0f;
        }

        internal void Regenerate()
        {
            foreach (var chunk in chunks)
            {
                if (chunk.view != null) UnityEngine.Object.Destroy(chunk.view.gameObject);
                chunk.view = null;
                chunk.IsBroken = true;
                chunk.IsFalling = false;
                chunk.animating = false;
            }
            chunks.Clear();
            animating.Clear();
            fallers.Clear();
            Generate();
            Changed?.Invoke();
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
