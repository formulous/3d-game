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

        IEnumerator StrikeUntilBroken(Vector3Int cell, int max = 60)
        {
            for (int i = 0; i < max; i++)
            {
                var chunk = game.Field.ChunkAt(cell);
                if (chunk == null || chunk.IsBroken) yield break;
                game.Hooks.Strike(chunk);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator D25_WallBreach_OpensThreeByThreeThroughToCavern()
        {
            yield return Start();
            game.Hooks.SetToolTier("pickaxe", 4);
            var w = game.World;
            var start = game.Hooks.StartColumn();
            int x = start.x, y = w.zoneFloor, last = w.wallBand.yMax - 1;
            game.Hooks.Dig(new Vector3Int(x, y, start.z), new Vector3Int(x, y, last - 1));
            game.Player.Teleport(new Vector3((x + 0.5f) * w.cellSize, y * w.cellSize + 0.1f, (last - 1 + 0.5f) * w.cellSize), 0f, 0f);
            yield return Seconds(0.3f);
            Assert.AreEqual(-1f, game.StrongWallOpenedAt, "wall opened by silent digging");
            var breaches = new List<UgGame.BreachInfo>();
            game.Breached += b => breaches.Add(b);
            yield return StrikeUntilBroken(new Vector3Int(x, y, last));
            yield return Seconds(0.5f);
            Assert.AreEqual(1, breaches.Count, "Breached not fired once");
            var info = breaches[0];
            Assert.IsFalse(info.floor);
            Assert.AreEqual("cavern1", info.nextAreaId);
            Assert.GreaterOrEqual(info.cleared, 6, "breach cleared too little");
            int solid = 0;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = 0; dy <= 1; dy++)
                    if (game.Field.IsSolid(new Vector3Int(x + dx, y + dy, last))) solid++;
            Assert.AreEqual(0, solid, "3x3 around the breach not opened");
            int z = last + 1, blocked = 0;
            for (; z < w.depth && z < last + 16 && w.kind[x, z] != UgColumn.CavernAir; z++)
                if (game.Field.IsSolid(new Vector3Int(x, y, z)) || game.Field.IsSolid(new Vector3Int(x, y + 1, z))) blocked++;
            Assert.AreEqual(0, blocked, "rock left between the breach and the cavern");
            Assert.AreEqual(UgColumn.CavernAir, w.kind[x, z], "breach does not reach cavern air within 15m");
            Debug.Log($"[QA] wall breach cleared {info.cleared}, cavern air {z - last} cells behind");
        }

        [UnityTest]
        public IEnumerator D25_FloorBreach_OpensPlateAndFiresOnce()
        {
            yield return Start();
            game.Hooks.SetToolTier("pickaxe", 5);
            game.Hooks.SetToolTier("drill", 3);
            game.Hooks.TeleportToCavern();
            yield return Seconds(0.3f);
            var w = game.World;
            var c = w.pitCenter;
            int top = w.surface[c.x, c.y];
            if (top > w.plateTop) game.Hooks.Dig(new Vector3Int(c.x, top, c.y), new Vector3Int(c.x, w.plateTop, c.y));
            game.Hooks.Dig(new Vector3Int(c.x, w.plateTop - 1, c.y), new Vector3Int(c.x, w.cavernLimit + 1, c.y));
            yield return Seconds(0.3f);
            Assert.AreEqual(-1f, game.StrongFloorOpenedAt, "floor opened by silent digging above the bottom layer");
            game.Player.Teleport(new Vector3((c.x + 0.5f) * w.cellSize, (w.cavernLimit + 1) * w.cellSize + 0.1f, (c.y + 0.5f) * w.cellSize), 0f, 0f);
            yield return Seconds(0.5f);
            var breaches = new List<UgGame.BreachInfo>();
            game.Breached += b => breaches.Add(b);
            var plateCell = new Vector3Int(c.x, w.cavernLimit, c.y);
            Assert.AreEqual(w.plateIndex, w.layout[c.x, w.cavernLimit, c.y], "no plate at the bottom layer of the pit");
            yield return StrikeUntilBroken(plateCell, 200);
            yield return Seconds(0.5f);
            Assert.AreEqual(1, breaches.Count, "floor Breached not fired once");
            Assert.IsTrue(breaches[0].floor);
            Assert.AreEqual("crystal", breaches[0].nextAreaId);
            int left = 0;
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                    for (int y = w.cavernLimit; y < w.plateTop; y++)
                        if (w.hole[c.x + dx, c.y + dz] && game.Field.IsSolid(new Vector3Int(c.x + dx, y, c.y + dz))) left++;
            Assert.AreEqual(0, left, "plate cells left in the 3x3 breach");
            Debug.Log($"[QA] floor breach cleared {breaches[0].cleared}");
        }

        [UnityTest]
        public IEnumerator NearestBase_IsBaseOfCurrentZone()
        {
            yield return Start();
            game.Hooks.SetToolTier("pickaxe", 4);
            game.Hooks.TeleportToCavern();
            yield return Seconds(0.3f);
            Assert.AreEqual(game.Balance.underground.cavern.id, game.NearestBase.id, "past the wall the nearest base should be the cavern base");
            game.Hooks.TeleportToStrongWall();
            yield return Seconds(0.3f);
            Assert.AreEqual("start", game.NearestBase.id, "before the wall the nearest base should be the start base");
        }

        [UnityTest]
        public IEnumerator Heartstone_FiveStages_EndingAfterSlow()
        {
            yield return Start();
            game.Hooks.SetToolTier("pickaxe", 5);
            game.Hooks.SetToolTier("drill", 5);
            game.Hooks.SetToolTier("charge", 5);
            Assert.IsTrue(game.Hooks.EnterSector(1));
            yield return Seconds(0.5f);
            Assert.IsTrue(game.Hooks.TeleportToHeartstone());
            yield return Seconds(0.3f);
            var cell = game.World.heartCell;
            var stages = new List<int>();
            int mined = 0;
            game.HeartStage += (n, total, at) => { stages.Add(n); Assert.AreEqual(5, total); };
            game.HeartstoneMined += () => mined++;
            int strikes = 0;
            while (strikes < 200)
            {
                var chunk = game.Field.ChunkAt(cell);
                if (chunk == null || chunk.IsBroken) break;
                int before = stages.Count;
                game.Hooks.Strike(chunk);
                strikes++;
                Assert.LessOrEqual(stages.Count - before, 1, "one strike skipped a heart stage");
                yield return null;
            }
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, stages, "heart stages not 1..5 in order");
            Assert.GreaterOrEqual(strikes, 5, "heartstone broke in fewer than 5 strikes");
            Assert.GreaterOrEqual(game.HeartstoneAt, 0f);
            Assert.AreEqual(0, mined, "ending fired before the slow motion");
            float t = 0f;
            while (mined == 0 && t < 5f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(1, mined, "ending not fired after the slow motion");
            Assert.That(t, Is.InRange(0.5f, 3f), "slow before the ending out of range");
            yield return Seconds(0.5f);
            Assert.AreEqual(1, mined, "ending fired twice");
            float r = 0f;
            float slowSeen = Time.timeScale;
            while (Time.timeScale < 0.9f && r < 5f) { r += Time.unscaledDeltaTime; yield return null; }
            Assert.Greater(Time.timeScale, 0.9f, "time scale still slowed 5s after the ending");
            Debug.Log($"[QA] heartstone strikes {strikes} ending after {t:0.00}s real, scale {slowSeen:0.00} back to normal after {r:0.00}s more");
        }

        [UnityTest]
        public IEnumerator HeartRoom_DiscoveredOnceWhenSeen()
        {
            yield return Start();
            Assert.IsTrue(game.Hooks.EnterSector(1));
            yield return Seconds(0.5f);
            var found = new List<string>();
            game.Discovered += d => found.Add(d.id);
            Assert.IsTrue(game.Hooks.TeleportToHeartstone());
            yield return Seconds(2f);
            Assert.AreEqual(1, found.Count(id => id == "heartroom"), "heartroom discovery not fired once: " + string.Join(",", found));
        }

        static long Hash(UgWorld w)
        {
            long h = 17;
            foreach (var v in w.layout) h = h * 31 + v;
            return h;
        }

        [UnityTest]
        public IEnumerator SectorB_Pregenerated_SameWorld_NoGenerationWait()
        {
            yield return Start();
            Assert.IsTrue(game.Hooks.EnterSector(1));
            yield return null;
            long direct = Hash(game.World);
            float directMs = game.SectorWorldMs;
            yield return Start();
            yield return Seconds(6f);
            Assert.IsTrue(game.Hooks.EnterSector(1));
            yield return null;
            Assert.AreEqual(direct, Hash(game.World), "pregenerated sector B differs from directly generated one");
            Assert.Less(game.SectorWorldMs, 30f, "sector B world still generated on entry");
            Debug.Log($"[QA] sector B world ms direct {directMs:0} warmed {game.SectorWorldMs:0}, load ms {game.SectorLoadMs:0}");
        }

        [UnityTest]
        public IEnumerator Charge2_BuyableAtDeepBase_NotElsewhere()
        {
            yield return Start();
            game.Hooks.SetToolTier("pickaxe", 5);
            game.Hooks.SetToolTier("drill", 5);
            game.Hooks.SetToolTier("charge", 1);
            Assert.IsTrue(game.Hooks.EnterSector(1));
            yield return Seconds(0.5f);
            game.Hooks.TeleportToCavern();
            yield return Seconds(0.5f);
            var deep = game.Bases.FirstOrDefault(b => b.id == "deep");
            Assert.IsNotNull(deep, "no deep base after the stronger wall: " + string.Join(",", game.Bases.Select(b => b.id + (b.active ? "+" : "-"))));
            Assert.IsTrue(deep.active, "deep base inactive");
            Assert.AreEqual("deep", game.NearestBase.id, "nearest base in the deep zone");
            game.Hooks.SetMoney(360000);
            var atCrystal = game.Hooks.ShopEntries("crystal").First(o => o.id == "tool:charge");
            Assert.AreEqual(OfferState.Locked, atCrystal.state, "charge 2 buyable at the crystal base");
            var atDeep = game.Hooks.ShopEntries("deep").First(o => o.id == "tool:charge");
            Assert.AreEqual(2, atDeep.tier);
            Assert.AreEqual(OfferState.Available, atDeep.state, $"charge 2 at deep base: {atDeep.state} {atDeep.reason}");
            Assert.IsTrue(game.Hooks.TeleportToBase("deep"));
            yield return Seconds(0.3f);
            Assert.IsTrue(game.AtShop, "standing at the deep base is not at a shop");
            Assert.AreEqual("deep", game.Focus.id);
            Assert.AreEqual(PurchaseResult.Success, game.TryPurchase("tool:charge"), "could not buy charge 2 at the deep base with 360000");
            Assert.AreEqual(2, game.Progress.OwnedTier("charge"));
            Assert.AreEqual(10000, game.Progress.Money);
            Assert.IsTrue(game.Hooks.TeleportToBase("crystal"));
            yield return Seconds(0.3f);
            game.Hooks.SetMoney(700000);
            Assert.AreNotEqual(PurchaseResult.Success, game.TryPurchase("tool:charge"), "bought charge 3 at the crystal base");
        }

        [UnityTest]
        public IEnumerator Charge2_BuyableFromWallPassage_PortableShop()
        {
            yield return Start();
            game.Hooks.SetToolTier("pickaxe", 5);
            game.Hooks.SetToolTier("drill", 5);
            game.Hooks.SetToolTier("charge", 1);
            game.Hooks.SetGearTier("shop", 1);
            Assert.IsTrue(game.Hooks.EnterSector(1));
            yield return Seconds(0.5f);
            game.Hooks.TeleportToCavern();
            yield return Seconds(0.5f);
            var w = game.World;
            var start = game.Hooks.StartColumn();
            for (int z = w.wallBand.yMin + 1; z < w.wallBand.yMax; z += 3)
            {
                game.Player.Teleport(new Vector3((start.x + 0.5f) * w.cellSize, start.y * w.cellSize + 0.1f, (z + 0.5f) * w.cellSize), 0f, 0f);
                yield return Seconds(0.2f);
                Assert.AreEqual("deep", game.NearestBase.id, $"wall passage z={z} (band {w.wallBand.yMin}..{w.wallBand.yMax}) judged as {game.NearestBase.id}");
            }
            game.Hooks.SetMoney(360000);
            Assert.AreEqual(PurchaseResult.Success, game.TryPurchase("tool:charge"), "charge 2 not bought from the wall passage");
        }
    }
}
