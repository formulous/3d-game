using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay
{
    public static class MineLayout
    {
        public const int FoyerDepth = 4;

        public static int[,,] Generate(MineDef mine, MineralDef[] minerals)
        {
            int w = mine.width;
            int h = mine.height;
            int d = mine.depth;
            var rng = new System.Random(mine.seed);
            var heights = new int[w, d];
            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < d; z++) heights[x, z] = h;
            }

            switch (mine.shape)
            {
                case "cavern": Cavern(heights, w, h, d, rng); break;
                case "terraces": Terraces(heights, w, h, d, rng); break;
                case "honeycomb": Honeycomb(heights, w, h, d, rng); break;
                default: Gallery(heights, w, h, d, rng); break;
            }

            int cx = w / 2;
            for (int x = cx - 2; x <= cx + 1; x++)
            {
                for (int z = 0; z < FoyerDepth; z++)
                {
                    if (x >= 0 && x < w && z < d) heights[x, z] = 0;
                }
            }

            int baseIndex = Math.Max(0, IndexOf(minerals, mine.baseMineral));
            var cells = new int[w, h, d];
            int sealCount = mine.seals != null ? mine.seals.Length : 0;
            var sealStart = new int[sealCount];
            var sealEnd = new int[sealCount];
            var sealMineral = new int[sealCount];
            for (int i = 0; i < sealCount; i++)
            {
                sealStart[i] = Mathf.Clamp(Mathf.RoundToInt(mine.seals[i].at * d), FoyerDepth + 1, d - 2);
                sealEnd[i] = Math.Min(d, sealStart[i] + Math.Max(1, mine.seals[i].thickness));
                sealMineral[i] = Math.Max(0, IndexOf(minerals, mine.seals[i].mineral));
            }

            int sectionCount = sealCount + 1;
            var sectionCells = new List<Vector3Int>[sectionCount];
            for (int i = 0; i < sectionCount; i++) sectionCells[i] = new List<Vector3Int>();

            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < d; z++)
                {
                    int seal = -1;
                    int section = 0;
                    for (int i = 0; i < sealCount; i++)
                    {
                        if (z >= sealStart[i] && z < sealEnd[i]) seal = i;
                        if (z >= sealEnd[i]) section = i + 1;
                    }
                    int top = seal >= 0 ? h : heights[x, z];
                    for (int y = 0; y < h; y++)
                    {
                        if (y >= top)
                        {
                            cells[x, y, z] = RoomLayout.Empty;
                        }
                        else if (seal >= 0)
                        {
                            cells[x, y, z] = sealMineral[seal];
                        }
                        else
                        {
                            cells[x, y, z] = baseIndex;
                            sectionCells[section].Add(new Vector3Int(x, y, z));
                        }
                    }
                }
            }

            for (int s = 0; s < sectionCount; s++)
            {
                if (mine.sections == null || s >= mine.sections.Length || mine.sections[s].ores == null) continue;
                GrowVeins(cells, sectionCells[s], mine.sections[s].ores, minerals, baseIndex, rng, sealStart, sealEnd, s);
            }
            return cells;
        }

        public static void GrowVeins(int[,,] cells, List<Vector3Int> pool, CompDef[] ores, MineralDef[] minerals, int baseIndex, System.Random rng, int[] sealStart = null, int[] sealEnd = null, int section = 0)
        {
            if (pool.Count == 0) return;
            int w = cells.GetLength(0);
            int h = cells.GetLength(1);
            int d = cells.GetLength(2);
            int minZ = section > 0 && sealEnd != null ? sealEnd[section - 1] : 0;
            int maxZ = sealStart != null && section < sealStart.Length ? sealStart[section] : d;
            var offsets = SupportSolver.NeighborOffsets;
            var frontier = new List<Vector3Int>();
            foreach (var ore in ores)
            {
                int m = IndexOf(minerals, ore.mineral);
                if (m < 0 || m == baseIndex || ore.share <= 0f) continue;
                int target = Mathf.RoundToInt(ore.share * pool.Count);
                int placed = 0;
                for (int guard = 0; guard < 60000 && placed < target; guard++)
                {
                    var start = pool[rng.Next(pool.Count)];
                    if (cells[start.x, start.y, start.z] != baseIndex) continue;
                    int size = Math.Max(1, ore.veinSize + rng.Next(-1, 2));
                    int grown = 0;
                    frontier.Clear();
                    frontier.Add(start);
                    while (grown < size && placed < target && frontier.Count > 0)
                    {
                        int pick = rng.Next(frontier.Count);
                        var c = frontier[pick];
                        frontier.RemoveAt(pick);
                        if (cells[c.x, c.y, c.z] != baseIndex) continue;
                        cells[c.x, c.y, c.z] = m;
                        grown++;
                        placed++;
                        for (int i = 0; i < offsets.Count; i++)
                        {
                            var n = c + offsets[i];
                            if (n.x < 0 || n.y < 0 || n.z < minZ || n.x >= w || n.y >= h || n.z >= maxZ) continue;
                            if (cells[n.x, n.y, n.z] == baseIndex) frontier.Add(n);
                        }
                    }
                }
            }
        }

        public static int IndexOf(MineralDef[] minerals, string id)
        {
            for (int i = 0; i < minerals.Length; i++)
            {
                if (minerals[i].id == id) return i;
            }
            return -1;
        }

        static void Carve(int[,] heights, int w, int d, int x0, int x1, int z0, int z1, int value)
        {
            for (int x = Math.Max(0, x0); x <= Math.Min(w - 1, x1); x++)
            {
                for (int z = Math.Max(0, z0); z <= Math.Min(d - 1, z1); z++) heights[x, z] = value;
            }
        }

        static void Gallery(int[,] heights, int w, int h, int d, System.Random rng)
        {
            int cx = w / 2;
            Carve(heights, w, d, cx - 2, cx + 1, 0, d - 4, 0);
            bool left = rng.Next(2) == 0;
            int z = 7 + rng.Next(3);
            while (z < d - 8)
            {
                int reach = left ? 2 : w - 3;
                int from = Math.Min(cx, reach);
                int to = Math.Max(cx, reach);
                Carve(heights, w, d, from, to, z, z + 2, 0);
                int rx = left ? 2 : w - 7;
                if (rng.Next(3) != 0) Carve(heights, w, d, rx, rx + 4, z - 1, z + 4, 0);
                left = !left;
                z += 7 + rng.Next(4);
            }
            Scatter(heights, w, h, d, rng, 0.07f, 1, 2);
        }

        static void Cavern(int[,] heights, int w, int h, int d, System.Random rng)
        {
            float cx = w * 0.5f;
            float cz = d * 0.5f + 1f;
            float rx = w * 0.5f - 3f;
            float rz = d * 0.5f - 4f;
            float ox = (float)rng.NextDouble() * 100f;
            float oz = (float)rng.NextDouble() * 100f;
            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < d; z++)
                {
                    float nx = (x + 0.5f - cx) / rx;
                    float nz = (z + 0.5f - cz) / rz;
                    float noise = Mathf.PerlinNoise(ox + x * 0.16f, oz + z * 0.16f) - 0.5f;
                    float r = nx * nx + nz * nz + noise * 0.55f;
                    if (r < 0.82f) heights[x, z] = 0;
                    else if (r < 0.95f) heights[x, z] = Math.Min(h, 1 + rng.Next(3));
                }
            }
            int icx = w / 2;
            Carve(heights, w, d, icx - 2, icx + 1, 0, d / 3, 0);
            int pillars = w * d / 45;
            for (int i = 0; i < pillars; i++)
            {
                int px = 3 + rng.Next(w - 7);
                int pz = FoyerDepth + 4 + rng.Next(Math.Max(1, d - FoyerDepth - 9));
                if (heights[px, pz] != 0) continue;
                if (Math.Abs(px - icx) < 3 && pz < d / 3) continue;
                int size = rng.Next(3) == 0 ? 2 : 1;
                int ph = 2 + rng.Next(Math.Max(1, h - 1));
                Carve(heights, w, d, px, px + size - 1, pz, pz + size - 1, Math.Min(h, ph));
            }
        }

        static void Terraces(int[,] heights, int w, int h, int d, System.Random rng)
        {
            int maxStep = Math.Max(1, h - 3);
            int stepDepth = Math.Max(4, (d - FoyerDepth - 2) / (maxStep + 2));
            for (int x = 3; x < w - 3; x++)
            {
                for (int z = 0; z < d - 2; z++)
                {
                    int step = z < FoyerDepth + 2 ? 0 : Math.Min(maxStep, 1 + (z - FoyerDepth - 2) / stepDepth);
                    heights[x, z] = step;
                }
            }
            for (int i = 0; i < w * d / 30; i++)
            {
                int px = 4 + rng.Next(Math.Max(1, w - 8));
                int pz = FoyerDepth + 4 + rng.Next(Math.Max(1, d - FoyerDepth - 8));
                if (Math.Abs(px - w / 2) < 3 && pz < FoyerDepth + 6) continue;
                heights[px, pz] = Math.Min(h, heights[px, pz] + 1 + rng.Next(3));
            }
        }

        static void Honeycomb(int[,] heights, int w, int h, int d, System.Random rng)
        {
            const int pitch = 8;
            const int open = 6;
            int cx = w / 2;
            int shift = ((cx - 3) % pitch + pitch) % pitch;
            for (int x = 1; x < w - 1; x++)
            {
                for (int z = 1; z < d - 1; z++)
                {
                    int lx = ((x - shift) % pitch + pitch) % pitch;
                    int lz = (z - 1) % pitch;
                    if (lx < open && lz < open) heights[x, z] = 0;
                }
            }
            for (int x = 1; x < w - 1; x++)
            {
                for (int z = 1; z < d - 1; z++)
                {
                    int lx = ((x - shift) % pitch + pitch) % pitch;
                    int lz = (z - 1) % pitch;
                    bool doorZ = lz >= open && (lx == 2 || lx == 3);
                    bool doorX = lx >= open && (lz == 2 || lz == 3);
                    if (doorZ && z < d - 3) heights[x, z] = 0;
                    if (doorX && x > 2 && x < w - 3)
                    {
                        int hashed = (x / pitch) * 31 + (z / pitch) * 17;
                        if (hashed % 3 != 0) heights[x, z] = 0;
                    }
                }
            }
            Scatter(heights, w, h, d, rng, 0.05f, 1, 3);
        }

        static void Scatter(int[,] heights, int w, int h, int d, System.Random rng, float chance, int min, int max)
        {
            int cx = w / 2;
            for (int x = 1; x < w - 1; x++)
            {
                for (int z = FoyerDepth + 2; z < d - 1; z++)
                {
                    if (heights[x, z] != 0) continue;
                    if (Math.Abs(x - cx) < 2) continue;
                    if (rng.NextDouble() < chance) heights[x, z] = Math.Min(h, min + rng.Next(max - min + 1));
                }
            }
        }

        public static int[,,] GeneratePlug(PlugDef plug, MineralDef[] minerals)
        {
            var cells = new int[plug.width, plug.height, plug.depth];
            int baseIndex = Math.Max(0, IndexOf(minerals, plug.baseMineral));
            var pool = new List<Vector3Int>();
            for (int x = 0; x < plug.width; x++)
            {
                for (int y = 0; y < plug.height; y++)
                {
                    for (int z = 0; z < plug.depth; z++)
                    {
                        cells[x, y, z] = baseIndex;
                        pool.Add(new Vector3Int(x, y, z));
                    }
                }
            }
            if (plug.ores != null) GrowVeins(cells, pool, plug.ores, minerals, baseIndex, new System.Random(plug.seed));
            return cells;
        }

        public static int ReachDepth(int[,,] cells)
        {
            int w = cells.GetLength(0);
            int h = cells.GetLength(1);
            int d = cells.GetLength(2);
            var visited = new bool[w, d];
            var queue = new Queue<Vector2Int>();
            int cx = w / 2;
            queue.Enqueue(new Vector2Int(cx, 0));
            visited[cx, 0] = true;
            int reached = 0;
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                reached = Math.Max(reached, c.y);
                int here = StandHeight(cells, c.x, c.y, h);
                for (int i = 0; i < 4; i++)
                {
                    int nx = c.x + (i == 0 ? 1 : i == 1 ? -1 : 0);
                    int nz = c.y + (i == 2 ? 1 : i == 3 ? -1 : 0);
                    if (nx < 0 || nz < 0 || nx >= w || nz >= d || visited[nx, nz]) continue;
                    int there = StandHeight(cells, nx, nz, h);
                    if (there - here > 1 || there > h - 2) continue;
                    visited[nx, nz] = true;
                    queue.Enqueue(new Vector2Int(nx, nz));
                }
            }
            return reached;
        }

        public static int StandHeight(int[,,] cells, int x, int z, int h)
        {
            int top = 0;
            for (int y = 0; y < h; y++)
            {
                if (cells[x, y, z] != RoomLayout.Empty) top = y + 1;
            }
            return top;
        }
    }
}
