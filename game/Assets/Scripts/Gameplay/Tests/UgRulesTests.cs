using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Gameplay.Tests
{
    public class UgRulesTests
    {
        static BalanceData Data()
        {
            return BalanceData.LoadUg();
        }

        static IEnumerable<int> Seeds()
        {
            for (int seed = 1; seed <= 20; seed++) yield return seed;
        }

        static bool[,] SoftReach(UgWorld world)
        {
            var reach = new bool[world.width, world.depth];
            var queue = new Queue<Vector2Int>();
            var room = world.startRoom;
            for (int x = room.xMin; x < room.xMax; x++)
            {
                for (int z = room.yMin; z < room.yMax; z++)
                {
                    reach[x, z] = true;
                    queue.Enqueue(new Vector2Int(x, z));
                }
            }
            var steps = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (var s in steps)
                {
                    int x = c.x + s.x;
                    int z = c.y + s.y;
                    if (!world.zone.Contains(new Vector2Int(x, z)) || reach[x, z] || !world.SoftColumn(x, z)) continue;
                    reach[x, z] = true;
                    queue.Enqueue(new Vector2Int(x, z));
                }
            }
            return reach;
        }

        [Test]
        public void SameSeedGivesSameWorld()
        {
            var data = Data();
            var a = UgLayout.Generate(data, 5);
            var b = UgLayout.Generate(data, 5);
            var c = UgLayout.Generate(data, 6);
            Assert.AreEqual(a.layout, b.layout);
            Assert.AreEqual(a.traceLevel, b.traceLevel);
            Assert.AreEqual(a.floorCorner, b.floorCorner);
            Assert.AreNotEqual(a.layout, c.layout);
        }

        [Test]
        public void StartRoomIsSmallEmptyAndHasCounter()
        {
            var data = Data();
            var ug = data.underground;
            foreach (int seed in Seeds())
            {
                var world = UgLayout.Generate(data, seed);
                var room = world.startRoom;
                Assert.AreEqual(ug.startSize, room.width);
                Assert.AreEqual(ug.startSize, room.height);
                Assert.AreEqual(4, world.digHeight);
                for (int x = room.xMin - 1; x <= room.xMax; x++)
                {
                    for (int z = room.yMin - 1; z <= room.yMax; z++)
                    {
                        bool inside = room.Contains(new Vector2Int(x, z));
                        for (int y = 0; y < world.digHeight; y++)
                        {
                            Assert.AreEqual(inside, world.layout[x, world.zoneFloor + y, z] < 0, "seed " + seed + " cell " + x + "," + y + "," + z);
                        }
                        Assert.AreEqual(world.zoneFloor, world.ground[x, z]);
                        Assert.AreEqual(world.zoneFloor + world.digHeight, world.ceil[x, z]);
                    }
                }
                int cx = Mathf.FloorToInt(world.counterPosition.x);
                int cz = Mathf.FloorToInt(world.counterPosition.z);
                Assert.IsTrue(room.Contains(new Vector2Int(cx, cz)));
                Assert.AreEqual(ug.wallDistance, world.wallBand.yMin - room.yMax);
                Assert.AreEqual(world.zoneFloor * world.cellSize, world.counterPosition.y, 0.001f);
                Assert.GreaterOrEqual(world.zone.width, 100, "first zone width");
                Assert.GreaterOrEqual(world.zone.height, 100, "first zone depth");
            }
        }

        [Test]
        public void WeakRockRoutesLeaveTheStartRoomInSeveralDirections()
        {
            var data = Data();
            var ug = data.underground;
            foreach (int seed in Seeds())
            {
                var world = UgLayout.Generate(data, seed);
                var reach = SoftReach(world);
                Assert.AreEqual(ug.weakPaths, world.paths.Count);
                int longPaths = 0;
                foreach (var path in world.paths)
                {
                    Assert.Greater(path.Count, 0);
                    var end = path[path.Count - 1];
                    Assert.IsTrue(reach[end.x, end.y], "seed " + seed + " path end not reachable through weak rock");
                    if (path.Count >= ug.weakPathMinLength) longPaths++;
                }
                Assert.GreaterOrEqual(longPaths, ug.weakPaths - 2, "seed " + seed);
                bool touchesWall = false;
                for (int x = world.wallBand.xMin; x < world.wallBand.xMax; x++) touchesWall |= reach[x, world.wallBand.yMin - 1];
                Assert.IsTrue(touchesWall, "seed " + seed + " weak rock does not lead to the strong wall");
                int count = 0;
                foreach (bool r in reach)
                {
                    if (r) count++;
                }
                Assert.Greater(count, world.zone.width * world.zone.height / 4, "seed " + seed + " weak area too small");
            }
        }

        [Test]
        public void VeinsAreSparseAndNoneIsALeadToTheWall()
        {
            var data = Data();
            foreach (int seed in Seeds())
            {
                var world = UgLayout.Generate(data, seed);
                int count = 0;
                foreach (var vein in world.veins)
                {
                    if (!vein.inCavern) count++;
                }
                float per100 = count * 100f / (world.zone.width * world.zone.height);
                Assert.Greater(per100, 0.4f, "seed " + seed + " too few veins");
                Assert.Less(per100, 0.85f, "seed " + seed + " veins denser than half of the first build (1.41 per 100 m2)");
            }
        }

        [Test]
        public void HardRockIsClusteredNotRingedByDistance()
        {
            var data = Data();
            foreach (int seed in Seeds())
            {
                var world = UgLayout.Generate(data, seed);
                int hard = 0;
                int sameNeighbor = 0;
                int hardNear = 0;
                int softFar = 0;
                var room = world.startRoom;
                for (int x = world.zone.xMin + 1; x < world.zone.xMax - 1; x++)
                {
                    for (int z = world.zone.yMin + 1; z < world.zone.yMax - 1; z++)
                    {
                        var m = world.MineralAt(x, world.zoneFloor, z);
                        if (m == null) continue;
                        float dist = new Vector2(x - room.center.x, z - room.center.y).magnitude;
                        if (m.hardness > 1 && !m.IsOre)
                        {
                            hard++;
                            var n = world.MineralAt(x + 1, world.zoneFloor, z);
                            if (n != null && n.hardness > 1) sameNeighbor++;
                            if (dist < 16f) hardNear++;
                        }
                        else if (dist > 28f)
                        {
                            softFar++;
                        }
                    }
                }
                Assert.Greater(hard, 300, "seed " + seed);
                Assert.Greater(sameNeighbor / (float)hard, 0.7f, "seed " + seed + " hard rock not clustered");
                Assert.Greater(hardNear, 10, "seed " + seed + " no hard rock near start");
                Assert.Greater(softFar, 400, "seed " + seed + " no weak rock far from start");
            }
        }

        [Test]
        public void StrongWallIsOnOneSideOnlyAndNeedsItsGrade()
        {
            var data = Data();
            var ug = data.underground;
            var gate = data.FindMineral(ug.wall.mineral);
            var progress = new Progression(data, new Bag());
            int needed = 0;
            for (int tier = 1; tier <= progress.MaxTier("pickaxe"); tier++)
            {
                if (MiningRules.CanBreak(progress.FindTool("pickaxe", tier).grade, gate.hardness))
                {
                    needed = tier;
                    break;
                }
            }
            Assert.Greater(needed, 1, "starting pickaxe must bounce off the strong wall");
            foreach (int seed in Seeds())
            {
                var world = UgLayout.Generate(data, seed);
                var band = world.wallBand;
                Assert.AreEqual(ug.cavern.width, band.width);
                for (int x = 0; x < world.width; x++)
                {
                    if (x >= band.xMin && x < band.xMax) continue;
                    for (int z = band.yMin; z < band.yMax + 2; z++) Assert.IsFalse(world.open[x, z], "seed " + seed + " open beside the wall at " + x + "," + z);
                }
                Assert.AreEqual(ug.wall.thickness, band.height);
                Assert.AreEqual(world.zone.yMax, band.yMin);
                for (int x = band.xMin; x < band.xMax; x++)
                {
                    for (int z = band.yMin; z < band.yMax; z++)
                    {
                        for (int y = 0; y < world.digHeight; y++) Assert.AreEqual(world.wallIndex, world.layout[x, world.zoneFloor + y, z]);
                    }
                    Assert.IsTrue(world.Passable(x, band.yMax), "seed " + seed + " cavern not open behind wall at x " + x);
                }
                for (int i = 0; i < world.zone.width; i++)
                {
                    if (world.zone.xMin > 0) Assert.IsFalse(world.open[world.zone.xMin - 1, i]);
                    if (world.zone.xMax < world.width) Assert.IsFalse(world.open[world.zone.xMax, i]);
                }
                for (int x = 0; x < world.width; x++)
                {
                    for (int z = 0; z < world.zone.yMax; z++)
                    {
                        for (int y = world.zoneFloor; y < world.zoneFloor + world.digHeight; y++)
                        {
                            if (world.layout[x, y, z] == world.wallIndex) Assert.Fail("seed " + seed + " strong wall inside the first zone at " + x + "," + z);
                        }
                    }
                }
            }
        }

        [Test]
        public void TracesPointAtNearbyOre()
        {
            var data = Data();
            float radius = data.underground.traceRadius;
            int r = Mathf.CeilToInt(radius);
            var world = UgLayout.Generate(data, 3);
            int traced = 0;
            for (int x = 0; x < world.width; x++)
            {
                for (int y = 0; y < world.height; y++)
                {
                    for (int z = 0; z < world.depth; z++)
                    {
                        var m = world.MineralAt(x, y, z);
                        if (m == null) continue;
                        var trace = world.TraceAt(x, y, z);
                        if (m.IsOre)
                        {
                            Assert.IsNull(trace);
                            foreach (var o in SupportSolver.NeighborOffsets)
                            {
                                var n = world.MineralAt(x + o.x, y + o.y, z + o.z);
                                if (n == null || n.IsOre || n.id == data.underground.wall.mineral || n.id == data.underground.cavern.farWallMineral) continue;
                                Assert.IsNotNull(world.TraceAt(x + o.x, y + o.y, z + o.z), "rock next to ore has no trace");
                            }
                            continue;
                        }
                        if (trace == null) continue;
                        traced++;
                        bool found = false;
                        for (int dx = -r; dx <= r && !found; dx++)
                        {
                            for (int dy = -r; dy <= r && !found; dy++)
                            {
                                for (int dz = -r; dz <= r && !found; dz++)
                                {
                                    if (Mathf.Sqrt(dx * dx + dy * dy + dz * dz) > radius) continue;
                                    var n = world.MineralAt(x + dx, y + dy, z + dz);
                                    found = n != null && n.id == trace.id;
                                }
                            }
                        }
                        Assert.IsTrue(found, "trace without ore in range at " + x + "," + y + "," + z);
                    }
                }
            }
            Assert.Greater(traced, 500);
        }

        [Test]
        public void CavernIsHugeOpenAndShowsTierTwoOre()
        {
            var data = Data();
            var cav = data.underground.cavern;
            foreach (int seed in Seeds())
            {
                var world = UgLayout.Generate(data, seed);
                int air = 0;
                int exposedTier2 = 0;
                int farWall = 0;
                float highest = 0f;
                float floorMin = float.MaxValue;
                float floorMax = float.MinValue;
                for (int x = 0; x < world.width; x++)
                {
                    for (int z = world.cavern.yMin; z < world.depth; z++)
                    {
                        if (world.kind[x, z] == UgColumn.CavernAir)
                        {
                            air++;
                            float clear = world.ceilCorner[x, z] - world.floorCorner[x, z];
                            Assert.GreaterOrEqual(clear, world.digHeight - 0.01f, "seed " + seed + " low ceiling at " + x + "," + z);
                            highest = Mathf.Max(highest, clear);
                            floorMin = Mathf.Min(floorMin, world.floorCorner[x, z]);
                            floorMax = Mathf.Max(floorMax, world.floorCorner[x, z]);
                        }
                        for (int y = 0; y < world.height; y++)
                        {
                            var m = world.MineralAt(x, y, z);
                            if (m == null) continue;
                            if (m.id == cav.farWallMineral) farWall++;
                            if (m.tier != 2) continue;
                            bool exposed = false;
                            foreach (var o in SupportSolver.NeighborOffsets)
                            {
                                exposed |= world.IsSpace(x + o.x, y + o.y, z + o.z) && world.MineralAt(x + o.x, y + o.y, z + o.z) == null;
                            }
                            if (exposed) exposedTier2++;
                        }
                    }
                }
                Assert.Greater(air, 4000, "seed " + seed);
                Assert.GreaterOrEqual(highest, cav.ceilMin, "seed " + seed);
                Assert.LessOrEqual(highest, cav.ceilMax + cav.relief + 0.01f, "seed " + seed);
                Assert.GreaterOrEqual(floorMax - floorMin, cav.drop - 0.01f, "seed " + seed + " cavern floor drop");
                int mid = world.wallBand.xMin + world.wallBand.width / 2;
                float entrance = world.floorCorner[mid, world.cavern.yMin + 1];
                Assert.AreEqual(world.zoneFloor, entrance, 0.01f, "seed " + seed + " entrance is level with the tunnel");
                for (int z = world.cavern.yMin + 20; z < world.depth; z++)
                {
                    for (int x = 0; x < world.width; x++)
                    {
                        if (world.kind[x, z] == UgColumn.CavernAir) Assert.Less(world.floorCorner[x, z], entrance + 0.01f, "seed " + seed + " floor above the entrance at " + x + "," + z);
                    }
                }
                Assert.AreEqual(cav.shafts, world.shafts.Count, "seed " + seed + " light shafts");
                foreach (var shaft in world.shafts) Assert.IsTrue(world.cavern.Contains(new Vector2Int(Mathf.FloorToInt(shaft.x), Mathf.FloorToInt(shaft.y))), "seed " + seed + " shaft outside cavern");
                foreach (var vein in world.veins)
                {
                    if (!vein.inCavern) continue;
                    foreach (var cell in vein.cells) Assert.Less(cell.y, world.ground[cell.x, cell.z] + cav.veinReach, "seed " + seed + " cavern ore out of reach");
                }
                Assert.Greater(exposedTier2, 60, "seed " + seed);
                Assert.Greater(farWall, 50, "seed " + seed);
            }
            var far = data.FindMineral(cav.farWallMineral);
            foreach (var tool in data.tools) Assert.IsFalse(MiningRules.CanBreak(tool.grade, far.hardness), tool.id + " should not break the far wall");
        }

        [Test]
        public void NothingCollapsesAtTheStart()
        {
            var data = Data();
            foreach (int seed in new[] { 1, 7, 11 })
            {
                var world = UgLayout.Generate(data, seed);
                var present = new bool[world.width, world.height, world.depth];
                var anchor = new bool[world.width, world.height, world.depth];
                for (int x = 0; x < world.width; x++)
                {
                    for (int z = 0; z < world.depth; z++)
                    {
                        for (int y = 0; y < world.height; y++)
                        {
                            bool bedrock = y < world.ground[x, z];
                            present[x, y, z] = bedrock || world.layout[x, y, z] >= 0;
                            anchor[x, y, z] = bedrock;
                        }
                    }
                }
                var loose = SupportSolver.FindUnsupported(present, anchor, data.underground.overhangLimit);
                Assert.AreEqual(0, loose.Count, "seed " + seed);
            }
        }

        [Test]
        public void PebblesAreLightCheapAndSellForWholeMoney()
        {
            var data = Data();
            var rock = data.FindMineral(data.underground.baseMineral);
            var pebble = rock.Drop;
            Assert.AreNotSame(rock, pebble);
            Assert.IsFalse(rock.IsOre);
            Assert.AreEqual(1, rock.pieces);
            Assert.AreEqual(0.05f, pebble.weight, 0.0001f);
            Assert.AreEqual(2, pebble.Value);
            foreach (var m in data.minerals)
            {
                if (m.tier == 0 && m.pieces > 0) Assert.AreSame(pebble, m.Drop, m.id);
            }
            var bag = new Bag(40f);
            var progress = new Progression(data, bag);
            Assert.IsTrue(bag.TryAdd(pebble));
            Assert.AreEqual(2, progress.Sell(bag));
            for (int i = 0; i < 100; i++) bag.TryAdd(pebble);
            Assert.AreEqual(5f, bag.Weight, 0.001f);
            Assert.AreEqual(200, progress.Sell(bag));
            Assert.AreEqual(202, progress.Money);
            Assert.AreEqual(0f, progress.Change);
        }

        [Test]
        public void EveryPickaxeTierBreaksSomethingNewAndReachesANewOre()
        {
            var data = Data();
            var world = UgLayout.Generate(data);
            var hardness = new HashSet<int>();
            var oreNeeds = new Dictionary<string, int>();
            var minerals = data.minerals;
            for (int x = 0; x < world.width; x++)
            {
                for (int y = 0; y < world.height; y++)
                {
                    for (int z = 0; z < world.depth; z++)
                    {
                        int index = world.layout[x, y, z];
                        if (index < 0) continue;
                        var m = minerals[index];
                        hardness.Add(m.hardness);
                        if (!m.IsOre) continue;
                        int need = int.MaxValue;
                        foreach (var o in SupportSolver.NeighborOffsets)
                        {
                            var n = world.MineralAt(x + o.x, y + o.y, z + o.z);
                            if (n == null) need = Mathf.Min(need, m.hardness);
                            else if (!n.IsOre) need = Mathf.Min(need, Mathf.Max(m.hardness, n.hardness));
                        }
                        if (need == int.MaxValue) continue;
                        if (!oreNeeds.TryGetValue(m.id, out int best) || need < best) oreNeeds[m.id] = need;
                    }
                }
            }
            var progress = new Progression(data, new Bag());
            int previous = 0;
            for (int tier = 1; tier <= progress.MaxTier("pickaxe"); tier++)
            {
                int grade = progress.FindTool("pickaxe", tier).grade;
                bool gained = false;
                foreach (int h in hardness) gained |= h > previous && h <= grade;
                Assert.IsTrue(gained, "pickaxe " + tier + " breaks nothing new");
                bool newOre = false;
                foreach (var pair in oreNeeds) newOre |= pair.Value > previous && pair.Value <= grade;
                Assert.IsTrue(newOre, "pickaxe " + tier + " reaches no new ore");
                previous = grade;
            }
        }

        [Test]
        public void OreIsEnoughForEveryUpgrade()
        {
            var data = Data();
            float cost = 0f;
            foreach (var tool in data.tools) cost += tool.price;
            foreach (var bag in data.bags) cost += bag.price;
            foreach (int seed in Seeds())
            {
                var world = UgLayout.Generate(data, seed);
                float zone = 0f;
                float all = 0f;
                for (int x = 0; x < world.width; x++)
                {
                    for (int y = 0; y < world.height; y++)
                    {
                        for (int z = 0; z < world.depth; z++)
                        {
                            var m = world.MineralAt(x, y, z);
                            if (m == null || !m.IsOre) continue;
                            float value = m.Value * m.pieces;
                            all += value;
                            if (z < world.zone.yMax && m.tier == 1) zone += value;
                        }
                    }
                }
                Assert.Greater(zone, cost, "seed " + seed + " first zone ore");
                Assert.Greater(all, cost * 3f, "seed " + seed + " total ore");
            }
        }

        [Test]
        public void SaveStateSurvivesJson()
        {
            var save = new UgSave
            {
                dataVersion = 77,
                seed = 5,
                money = 321,
                toolFamilies = new[] { "pickaxe", "drill" },
                toolTiers = new[] { 4, 0 },
                bagTier = 3,
                bagIds = new[] { "pebble", "copper" },
                bagCounts = new[] { 31, 7 },
                playerPosition = new Vector3(40.5f, 0.1f, 60.5f),
                yaw = 12f,
                pitch = -3f,
                playTime = 345.5f,
                wallFoundAt = 120f,
                wallOpenedAt = 300f,
                areaEnteredAt = 310f,
                hasCavernBase = true,
                cavernBase = new Vector3(44.5f, 0f, 80.5f),
                purchases = new[] { new PurchaseRecord { time = 60f, label = "가방 2단계" } }
            };
            string json = JsonUtility.ToJson(save);
            var back = JsonUtility.FromJson<UgSave>(json);
            Assert.AreEqual(json, JsonUtility.ToJson(back));
            Assert.AreEqual(300f, back.wallOpenedAt);
        }
    }
}
