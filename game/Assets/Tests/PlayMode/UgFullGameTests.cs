using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.Gameplay;
using Game.Systems;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public class UgFullGameTests
    {
        const int Seed = 7;
        UgGame game;

        [TearDown]
        public void TearDown()
        {
            if (game != null) game.Shutdown();
            game = null;
            SaveStore.EnabledOverride = null;
        }

        IEnumerator Start(UgSave save = null, byte[] dug = null)
        {
            if (game != null) game.Shutdown();
            game = null;
            yield return null;
            SaveStore.EnabledOverride = false;
            game = UgGame.StartGame(new UgOptions { seed = Seed, save = save, dug = dug });
            yield return null;
            yield return null;
        }

        static IEnumerator Seconds(float s)
        {
            float t = 0f;
            while (t < s)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        static readonly string[] AreaOrder = { "", "cavern1", "crystal", "deep" };

        [Test]
        public void Data_ToolLadder_FifteenTiers_RisingPriceGradeArea()
        {
            var data = BalanceData.LoadUg();
            foreach (var family in new[] { "pickaxe", "drill", "charge" })
                Assert.AreEqual(5, data.tools.Count(t => t.family == family), family + " tiers");
            var ladder = data.tools.OrderBy(t => t.grade).ToArray();
            Assert.AreEqual(15, ladder.Length);
            for (int i = 1; i < ladder.Length; i++)
            {
                Assert.Greater(ladder[i].price, ladder[i - 1].price, $"{ladder[i].id} price not above {ladder[i - 1].id}");
                Assert.Greater(ladder[i].grade, ladder[i - 1].grade);
                int a = System.Array.IndexOf(AreaOrder, ladder[i].area ?? "");
                int b = System.Array.IndexOf(AreaOrder, ladder[i - 1].area ?? "");
                Assert.GreaterOrEqual(a, 0, $"{ladder[i].id} unknown area {ladder[i].area}");
                Assert.GreaterOrEqual(a, b, $"{ladder[i].id} sold in an earlier area than {ladder[i - 1].id}");
            }
            var kinds = data.gears.Select(g => g.id).Distinct().ToArray();
            CollectionAssert.IsSubsetOf(new[] { "boots", "magnet", "lamp", "detector", "shop", "elevator" }, kinds, "gear kinds (D19)");
        }

        [UnityTest]
        public IEnumerator SectorB_Enter_DepthMapZone()
        {
            yield return Start();
            Assert.AreEqual(2, game.SectorCount);
            int mapChanged = 0;
            var areas = new List<string>();
            game.MapSectorChanged += () => mapChanged++;
            game.AreaEntered += a => areas.Add(a.id);
            int w = game.MapWidth;
            Assert.IsTrue(game.Hooks.EnterSector(1), "EnterSector(1) failed");
            yield return Seconds(0.8f);
            Assert.AreEqual(1, game.Sector);
            Assert.AreEqual(1, mapChanged, "MapSectorChanged not fired once");
            Assert.That(game.PlayerDepth, Is.InRange(135f, 205f), "crystal depth");
            Assert.IsTrue(game.Zones.First(z => z.id == "crystal").entered, "crystal zone not entered");
            Assert.IsTrue(game.ValidStand(game.Player.Position), "landed inside rock");
            Debug.Log($"[QA] sector B depth {game.PlayerDepth:0.0} map {w} -> {game.MapWidth} areas {string.Join(",", areas)}");
        }

        [UnityTest]
        public IEnumerator Heartstone_ForceEnding_FiresOnce_Records()
        {
            yield return Start();
            int fired = 0;
            game.HeartstoneMined += () => fired++;
            Assert.IsTrue(game.Hooks.EnterSector(1));
            yield return Seconds(0.5f);
            Assert.IsTrue(game.Hooks.TeleportToHeartstone(), "no heartstone in sector B");
            yield return Seconds(0.5f);
            Assert.That(game.PlayerDepth, Is.InRange(290f, 310f), "heartstone room depth");
            game.ForceEnding();
            game.ForceEnding();
            Assert.AreEqual(1, fired, "HeartstoneMined not exactly once");
            Assert.GreaterOrEqual(game.HeartstoneAt, 0f);
            Assert.GreaterOrEqual(game.MaxDepth, 290f);
            var save = game.ExportState();
            Assert.GreaterOrEqual(save.heartstoneAt, 0f, "heartstoneAt not saved");
        }

        [UnityTest]
        public IEnumerator Elevator_TravelBetweenReachedBases()
        {
            yield return Start();
            game.Hooks.SetToolTier("pickaxe", 4);
            game.Hooks.TeleportToCavern();
            yield return Seconds(0.5f);
            Assert.IsTrue(game.Hooks.TeleportToBase("start"));
            yield return null;
            Assert.IsFalse(game.CanTravel(game.Balance.underground.cavern.id), "travel without elevator");
            game.Hooks.SetGearTier("elevator", 1);
            Assert.IsTrue(game.HasElevator);
            Assert.IsTrue(game.CanTravel(game.Balance.underground.cavern.id), "cannot travel to reached cavern base");
            Assert.IsTrue(game.TravelTo(game.Balance.underground.cavern.id));
            yield return null;
            Assert.IsTrue(game.ValidStand(game.Player.Position));
            Assert.AreEqual(game.Balance.underground.cavern.id, game.NearestBase.id);
            Assert.IsTrue(game.TravelTargets().All(b => b.active), "inactive base in travel list");
        }

        [UnityTest]
        public IEnumerator Detector_RangeByTier()
        {
            yield return Start();
            var hits = new List<DetectHit>();
            game.Detect(hits);
            Assert.AreEqual(0, hits.Count, "detector works without buying");
            game.Hooks.SetGearTier("detector", 1);
            game.Detect(hits);
            float range = game.Balance.gears.First(g => g.id == "detector" && g.tier == 1).value;
            Assert.IsTrue(hits.All(h => Vector3.Distance(h.position, game.Player.Position) <= range + 0.01f), "hit outside range");
            Assert.IsTrue(hits.All(h => h.mineral != null && h.mineral.IsOre));
            int near = hits.Count;
            game.Hooks.SetGearTier("detector", 3);
            game.Detect(hits);
            Assert.GreaterOrEqual(hits.Count, near, "higher tier sees fewer veins");
            Assert.Greater(hits.Count, 0, "tier 3 sees no vein from start");
        }

        [UnityTest]
        public IEnumerator Save_InSectorB_RestoresSector()
        {
            yield return Start();
            Assert.IsTrue(game.Hooks.EnterSector(1));
            yield return Seconds(0.6f);
            float depth = game.PlayerDepth;
            var save = JsonUtility.FromJson<UgSave>(JsonUtility.ToJson(game.ExportState()));
            var dug = game.ExportDug();
            yield return Start(save, dug);
            yield return Seconds(0.6f);
            Assert.AreEqual(1, game.Sector, "sector not restored");
            Assert.AreEqual(depth, game.PlayerDepth, 2f, "depth not restored");
            Assert.IsTrue(game.ValidStand(game.Player.Position));
        }

        [UnityTest]
        public IEnumerator StrongFloor_NeedsGradeOfPlate()
        {
            yield return Start();
            var plate = game.Balance.minerals[game.World.plateIndex];
            var weak = game.Balance.tools.Where(t => t.grade < plate.hardness).OrderByDescending(t => t.grade).First();
            var strong = game.Balance.tools.Where(t => t.grade >= plate.hardness).OrderBy(t => t.grade).First();
            Assert.IsFalse(MiningRules.CanBreak(weak.grade, plate.hardness), weak.id + " breaks the strong floor");
            Assert.IsTrue(MiningRules.CanBreak(strong.grade, plate.hardness), strong.id + " cannot break the strong floor");
            Assert.AreEqual("cavern1", strong.area ?? "", "first tool for the strong floor not sold in the cavern");
            Debug.Log($"[QA] strong floor {plate.id} hardness {plate.hardness}: first tool {strong.id} ({strong.price})");
        }

        [UnityTest]
        public IEnumerator NextGate_WallThenFloorThenHeart_ReadyOnce()
        {
            yield return Start();
            Assert.IsTrue(game.NextGate(out _, out string label, out bool ok), "no gate at start");
            Assert.AreEqual(game.Balance.minerals[game.World.wallIndex].name, label);
            Assert.IsFalse(ok, "strong wall breakable with pickaxe 1");
            var ready = new List<string>();
            game.GateReady += l => ready.Add(l);
            game.Hooks.SetToolTier("pickaxe", 4);
            yield return Seconds(0.6f);
            Assert.IsTrue(game.NextGate(out _, out label, out ok));
            Assert.IsTrue(ok, "strong wall not breakable with pickaxe 4");
            Assert.AreEqual(1, ready.Count, "GateReady not fired once for the wall: " + string.Join(",", ready));
            game.Hooks.TeleportToCavern();
            yield return Seconds(0.6f);
            Assert.IsTrue(game.NextGate(out var floorPos, out label, out ok), "no strong floor gate after the wall");
            Assert.AreEqual(game.Balance.minerals[game.World.plateIndex].name, label);
            Assert.IsFalse(ok, "strong floor breakable with pickaxe 4");
            Assert.Greater(game.World.DepthOf(floorPos.y), 100f, "strong floor gate not deep");
            Assert.IsTrue(game.Hooks.EnterSector(1));
            yield return Seconds(0.6f);
            Assert.IsTrue(game.NextGate(out _, out label, out ok), "no gate in sector B");
            Debug.Log($"[QA] sector B first gate {label} breakable {ok}");
            Assert.AreEqual(1, ready.Count, "GateReady fired again: " + string.Join(",", ready));
        }
    }
}
