using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Gameplay.Tests
{
    public class M0RulesTests
    {
        BalanceData data;

        [SetUp]
        public void SetUp()
        {
            data = BalanceData.Load();
        }

        [Test]
        public void Data_LoadsMineralsToolsBags()
        {
            Assert.GreaterOrEqual(data.minerals.Length, 4);
            Assert.GreaterOrEqual(data.tools.Length, 4);
            Assert.GreaterOrEqual(data.bags.Length, 2);
            int tier1 = 0;
            int tier2 = 0;
            foreach (var mineral in data.minerals)
            {
                if (mineral.tier == 1) tier1++;
                if (mineral.tier == 2) tier2++;
            }
            Assert.GreaterOrEqual(tier1, 2);
            Assert.GreaterOrEqual(tier2, 1);
        }

        [Test]
        public void Hardness_LowerGradeBounces()
        {
            float durability = 5f;
            var result = MiningRules.Resolve(1, 2, 3f, ref durability);
            Assert.AreEqual(HitResult.Bounce, result);
            Assert.AreEqual(5f, durability);
        }

        [Test]
        public void Hardness_EqualGradeDamagesThenBreaks()
        {
            float durability = 3f;
            Assert.AreEqual(HitResult.Damage, MiningRules.Resolve(2, 2, 2f, ref durability));
            Assert.AreEqual(1f, durability);
            Assert.AreEqual(HitResult.Break, MiningRules.Resolve(2, 2, 2f, ref durability));
            Assert.AreEqual(0f, durability);
        }

        [Test]
        public void Hardness_StartToolBouncesOnTier2AndUpgradeBreaks()
        {
            var progress = new Progression(data, new Bag());
            var silver = data.FindMineral("silver");
            Assert.IsFalse(MiningRules.CanBreak(progress.CurrentTool.grade, silver.hardness));
            progress.SetToolTier("pickaxe", 2);
            Assert.IsTrue(MiningRules.CanBreak(progress.CurrentTool.grade, silver.hardness));
            foreach (var mineral in data.minerals)
            {
                if (mineral.tier <= 1) Assert.IsTrue(MiningRules.CanBreak(1, mineral.hardness), mineral.id);
            }
        }

        [Test]
        public void Bag_RejectsOverCapacity()
        {
            var bag = new Bag(10f);
            var ore = new MineralDef { id = "a", weight = 4f, value = 3 };
            Assert.IsTrue(bag.TryAdd(ore));
            Assert.IsTrue(bag.TryAdd(ore));
            Assert.IsFalse(bag.TryAdd(ore));
            Assert.AreEqual(8f, bag.Weight);
            Assert.AreEqual(2, bag.CountOf("a"));
            var light = new MineralDef { id = "b", weight = 2f, value = 1 };
            Assert.IsTrue(bag.TryAdd(light));
            Assert.AreEqual(1f, bag.Fill01);
            Assert.IsFalse(bag.CanAdd(light));
        }

        [Test]
        public void Bag_ReservedWeightCounts()
        {
            var bag = new Bag(10f);
            var ore = new MineralDef { id = "a", weight = 4f, value = 3 };
            Assert.IsTrue(bag.CanAdd(ore, 6f));
            Assert.IsFalse(bag.CanAdd(ore, 7f));
        }

        [Test]
        public void Sell_PaysSumOfValuesAndEmptiesBag()
        {
            var bag = new Bag();
            var progress = new Progression(data, bag);
            var copper = data.FindMineral("copper");
            var tin = data.FindMineral("tin");
            bag.TryAdd(copper);
            bag.TryAdd(copper);
            bag.TryAdd(tin);
            int expected = copper.value * 2 + tin.value;
            Assert.AreEqual(expected, bag.SellValue);
            int moneyEvents = 0;
            progress.MoneyChanged += () => moneyEvents++;
            Assert.AreEqual(expected, progress.Sell(bag));
            Assert.AreEqual(expected, progress.Money);
            Assert.AreEqual(0f, bag.Weight);
            Assert.AreEqual(0, bag.CountOf("copper"));
            Assert.AreEqual(1, moneyEvents);
            Assert.AreEqual(0, progress.Sell(bag));
        }

        [Test]
        public void Start_OwnsFirstPickaxeAndFirstBag()
        {
            var bag = new Bag();
            var progress = new Progression(data, bag);
            Assert.AreEqual("pickaxe", progress.CurrentTool.family);
            Assert.AreEqual(1, progress.CurrentTool.tier);
            Assert.AreEqual(0, progress.OwnedTier("drill"));
            Assert.AreEqual(progress.FindBag(1).capacity, bag.Capacity);
        }

        [Test]
        public void Unlock_DrillLockedUntilPickaxeTier3()
        {
            var progress = new Progression(data, new Bag());
            progress.SetMoney(100000);
            var drill = progress.FindOffer("tool:drill");
            Assert.AreEqual(OfferState.Locked, drill.state);
            StringAssert.Contains("3단계", drill.reason);
            Assert.AreEqual(PurchaseResult.Locked, progress.TryPurchase("tool:drill"));

            Assert.AreEqual(PurchaseResult.Success, progress.TryPurchase("tool:pickaxe"));
            Assert.AreEqual(OfferState.Locked, progress.FindOffer("tool:drill").state);
            Assert.AreEqual(PurchaseResult.Success, progress.TryPurchase("tool:pickaxe"));
            Assert.AreEqual(3, progress.OwnedTier("pickaxe"));
            Assert.AreEqual(OfferState.Available, progress.FindOffer("tool:drill").state);
            Assert.AreEqual(OfferState.Maxed, progress.FindOffer("tool:pickaxe").state);
            Assert.AreEqual(PurchaseResult.Maxed, progress.TryPurchase("tool:pickaxe"));

            Assert.AreEqual(PurchaseResult.Success, progress.TryPurchase("tool:drill"));
            Assert.AreEqual("drill", progress.CurrentTool.family);
            Assert.IsTrue(progress.CurrentTool.IsHold);
            Assert.Greater(progress.CurrentTool.maxTargets, 1);
        }

        [Test]
        public void Purchase_NeedsMoneyAndDeducts()
        {
            var progress = new Progression(data, new Bag());
            int price = progress.FindTool("pickaxe", 2).price;
            progress.SetMoney(price - 1);
            Assert.AreEqual(OfferState.NotEnoughMoney, progress.FindOffer("tool:pickaxe").state);
            Assert.AreEqual(PurchaseResult.NotEnoughMoney, progress.TryPurchase("tool:pickaxe"));
            progress.SetMoney(price + 5);
            Assert.AreEqual(PurchaseResult.Success, progress.TryPurchase("tool:pickaxe"));
            Assert.AreEqual(5, progress.Money);
            Assert.AreEqual(2, progress.CurrentTool.tier);
            Assert.AreEqual(PurchaseResult.Unknown, progress.TryPurchase("nope"));
        }

        [Test]
        public void Purchase_BagRaisesCapacity()
        {
            var bag = new Bag();
            var progress = new Progression(data, bag);
            float before = bag.Capacity;
            progress.SetMoney(100000);
            Assert.AreEqual(PurchaseResult.Success, progress.TryPurchase(Progression.BagOfferId));
            Assert.Greater(bag.Capacity, before);
            Assert.AreEqual(2, progress.BagTier);
        }

        [Test]
        public void Collapse_ColumnFallsWhenBaseRemoved()
        {
            var present = new bool[1, 4, 1];
            present[0, 1, 0] = true;
            present[0, 2, 0] = true;
            present[0, 3, 0] = true;
            var loose = SupportSolver.FindUnsupported(present, null, 1);
            Assert.AreEqual(3, loose.Count);
        }

        [Test]
        public void Collapse_GroundedColumnStays()
        {
            var present = new bool[1, 4, 1];
            for (int y = 0; y < 4; y++) present[0, y, 0] = true;
            Assert.AreEqual(0, SupportSolver.FindUnsupported(present, null, 1).Count);
        }

        [Test]
        public void Collapse_OverhangLimitHoldsOneCellOnly()
        {
            var present = new bool[4, 2, 1];
            present[0, 0, 0] = true;
            present[0, 1, 0] = true;
            present[1, 1, 0] = true;
            present[2, 1, 0] = true;
            present[3, 1, 0] = true;
            var loose = SupportSolver.FindUnsupported(present, null, 1);
            CollectionAssert.AreEquivalent(new List<Vector3Int> { new Vector3Int(2, 1, 0), new Vector3Int(3, 1, 0) }, loose);
            Assert.AreEqual(3, SupportSolver.FindUnsupported(present, null, 0).Count);
            Assert.AreEqual(0, SupportSolver.FindUnsupported(present, null, 3).Count);
        }

        [Test]
        public void Collapse_ChainTakesEverythingAbove()
        {
            var present = new bool[3, 3, 3];
            for (int x = 0; x < 3; x++)
            {
                for (int z = 0; z < 3; z++)
                {
                    present[x, 1, z] = true;
                    present[x, 2, z] = true;
                }
            }
            present[0, 0, 0] = true;
            var loose = SupportSolver.FindUnsupported(present, null, 1);
            Assert.AreEqual(18 - 2 - 4, loose.Count);
            present[0, 0, 0] = false;
            Assert.AreEqual(18, SupportSolver.FindUnsupported(present, null, 1).Count);
        }

        [Test]
        public void Collapse_AnchorStaysAndHoldsNeighbors()
        {
            var present = new bool[4, 3, 1];
            present[1, 1, 0] = true;
            present[1, 2, 0] = true;
            present[0, 1, 0] = true;
            present[2, 2, 0] = true;
            present[3, 2, 0] = true;
            var anchor = new bool[4, 3, 1];
            anchor[1, 1, 0] = true;
            var loose = SupportSolver.FindUnsupported(present, anchor, 1);
            CollectionAssert.AreEquivalent(new List<Vector3Int> { new Vector3Int(3, 2, 0) }, loose);
        }

        [Test]
        public void Layout_SameSeedSameRoomAndHasAllMinerals()
        {
            var a = RoomLayout.Generate(data.room, data.minerals, 77);
            var b = RoomLayout.Generate(data.room, data.minerals, 77);
            var c = RoomLayout.Generate(data.room, data.minerals, 78);
            var counts = new int[data.minerals.Length];
            bool same = true;
            bool differs = false;
            for (int x = 0; x < data.room.width; x++)
            {
                for (int y = 0; y < data.room.height; y++)
                {
                    for (int z = 0; z < data.room.depth; z++)
                    {
                        if (a[x, y, z] != b[x, y, z]) same = false;
                        if (a[x, y, z] != c[x, y, z]) differs = true;
                        if (a[x, y, z] != RoomLayout.Empty) counts[a[x, y, z]]++;
                    }
                }
            }
            Assert.IsTrue(same);
            Assert.IsTrue(differs);
            for (int i = 0; i < counts.Length; i++)
            {
                Assert.Greater(counts[i], 0, data.minerals[i].id);
            }
        }

        [Test]
        public void Layout_FreshRoomHasNothingToCollapse()
        {
            var layout = RoomLayout.Generate(data.room, data.minerals, data.room.seed);
            var present = new bool[data.room.width, data.room.height, data.room.depth];
            for (int x = 0; x < data.room.width; x++)
            {
                for (int y = 0; y < data.room.height; y++)
                {
                    for (int z = 0; z < data.room.depth; z++)
                    {
                        present[x, y, z] = layout[x, y, z] != RoomLayout.Empty;
                    }
                }
            }
            Assert.AreEqual(0, SupportSolver.FindUnsupported(present, null, data.room.overhangLimit).Count);
        }
    }
}
