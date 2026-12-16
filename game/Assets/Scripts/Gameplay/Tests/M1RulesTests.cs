using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Gameplay.Tests
{
    public class M1RulesTests
    {
        BalanceData data;

        [SetUp]
        public void SetUp()
        {
            data = BalanceData.LoadM1();
        }

        MineDef Mine(string id)
        {
            foreach (var mine in data.mines)
            {
                if (mine.id == id) return mine;
            }
            return null;
        }

        static int[] Count(int[,,] cells, int minerals, int zFrom, int zTo)
        {
            var counts = new int[minerals];
            for (int x = 0; x < cells.GetLength(0); x++)
            {
                for (int y = 0; y < cells.GetLength(1); y++)
                {
                    for (int z = zFrom; z < zTo; z++)
                    {
                        if (cells[x, y, z] != RoomLayout.Empty) counts[cells[x, y, z]]++;
                    }
                }
            }
            return counts;
        }

        [Test]
        public void Data_HasRequiredVariety()
        {
            Assert.GreaterOrEqual(data.mines.Length, 5);
            int tier1 = 0;
            int tier2 = 0;
            foreach (var mineral in data.minerals)
            {
                if (!mineral.DropsOre) continue;
                if (mineral.tier == 1) tier1++;
                if (mineral.tier == 2) tier2++;
            }
            Assert.GreaterOrEqual(tier1, 3);
            Assert.GreaterOrEqual(tier2, 2);
            var shapes = new HashSet<string>();
            foreach (var mine in data.mines) shapes.Add(mine.shape);
            Assert.GreaterOrEqual(shapes.Count, 3);
            var progress = new Progression(data, new Bag());
            Assert.AreEqual(5, progress.MaxTier("pickaxe"));
        }

        [Test]
        public void Data_SameTierOresShareHardness()
        {
            var byTier = new Dictionary<int, int>();
            foreach (var mineral in data.minerals)
            {
                if (!mineral.DropsOre) continue;
                if (byTier.TryGetValue(mineral.tier, out int hardness)) Assert.AreEqual(hardness, mineral.hardness, mineral.id);
                else byTier[mineral.tier] = mineral.hardness;
            }
            Assert.Less(byTier[1], byTier[2]);
        }

        [Test]
        public void Data_OreValuePerWeightDiffers()
        {
            var ratios = new HashSet<int>();
            foreach (var mineral in data.minerals)
            {
                if (mineral.DropsOre) ratios.Add(Mathf.RoundToInt(100f * mineral.value / mineral.weight));
            }
            Assert.GreaterOrEqual(ratios.Count, 5);
        }

        [Test]
        public void Layout_EveryMineIsDeterministicAndStable()
        {
            foreach (var mine in data.mines)
            {
                var a = MineLayout.Generate(mine, data.minerals);
                var b = MineLayout.Generate(mine, data.minerals);
                Assert.AreEqual(mine.width, a.GetLength(0), mine.id);
                Assert.AreEqual(mine.height, a.GetLength(1), mine.id);
                Assert.AreEqual(mine.depth, a.GetLength(2), mine.id);
                var present = new bool[mine.width, mine.height, mine.depth];
                bool same = true;
                for (int x = 0; x < mine.width; x++)
                {
                    for (int y = 0; y < mine.height; y++)
                    {
                        for (int z = 0; z < mine.depth; z++)
                        {
                            if (a[x, y, z] != b[x, y, z]) same = false;
                            present[x, y, z] = a[x, y, z] != RoomLayout.Empty;
                        }
                    }
                }
                Assert.IsTrue(same, mine.id);
                Assert.AreEqual(0, SupportSolver.FindUnsupported(present, null, data.world.overhangLimit).Count, mine.id);
            }
        }

        [Test]
        public void Layout_MinesAreMuchBiggerThanM0Room()
        {
            var m0 = BalanceData.Load();
            int m0Cells = m0.room.width * m0.room.height * m0.room.depth;
            foreach (var mine in data.mines)
            {
                Assert.Greater(mine.width * mine.height * mine.depth, m0Cells * 4, mine.id);
            }
        }

        [Test]
        public void Layout_EntranceIsOpenAndFrontIsWalkableUpToSeal()
        {
            foreach (var mine in data.mines)
            {
                var cells = MineLayout.Generate(mine, data.minerals);
                int cx = mine.width / 2;
                for (int z = 0; z < MineLayout.FoyerDepth; z++)
                {
                    Assert.AreEqual(RoomLayout.Empty, cells[cx, 0, z], mine.id);
                    Assert.AreEqual(RoomLayout.Empty, cells[cx, 1, z], mine.id);
                }
                int sealZ = mine.seals != null && mine.seals.Length > 0 ? Mathf.RoundToInt(mine.seals[0].at * mine.depth) : mine.depth - 6;
                Assert.GreaterOrEqual(MineLayout.ReachDepth(cells), Mathf.Max(MineLayout.FoyerDepth, sealZ - 2), mine.id);
            }
        }

        [Test]
        public void Layout_SealSpansWholeCrossSection()
        {
            foreach (var mine in data.mines)
            {
                if (mine.seals == null) continue;
                var cells = MineLayout.Generate(mine, data.minerals);
                foreach (var seal in mine.seals)
                {
                    int index = data.MineralIndex(seal.mineral);
                    int z = Mathf.Clamp(Mathf.RoundToInt(seal.at * mine.depth), MineLayout.FoyerDepth + 1, mine.depth - 2);
                    for (int x = 0; x < mine.width; x++)
                    {
                        for (int y = 0; y < mine.height; y++) Assert.AreEqual(index, cells[x, y, z], mine.id);
                    }
                    Assert.Less(MineLayout.ReachDepth(cells), z, mine.id);
                }
            }
        }

        [Test]
        public void Layout_CompositionFollowsSections()
        {
            var copper = Mine("copper");
            var cells = MineLayout.Generate(copper, data.minerals);
            int sealZ = Mathf.RoundToInt(copper.seals[0].at * copper.depth);
            var front = Count(cells, data.minerals.Length, 0, sealZ);
            var back = Count(cells, data.minerals.Length, sealZ + copper.seals[0].thickness, copper.depth);
            int c = data.MineralIndex("copper");
            int t = data.MineralIndex("tin");
            Assert.Greater(front[c], 50);
            Assert.AreEqual(0, front[t]);
            Assert.Greater(back[t], 0);
            Assert.AreEqual(0, front[data.MineralIndex("silver")] + back[data.MineralIndex("silver")]);

            var quartz = Mine("quartz");
            var q = MineLayout.Generate(quartz, data.minerals);
            int qz = Mathf.RoundToInt(quartz.seals[0].at * quartz.depth);
            Assert.AreEqual(0, Count(q, data.minerals.Length, 0, qz)[data.MineralIndex("quartz")]);
            Assert.Greater(Count(q, data.minerals.Length, qz, quartz.depth)[data.MineralIndex("quartz")], 100);
        }

        [Test]
        public void Layout_ReservesCoverTheWholeLadder()
        {
            int total = 0;
            foreach (var mine in data.mines)
            {
                var cells = MineLayout.Generate(mine, data.minerals);
                var counts = Count(cells, data.minerals.Length, 0, mine.depth);
                for (int i = 0; i < counts.Length; i++) total += counts[i] * data.minerals[i].value * data.minerals[i].pieces;
            }
            int ladder = 0;
            foreach (var tool in data.tools) ladder += tool.price;
            foreach (var bag in data.bags) ladder += bag.price;
            Assert.Greater(total, ladder * 5);
        }

        [Test]
        public void Plug_BouncesUntilGradeFourThenOpens()
        {
            var plug = data.world.plug;
            var cells = MineLayout.GeneratePlug(plug, data.minerals);
            var progress = new Progression(data, new Bag());
            for (int tier = 1; tier <= 5; tier++)
            {
                progress.SetToolTier("pickaxe", tier);
                bool all = true;
                foreach (int index in cells)
                {
                    if (!MiningRules.CanBreak(progress.CurrentTool.grade, data.minerals[index].hardness)) all = false;
                }
                Assert.AreEqual(tier >= 4, all, "tier " + tier);
            }
            foreach (int index in cells) Assert.AreNotEqual(RoomLayout.Empty, index);
        }

        [Test]
        public void Plug_HardChunksAnchorSoNothingFallsBeforeUnlock()
        {
            var plug = data.world.plug;
            var present = new bool[plug.width, plug.height, plug.depth];
            var anchor = new bool[plug.width, plug.height, plug.depth];
            for (int x = 0; x < plug.width; x++)
            {
                for (int y = 1; y < plug.height; y++)
                {
                    for (int z = 0; z < plug.depth; z++)
                    {
                        present[x, y, z] = true;
                        anchor[x, y, z] = true;
                    }
                }
            }
            Assert.AreEqual(0, SupportSolver.FindUnsupported(present, anchor, 1).Count);
            Assert.AreEqual(plug.width * (plug.height - 1) * plug.depth, SupportSolver.FindUnsupported(present, null, 1).Count);
        }

        [Test]
        public void Growth_EachPickaxeTierBreaksSomethingNew()
        {
            var progress = new Progression(data, new Bag());
            int previous = 0;
            for (int tier = 1; tier <= 5; tier++)
            {
                var tool = progress.FindTool("pickaxe", tier);
                int breakable = 0;
                foreach (var mineral in data.minerals)
                {
                    if (MiningRules.CanBreak(tool.grade, mineral.hardness)) breakable++;
                }
                Assert.Greater(breakable, previous, "tier " + tier);
                previous = breakable;
                if (tier > 1) Assert.Greater(tool.unlocks.Length, 0, "tier " + tier);
            }
        }

        [Test]
        public void Growth_PricesRiseAndDrillNeedsLastPickaxe()
        {
            var progress = new Progression(data, new Bag());
            int last = -1;
            for (int tier = 1; tier <= 5; tier++)
            {
                int price = progress.FindTool("pickaxe", tier).price;
                Assert.Greater(price, last);
                last = price;
            }
            var drill = progress.FindTool("drill", 1);
            Assert.Greater(drill.price, last);
            Assert.AreEqual("pickaxe", drill.requiresFamily);
            Assert.GreaterOrEqual(drill.requiresTier, 4);
            float capacity = 0f;
            foreach (var bag in data.bags)
            {
                Assert.Greater(bag.capacity, capacity);
                capacity = bag.capacity;
            }
            progress.SetMoney(1000000);
            Assert.AreEqual(OfferState.Locked, progress.FindOffer("tool:drill").state);
            for (int i = 0; i < 4; i++) Assert.AreEqual(PurchaseResult.Success, progress.TryPurchase("tool:pickaxe"));
            Assert.AreEqual(PurchaseResult.Success, progress.TryPurchase("tool:drill"));
        }

        [Test]
        public void Offer_ListsChangesAndUnlocks()
        {
            var progress = new Progression(data, new Bag());
            var offer = progress.FindOffer("tool:pickaxe");
            Assert.AreEqual(5, offer.maxTier);
            Assert.Greater(offer.changes.Length, 0);
            StringAssert.Contains("→", offer.changes[0]);
            Assert.Greater(offer.unlocks.Length, 0);
            var bag = progress.FindOffer(Progression.BagOfferId);
            Assert.AreEqual(data.bags.Length, bag.maxTier);
            StringAssert.Contains("kg", bag.changes[0]);
        }

        [Test]
        public void Terrain_RidgeBlocksAndPassIsFlat()
        {
            var shape = new TerrainShape(data.world, data.mines);
            var world = data.world;
            for (float x = -world.radius + 30f; x < world.radius - 30f; x += 7f)
            {
                if (Mathf.Abs(x - world.passX) < world.passHalfWidth + 6f) continue;
                float crest = shape.HeightAt(x, shape.RidgeZ(x));
                float south = shape.HeightAt(x, shape.RidgeZ(x) - world.ridgeHalfWidth - 12f);
                Assert.Greater(crest - south, world.ridgeHeight * 0.6f, "x=" + x);
            }
            float pz = shape.RidgeZ(world.passX);
            for (float dz = -world.ridgeHalfWidth; dz <= world.ridgeHalfWidth; dz += 2f)
            {
                Assert.AreEqual(shape.CanyonY, shape.HeightAt(world.passX, pz + dz), 0.05f);
            }
            float wall = shape.HeightAt(world.passX + data.world.plug.width * 0.5f, pz);
            Assert.Greater(wall - shape.CanyonY, data.world.plug.height);
        }

        [Test]
        public void Terrain_SitesAreFlatDryAndOnTheRightSide()
        {
            var shape = new TerrainShape(data.world, data.mines);
            var world = data.world;
            Assert.IsFalse(shape.NorthOfRidge(world.village.x, world.village.z));
            foreach (var mine in data.mines)
            {
                float x = mine.entrance.x;
                float z = mine.entrance.z;
                float h = shape.HeightAt(x, z);
                Assert.Greater(h, world.waterLevel + 1f, mine.id);
                Assert.AreEqual(h, shape.HeightAt(x + 5f, z - 5f), 0.05f, mine.id);
                Assert.Less(Mathf.Sqrt(x * x + z * z), world.radius - 40f, mine.id);
                Assert.AreEqual(mine.tierLabel.Contains("2"), shape.NorthOfRidge(x, z), mine.id);
                Assert.Greater(Mathf.Abs(z - shape.RidgeZ(x)), world.ridgeHalfWidth + 25f, mine.id);
            }
            float edge = shape.HeightAt(world.radius - 2f, 0f);
            Assert.Greater(edge, world.borderHeight * 0.8f);
        }

        [Test]
        public void Save_JsonRoundTripIsStable()
        {
            var save = new M1Save
            {
                dataVersion = M1Game.DataVersion(data),
                money = 321,
                toolFamilies = new[] { "pickaxe", "drill" },
                toolTiers = new[] { 3, 0 },
                bagTier = 2,
                bagIds = new[] { "copper", "tin" },
                bagCounts = new[] { 4, 2 },
                location = "copper",
                playerPosition = new Vector3(1f, 2f, 3f),
                playTime = 99.5f,
                fields = new[] { new FieldSave { id = "copper", discovered = true, seen = new[] { "rock", "copper" }, removed = "AAEC" } },
                purchases = new[] { new PurchaseRecord { time = 60f, label = "곡괭이 2단계" } }
            };
            string json = JsonUtility.ToJson(save);
            var back = JsonUtility.FromJson<M1Save>(json);
            Assert.AreEqual(json, JsonUtility.ToJson(back));
            Assert.AreEqual("AAEC", back.fields[0].removed);
            Assert.AreEqual(M1Game.DataVersion(BalanceData.LoadM1()), back.dataVersion);
        }
    }
}
