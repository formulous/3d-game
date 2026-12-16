using System.Collections.Generic;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public class M0QaRulesTests
    {
        BalanceData data;

        [SetUp]
        public void SetUp()
        {
            data = BalanceData.Load();
        }

        static MineralDef Ore(string id, float weight, int value)
        {
            return new MineralDef { id = id, weight = weight, value = value, pieces = 1 };
        }

        [Test]
        public void Data_MineralsValid()
        {
            var ids = new HashSet<string>();
            foreach (var m in data.minerals)
            {
                Assert.IsTrue(ids.Add(m.id), "duplicate mineral id " + m.id);
                Assert.Greater(m.hardness, 0, m.id);
                Assert.Greater(m.durability, 0f, m.id);
                if (m.DropsOre)
                {
                    Assert.Greater(m.weight, 0f, m.id + " drops ore but weight 0");
                    Assert.Greater(m.value, 0, m.id + " drops ore but value 0");
                }
            }
            Assert.IsNotNull(data.FindMineral(data.room.baseMineral), "base mineral missing");
        }

        [Test]
        public void Data_ToolsValid()
        {
            var ids = new HashSet<string>();
            foreach (var t in data.tools)
            {
                Assert.IsTrue(ids.Add(t.id), "duplicate tool id " + t.id);
                Assert.Greater(t.power, 0f, t.id);
                Assert.Greater(t.hitsPerSecond, 0f, t.id);
                Assert.Greater(t.reach, 0f, t.id);
                Assert.GreaterOrEqual(t.maxTargets, 1, t.id);
                if (!string.IsNullOrEmpty(t.requiresFamily))
                {
                    bool found = false;
                    foreach (var r in data.tools) if (r.family == t.requiresFamily && r.tier == t.requiresTier) found = true;
                    Assert.IsTrue(found, t.id + " requires missing tool " + t.requiresFamily + " " + t.requiresTier);
                }
            }
            var byFamily = new Dictionary<string, List<ToolDef>>();
            foreach (var t in data.tools)
            {
                if (!byFamily.ContainsKey(t.family)) byFamily[t.family] = new List<ToolDef>();
                byFamily[t.family].Add(t);
            }
            foreach (var pair in byFamily)
            {
                pair.Value.Sort((a, b) => a.tier.CompareTo(b.tier));
                for (int i = 0; i < pair.Value.Count; i++)
                {
                    Assert.AreEqual(i + 1, pair.Value[i].tier, pair.Key + " tiers not contiguous");
                    if (i > 0)
                    {
                        Assert.GreaterOrEqual(pair.Value[i].grade, pair.Value[i - 1].grade, pair.Key + " grade drops");
                        Assert.Greater(pair.Value[i].price, 0, pair.Key + " upgrade free");
                    }
                }
            }
        }

        [Test]
        public void Data_BagsIncreaseAndAtLeastOneOrePerBag()
        {
            float prev = 0f;
            foreach (var b in data.bags)
            {
                Assert.Greater(b.capacity, prev, "bag tier " + b.tier + " capacity not increasing");
                prev = b.capacity;
            }
            foreach (var m in data.minerals)
            {
                if (m.DropsOre) Assert.LessOrEqual(m.weight, data.bags[0].capacity, m.id + " heavier than start bag");
            }
        }

        [Test]
        public void Data_EveryMineralBreakableByMaxTool()
        {
            int maxGrade = 0;
            foreach (var t in data.tools) maxGrade = Mathf.Max(maxGrade, t.grade);
            foreach (var m in data.minerals) Assert.LessOrEqual(m.hardness, maxGrade, m.id + " unbreakable");
        }

        [Test]
        public void Bag_ExactCapacityAccepted_OverByOneRejectedWhole()
        {
            var bag = new Bag(10f);
            var ore = Ore("x", 2.5f, 1);
            for (int i = 0; i < 4; i++) Assert.IsTrue(bag.TryAdd(ore));
            Assert.AreEqual(10f, bag.Weight, 0.0001f);
            Assert.AreEqual(1f, bag.Fill01);
            Assert.IsFalse(bag.TryAdd(ore));
            Assert.AreEqual(4, bag.CountOf("x"));
            Assert.AreEqual(10f, bag.Weight, 0.0001f);
        }

        [Test]
        public void Bag_FloatAccumulation_FillsToCapacity()
        {
            var bag = new Bag(1f);
            var ore = Ore("x", 0.1f, 1);
            int n = 0;
            while (bag.TryAdd(ore) && n < 100) n++;
            Assert.AreEqual(10, n, "0.1kg x10 should fit in 1kg");
        }

        [Test]
        public void Bag_SellEmpty_NoEventNoMoney()
        {
            var bag = new Bag(10f);
            int changed = 0;
            bag.Changed += () => changed++;
            Assert.AreEqual(0, bag.SellAll());
            Assert.AreEqual(0, changed);
        }

        [Test]
        public void Bag_UpgradeKeepsContents()
        {
            var bag = new Bag();
            var progress = new Progression(data, bag);
            var copper = data.FindMineral("copper");
            while (bag.TryAdd(copper)) { }
            float weight = bag.Weight;
            int value = bag.SellValue;
            Assert.AreEqual(1f, bag.Fill01, 0.0001f);
            progress.SetMoney(10000);
            Assert.AreEqual(PurchaseResult.Success, progress.TryPurchase(Progression.BagOfferId));
            Assert.AreEqual(weight, bag.Weight);
            Assert.AreEqual(value, bag.SellValue);
            Assert.Less(bag.Fill01, 1f);
            Assert.IsTrue(bag.TryAdd(copper));
        }

        [Test]
        public void Purchase_ExactMoney_DeductsToZero()
        {
            var progress = new Progression(data, new Bag());
            var offer = progress.FindOffer("tool:pickaxe");
            progress.SetMoney(offer.price);
            Assert.AreEqual(PurchaseResult.Success, progress.TryPurchase("tool:pickaxe"));
            Assert.AreEqual(0, progress.Money);
        }

        [Test]
        public void Purchase_OneShort_RejectedMoneyUnchanged()
        {
            var progress = new Progression(data, new Bag());
            var offer = progress.FindOffer("tool:pickaxe");
            progress.SetMoney(offer.price - 1);
            Assert.AreEqual(OfferState.NotEnoughMoney, progress.FindOffer("tool:pickaxe").state);
            Assert.AreEqual(PurchaseResult.NotEnoughMoney, progress.TryPurchase("tool:pickaxe"));
            Assert.AreEqual(offer.price - 1, progress.Money);
            Assert.AreEqual(1, progress.OwnedTier("pickaxe"));
        }

        [Test]
        public void Purchase_AllTheWay_ThenMaxed()
        {
            var progress = new Progression(data, new Bag());
            progress.SetMoney(1000000);
            int guard = 0;
            while (progress.TryPurchase("tool:pickaxe") == PurchaseResult.Success && guard++ < 20) { }
            while (progress.TryPurchase("tool:drill") == PurchaseResult.Success && guard++ < 40) { }
            while (progress.TryPurchase(Progression.BagOfferId) == PurchaseResult.Success && guard++ < 60) { }
            foreach (var offer in progress.GetOffers())
            {
                Assert.AreEqual(OfferState.Maxed, offer.state, offer.id);
                Assert.AreEqual(0, offer.price, offer.id);
            }
            int money = progress.Money;
            Assert.AreEqual(PurchaseResult.Maxed, progress.TryPurchase("tool:pickaxe"));
            Assert.AreEqual(PurchaseResult.Unknown, progress.TryPurchase("nope"));
            Assert.AreEqual(money, progress.Money);
            Assert.AreEqual("drill", progress.CurrentTool.family);
        }

        [Test]
        public void Purchase_LockedDrill_EvenWithMoney()
        {
            var progress = new Progression(data, new Bag());
            progress.SetMoney(1000000);
            var offer = progress.FindOffer("tool:drill");
            Assert.AreEqual(OfferState.Locked, offer.state);
            Assert.IsNotEmpty(offer.reason);
            Assert.AreEqual(PurchaseResult.Locked, progress.TryPurchase("tool:drill"));
            Assert.AreEqual(1000000, progress.Money);
        }

        [Test]
        public void Offers_ChangeEventsFire()
        {
            var progress = new Progression(data, new Bag());
            int offers = 0, money = 0, tool = 0;
            progress.OffersChanged += () => offers++;
            progress.MoneyChanged += () => money++;
            progress.ToolChanged += () => tool++;
            progress.SetMoney(1000);
            progress.TryPurchase("tool:pickaxe");
            Assert.GreaterOrEqual(offers, 2);
            Assert.GreaterOrEqual(money, 2);
            Assert.AreEqual(1, tool);
        }

        [Test]
        public void Extend_NewMineralFromJson_NoCodeChange()
        {
            var json = Resources.Load<TextAsset>("M0Balance").text;
            const string extra = "{ \"id\": \"qa_gold\", \"name\": \"QA금\", \"tier\": 2, \"hardness\": 2, \"durability\": 9, \"value\": 40, \"weight\": 7, \"pieces\": 2, \"share\": 0.05, \"veinSize\": 2, \"color\": [1, 0.8, 0.2] },";
            int at = json.IndexOf("\"minerals\": [") + "\"minerals\": [".Length;
            json = json.Insert(at, extra);
            var ext = BalanceData.Load(json);
            var gold = ext.FindMineral("qa_gold");
            Assert.IsNotNull(gold);
            var bag = new Bag();
            var progress = new Progression(ext, bag);
            Assert.IsFalse(MiningRules.CanBreak(progress.CurrentTool.grade, gold.hardness));
            progress.SetToolTier("pickaxe", 2);
            Assert.IsTrue(MiningRules.CanBreak(progress.CurrentTool.grade, gold.hardness));
            Assert.IsTrue(bag.TryAdd(gold));
            Assert.AreEqual(40, progress.Sell(bag));
            int goldIndex = System.Array.IndexOf(ext.minerals, gold);
            var cells = RoomLayout.Generate(ext.room, ext.minerals, ext.room.seed);
            int count = 0;
            foreach (var c in cells) if (c == goldIndex) count++;
            Assert.Greater(count, 0, "new mineral not placed in room");
        }

        [Test]
        public void Extend_NewToolTierFromJson_NoCodeChange()
        {
            var json = Resources.Load<TextAsset>("M0Balance").text;
            const string extra = "{ \"id\": \"pickaxe4\", \"family\": \"pickaxe\", \"name\": \"곡괭이\", \"mode\": \"strike\", \"tier\": 4, \"grade\": 4, \"power\": 4, \"hitsPerSecond\": 3, \"radius\": 0, \"maxTargets\": 1, \"reach\": 3.4, \"price\": 500, \"requiresFamily\": \"\", \"requiresTier\": 0 },";
            int at = json.IndexOf("\"tools\": [") + "\"tools\": [".Length;
            json = json.Insert(at, extra);
            var ext = BalanceData.Load(json);
            var progress = new Progression(ext, new Bag());
            progress.SetMoney(1000000);
            for (int i = 0; i < 3; i++) Assert.AreEqual(PurchaseResult.Success, progress.TryPurchase("tool:pickaxe"));
            Assert.AreEqual(4, progress.OwnedTier("pickaxe"));
            Assert.AreEqual(OfferState.Available, progress.FindOffer("tool:drill").state);
        }
    }

}
