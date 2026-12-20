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

    public struct UgPocket
    {
        public Vector3Int cell;
        public string id;
        public string name;
        public float radius;
        public bool open;
        public PocketDef def;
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
        public int[,] surface;
        public bool[,] hole;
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
        public int zoneLimit;
        public int cavernLimit;
        public int surfaceDepth;
        public int plateIndex = -1;
        public Vector2Int pitCenter;
        public int pitRadius;
        public int plateTop;
        public Vector3Int heartCell = new Vector3Int(0, -1, 0);
        public int heartIndex = -1;
        public bool HasHeart => heartCell.y >= 0;
        public int wallIndex;
        public int farWallIndex;
        public Vector3 counterPosition;
        public Vector3 startSpawn;
        public float startYaw;
        public readonly List<UgVein> veins = new List<UgVein>();
        public readonly List<Vector3Int> geodes = new List<Vector3Int>();
        public readonly List<UgPocket> pockets = new List<UgPocket>();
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
            return y >= ground[x, z] && y < ceil[x, z] && layout[x, y, z] < 0;
        }

        public bool Standable(int x, int y, int z)
        {
            if (!IsSpace(x, y, z) || !IsSpace(x, y + 1, z)) return false;
            return y == ground[x, z] || layout[x, y - 1, z] >= 0;
        }

        public bool Passable(int x, int z)
        {
            if (x < 0 || z < 0 || x >= width || z >= depth || !open[x, z]) return false;
            return Standable(x, surface[x, z], z);
        }

        public bool SoftColumn(int x, int z)
        {
            if (x < 0 || z < 0 || x >= width || z >= depth || !open[x, z]) return false;
            int g = surface[x, z];
            if (kind[x, z] == UgColumn.Zone || kind[x, z] == UgColumn.Wall) g = zoneFloor;
            for (int y = g; y < g + 2 && y < height; y++)
            {
                int index = layout[x, y, z];
                if (index >= 0 && data.minerals[index].hardness > 1) return false;
            }
            return true;
        }

        public float DepthOf(float worldY)
        {
            return surfaceDepth + (zoneFloor * cellSize - worldY);
        }

        public float HeightOfDepth(float depthMeters)
        {
            return zoneFloor * cellSize - (depthMeters - surfaceDepth);
        }

        public float FloorAt(float worldX, float worldZ)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt(worldX / cellSize), 0, width - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt(worldZ / cellSize), 0, depth - 1);
            return surface[x, z] * cellSize;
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
            return new Vector3(wx, surface[x, z] * cellSize, wz);
        }
    }

    public static class UgLayout
    {
        public const int Revision = 5;
        const int Empty = RoomLayout.Empty;

        public static UgWorld Generate(BalanceData data, int seed = 0)
        {
            return Generate(data, data.underground, seed);
        }

        public static UgWorld Generate(BalanceData data, UgDef ug, int seed = 0)
        {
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
            int zoneFloor = Mathf.Max(ug.digDepth, Mathf.Max(0, cav.drop) + Mathf.Max(0, cav.digDepth));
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
                zoneLimit = zoneFloor - Mathf.Max(0, ug.digDepth),
                cavernLimit = zoneFloor - Mathf.Max(0, cav.drop) - Mathf.Max(0, cav.digDepth),
                surfaceDepth = ug.firstAreaDepth,
                layout = new int[w, h, d],
                ground = new int[w, d],
                ceil = new int[w, d],
                surface = new int[w, d],
                hole = new bool[w, d],
                open = new bool[w, d],
                kind = new UgColumn[w, d],
                weakPath = new bool[w, d],
                ceilCorner = new float[w + 1, d + 1],
                traceMineral = new sbyte[w, h, d],
                traceLevel = new byte[w, h, d],
                zone = new RectInt(zoneX, 0, ug.width, ug.depth),
                wallBand = new RectInt((w - Mathf.Min(w, cav.width)) / 2, wallZ0, Mathf.Min(w, cav.width), ug.wall.thickness),
                cavern = new RectInt(0, wallZ1, w, cav.depth),
                wallIndex = data.MineralIndex(ug.wall.mineral),
                farWallIndex = -1,
                plateIndex = data.MineralIndex(cav.plateMineral)
            };
            if (world.wallIndex < 0) throw new InvalidOperationException("강한 벽 광물 없음: " + ug.wall.mineral);
            int size = Mathf.Max(1, ug.startSize);
            int startX = zoneX + (ug.width - size) / 2;
            int startZ = Mathf.Max(2, wallZ0 - ug.wallDistance - size);
            world.startRoom = new RectInt(startX, startZ, size, size);

            var layout = world.layout;
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    for (int z = 0; z < d; z++) layout[x, y, z] = Empty;
                }
            }

            var dist = BuildColumns(world, cav, ox, oz);
            BuildHeights(world, cav, dist, ox, oz);
            FillZone(world, ug, rng, ox, oz);
            FillCavern(world, cav, rng, dist, ox, oz);
            CarveGeodes(world, ug, rng);
            CarvePockets(world, ug, rng);
            CarveHeart(world, cav);
            BuildTraces(world, ug);
            world.floorCorner = new float[w + 1, d + 1];
            for (int x = 0; x <= w; x++)
            {
                for (int z = 0; z <= d; z++) world.floorCorner[x, z] = world.surface[Mathf.Min(x, w - 1), Mathf.Min(z, d - 1)];
            }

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
                        inside[x, z] = u < edge && v < 0.985f;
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

        static float CavernFloor(UgWorld world, UgCavernDef cav, float x, float z, float ox, float oz)
        {
            int z1 = world.cavern.y;
            float scale = Mathf.Max(4f, cav.reliefScale);
            float fbm = 0.65f * Mathf.PerlinNoise(x / scale + ox, z / scale + oz) + 0.35f * Mathf.PerlinNoise(x * 2f / scale + oz, z * 2f / scale + ox);
            float run = Mathf.Clamp01((z - z1 - cav.slopeStart) / Mathf.Max(4f, cav.depth * cav.slopeEnd - cav.slopeStart));
            float slope = cav.drop * (1f - (1f - run) * (1f - run));
            float relief = cav.relief * Smooth(z1 + cav.slopeStart + 14f, z1 + cav.slopeStart + 34f, z) * (Mathf.Clamp01(fbm) - 0.4f);
            return Mathf.Max(world.cavernLimit + 2f, world.zoneFloor - slope + Mathf.Min(0f, relief) + Mathf.Max(0f, relief) * run);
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
                    float ceiling = world.zoneFloor + world.digHeight;
                    if (z > z1)
                    {
                        float floor = CavernFloor(world, cav, x, z, ox, oz);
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
                        float lift = Mathf.Max(floor + 6f, world.zoneFloor - (world.zoneFloor - floor) * 0.6f + clear);
                        ceiling = Mathf.Min(h, Mathf.Lerp(low, lift, Smooth(z1, z1 + 7f, z)));
                    }
                    world.ceilCorner[x, z] = ceiling;
                }
            }
            int pitZ = z1 + Mathf.RoundToInt(cav.depth * cav.pitAt);
            world.pitCenter = new Vector2Int(w / 2, pitZ);
            world.heartIndex = world.data.MineralIndex(cav.heartMineral);
            world.pitRadius = world.plateIndex >= 0 && world.heartIndex < 0 ? Mathf.Max(0, cav.pitRadius) : 0;
            world.plateTop = world.cavernLimit + Mathf.Max(1, cav.plateThickness);
            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < d; z++)
                {
                    if (!world.open[x, z])
                    {
                        world.ground[x, z] = h;
                        world.ceil[x, z] = h;
                        world.surface[x, z] = h;
                        continue;
                    }
                    var kind = world.kind[x, z];
                    float high = Mathf.Max(Mathf.Max(world.ceilCorner[x, z], world.ceilCorner[x + 1, z]), Mathf.Max(world.ceilCorner[x, z + 1], world.ceilCorner[x + 1, z + 1]));
                    if (kind == UgColumn.Zone || kind == UgColumn.Wall)
                    {
                        world.ground[x, z] = world.zoneLimit;
                        world.surface[x, z] = world.zoneFloor + world.digHeight;
                        world.ceil[x, z] = world.zoneFloor + world.digHeight;
                        continue;
                    }
                    world.ground[x, z] = world.cavernLimit;
                    int top = Mathf.Clamp(Mathf.RoundToInt(CavernFloor(world, cav, x + 0.5f, z + 0.5f, ox, oz)), world.cavernLimit + 1, world.zoneFloor);
                    if (z < z1 + 3) top = world.zoneFloor;
                    float pit = new Vector2(x + 0.5f - world.pitCenter.x, z + 0.5f - world.pitCenter.y).magnitude;
                    if (world.pitRadius > 0 && pit <= world.pitRadius)
                    {
                        top = world.plateTop;
                        world.hole[x, z] = true;
                    }
                    world.surface[x, z] = top;
                    world.ceil[x, z] = Mathf.Clamp(Mathf.CeilToInt(high - 0.001f), top + 3, h);
                }
            }
            if (world.startRoom.width > 0)
            {
                var room = world.startRoom;
                for (int x = room.xMin; x < room.xMax; x++)
                {
                    for (int z = room.yMin; z < room.yMax; z++) world.surface[x, z] = world.zoneFloor;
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
            int top = world.zoneFloor + world.digHeight;
            for (int x = zone.xMin; x < zone.xMax; x++)
            {
                for (int z = zone.yMin; z < zone.yMax; z++)
                {
                    bool inRoom = room.Contains(new Vector2Int(x, z));
                    for (int y = world.zoneLimit; y < top; y++) world.layout[x, y, z] = inRoom && y >= world.zoneFloor ? Empty : baseIndex;
                }
            }
            var band = world.wallBand;
            for (int x = band.xMin; x < band.xMax; x++)
            {
                for (int z = band.yMin; z < band.yMax; z++)
                {
                    for (int y = world.zoneLimit; y < top; y++) world.layout[x, y, z] = world.wallIndex;
                }
            }

            var columns = new List<Vector2Int>();
            for (int x = zone.xMin; x < zone.xMax; x++)
            {
                for (int z = zone.yMin; z < zone.yMax; z++) columns.Add(new Vector2Int(x, z));
            }
            ApplyClusters(world, ug.clusters, columns, baseIndex, ox, oz, world.zoneLimit, top, world.zoneFloor, Mathf.Max(1, ug.digDepth), ug.softRadius);
            CarvePaths(world, ug, rng, baseIndex);
            PlaceGuide(world, ug, rng, baseIndex);
            PlaceVeins(world, ug.veins, baseIndex, rng, false, ug.nearStartRadius, 5);
        }

        static int RoomDistance(RectInt room, int x, int z)
        {
            int dx = x < room.xMin ? room.xMin - x : x >= room.xMax ? x - room.xMax + 1 : 0;
            int dz = z < room.yMin ? room.yMin - z : z >= room.yMax ? z - room.yMax + 1 : 0;
            return Mathf.Max(dx, dz);
        }

        static void ApplyClusters(UgWorld world, UgClusterDef[] clusters, List<Vector2Int> columns, int baseIndex, float ox, float oz, int y0, int y1, int topLevel, int range, int softRadius)
        {
            if (clusters == null || columns.Count == 0) return;
            var sorted = new float[columns.Count];
            for (int c = 0; c < clusters.Length; c++)
            {
                var def = clusters[c];
                int index = world.data.MineralIndex(def.mineral);
                if (index < 0 || def.cover <= 0f) continue;
                float scale = Mathf.Max(2f, def.scale);
                float sx = ox + 131.7f * (c + 1);
                float sz = oz + 71.3f * (c + 1);
                for (int i = 0; i < columns.Count; i++) sorted[i] = Mathf.PerlinNoise(columns[i].x / scale + sx, columns[i].y / scale + sz);
                Array.Sort(sorted);
                float threshold = sorted[Mathf.Clamp(Mathf.FloorToInt(columns.Count * (1f - def.cover)), 0, columns.Count - 1)];
                for (int i = 0; i < columns.Count; i++)
                {
                    int x = columns[i].x;
                    int z = columns[i].y;
                    bool soft = softRadius > 0 && RoomDistance(world.startRoom, x, z) <= softRadius;
                    int yEnd = Mathf.Min(y1, world.height);
                    for (int y = Mathf.Max(0, y0); y < yEnd; y++)
                    {
                        int current = world.layout[x, y, z];
                        if (current != baseIndex) continue;
                        float dep = Mathf.Clamp01((topLevel - y) / (float)range);
                        if (dep < def.depthFrom) continue;
                        if (soft && y >= topLevel - 3) continue;
                        float value = Mathf.PerlinNoise(x / scale + sx + y * 0.13f, z / scale + sz - y * 0.09f) + def.depthBias * dep;
                        if (value >= threshold) world.layout[x, y, z] = index;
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
                float wander = i == 0 ? 0.35f : 0.9f;
                var pos = center;
                var path = new List<Vector2Int>();
                for (int step = 0; step < 400; step++)
                {
                    heading += ((float)rng.NextDouble() - 0.5f) * wander;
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

        static void PlaceGuide(UgWorld world, UgDef ug, System.Random rng, int baseIndex)
        {
            if (string.IsNullOrEmpty(ug.guideVein) || world.paths.Count == 0) return;
            UgVeinDef def = null;
            foreach (var v in ug.veins)
            {
                if (v.id == ug.guideVein) def = v;
            }
            var path = world.paths[0];
            if (def == null || def.ores == null || def.ores.Length == 0 || path.Count == 0) return;
            var at = path[Mathf.Clamp(ug.guideDistance, 0, path.Count - 1)];
            var info = new UgVein { def = def.id, center = new Vector3Int(at.x, world.zoneFloor + 1, at.y), inCavern = false };
            int index = world.data.MineralIndex(def.ores[0].mineral);
            if (index < 0) return;
            for (int i = 0; i < path.Count && info.cells.Count < ug.guideSize; i++)
            {
                var c = path[i];
                if (Mathf.Abs(i - ug.guideDistance) > 2) continue;
                for (int y = world.zoneFloor; y < world.zoneFloor + 3 && info.cells.Count < ug.guideSize; y++)
                {
                    if (world.layout[c.x, y, c.y] != baseIndex) continue;
                    world.layout[c.x, y, c.y] = index;
                    info.cells.Add(new Vector3Int(c.x, y, c.y));
                }
            }
            if (info.cells.Count > 0) world.veins.Add(info);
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
                    var kind = world.kind[x, z];
                    if (kind != UgColumn.CavernRind && kind != UgColumn.CavernAir) continue;
                    int g = world.surface[x, z];
                    bool pit = world.hole[x, z];
                    for (int y = world.cavernLimit; y < g; y++) world.layout[x, y, z] = pit ? world.plateIndex : baseIndex;
                    columns.Add(new Vector2Int(x, z));
                    if (kind != UgColumn.CavernRind) continue;
                    int top = TopLimit(world, x, z);
                    float n = Mathf.PerlinNoise(x / 9f + oz, z / 9f + ox);
                    int tall = Mathf.RoundToInt(Mathf.Lerp(cav.rindMin, cav.rindMax, n));
                    int limit = Mathf.Min(top, g + tall);
                    for (int y = g; y < limit; y++) world.layout[x, y, z] = baseIndex;
                    world.surface[x, z] = Mathf.Max(g, limit);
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
                if ((c - new Vector2(world.pitCenter.x, world.pitCenter.y)).magnitude < world.pitRadius + 8f) continue;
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
                        if (px < 0 || pz < 0 || px >= w || pz >= d || world.kind[px, pz] != UgColumn.CavernAir || world.hole[px, pz]) continue;
                        float k = new Vector2(px + 0.5f - c.x, pz + 0.5f - c.y).magnitude / radius;
                        if (k > 1f) continue;
                        int g = world.surface[px, pz];
                        int limit = Mathf.Min(TopLimit(world, px, pz), g + Mathf.Max(1, Mathf.RoundToInt(tall * (1f - 0.6f * k * k))));
                        for (int y = g; y < limit; y++) world.layout[px, y, pz] = baseIndex;
                        world.surface[px, pz] = Mathf.Max(g, limit);
                        world.kind[px, pz] = UgColumn.CavernPillar;
                    }
                }
            }

            int range = Mathf.Max(1, world.zoneFloor - world.cavernLimit);
            ApplyClusters(world, cav.clusters, columns, baseIndex, ox + 900f, oz + 900f, world.cavernLimit, world.height, world.zoneFloor, range, 0);
            PlaceVeins(world, cav.veins, baseIndex, rng, true, 0, 0);
            PlaceShafts(world, cav, rng, dist);
        }

        static void PlaceShafts(UgWorld world, UgCavernDef cav, System.Random rng, int[,] dist)
        {
            if (cav.shafts <= 0) return;
            int z1 = world.cavern.y;
            float Radius() => Mathf.Lerp(cav.shaftRadiusMin, cav.shaftRadiusMax, (float)rng.NextDouble());
            world.shafts.Add(new Vector4(world.pitCenter.x, world.pitCenter.y, cav.shaftRadiusMax, cav.shaftLight));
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

        static void CarvePockets(UgWorld world, UgDef ug, System.Random rng)
        {
            if (ug.pockets == null) return;
            foreach (var def in ug.pockets)
            {
                if (def == null || def.count <= 0 || string.IsNullOrEmpty(def.mineral)) continue;
                int ore = RequireMineral(world.data, def.mineral);
                float r = Mathf.Max(1f, def.radius);
                int ri = Mathf.CeilToInt(r) + 1;
                if (def.where == "shaft")
                {
                    for (int i = 1; i < world.shafts.Count && i <= def.count; i++)
                    {
                        int cx = Mathf.FloorToInt(world.shafts[i].x);
                        int cz = Mathf.FloorToInt(world.shafts[i].y);
                        if (cx < 0 || cz < 0 || cx >= world.width || cz >= world.depth) continue;
                        bool any = false;
                        for (int dx = -ri; dx <= ri; dx++)
                        {
                            for (int dz = -ri; dz <= ri; dz++)
                            {
                                int x = cx + dx;
                                int z = cz + dz;
                                if (x < 0 || z < 0 || x >= world.width || z >= world.depth || dx * dx + dz * dz > r * r) continue;
                                if (world.kind[x, z] != UgColumn.CavernAir || world.hole[x, z]) continue;
                                int top = world.surface[x, z];
                                for (int y = top - 1; y >= top - 2 && y > world.cavernLimit; y--)
                                {
                                    if (!world.InBounds(x, y, z) || world.layout[x, y, z] < 0 || rng.NextDouble() >= def.fill) continue;
                                    world.layout[x, y, z] = ore;
                                    any = true;
                                }
                            }
                        }
                        if (any) world.pockets.Add(new UgPocket { cell = new Vector3Int(cx, world.surface[cx, cz], cz), id = def.id, name = def.name, radius = r, open = true, def = def });
                    }
                    continue;
                }
                bool inCavern = def.where == "cavern";
                int placed = 0;
                int tries = 0;
                while (placed < def.count && tries++ < def.count * 80)
                {
                    int x;
                    int y;
                    int z;
                    if (inCavern)
                    {
                        if (world.width - ri - 1 <= ri + 1 || world.depth - ri - 1 <= world.cavern.y + ri + 4) break;
                        bool close = placed < def.near && tries < def.count * 40;
                        x = rng.Next(ri + 1, world.width - ri - 1);
                        z = rng.Next(world.cavern.y + ri + 4, world.depth - ri - 1);
                        if (close)
                        {
                            x = Mathf.Clamp(world.wallBand.xMin + world.wallBand.width / 2 + rng.Next(-10, 11), ri + 1, world.width - ri - 2);
                            z = Mathf.Clamp(world.cavern.y + ri + 4 + rng.Next(0, 11), world.cavern.y + ri + 4, world.depth - ri - 2);
                        }
                        if (world.kind[x, z] != UgColumn.CavernAir || world.hole[x, z]) continue;
                        int top = world.surface[x, z] - ri - 1;
                        int bottom = world.cavernLimit + ri + 1;
                        if (top <= bottom) continue;
                        y = close ? Mathf.Max(bottom, top - 1 - rng.Next(0, 3)) : rng.Next(bottom, top);
                        float px = x - world.pitCenter.x;
                        float pz = z - world.pitCenter.y;
                        if (px * px + pz * pz < (world.pitRadius + ri + 3) * (world.pitRadius + ri + 3)) continue;
                    }
                    else
                    {
                        if (world.zone.xMax - ri - 2 <= world.zone.xMin + ri + 2 || world.wallBand.yMin - ri - 2 <= world.zone.yMin + ri + 2 || world.zoneFloor - ri - 2 <= world.zoneLimit + ri + 1) break;
                        x = rng.Next(world.zone.xMin + ri + 2, world.zone.xMax - ri - 2);
                        z = rng.Next(world.zone.yMin + ri + 2, world.wallBand.yMin - ri - 2);
                        y = rng.Next(world.zoneLimit + ri + 1, world.zoneFloor - ri - 2);
                        if (placed < def.near && tries < def.count * 40)
                        {
                            x = Mathf.Clamp(world.startRoom.xMin + world.startRoom.width / 2 + rng.Next(-12, 13), world.zone.xMin + ri + 2, world.zone.xMax - ri - 3);
                            z = Mathf.Clamp(world.startRoom.yMin + world.startRoom.height / 2 + rng.Next(-12, 13), world.zone.yMin + ri + 2, world.wallBand.yMin - ri - 3);
                            y = Mathf.Max(world.zoneLimit + ri + 1, world.zoneFloor - ri - 2 - rng.Next(0, 5));
                        }
                        if (RoomDistance(world.startRoom, x, z) < ri + 4) continue;
                    }
                    var center = new Vector3Int(x, y, z);
                    bool near = false;
                    foreach (var other in world.pockets) near |= (other.cell - center).sqrMagnitude < 10 * 10;
                    foreach (var other in world.geodes) near |= (other - center).sqrMagnitude < 14 * 14;
                    if (near) continue;
                    for (int dx = -ri; dx <= ri; dx++)
                    {
                        for (int dy = -ri; dy <= ri; dy++)
                        {
                            for (int dz = -ri; dz <= ri; dz++)
                            {
                                int cx = x + dx;
                                int cy = y + dy;
                                int cz = z + dz;
                                if (!world.InBounds(cx, cy, cz) || world.layout[cx, cy, cz] < 0 || world.hole[cx, cz]) continue;
                                var kind = world.kind[cx, cz];
                                if (inCavern ? kind != UgColumn.CavernAir && kind != UgColumn.CavernRind : kind != UgColumn.Zone) continue;
                                float d = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                                if (d <= r) world.layout[cx, cy, cz] = def.hollow ? Empty : ore;
                                else if (d <= r + 1.2f && rng.NextDouble() < def.fill) world.layout[cx, cy, cz] = ore;
                            }
                        }
                    }
                    world.pockets.Add(new UgPocket { cell = center, id = def.id, name = def.name, radius = r, open = def.hollow, def = def });
                    placed++;
                }
            }
        }

        static void CarveGeodes(UgWorld world, UgDef ug, System.Random rng)
        {
            if (ug.geodes <= 0) return;
            float r = Mathf.Max(2f, ug.geodeRadius);
            int ri = Mathf.CeilToInt(r);
            int h = Mathf.Max(3, ug.geodeHeight);
            int tries = 0;
            while (world.geodes.Count < ug.geodes && tries++ < 600)
            {
                int x = rng.Next(world.zone.xMin + ri + 2, world.zone.xMax - ri - 2);
                int z = rng.Next(world.zone.yMin + ri + 2, world.wallBand.yMin - ri - 2);
                int y = rng.Next(world.zoneLimit + 2, world.zoneFloor - h - 2);
                if (world.geodes.Count == 0 && tries < 200)
                {
                    x = Mathf.Clamp(world.startRoom.xMin + world.startRoom.width / 2 + rng.Next(-14, 15), world.zone.xMin + ri + 2, world.zone.xMax - ri - 3);
                    z = Mathf.Clamp(world.startRoom.yMin + world.startRoom.height / 2 + rng.Next(-14, 15), world.zone.yMin + ri + 2, world.wallBand.yMin - ri - 3);
                    y = Mathf.Max(world.zoneLimit + 2, world.zoneFloor - h - 2 - rng.Next(0, 4));
                }
                if (RoomDistance(world.startRoom, x, z) < ri + 5) continue;
                bool near = false;
                foreach (var other in world.geodes) near |= (other - new Vector3Int(x, y, z)).sqrMagnitude < 18 * 18;
                if (near) continue;
                for (int dx = -ri; dx <= ri; dx++)
                {
                    for (int dz = -ri; dz <= ri; dz++)
                    {
                        float d = Mathf.Sqrt(dx * dx + dz * dz) / r;
                        if (d > 1f) continue;
                        int top = Mathf.Max(2, Mathf.RoundToInt(h * Mathf.Sqrt(1f - d * d * 0.8f)));
                        for (int dy = 0; dy < top; dy++)
                        {
                            if (world.InBounds(x + dx, y + dy, z + dz) && world.kind[x + dx, z + dz] == UgColumn.Zone) world.layout[x + dx, y + dy, z + dz] = -1;
                        }
                    }
                }
                world.geodes.Add(new Vector3Int(x, y, z));
            }
        }

        static void CarveHeart(UgWorld world, UgCavernDef cav)
        {
            if (world.heartIndex < 0) return;
            int cx = world.pitCenter.x;
            int cz = world.pitCenter.y;
            int r = Mathf.Max(2, cav.pitRadius);
            int low = world.cavernLimit;
            int roomTop = low + 4;
            int shell = Mathf.Max(1, cav.plateThickness);
            for (int x = cx - r - shell; x <= cx + r + shell; x++)
            {
                for (int z = cz - r - shell; z <= cz + r + shell; z++)
                {
                    if (x < 0 || z < 0 || x >= world.width || z >= world.depth || world.kind[x, z] != UgColumn.CavernAir) continue;
                    float dist = new Vector2(x - cx, z - cz).magnitude;
                    if (dist > r + shell + 0.5f) continue;
                    bool inside = dist <= r + 0.5f;
                    int top = Mathf.Min(world.surface[x, z], roomTop + shell);
                    for (int y = low; y < top; y++)
                    {
                        if (inside && y < roomTop) world.layout[x, y, z] = -1;
                        else if (world.plateIndex >= 0) world.layout[x, y, z] = world.plateIndex;
                    }
                }
            }
            world.heartCell = new Vector3Int(cx, low, cz);
            world.layout[cx, low, cz] = world.heartIndex;
        }

        static void PlaceVeins(UgWorld world, UgVeinDef[] defs, int baseIndex, System.Random rng, bool inCavern, int nearRadius, int spacing)
        {
            if (defs == null) return;
            var data = world.data;
            var frontier = new List<Vector3Int>();
            var offsets = SupportSolver.NeighborOffsets;
            var local = new List<Vector3Int>();
            var area = inCavern ? world.cavern : world.zone;
            int limit = inCavern ? world.cavernLimit : world.zoneLimit;
            int total = Mathf.Max(1, world.zoneFloor - limit);
            foreach (var def in defs)
            {
                if (def.ores == null || def.ores.Length == 0) continue;
                int host = string.IsNullOrEmpty(def.host) ? baseIndex : data.MineralIndex(def.host);
                if (host < 0) continue;
                float share = 0f;
                foreach (var ore in def.ores) share += Mathf.Max(0f, ore.share);
                if (share <= 0f) continue;
                int yLow = def.depthMax > 0 ? Mathf.Max(limit, world.zoneFloor - def.depthMax) : limit;
                int yHigh = Mathf.Min(world.height, world.zoneFloor - def.depthMin + (def.depthMin > 0 ? 0 : (inCavern ? world.height : world.digHeight)));
                if (yHigh <= yLow) continue;
                for (int k = 0; k < def.count; k++)
                {
                    bool near = k < def.nearStart && !inCavern;
                    Vector3Int center = default;
                    bool found = false;
                    for (int attempt = 0; attempt < 600 && !found; attempt++)
                    {
                        var c = new Vector3Int(rng.Next(area.xMin, area.xMax), 0, rng.Next(area.yMin, area.yMax));
                        if (near)
                        {
                            c.x = world.startRoom.xMin + rng.Next(-nearRadius, world.startRoom.width + nearRadius);
                            c.z = world.startRoom.yMin + rng.Next(-nearRadius, world.startRoom.height + nearRadius);
                            c.y = world.zoneFloor + rng.Next(-2, world.digHeight);
                            if (!world.zone.Contains(new Vector2Int(c.x, c.z))) continue;
                        }
                        else
                        {
                            c.y = rng.Next(yLow, yHigh);
                        }
                        if (!world.InBounds(c.x, c.y, c.z) || world.layout[c.x, c.y, c.z] != host) continue;
                        if (!inCavern && RoomDistance(world.startRoom, c.x, c.z) < 2) continue;
                        bool crowded = false;
                        if (spacing > 0)
                        {
                            foreach (var vein in local)
                            {
                                if (Mathf.Abs(vein.x - c.x) < spacing && Mathf.Abs(vein.z - c.z) < spacing && Mathf.Abs(vein.y - c.y) < spacing)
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
                    SetOre(world, def, share, center, rng, info);
                    frontier.Add(center);
                    int tries = 0;
                    while (info.cells.Count < target && frontier.Count > 0 && tries++ < target * 30)
                    {
                        var from = frontier[rng.Next(frontier.Count)];
                        var next = from + offsets[rng.Next(offsets.Count)];
                        if (!world.InBounds(next.x, next.y, next.z) || world.layout[next.x, next.y, next.z] != host) continue;
                        if (!inCavern && (!world.zone.Contains(new Vector2Int(next.x, next.z)) || RoomDistance(world.startRoom, next.x, next.z) < 2)) continue;
                        SetOre(world, def, share, next, rng, info);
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
            if (!info.inCavern && cell.y >= world.zoneFloor && world.weakPath[cell.x, cell.z] && world.data.minerals[index].hardness > 1) return;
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
            var layout = world.layout;
            for (int x = 0; x < world.width; x++)
            {
                for (int z = 0; z < world.depth; z++)
                {
                    if (!world.open[x, z]) continue;
                    int y1 = Mathf.Min(world.height, world.ceil[x, z]);
                    for (int y = world.ground[x, z]; y < y1; y++)
                    {
                        int index = layout[x, y, z];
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
                                    int other = layout[nx, ny, nz];
                                    if (other < 0 || other == world.wallIndex || other == world.plateIndex || minerals[other].IsOre) continue;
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
