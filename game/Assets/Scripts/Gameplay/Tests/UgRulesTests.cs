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
            for (int seed = 1; seed <= 3; seed++) yield return seed;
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
            var a = UgLayout.Generate(data, 7);
            var b = UgLayout.Generate(data, 7);
            var c = UgLayout.Generate(data, 8);
            Assert.AreEqual(a.layout, b.layout);
            Assert.AreNotEqual(a.layout, c.layout);
            Assert.AreEqual(a.surface, b.surface);
        }

        [Test]
        public void DepthIsRealMetersFromThirtyDown()
        {
            var data = Data();
            var ug = data.underground;
            var world = UgLayout.Generate(data);
            Assert.AreEqual(30f, world.DepthOf(world.zoneFloor * world.cellSize), 0.001f);
            Assert.AreEqual(30f + ug.digDepth, world.DepthOf(world.zoneLimit * world.cellSize), 0.001f);
            Assert.AreEqual(30f + ug.cavern.drop + ug.cavern.digDepth, world.DepthOf(world.cavernLimit * world.cellSize), 0.001f);
            Assert.AreEqual(world.zoneFloor * world.cellSize, world.HeightOfDepth(30f), 0.001f);
            Assert.AreEqual(100, world.zone.width);
            Assert.AreEqual(100, world.zone.height);
        }

        [Test]
        public void StartRoomIsSmallEmptyAndSolidBelowDownToTheLimit()
        {
            var data = Data();
            var ug = data.underground;
            foreach (int seed in Seeds())
            {
                var world = UgLayout.Generate(data, seed);
                var room = world.startRoom;
                Assert.AreEqual(ug.startSize, room.width);
                Assert.AreEqual(ug.wallDistance, world.wallBand.yMin - room.yMax);
                for (int x = room.xMin; x < room.xMax; x++)
                {
                    for (int z = room.yMin; z < room.yMax; z++)
                    {
                        Assert.IsTrue(world.Standable(x, world.zoneFloor, z), "seed " + seed);
                        for (int y = world.zoneLimit; y < world.zoneFloor; y++) Assert.GreaterOrEqual(world.layout[x, y, z], 0);
                        for (int y = world.zoneFloor; y < world.zoneFloor + world.digHeight; y++) Assert.Less(world.layout[x, y, z], 0);
                    }
                }
                for (int x = world.zone.xMin; x < world.zone.xMax; x += 7)
                {
                    for (int z = world.zone.yMin; z < world.zone.yMax; z += 7)
                    {
                        if (room.Contains(new Vector2Int(x, z))) continue;
                        Assert.AreEqual(world.zoneLimit, world.ground[x, z]);
                        Assert.AreEqual(world.zoneFloor + world.digHeight, world.ceil[x, z]);
                        for (int y = world.zoneLimit; y < world.ceil[x, z]; y++) Assert.GreaterOrEqual(world.layout[x, y, z], 0, "hole in the first zone");
                        for (int y = 0; y < world.zoneLimit; y++) Assert.Less(world.layout[x, y, z], 0, "chunk below the limit");
                    }
                }
            }
        }

        [Test]
        public void WeakRockAndAGuideVeinLeadTowardTheWall()
        {
            var data = Data();
            foreach (int seed in Seeds())
            {
                var world = UgLayout.Generate(data, seed);
                var reach = SoftReach(world);
                bool touchesWall = false;
                for (int x = world.wallBand.xMin; x < world.wallBand.xMax; x++) touchesWall |= reach[x, world.wallBand.yMin - 1];
                Assert.IsTrue(touchesWall, "seed " + seed + " weak rock does not lead to the strong wall");
                bool guide = false;
                foreach (var vein in world.veins)
                {
                    if (vein.inCavern || vein.def != data.underground.guideVein) continue;
                    int dz = vein.center.z - world.startRoom.yMax;
                    if (dz >= 0 && dz <= data.underground.guideDistance + 3 && Mathf.Abs(vein.center.x - (world.startRoom.xMin + 1)) <= 4 && vein.center.y >= world.zoneFloor) guide = true;
                }
                Assert.IsTrue(guide, "seed " + seed + " no guide vein toward the wall");
            }
        }

        static float OreValue(UgWorld world, RectInt area, int y0, int y1)
        {
            float sum = 0f;
            int cells = 0;
            for (int x = area.xMin; x < area.xMax; x++)
            {
                for (int z = area.yMin; z < area.yMax; z++)
                {
                    if (!world.open[x, z]) continue;
                    for (int y = y0; y < y1; y++)
                    {
                        int index = world.layout[x, y, z];
                        if (index < 0) continue;
                        cells++;
                        var m = world.data.minerals[index];
                        if (m.IsOre) sum += m.Value * m.pieces;
                    }
                }
            }
            return cells == 0 ? 0f : sum / cells;
        }

        [Test]
        public void DeeperRockHoldsBetterOre()
        {
            var data = Data();
            foreach (int seed in Seeds())
            {
                var world = UgLayout.Generate(data, seed);
                int mid = (world.zoneLimit + world.zoneFloor) / 2;
                float top = OreValue(world, world.zone, mid, world.zoneFloor + world.digHeight);
                float bottom = OreValue(world, world.zone, world.zoneLimit, mid);
                Assert.Greater(bottom, top * 1.3f, "seed " + seed + " first zone");
                int cavMid = (world.cavernLimit + world.zoneFloor) / 2;
                float cavTop = OreValue(world, world.cavern, cavMid, world.zoneFloor);
                float cavBottom = OreValue(world, world.cavern, world.cavernLimit, cavMid);
                Assert.Greater(cavBottom, cavTop, "seed " + seed + " cavern");
                Assert.Greater(cavTop, top, "seed " + seed + " cavern is richer than the first zone");
            }
        }

        [Test]
        public void StrongWallSpansTheCavernWidthDownToTheLimit()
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
                Assert.AreEqual(ug.wall.thickness, band.height);
                for (int x = 0; x < world.width; x++)
                {
                    if (x >= band.xMin && x < band.xMax) continue;
                    for (int z = band.yMin; z < band.yMax + 2; z++) Assert.IsFalse(world.open[x, z], "seed " + seed + " open beside the wall at " + x + "," + z);
                }
                for (int x = band.xMin; x < band.xMax; x++)
                {
                    for (int z = band.yMin; z < band.yMax; z++)
                    {
                        for (int y = world.zoneLimit; y < world.zoneFloor + world.digHeight; y++) Assert.AreEqual(world.wallIndex, world.layout[x, y, z]);
                    }
                    Assert.IsTrue(world.Standable(x, world.zoneFloor, band.yMax), "seed " + seed + " cavern not open behind wall at x " + x);
                }
            }
        }

        [Test]
        public void CavernSlopesDownFromTheEntranceAndHasAPitWithAStrongFloor()
        {
            var data = Data();
            var cav = data.underground.cavern;
            foreach (int seed in Seeds())
            {
                var world = UgLayout.Generate(data, seed);
                int air = 0;
                int lowest = int.MaxValue;
                float highest = 0f;
                for (int x = 0; x < world.width; x++)
                {
                    for (int z = world.cavern.yMin; z < world.depth; z++)
                    {
                        if (world.kind[x, z] != UgColumn.CavernAir) continue;
                        air++;
                        Assert.LessOrEqual(world.surface[x, z], world.zoneFloor, "seed " + seed + " floor above the entrance");
                        if (!world.hole[x, z]) lowest = Mathf.Min(lowest, world.surface[x, z]);
                        highest = Mathf.Max(highest, world.ceil[x, z] - world.surface[x, z]);
                        if (!world.hole[x, z])
                        {
                            for (int y = world.cavernLimit; y < world.surface[x, z]; y++) Assert.GreaterOrEqual(world.layout[x, y, z], 0, "seed " + seed + " hole under the cavern floor");
                        }
                    }
                }
                Assert.Greater(air, 4000, "seed " + seed);
                Assert.GreaterOrEqual(highest, cav.ceilMin, "seed " + seed);
                Assert.LessOrEqual(lowest, world.zoneFloor - cav.drop + 3, "seed " + seed + " cavern floor drop");
                Assert.Greater(world.pitRadius, 0);
                int plate = 0;
                for (int x = 0; x < world.width; x++)
                {
                    for (int z = world.cavern.yMin; z < world.depth; z++)
                    {
                        if (!world.hole[x, z]) continue;
                        plate++;
                        Assert.AreEqual(world.plateTop, world.surface[x, z]);
                        for (int y = world.cavernLimit; y < world.plateTop; y++) Assert.AreEqual(world.plateIndex, world.layout[x, y, z]);
                        for (int y = world.plateTop; y < world.ceil[x, z]; y++) Assert.Less(world.layout[x, y, z], 0);
                    }
                }
                Assert.Greater(plate, 40, "seed " + seed);
                Assert.Greater(data.minerals[world.plateIndex].hardness, data.FindMineral(data.underground.wall.mineral).hardness);
            }
        }

        [Test]
        public void TunnelsHoldButWideUnderminedRoofsFall()
        {
            var present = new bool[7, 6, 7];
            for (int x = 0; x < 7; x++)
            {
                for (int y = 0; y < 6; y++)
                {
                    for (int z = 0; z < 7; z++) present[x, y, z] = true;
                }
            }
            for (int z = 0; z < 7; z++)
            {
                present[3, 1, z] = false;
                present[3, 2, z] = false;
                present[2, 1, z] = false;
                present[2, 2, z] = false;
            }
            Assert.AreEqual(0, SupportSolver.FindUnsupported(present, null, 1).Count, "a two-wide tunnel must hold");
            for (int x = 0; x < 7; x++)
            {
                for (int y = 0; y < 6; y++)
                {
                    for (int z = 0; z < 7; z++) present[x, y, z] = true;
                }
            }
            for (int x = 2; x <= 4; x++)
            {
                for (int z = 2; z <= 4; z++)
                {
                    present[x, 1, z] = false;
                    present[x, 2, z] = false;
                }
            }
            var loose = SupportSolver.FindUnsupported(present, null, 1);
            Assert.AreEqual(3, loose.Count, "the middle column above a three-wide room falls");
            foreach (var c in loose) Assert.AreEqual(new Vector2Int(3, 3), new Vector2Int(c.x, c.z));
        }

        [Test]
        public void UpperToolsAreSoldOnlyAtTheCavernBase()
        {
            var data = Data();
            var progress = new Progression(data, new Bag());
            progress.SetToolTier("pickaxe", 4);
            progress.SetMoney(1000000);
            string here = "start";
            progress.AreaLock = area => area == here ? null : "공동 거점에서 판매";
            var offer = progress.FindOffer(Progression.ToolOfferPrefix + "pickaxe");
            Assert.AreEqual(OfferState.Locked, offer.state);
            Assert.AreEqual("공동 거점에서 판매", offer.reason);
            Assert.AreEqual(PurchaseResult.Locked, progress.TryPurchase(offer.id));
            here = data.underground.cavern.id;
            Assert.AreEqual(OfferState.Available, progress.FindOffer(offer.id).state);
            Assert.AreEqual(PurchaseResult.Success, progress.TryPurchase(offer.id));
            Assert.AreEqual("곡괭이", offer.section);
            Assert.AreEqual("보조", progress.FindOffer(Progression.BagOfferId).section);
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
            foreach (var tool in data.tools)
            {
                if (string.IsNullOrEmpty(tool.area)) cost += tool.price;
            }
            foreach (var bag in data.bags)
            {
                if (string.IsNullOrEmpty(bag.area)) cost += bag.price;
            }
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
                Assert.Greater(all, zone * 3f, "seed " + seed + " total ore");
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
