using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay
{
    public static class RoomLayout
    {
        public const int Empty = -1;

        public static int[,,] Generate(RoomDef room, MineralDef[] minerals, int seed)
        {
            int w = room.width;
            int h = room.height;
            int d = room.depth;
            int wd = room.wallDepth;
            var cells = new int[w, h, d];
            var rng = new System.Random(seed);
            int baseIndex = 0;
            for (int i = 0; i < minerals.Length; i++)
            {
                if (minerals[i].id == room.baseMineral) baseIndex = i;
            }

            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    for (int z = 0; z < d; z++)
                    {
                        bool wall = x < wd || x >= w - wd || z >= d - wd;
                        cells[x, y, z] = wall ? baseIndex : Empty;
                    }
                }
            }

            int minX = wd + 2;
            int maxX = w - wd - 2;
            int minZ = 4;
            int maxZ = d - wd - 2;
            int placedPillars = 0;
            for (int attempt = 0; attempt < room.pillars * 30 && placedPillars < room.pillars; attempt++)
            {
                if (maxX <= minX || maxZ <= minZ) break;
                int px = rng.Next(minX, maxX);
                int pz = rng.Next(minZ, maxZ);
                bool clear = true;
                for (int dx = -1; dx <= 1 && clear; dx++)
                {
                    for (int dz = -1; dz <= 1 && clear; dz++)
                    {
                        if (cells[px + dx, 0, pz + dz] != Empty) clear = false;
                    }
                }
                if (!clear) continue;
                if (NearPoint(room, px, pz, room.spawn, 4.5f) || NearPoint(room, px, pz, room.counter, 3.5f)) continue;
                int ph = Math.Min(h, rng.Next(room.pillarMinHeight, room.pillarMaxHeight + 1));
                for (int y = 0; y < ph; y++) cells[px, y, pz] = baseIndex;
                placedPillars++;
            }

            var filled = new List<Vector3Int>();
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    for (int z = 0; z < d; z++)
                    {
                        if (cells[x, y, z] != Empty) filled.Add(new Vector3Int(x, y, z));
                    }
                }
            }

            var offsets = SupportSolver.NeighborOffsets;
            var frontier = new List<Vector3Int>();
            for (int m = 0; m < minerals.Length; m++)
            {
                if (m == baseIndex || minerals[m].share <= 0f) continue;
                int target = Mathf.RoundToInt(minerals[m].share * filled.Count);
                int placed = 0;
                for (int guard = 0; guard < 20000 && placed < target; guard++)
                {
                    var start = filled[rng.Next(filled.Count)];
                    if (cells[start.x, start.y, start.z] != baseIndex) continue;
                    int size = Math.Max(1, minerals[m].veinSize + rng.Next(-1, 2));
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
                            if (n.x < 0 || n.y < 0 || n.z < 0 || n.x >= w || n.y >= h || n.z >= d) continue;
                            if (cells[n.x, n.y, n.z] == baseIndex) frontier.Add(n);
                        }
                    }
                }
            }
            return cells;
        }

        static bool NearPoint(RoomDef room, int cellX, int cellZ, Vector3 point, float cells)
        {
            float size = Mathf.Max(0.01f, room.chunkSize);
            float dx = cellX + 0.5f - (point.x / size + room.width * 0.5f);
            float dz = cellZ + 0.5f - point.z / size;
            return dx * dx + dz * dz < cells * cells;
        }
    }
}
