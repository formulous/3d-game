using System.Collections.Generic;
using System.Linq;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public class UgQaWorldTests
    {
        static readonly int[] Seeds = Enumerable.Range(1, 20).ToArray();

        static ToolDef FirstToolThatBreaks(BalanceData data, int hardness)
        {
            return data.tools.Where(t => t.family == "pickaxe" && MiningRules.CanBreak(t.grade, hardness)).OrderBy(t => t.tier).FirstOrDefault();
        }

        static float BreakSeconds(MineralDef m, ToolDef tool)
        {
            return Mathf.Ceil(m.durability / tool.power - 0.0001f) / tool.hitsPerSecond;
        }

        [Test]
        public void DigLayer_FourHigh_NoChunksAboveOrBelow()
        {
            var data = BalanceData.LoadUg();
            foreach (int seed in Seeds)
            {
                var w = UgLayout.Generate(data, seed);
                int badKind = 0, badHeight = 0, outside = 0, space = 0;
                string first = null;
                for (int x = w.zone.xMin; x < w.zone.xMax; x++)
                {
                    for (int z = w.zone.yMin; z < w.zone.yMax; z++)
                    {
                        if (w.kind[x, z] != UgColumn.Zone) { badKind++; first = first ?? $"kind ({x},{z})"; }
                        if (w.ceil[x, z] - w.ground[x, z] != w.digHeight) { badHeight++; first = first ?? $"height ({x},{z})"; }
                        int g = w.ground[x, z], c = w.ceil[x, z];
                        for (int y = 0; y < w.height; y++)
                        {
                            bool inLayer = y >= g && y < c;
                            if (!inLayer && w.layout[x, y, z] >= 0) { outside++; first = first ?? $"chunk ({x},{y},{z})"; }
                            if (inLayer != w.IsSpace(x, y, z)) { space++; first = first ?? $"space ({x},{y},{z})"; }
                        }
                    }
                }
                Assert.AreEqual(0, badKind + badHeight + outside + space, $"seed {seed} kind {badKind} height {badHeight} outsideChunks {outside} space {space} first {first}");
            }
        }

        [Test]
        public void OpenColumns_HaveHeadroom_CavernInsideRect()
        {
            var data = BalanceData.LoadUg();
            float need = data.player.height;
            foreach (int seed in Seeds)
            {
                var w = UgLayout.Generate(data, seed);
                Assert.AreEqual(w.width + 1, w.floorCorner.GetLength(0));
                Assert.AreEqual(w.depth + 1, w.floorCorner.GetLength(1));
                int noSpace = 0, outRect = 0, low = 0;
                string first = null;
                for (int x = 0; x < w.width; x++)
                {
                    for (int z = 0; z < w.depth; z++)
                    {
                        if (!w.open[x, z]) continue;
                        if (w.ground[x, z] >= w.ceil[x, z]) { noSpace++; first = first ?? $"space ({x},{z})"; }
                        if (w.kind[x, z] != UgColumn.CavernAir) continue;
                        if (!w.cavern.Contains(new Vector2Int(x, z))) { outRect++; first = first ?? $"rect ({x},{z})"; }
                        for (int dx = 0; dx <= 1; dx++)
                            for (int dz = 0; dz <= 1; dz++)
                                if (w.ceilCorner[x + dx, z + dz] - w.floorCorner[x + dx, z + dz] < need) { low++; first = first ?? $"low ({x + dx},{z + dz})"; }
                    }
                }
                Assert.AreEqual(0, noSpace + outRect + low, $"seed {seed} noSpace {noSpace} outsideRect {outRect} low {low} first {first}");
            }
        }

        [Test]
        public void StrongWall_TunnelTakesAboutAMinute()
        {
            var data = BalanceData.LoadUg();
            var gate = data.FindMineral(data.underground.wall.mineral);
            var tool = FirstToolThatBreaks(data, gate.hardness);
            Assert.IsNotNull(tool, "no pickaxe breaks the strong wall");
            int chunks = data.underground.wall.thickness * 2;
            float seconds = chunks * BreakSeconds(gate, tool);
            Debug.Log($"[QA] strong wall: pickaxe {tool.tier}, {chunks} chunks, {seconds:0.0}s pure strike time");
            Assert.That(seconds, Is.InRange(35f, 90f), "strong wall tunnel time (pure strikes, 2-high, 1-wide)");
            var next = data.tools.Where(t => t.family == "pickaxe" && t.tier == tool.tier + 1).FirstOrDefault();
            if (next != null) Assert.Greater(chunks * BreakSeconds(gate, next), 15f, "next tier makes the wall trivial");
        }

        [Test]
        public void StrongWall_StraightSoftRouteWithinFiveMinutes()
        {
            var data = BalanceData.LoadUg();
            var tool = data.tools.First(t => t.family == "pickaxe" && t.tier == 1);
            float walk = 1f / data.player.moveSpeed;
            var steps = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            float worst = 0f;
            foreach (int seed in Seeds)
            {
                var w = UgLayout.Generate(data, seed);
                var cost = new float[w.width, w.depth];
                for (int x = 0; x < w.width; x++)
                    for (int z = 0; z < w.depth; z++) cost[x, z] = float.MaxValue;
                var open = new List<Vector2Int>();
                var room = w.startRoom;
                for (int x = room.xMin; x < room.xMax; x++)
                {
                    for (int z = room.yMin; z < room.yMax; z++)
                    {
                        cost[x, z] = 0f;
                        open.Add(new Vector2Int(x, z));
                    }
                }
                float best = float.MaxValue;
                while (open.Count > 0)
                {
                    int bi = 0;
                    for (int i = 1; i < open.Count; i++) if (cost[open[i].x, open[i].y] < cost[open[bi].x, open[bi].y]) bi = i;
                    var c = open[bi];
                    open.RemoveAt(bi);
                    float cc = cost[c.x, c.y];
                    if (c.y == w.wallBand.yMin - 1) best = Mathf.Min(best, cc);
                    foreach (var s in steps)
                    {
                        int x = c.x + s.x, z = c.y + s.y;
                        if (!w.zone.Contains(new Vector2Int(x, z)) || !w.SoftColumn(x, z)) continue;
                        float add = walk;
                        int g = w.ground[x, z];
                        for (int y = g; y < g + 2; y++)
                        {
                            var m = w.MineralAt(x, y, z);
                            if (m != null) add += BreakSeconds(m, tool);
                        }
                        if (cc + add < cost[x, z])
                        {
                            if (cost[x, z] == float.MaxValue) open.Add(new Vector2Int(x, z));
                            cost[x, z] = cc + add;
                        }
                    }
                }
                Assert.Less(best, float.MaxValue, $"seed {seed} no soft route to the strong wall");
                worst = Mathf.Max(worst, best);
            }
            Debug.Log($"[QA] straight soft route to strong wall, worst of 20 seeds: {worst:0.0}s");
            Assert.Less(worst, 120f, "even the direct route eats most of the 5-minute budget");
        }

        [Test]
        public void DataOnly_NewOreAndVein_Generated()
        {
            var data = BalanceData.LoadUg();
            var copper = data.FindMineral("copper");
            var qa = JsonUtility.FromJson<MineralDef>(JsonUtility.ToJson(copper));
            qa.id = "qa_ore";
            qa.name = "QA 광석";
            data.minerals = data.minerals.Concat(new[] { qa }).ToArray();
            var vein = new UgVeinDef { id = "qa_ore", ores = new[] { new CompDef { mineral = "qa_ore", share = 1f } }, count = 4, sizeMin = 8, sizeMax = 12 };
            data.underground.veins = data.underground.veins.Concat(new[] { vein }).ToArray();
            var reloaded = BalanceData.LoadUg(JsonUtility.ToJson(data));
            Assert.IsNotNull(reloaded.FindMineral("qa_ore"));

            var w = UgLayout.Generate(reloaded, 3);
            int cells = 0, traces = 0;
            for (int x = 0; x < w.width; x++)
                for (int y = 0; y < w.height; y++)
                    for (int z = 0; z < w.depth; z++)
                    {
                        var m = w.MineralAt(x, y, z);
                        if (m != null && m.id == "qa_ore") cells++;
                        var t = w.TraceAt(x, y, z);
                        if (t != null && t.id == "qa_ore") traces++;
                    }
            Assert.Greater(cells, 0, "new ore from JSON not placed");
            Assert.Greater(traces, 0, "new ore has no traces");
            Assert.IsTrue(w.veins.Any(v => v.def == "qa_ore"));
        }
    }
}
