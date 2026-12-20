using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay
{
    public enum UgColumn : byte
    {
        Solid = 0,
        Zone = 1,
        Wall = 2,
        CavernAir = 3,
        CavernRind = 4,
        CavernPillar = 5
    }

    public sealed class UgVein
    {
        public string def;
        public Vector3Int center;
        public bool inCavern;
        public readonly List<Vector3Int> cells = new List<Vector3Int>();
    }

    public sealed class UgWorld
    {
        public BalanceData data;
        public int seed;
        public int width;
        public int height;
        public int depth;
        public float cellSize;
        public int[,,] layout;
        public int[,] ground;
        public int[,] ceil;
        public bool[,] open;
        public UgColumn[,] kind;
        public bool[,] weakPath;
        public float[,] floorCorner;
        public float[,] ceilCorner;
        public sbyte[,,] traceMineral;
        public byte[,,] traceLevel;
        public RectInt zone;
        public RectInt startRoom;
        public RectInt wallBand;
        public RectInt cavern;
        public int digHeight;
        public int zoneFloor;
        public int wallIndex;
        public int farWallIndex;
        public Vector3 counterPosition;
        public Vector3 startSpawn;
        public float startYaw;
        public readonly List<UgVein> veins = new List<UgVein>();
        public readonly List<Vector4> shafts = new List<Vector4>();
        public readonly List<List<Vector2Int>> paths = new List<List<Vector2Int>>();

        public bool InBounds(int x, int y, int z)
        {
            return x >= 0 && y >= 0 && z >= 0 && x < width && y < height && z < depth;
        }

        public MineralDef MineralAt(int x, int y, int z)
        {
            if (!InBounds(x, y, z)) return null;
            int index = layout[x, y, z];
            return index < 0 ? null : data.minerals[index];
        }

        public MineralDef TraceAt(int x, int y, int z)
        {
            if (!InBounds(x, y, z) || traceLevel[x, y, z] == 0) return null;
            return data.minerals[traceMineral[x, y, z]];
        }

        public bool IsSpace(int x, int y, int z)
        {
            if (!InBounds(x, y, z) || !open[x, z]) return false;
            return y >= ground[x, z] && y < ceil[x, z];
        }

        public bool Passable(int x, int z)
        {
            if (x < 0 || z < 0 || x >= width || z >= depth || !open[x, z]) return false;
            int g = ground[x, z];
            return g + 1 < height && layout[x, g, z] < 0 && layout[x, g + 1, z] < 0;
        }

        public bool SoftColumn(int x, int z)
        {
            if (x < 0 || z < 0 || x >= width || z >= depth || !open[x, z]) return false;
            int g = ground[x, z];
            for (int y = g; y < g + 2 && y < height; y++)
            {
                int index = layout[x, y, z];
                if (index >= 0 && data.minerals[index].hardness > 1) return false;
            }
            return true;
        }

        public float FloorAt(float worldX, float worldZ)
        {
            return Sample(floorCorner, worldX / cellSize, worldZ / cellSize) * cellSize;
        }

        public float CeilAt(float worldX, float worldZ)
        {
            return Sample(ceilCorner, worldX / cellSize, worldZ / cellSize) * cellSize;
        }

        float Sample(float[,] corners, float x, float z)
        {
            x = Mathf.Clamp(x, 0f, width - 0.001f);
            z = Mathf.Clamp(z, 0f, depth - 0.001f);
            int x0 = Mathf.FloorToInt(x);
            int z0 = Mathf.FloorToInt(z);
            float tx = x - x0;
            float tz = z - z0;
            float a = Mathf.Lerp(corners[x0, z0], corners[x0 + 1, z0], tx);
            float b = Mathf.Lerp(corners[x0, z0 + 1], corners[x0 + 1, z0 + 1], tx);
            return Mathf.Lerp(a, b, tz);
        }

        public Vector3 ColumnFloor(int x, int z)
        {
            float wx = (x + 0.5f) * cellSize;
            float wz = (z + 0.5f) * cellSize;
            return new Vector3(wx, FloorAt(wx, wz), wz);
        }
    }

    public static class UgLayout
    {
        const int Empty = RoomLayout.Empty;
        const int GalleryDepth = 4;

        public static UgWorld Generate(BalanceData data, int seed = 0)
        {
            var ug = data.underground;
            var cav = ug.cavern;
            if (seed == 0) seed = ug.seed;
            var rng = new System.Random(seed);
            float ox = (float)rng.NextDouble() * 500f + 37f;
            float oz = (float)rng.NextDouble() * 500f + 91f;

            int w = Mathf.Max(ug.width, cav.width);
            int zoneX = (w - ug.width) / 2;
            int wallZ0 = ug.depth;
            int wallZ1 = wallZ0 + ug.wall.thickness;
            int d = wallZ1 + cav.depth;
            int zoneFloor = Mathf.Max(0, cav.drop);
            int h = zoneFloor + Mathf.Max(ug.digHeight, cav.ceilMax + 1);

            var world = new UgWorld
            {
                data = data,
                seed = seed,
                width = w,
                height = h,
                depth = d,
                cellSize = ug.chunkSize,
                digHeight = ug.digHeight,
                zoneFloor = zoneFloor,
                layout = new int[w, h, d],
                ground = new int[w, d],
                ceil = new int[w, d],
                open = new bool[w, d],
                kind = new UgColumn[w, d],
                weakPath = new bool[w, d],
                floorCorner = new float[w + 1, d + 1],
                ceilCorner = new float[w + 1, d + 1],
                traceMineral = new sbyte[w, h, d],
                traceLevel = new byte[w, h, d],
                zone = new RectInt(zoneX, 0, ug.width, ug.depth),
                wallBand = new RectInt(zoneX, wallZ0, ug.width, ug.wall.thickness),
                cavern = new RectInt(0, wallZ1, w, cav.depth),
                wallIndex = data.MineralIndex(ug.wall.mineral),
                farWallIndex = data.MineralIndex(cav.farWallMineral)
            };
            if (world.wallIndex < 0) throw new InvalidOperationException("강한 벽 광물 없음: " + ug.wall.mineral);
            int size = Mathf.Max(1, ug.startSize);
            int startX = zoneX + (ug.width - size) / 2;
            int startZ = Mathf.Max(2, wallZ0 - ug.wallDistance - size);
            world.startRoom = new RectInt(startX, startZ, size, size);

            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    for (int z = 0; z < d; z++) world.layout[x, y, z] = Empty;
                }
            }

            var dist = BuildColumns(world, cav, ox, oz);
            BuildHeights(world, cav, dist, ox, oz);
            FillZone(world, ug, rng, ox, oz);
            FillCavern(world, cav, rng, dist, ox, oz);
            BuildTraces(world, ug);

            float cs = world.cellSize;
            world.counterPosition = new Vector3((startX + 0.5f) * cs, zoneFloor * cs, (startZ + 0.5f) * cs);
            world.startSpawn = new Vector3((startX + size * 0.5f) * cs, zoneFloor * cs + 0.1f, (startZ + size * 0.5f) * cs);
            var toCounter = world.counterPosition - world.startSpawn;
            world.startYaw = Mathf.Atan2(toCounter.x, toCounter.z) * Mathf.Rad2Deg;
            return world;
        }

        static int[,] BuildColumns(UgWorld world, UgCavernDef cav, float ox, float oz)
        {
            int w = world.width;
            int d = world.depth;
            var inside = new bool[w, d];
            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < d; z++)
                {
                    if (world.zone.Contains(new Vector2Int(x, z)))
                    {
                        world.kind[x, z] = UgColumn.Zone;
                        world.open[x, z] = true;
                    }
                    else if (world.wallBand.Contains(new Vector2Int(x, z)))
                    {
                        world.kind[x, z] = UgColumn.Wall;
                        world.open[x, z] = true;
                    }
                    else if (z >= world.cavern.y)
                    {
                        float v = (z - world.cavern.y + 0.5f) / cav.depth;
                        float u = Mathf.Abs((x + 0.5f - w * 0.5f) / (cav.width * 0.5f));
                        float n = Mathf.PerlinNoise(v * 5f + ox, (x < w / 2 ? 3.3f : 11.7f) + oz);
                        float edge = (1f - 0.4f * Smooth(0.55f, 1f, v)) * (1f - 0.16f * n * Smooth(0.03f, 0.2f, v));
                        bool gallery = z < world.cavern.y + GalleryDepth && x >= world.wallBand.xMin && x < world.wallBand.xMax;
                        inside[x, z] = gallery || (u < edge && v < 0.985f);
                    }
                }
            }

            var dist = new int[w, d];
            var queue = new Queue<Vector2Int>();
            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < d; z++)
                {
                    dist[x, z] = inside[x, z] ? int.MaxValue : 0;
                    if (!inside[x, z] && !world.open[x, z]) queue.Enqueue(new Vector2Int(x, z));
                }
            }
            for (int x = 0; x < w; x++)
            {
                for (int z = world.cavern.y; z < d; z++)
                {
                    if (!inside[x, z]) continue;
                    if (x == 0 || x == w - 1 || z == d - 1)
                    {
                        dist[x, z] = 1;
                        queue.Enqueue(new Vector2Int(x, z));
                    }
                }
            }
            var steps = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (var s in steps)
                {
                    int nx = c.x + s.x;
                    int nz = c.y + s.y;
                    if (nx < 0 || nz < 0 || nx >= w || nz >= d || !inside[nx, nz]) continue;
                    if (dist[nx, nz] <= dist[c.x, c.y] + 1) continue;
                    dist[nx, nz] = dist[c.x, c.y] + 1;
                    queue.Enqueue(new Vector2Int(nx, nz));
                }
            }
            for (int x = 0; x < w; x++)
            {
                for (int z = world.cavern.y; z < d; z++)
                {
                    if (!inside[x, z]) continue;
                    world.open[x, z] = true;
                    bool behindWall = z < world.cavern.y + 3 && x >= world.wallBand.xMin && x < world.wallBand.xMax;
                    world.kind[x, z] = dist[x, z] <= cav.rind && !behindWall ? UgColumn.CavernRind : UgColumn.CavernAir;
                }
            }
            return dist;
        }

        static void BuildHeights(UgWorld world, UgCavernDef cav, int[,] dist, float ox, float oz)
        {
            int w = world.width;
            int d = world.depth;
            int h = world.height;
            int z1 = world.cavern.y;
            for (int x = 0; x <= w; x++)
            {
                for (int z = 0; z <= d; z++)
                {
                    float floor = world.zoneFloor;
                    float ceiling = world.zoneFloor + world.digHeight;
                    if (z > z1)
                    {
                        float scale = Mathf.Max(4f, cav.reliefScale);
                        float fbm = 0.65f * Mathf.PerlinNoise(x / scale + ox, z / scale + oz) + 0.35f * Mathf.PerlinNoise(x * 2f / scale + oz, z * 2f / scale + ox);
                        float run = Mathf.Clamp01((z - z1 - cav.slopeStart) / Mathf.Max(4f, cav.depth * cav.slopeEnd - cav.slopeStart));
                        float slope = world.zoneFloor * (1f - run) * (1f - run);
                        floor = Mathf.Max(0f, slope + cav.relief * Smooth(z1 + cav.slopeStart + 14f, z1 + cav.slopeStart + 34f, z) * (Mathf.Clamp01(fbm) - 0.4f));
                        int edge = int.MaxValue;
                        for (int dx = -1; dx <= 0; dx++)
                        {
                            for (int dz = -1; dz <= 0; dz++)
                            {
                                int cx = x + dx;
                                int cz = z + dz;
                                int value = cx < 0 || cz < 0 || cx >= w || cz >= d ? 0 : world.kind[cx, cz] == UgColumn.Wall ? 99 : dist[cx, cz];
                                if (value < edge) edge = value;
                            }
                        }
                        float roof = cav.ceilMin + (cav.ceilMax - cav.ceilMin) * Mathf.Clamp01(Mathf.PerlinNoise(x / 30f + oz, z / 30f + ox));
                        float clear = Mathf.Lerp(cav.ceilMin * 0.45f, roof, Smooth(0f, 12f, edge));
                        float low = world.zoneFloor + world.digHeight;
                        ceiling = Mathf.Min(h, Mathf.Lerp(low, Mathf.Max(floor + 3f, slope + clear), Smooth(z1, z1 + 7f, z)));
                    }
                    world.floorCorner[x, z] = floor;
                    world.ceilCorner[x, z] = ceiling;
                }
            }
            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < d; z++)
                {
                    if (!world.open[x, z])
                    {
                        world.ground[x, z] = h;
                        world.ceil[x, z] = h;
                        continue;
                    }
                    float low = Mathf.Min(Mathf.Min(world.floorCorner[x, z], world.floorCorner[x + 1, z]), Mathf.Min(world.floorCorner[x, z + 1], world.floorCorner[x + 1, z + 1]));
                    float high = Mathf.Max(Mathf.Max(world.ceilCorner[x, z], world.ceilCorner[x + 1, z]), Mathf.Max(world.ceilCorner[x, z + 1], world.ceilCorner[x + 1, z + 1]));
                    world.ground[x, z] = Mathf.Clamp(Mathf.FloorToInt(low), 0, h - 1);
                    world.ceil[x, z] = Mathf.Clamp(Mathf.CeilToInt(high - 0.001f), world.ground[x, z] + 1, h);
                }
            }
        }

        static int TopLimit(UgWorld world, int x, int z)
        {
            float low = Mathf.Min(Mathf.Min(world.ceilCorner[x, z], world.ceilCorner[x + 1, z]), Mathf.Min(world.ceilCorner[x, z + 1], world.ceilCorner[x + 1, z + 1]));
            return Mathf.Min(world.height, Mathf.FloorToInt(low + 0.001f));
        }

        static void FillZone(UgWorld world, UgDef ug, System.Random rng, float ox, float oz)
        {
            var data = world.data;
            int baseIndex = RequireMineral(data, ug.baseMineral);
            var zone = world.zone;
            var room = world.startRoom;
            for (int x = zone.xMin; x < zone.xMax; x++)
            {
                for (int z = zone.yMin; z < zone.yMax; z++)
                {
                    bool inRoom = room.Contains(new Vector2Int(x, z));
                    for (int y = 0; y < world.digHeight; y++) world.layout[x, world.zoneFloor + y, z] = inRoom ? Empty : baseIndex;
                }
            }
            var band = world.wallBand;
            for (int x = band.xMin; x < band.xMax; x++)
            {
                for (int z = band.yMin; z < band.yMax; z++)
                {
                    for (int y = 0; y < world.digHeight; y++) world.layout[x, world.zoneFloor + y, z] = world.wallIndex;
                }
            }

            var columns = new List<Vector2Int>();
            for (int x = zone.xMin; x < zone.xMax; x++)
            {
                for (int z = zone.yMin; z < zone.yMax; z++)
                {
                    if (RoomDistance(room, x, z) > ug.softRadius) columns.Add(new Vector2Int(x, z));
                }
            }
            ApplyClusters(world, ug.clusters, columns, baseIndex, ox, oz);
            CarvePaths(world, ug, rng, baseIndex);

            var cells = new List<Vector3Int>();
            for (int x = zone.xMin; x < zone.xMax; x++)
            {
                for (int z = zone.yMin; z < zone.yMax; z++)
                {
                    if (RoomDistance(room, x, z) < 2) continue;
                    for (int y = 0; y < world.digHeight; y++) cells.Add(new Vector3Int(x, world.zoneFloor + y, z));
                }
            }
            PlaceVeins(world, ug.veins, cells, baseIndex, rng, false, ug.nearStartRadius, 5, 0);
        }

        static int RoomDistance(RectInt room, int x, int z)
        {
            int dx = x < room.xMin ? room.xMin - x : x >= room.xMax ? x - room.xMax + 1 : 0;
            int dz = z < room.yMin ? room.yMin - z : z >= room.yMax ? z - room.yMax + 1 : 0;
            return Mathf.Max(dx, dz);
        }

        static void ApplyClusters(UgWorld world, UgClusterDef[] clusters, List<Vector2Int> columns, int baseIndex, float ox, float oz)
        {
            if (clusters == null || columns.Count == 0) return;
            var values = new float[columns.Count];
            var sorted = new float[columns.Count];
            for (int c = 0; c < clusters.Length; c++)
            {
                var def = clusters[c];
                int index = world.data.MineralIndex(def.mineral);
                if (index < 0 || def.cover <= 0f) continue;
                float scale = Mathf.Max(2f, def.scale);
                float sx = ox + 131.7f * (c + 1);
                float sz = oz + 71.3f * (c + 1);
                for (int i = 0; i < columns.Count; i++)
                {
                    values[i] = Mathf.PerlinNoise(columns[i].x / scale + sx, columns[i].y / scale + sz);
                    sorted[i] = values[i];
                }
                Array.Sort(sorted);
                float threshold = sorted[Mathf.Clamp(Mathf.FloorToInt(columns.Count * (1f - def.cover)), 0, columns.Count - 1)];
                for (int i = 0; i < columns.Count; i++)
                {
                    if (values[i] < threshold) continue;
                    int x = columns[i].x;
                    int z = columns[i].y;
                    for (int y = 0; y < world.height; y++)
                    {
                        int current = world.layout[x, y, z];
                        if (current < 0 || current == world.wallIndex || current == world.farWallIndex) continue;
                        if (world.data.minerals[current].IsOre) continue;
                        world.layout[x, y, z] = index;
                    }
                }
            }
        }

        static void CarvePaths(UgWorld world, UgDef ug, System.Random rng, int baseIndex)
        {
            var zone = world.zone;
            var room = world.startRoom;
            var center = new Vector2(room.xMin + room.width * 0.5f, room.yMin + room.height * 0.5f);
            int count = Mathf.Max(1, ug.weakPaths);
            for (int i = 0; i < count; i++)
            {
                float baseAngle = Mathf.PI * 0.5f + i * Mathf.PI * 2f / count;
                float heading = baseAngle;
                var pos = center;
                var path = new List<Vector2Int>();
                for (int step = 0; step < 400; step++)
                {
                    heading += ((float)rng.NextDouble() - 0.5f) * 0.9f;
                    heading = Mathf.Lerp(heading, baseAngle, 0.18f);
                    pos += new Vector2(Mathf.Cos(heading), Mathf.Sin(heading));
                    int cx = Mathf.FloorToInt(pos.x);
                    int cz = Mathf.FloorToInt(pos.y);
                    if (cx < zone.xMin + 1 || cx >= zone.xMax - 1 || cz < zone.yMin + 1 || cz >= zone.yMax) break;
                    var cell = new Vector2Int(cx, cz);
                    if (path.Count == 0 || path[path.Count - 1] != cell) path.Add(cell);
                    for (int dx = 0; dx < ug.weakPathWidth; dx++)
                    {
                        for (int dz = 0; dz < ug.weakPathWidth; dz++)
                        {
                            int x = cx + dx;
                            int z = cz + dz;
                            if (!zone.Contains(new Vector2Int(x, z)) || room.Contains(new Vector2Int(x, z))) continue;
                            world.weakPath[x, z] = true;
                            for (int y = world.zoneFloor; y < world.zoneFloor + world.digHeight; y++)
                            {
                                int current = world.layout[x, y, z];
                                if (current >= 0 && !world.data.minerals[current].IsOre) world.layout[x, y, z] = baseIndex;
                            }
                        }
                    }
                }
                world.paths.Add(path);
            }
        }

        static void FillCavern(UgWorld world, UgCavernDef cav, System.Random rng, int[,] dist, float ox, float oz)
        {
            var data = world.data;
            int baseIndex = RequireMineral(data, cav.baseMineral);
            int w = world.width;
            int d = world.depth;
            int z1 = world.cavern.y;
            var columns = new List<Vector2Int>();
            for (int x = 0; x < w; x++)
            {
                for (int z = z1; z < d; z++)
                {
                    if (world.kind[x, z] != UgColumn.CavernRind) continue;
                    float v = (z - z1 + 0.5f) / cav.depth;
                    int g = world.ground[x, z];
                    int top = TopLimit(world, x, z);
                    bool far = world.farWallIndex >= 0 && v >= cav.farWallFrom;
                    float n = Mathf.PerlinNoise(x / 9f + oz, z / 9f + ox);
                    int tall = far ? top - g : Mathf.RoundToInt(Mathf.Lerp(cav.rindMin, cav.rindMax, n));
                    int limit = Mathf.Min(top, g + tall);
                    for (int y = g; y < limit; y++) world.layout[x, y, z] = far ? world.farWallIndex : baseIndex;
                    if (!far) columns.Add(new Vector2Int(x, z));
                }
            }

            var centers = new List<Vector2>();
            int guard = 0;
            while (centers.Count < cav.pillars && guard++ < 4000)
            {
                int x = rng.Next(0, w);
                int z = rng.Next(z1 + 12, d);
                if (world.kind[x, z] != UgColumn.CavernAir || dist[x, z] < cav.rind + 7) continue;
                var c = new Vector2(x + 0.5f, z + 0.5f);
                bool near = false;
                foreach (var other in centers) near |= (other - c).sqrMagnitude < 13f * 13f;
                if (near) continue;
                centers.Add(c);
                float radius = Mathf.Lerp(cav.pillarRadiusMin, cav.pillarRadiusMax, (float)rng.NextDouble());
                int tall = rng.Next(cav.pillarHeightMin, cav.pillarHeightMax + 1);
                int r = Mathf.CeilToInt(radius);
                for (int px = x - r; px <= x + r; px++)
                {
                    for (int pz = z - r; pz <= z + r; pz++)
                    {
                        if (px < 0 || pz < 0 || px >= w || pz >= d || world.kind[px, pz] != UgColumn.CavernAir) continue;
                        float k = new Vector2(px + 0.5f - c.x, pz + 0.5f - c.y).magnitude / radius;
                        if (k > 1f) continue;
                        int g = world.ground[px, pz];
                        int limit = Mathf.Min(TopLimit(world, px, pz), g + Mathf.Max(1, Mathf.RoundToInt(tall * (1f - 0.6f * k * k))));
                        for (int y = g; y < limit; y++) world.layout[px, y, pz] = baseIndex;
                        world.kind[px, pz] = UgColumn.CavernPillar;
                        columns.Add(new Vector2Int(px, pz));
                    }
                }
            }

            ApplyClusters(world, cav.clusters, columns, baseIndex, ox + 900f, oz + 900f);
            var cells = new List<Vector3Int>();
            foreach (var column in columns)
            {
                int g = world.ground[column.x, column.y];
                int top = cav.veinReach > 0 ? Mathf.Min(world.height, g + cav.veinReach) : world.height;
                for (int y = g; y < top; y++)
                {
                    if (world.layout[column.x, y, column.y] >= 0) cells.Add(new Vector3Int(column.x, y, column.y));
                }
            }
            PlaceVeins(world, cav.veins, cells, baseIndex, rng, true, 0, 0, cav.veinReach);
            PlaceShafts(world, cav, rng, dist);
        }

        static void PlaceShafts(UgWorld world, UgCavernDef cav, System.Random rng, int[,] dist)
        {
            if (cav.shafts <= 0) return;
            int z1 = world.cavern.y;
            float Radius() => Mathf.Lerp(cav.shaftRadiusMin, cav.shaftRadiusMax, (float)rng.NextDouble());
            world.shafts.Add(new Vector4(world.width * 0.5f, z1 + cav.depth * Mathf.Max(0.5f, cav.farWallFrom - 0.1f), cav.shaftRadiusMax, cav.shaftLight));
            int guard = 0;
            while (world.shafts.Count < cav.shafts && guard++ < 4000)
            {
                int x = rng.Next(0, world.width);
                int z = rng.Next(z1 + 10, world.depth);
                if (world.kind[x, z] != UgColumn.CavernAir || dist[x, z] < cav.rind + 4) continue;
                bool near = false;
                foreach (var other in world.shafts)
                {
                    float dx = other.x - x;
                    float dz = other.y - z;
                    near |= dx * dx + dz * dz < 20f * 20f;
                }
                if (near) continue;
                world.shafts.Add(new Vector4(x + 0.5f, z + 0.5f, Radius(), cav.shaftLight * (0.75f + 0.25f * (float)rng.NextDouble())));
            }
        }

        static void PlaceVeins(UgWorld world, UgVeinDef[] defs, List<Vector3Int> cells, int baseIndex, System.Random rng, bool inCavern, int nearRadius, int spacing, int reach)
        {
            if (defs == null || cells.Count == 0) return;
            var data = world.data;
            var frontier = new List<Vector3Int>();
            var offsets = SupportSolver.NeighborOffsets;
            var local = new List<Vector3Int>();
            foreach (var def in defs)
            {
                if (def.ores == null || def.ores.Length == 0) continue;
                int host = string.IsNullOrEmpty(def.host) ? baseIndex : data.MineralIndex(def.host);
                if (host < 0) continue;
                float total = 0f;
                foreach (var ore in def.ores) total += Mathf.Max(0f, ore.share);
                if (total <= 0f) continue;
                for (int k = 0; k < def.count; k++)
                {
                    bool near = k < def.nearStart && !inCavern;
                    Vector3Int center = default;
                    bool found = false;
                    for (int attempt = 0; attempt < 400 && !found; attempt++)
                    {
                        var c = cells[rng.Next(cells.Count)];
                        if (world.layout[c.x, c.y, c.z] != host) continue;
                        if (near && RoomDistance(world.startRoom, c.x, c.z) > nearRadius) continue;
                        bool crowded = false;
                        if (spacing > 0)
                        {
                            foreach (var vein in local)
                            {
                                if (Mathf.Abs(vein.x - c.x) < spacing && Mathf.Abs(vein.z - c.z) < spacing)
                                {
                                    crowded = true;
                                    break;
                                }
                            }
                        }
                        if (crowded) continue;
                        center = c;
                        found = true;
                    }
                    if (!found) continue;
                    local.Add(center);
                    var info = new UgVein { def = def.id, center = center, inCavern = inCavern };
                    int target = rng.Next(Mathf.Max(1, def.sizeMin), Mathf.Max(def.sizeMin, def.sizeMax) + 1);
                    frontier.Clear();
                    SetOre(world, def, total, center, rng, info);
                    frontier.Add(center);
                    int tries = 0;
                    while (info.cells.Count < target && frontier.Count > 0 && tries++ < target * 30)
                    {
                        var from = frontier[rng.Next(frontier.Count)];
                        var next = from + offsets[rng.Next(offsets.Count)];
                        if (!world.InBounds(next.x, next.y, next.z) || world.layout[next.x, next.y, next.z] != host) continue;
                        if (!inCavern && (!world.zone.Contains(new Vector2Int(next.x, next.z)) || RoomDistance(world.startRoom, next.x, next.z) < 2)) continue;
                        if (reach > 0 && next.y >= world.ground[next.x, next.z] + reach) continue;
                        SetOre(world, def, total, next, rng, info);
                        frontier.Add(next);
                    }
                    world.veins.Add(info);
                }
            }
        }

        static void SetOre(UgWorld world, UgVeinDef def, float total, Vector3Int cell, System.Random rng, UgVein info)
        {
            float roll = (float)rng.NextDouble() * total;
            string id = def.ores[def.ores.Length - 1].mineral;
            foreach (var ore in def.ores)
            {
                roll -= Mathf.Max(0f, ore.share);
                if (roll <= 0f)
                {
                    id = ore.mineral;
                    break;
                }
            }
            int index = world.data.MineralIndex(id);
            if (index < 0) return;
            if (!info.inCavern && world.weakPath[cell.x, cell.z] && world.data.minerals[index].hardness > 1) return;
            world.layout[cell.x, cell.y, cell.z] = index;
            info.cells.Add(cell);
        }

        static void BuildTraces(UgWorld world, UgDef ug)
        {
            float radius = ug.traceRadius;
            if (radius <= 0f) return;
            int r = Mathf.CeilToInt(radius);
            var best = new byte[world.width, world.height, world.depth];
            var minerals = world.data.minerals;
            for (int x = 0; x < world.width; x++)
            {
                for (int y = 0; y < world.height; y++)
                {
                    for (int z = 0; z < world.depth; z++)
                    {
                        int index = world.layout[x, y, z];
                        if (index < 0) continue;
                        if (!minerals[index].IsOre && index != world.wallIndex) continue;
                        for (int dx = -r; dx <= r; dx++)
                        {
                            for (int dy = -r; dy <= r; dy++)
                            {
                                for (int dz = -r; dz <= r; dz++)
                                {
                                    int nx = x + dx;
                                    int ny = y + dy;
                                    int nz = z + dz;
                                    if (!world.InBounds(nx, ny, nz)) continue;
                                    int other = world.layout[nx, ny, nz];
                                    if (other < 0 || other == world.wallIndex || other == world.farWallIndex || minerals[other].IsOre) continue;
                                    float dist = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                                    if (dist > radius) continue;
                                    byte score = (byte)(255 - Mathf.RoundToInt(dist * 40f));
                                    if (score <= best[nx, ny, nz]) continue;
                                    best[nx, ny, nz] = score;
                                    world.traceMineral[nx, ny, nz] = (sbyte)index;
                                    world.traceLevel[nx, ny, nz] = (byte)(dist <= 1.5f ? 2 : 1);
                                }
                            }
                        }
                    }
                }
            }
        }

        static int RequireMineral(BalanceData data, string id)
        {
            int index = data.MineralIndex(id);
            if (index < 0) throw new InvalidOperationException("광물 없음: " + id);
            return index;
        }

        public static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
