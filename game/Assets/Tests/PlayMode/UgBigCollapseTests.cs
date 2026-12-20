using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game.Gameplay;
using Game.Systems;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public class UgBigCollapseTests
    {
        const int Seed = 7;
        UgGame game;
        int savedBatch;

        [TearDown]
        public void TearDown()
        {
            if (game != null)
            {
                game.Balance.feel.collapseBatch = savedBatch;
                game.Shutdown();
            }
            game = null;
            SaveStore.EnabledOverride = null;
        }

        IEnumerator Start(UgSave save = null, byte[] dug = null)
        {
            if (game != null)
            {
                game.Balance.feel.collapseBatch = savedBatch;
                game.Shutdown();
            }
            game = null;
            yield return null;
            SaveStore.EnabledOverride = false;
            game = UgGame.StartGame(new UgOptions { seed = Seed, save = save, dug = dug });
            savedBatch = game.Balance.feel.collapseBatch;
            game.Hooks.SetToolTier("pickaxe", 5);
            game.Hooks.SetToolTier("drill", 5);
            game.Hooks.SetToolTier("charge", 5);
            game.Hooks.SetBagTier(99);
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

        static readonly MethodInfo RemoveSilentlyM = typeof(CaveRoom).GetMethod("RemoveSilently", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly MethodInfo SolveM = typeof(CaveRoom).GetMethod("SolveCollapse", BindingFlags.Instance | BindingFlags.NonPublic);

        void Remove(Vector3Int c) => RemoveSilentlyM.Invoke(game.Field, new object[] { c });
        int Solve() => (int)SolveM.Invoke(game.Field, new object[] { game.Progress.CurrentTool.grade, true });

        RectInt BlockArea(int index)
        {
            var w = game.World;
            int height = w.ceil[w.startRoom.xMin, w.startRoom.yMin - 3] - w.zoneLimit;
            int side = Mathf.CeilToInt(Mathf.Sqrt(460f / Mathf.Max(1, height - 1)));
            int x0 = w.startRoom.xMin - 6 - side - index * (side + 4);
            int z0 = w.startRoom.yMin + 1;
            return new RectInt(x0, z0, side, side);
        }

        int PrepareBlock(RectInt a)
        {
            var w = game.World;
            int top = 0;
            for (int x = a.xMin - 1; x <= a.xMax; x++)
                for (int z = a.yMin - 1; z <= a.yMax; z++)
                    top = Mathf.Max(top, w.ceil[x, z]);
            for (int x = a.xMin - 1; x <= a.xMax; x++)
                for (int z = a.yMin - 1; z <= a.yMax; z++)
                {
                    bool ring = x < a.xMin || x >= a.xMax || z < a.yMin || z >= a.yMax;
                    if (ring) { for (int y = w.zoneLimit; y < top; y++) Remove(new Vector3Int(x, y, z)); }
                    else Remove(new Vector3Int(x, w.zoneLimit, z));
                }
            return CountSolid(a);
        }

        int CountSolid(RectInt a)
        {
            var w = game.World;
            int n = 0;
            for (int x = a.xMin; x < a.xMax; x++)
                for (int z = a.yMin; z < a.yMax; z++)
                    for (int y = w.zoneLimit; y < w.ceil[x, z] + 1; y++)
                        if (game.Field.IsSolid(new Vector3Int(x, y, z))) n++;
            return n;
        }

        IEnumerator WaitSettled(float max = 20f)
        {
            float t = 0f;
            while ((game.Field.FallingCount > 0 || game.Field.PendingCollapse > 0) && t < max)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return Seconds(0.5f);
        }

        struct Outcome
        {
            public int solidBefore, collapsedEvent, eventCount, solidAfter, framesToClear, pieces, bagValue, bagCount, leftover;
        }

        IEnumerator RunCollapse(int batch, System.Action<Outcome> done)
        {
            yield return Start();
            game.Balance.feel.collapseBatch = batch;
            var area = BlockArea(0);
            var o = new Outcome();
            o.solidBefore = PrepareBlock(area);
            var events = new List<int>();
            game.Collapsed += n => events.Add(n);
            Random.InitState(1234);
            Solve();
            int frames = 0;
            while (game.Field.PendingCollapse > 0 && frames < 200) { frames++; yield return null; }
            o.framesToClear = frames;
            yield return WaitSettled();
            o.eventCount = events.Count;
            foreach (var e in events) o.collapsedEvent += e;
            o.solidAfter = CountSolid(area);
            o.leftover = Solve();
            yield return WaitSettled();
            o.pieces = game.Pieces.ActiveCount;
            game.Hooks.CollectAll();
            o.bagValue = game.Bag.SellValue;
            o.bagCount = 0;
            foreach (var m in game.Balance.minerals) o.bagCount += game.Bag.CountOf(m.id);
            done(o);
        }

        [UnityTest]
        public IEnumerator BigCollapse_SplitMatchesSingle_NoFloatingLeft()
        {
            Outcome split = default, single = default;
            yield return RunCollapse(150, r => split = r);
            yield return RunCollapse(100000, r => single = r);
            Debug.Log($"[QA] big collapse split: before {split.solidBefore} event {split.collapsedEvent}x{split.eventCount} frames {split.framesToClear} after {split.solidAfter} leftover {split.leftover} pieces {split.pieces} bag {split.bagCount}/{split.bagValue}");
            Debug.Log($"[QA] big collapse single: before {single.solidBefore} event {single.collapsedEvent}x{single.eventCount} frames {single.framesToClear} after {single.solidAfter} leftover {single.leftover} pieces {single.pieces} bag {single.bagCount}/{single.bagValue}");
            Assert.GreaterOrEqual(split.solidBefore, 400, "block smaller than 400 chunks");
            Assert.Greater(split.framesToClear, 1, "split path not used");
            Assert.AreEqual(0, split.solidAfter, "floating chunks left after split collapse");
            Assert.AreEqual(0, split.leftover, "unsupported chunks found after split collapse");
            Assert.AreEqual(0, single.solidAfter);
            Assert.AreEqual(single.solidBefore, split.solidBefore);
            Assert.AreEqual(single.collapsedEvent, split.collapsedEvent, "collapse count differs");
            Assert.AreEqual(single.eventCount, split.eventCount, "collapse event fired a different number of times");
            Assert.AreEqual(single.bagValue, split.bagValue, "collected value differs");
            Assert.AreEqual(single.bagCount, split.bagCount, "collected piece count differs");
        }

        [UnityTest]
        public IEnumerator BigCollapse_SaveMidWave_NoFloatingAfterLoad()
        {
            yield return Start();
            var area = BlockArea(0);
            int before = PrepareBlock(area);
            Assert.GreaterOrEqual(before, 400);
            Solve();
            yield return null;
            int pending = game.Field.PendingCollapse;
            Assert.Greater(pending, 0, "wave already finished, cannot save mid-wave");
            var save = JsonUtility.FromJson<UgSave>(JsonUtility.ToJson(game.ExportState()));
            var dug = game.ExportDug();
            yield return Start(save, dug);
            yield return Seconds(0.5f);
            yield return WaitSettled();
            int solid = CountSolid(area);
            int leftover = Solve();
            yield return WaitSettled();
            int solidAfterSolve = CountSolid(area);
            Debug.Log($"[QA] save mid-wave: before {before} pending at save {pending} solid after load {solid} loose found {leftover} solid after solve {solidAfterSolve}");
            Assert.AreEqual(0, solid, $"{solid} floating chunks restored after loading a mid-wave save");
        }

        [UnityTest]
        public IEnumerator BigCollapse_SecondCollapseDuringWave_NoException()
        {
            yield return Start();
            var a = BlockArea(0);
            var b = BlockArea(1);
            int na = PrepareBlock(a);
            var events = new List<int>();
            game.Collapsed += n => events.Add(n);
            Solve();
            yield return null;
            Assert.Greater(game.Field.PendingCollapse, 0);
            int nb = PrepareBlock(b);
            Solve();
            yield return null;
            game.Hooks.Dig(new Vector3Int(a.xMin + 1, game.World.zoneLimit + 3, a.yMin + 1), new Vector3Int(a.xMin + 1, game.World.zoneLimit + 3, a.yMin + 1));
            Solve();
            yield return null;
            Solve();
            yield return WaitSettled();
            int left = CountSolid(a) + CountSolid(b);
            Debug.Log($"[QA] overlapping collapse: a {na} b {nb} events {string.Join(",", events)} left {left}");
            Assert.AreEqual(0, left, "chunks left after overlapping collapses");
        }
    }
}
