using System.Collections;
using System.Diagnostics;
using System.IO;
using Game.Gameplay;
using Game.Systems;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace Game.Tests.PlayMode
{
    public class UgSaveRobustnessTests
    {
        const int Seed = 7;
        UgGame game;
        string dir;
        int areaEvents;

        [SetUp]
        public void SetUp()
        {
            SaveStore.EnabledOverride = true;
            SaveStore.Kind = "ug";
            dir = Path.Combine(Application.temporaryCachePath, "qa-ug-save-tests");
            Directory.CreateDirectory(dir);
            SaveStore.FilePath = Path.Combine(dir, "save.json");
            if (File.Exists(SaveStore.FilePath)) File.Delete(SaveStore.FilePath);
        }

        [TearDown]
        public void TearDown()
        {
            LogAssert.ignoreFailingMessages = false;
            if (game != null) game.Shutdown();
            game = null;
            SaveStore.FilePath = null;
            SaveStore.EnabledOverride = null;
            SaveStore.Kind = null;
            Time.timeScale = 1f;
        }

        IEnumerator Start(UgSave save = null, byte[] dug = null)
        {
            if (game != null) game.Shutdown();
            game = null;
            yield return null;
            game = UgGame.StartGame(new UgOptions { seed = Seed, save = save, dug = dug });
            areaEvents = 0;
            game.AreaEntered += _ => areaEvents++;
            yield return null;
            yield return null;
        }

        static UgSave Clone(UgSave save)
        {
            return JsonUtility.FromJson<UgSave>(JsonUtility.ToJson(save));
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

        bool NearStart()
        {
            var p = game.Player.Position;
            var s = game.World.startSpawn;
            return new Vector2(p.x - s.x, p.z - s.z).magnitude < 2.5f;
        }

        byte[] MapBytes()
        {
            var buf = new byte[game.MapWidth * game.MapDepth];
            game.CopyMap(buf);
            return buf;
        }

        static string NoClock(UgSave s)
        {
            var c = Clone(s);
            c.playerPosition = Vector3.zero;
            c.yaw = c.pitch = 0f;
            c.playTime = 0f;
            return JsonUtility.ToJson(c);
        }

        [UnityTest]
        public IEnumerator RoundTrip_AfterCavern_RestoresDugMapBasesNoRepeatBanner()
        {
            yield return Start();
            game.Hooks.SetToolTier("pickaxe", 4);
            game.Hooks.SetMoney(777);
            game.Hooks.TeleportToCavern();
            yield return Seconds(1f);
            Assert.IsTrue(game.CavernEntered, "cavern not entered after TeleportToCavern");
            Assert.AreEqual(1, areaEvents, "AreaEntered count on first entry");
            Assert.AreEqual(2, CountActiveBases(), "cavern base not active");
            var save = game.ExportState();
            var dug = game.ExportDug();
            var map = MapBytes();
            var json = JsonUtility.ToJson(save);

            yield return Start(JsonUtility.FromJson<UgSave>(json), (byte[])dug.Clone());
            yield return Seconds(1f);
            Assert.IsTrue(game.DugRestored);
            Assert.IsTrue(game.CavernEntered);
            Assert.AreEqual(0, areaEvents, "region banner event fired again after restore");
            Assert.AreEqual(2, CountActiveBases(), "cavern base missing after restore");
            Assert.AreEqual(dug, game.ExportDug(), "dug bits differ after restore");
            Assert.AreEqual(map, MapBytes(), "map differs after restore");
            Assert.AreEqual(NoClock(JsonUtility.FromJson<UgSave>(json)), NoClock(game.ExportState()), "state differs after restore");
            Assert.Less(Vector3.Distance(save.playerPosition, game.Player.Position), 0.6f, "player not restored in cavern");
        }

        int CountActiveBases()
        {
            int n = 0;
            foreach (var b in game.Bases) if (b.active) n++;
            return n;
        }

        [UnityTest]
        public IEnumerator LargeDug_TenThousandChunks_RoundTripSizeAndTime()
        {
            yield return Start();
            game.Hooks.SetToolTier("pickaxe", 5);
            var zone = game.World.zone;
            int removed = 0;
            for (int x = zone.xMin; x < zone.xMax; x++) removed += game.Hooks.Dig(new Vector3Int(x, 0, zone.yMin), new Vector3Int(x, 0, zone.yMax - 1));
            yield return null;
            Assert.Greater(removed, 8000, "Hooks.Dig removed too few chunks");
            int views = game.Field.ViewCount;
            var sw = Stopwatch.StartNew();
            var dug = game.ExportDug();
            var json = JsonUtility.ToJson(game.ExportState());
            float exportMs = (float)sw.Elapsed.TotalMilliseconds;
            Assert.IsTrue(SaveStore.Write(json, dug, "qa-large"));
            long fileBytes = SaveStore.LastFileBytes;
            float writeMs = SaveStore.LastWriteMs;
            var file = SaveStore.Load();
            Assert.IsNotNull(file);
            var back = SaveStore.WorldOf(file);
            Assert.AreEqual(dug, back, "packed dug differs");
            Debug.Log($"[QA] large dug removed={removed} chunks={game.Field.Chunks.Count} views={views} dugBytes={dug.Length} file={fileBytes}B export={exportMs:0.0}ms write={writeMs:0.0}ms buildMs={game.BuildMs:0}");
            Assert.Less(writeMs + exportMs, 250f, "save too slow for autosave");

            var map = MapBytes();
            sw.Restart();
            yield return Start(JsonUtility.FromJson<UgSave>(file.game), back);
            float restoreMs = (float)sw.Elapsed.TotalMilliseconds;
            Debug.Log($"[QA] large dug restore {restoreMs:0}ms views={game.Field.ViewCount}");
            Assert.IsTrue(game.DugRestored);
            Assert.AreEqual(dug, game.ExportDug());
            Assert.AreEqual(map, MapBytes());
        }

        [UnityTest]
        public IEnumerator SavedInsideRock_LandsAtStart()
        {
            yield return Start();
            var save = Clone(game.ExportState());
            var zone = game.World.zone;
            int x = zone.xMin + 2, z = zone.yMin + 2;
            save.playerPosition = new Vector3((x + 0.5f) * game.World.cellSize, (game.World.zoneFloor - 3) * game.World.cellSize + 0.1f, (z + 0.5f) * game.World.cellSize);
            Assert.IsFalse(game.ValidStand(save.playerPosition), "chosen spot is not inside rock");
            yield return Start(save, game.ExportDug());
            yield return Seconds(0.5f);
            Assert.IsTrue(NearStart(), "player not moved to start: " + game.Player.Position);
            Assert.IsTrue(game.ValidStand(game.Player.Position));
        }

        [UnityTest]
        public IEnumerator SavedOutsideWorldOrNaN_LandsAtStart()
        {
            foreach (var bad in new[] { new Vector3(-500f, 3f, -500f), new Vector3(30f, 200f, 30f), new Vector3(30f, -50f, 30f), new Vector3(float.NaN, 0f, 0f) })
            {
                yield return Start();
                var save = Clone(game.ExportState());
                save.playerPosition = bad;
                LogAssert.ignoreFailingMessages = true;
                yield return Start(save, game.ExportDug());
                LogAssert.ignoreFailingMessages = false;
                yield return Seconds(0.5f);
                Assert.IsTrue(NearStart(), $"saved {bad} → player at {game.Player.Position}");
            }
        }

        [UnityTest]
        public IEnumerator DataVersionMismatch_KeepsProgressDropsDugAndMilestones()
        {
            yield return Start();
            game.Hooks.SetMoney(1234);
            game.Hooks.SetToolTier("pickaxe", 4);
            game.Hooks.TeleportToCavern();
            yield return Seconds(0.5f);
            var save = Clone(game.ExportState());
            var dug = game.ExportDug();
            save.dataVersion += 1;
            yield return Start(save, dug);
            Assert.IsFalse(game.DugRestored);
            Assert.AreEqual(1234, game.Progress.Money);
            Assert.AreEqual(4, game.Progress.OwnedTier("pickaxe"));
            Assert.IsFalse(game.CavernEntered, "cavern flag kept though dug dropped");
            Assert.Less(game.StrongWallOpenedAt, 0f);
            Assert.AreEqual(1, CountActiveBases(), "cavern base kept though dug dropped");
            Assert.IsTrue(NearStart());
        }

        [UnityTest]
        public IEnumerator CorruptDug_DoesNotThrow_FallsBackToStart()
        {
            yield return Start();
            game.Hooks.TeleportToStrongWall();
            yield return null;
            var save = Clone(game.ExportState());
            var good = game.ExportDug();
            var cases = new[]
            {
                new byte[0],
                new byte[] { 1, 2, 3 },
                Truncate(good, good.Length / 2),
                WithInt(good, 8, 5),
                WithInt(good, 0, 99)
            };
            foreach (var dug in cases)
            {
                if (game != null) game.Shutdown();
                game = null;
                yield return null;
                System.Exception error = null;
                try
                {
                    game = UgGame.StartGame(new UgOptions { seed = Seed, save = Clone(save), dug = dug });
                }
                catch (System.Exception e)
                {
                    error = e;
                    if (UgGame.Instance != null) UgGame.Instance.Shutdown();
                }
                Assert.IsNull(error, $"dug len {dug.Length} throws: {error}");
                yield return Seconds(0.3f);
                if (dug.Length > 0) Assert.IsFalse(game.DugRestored, $"corrupt dug len {dug.Length} accepted");
                Assert.IsTrue(game.ValidStand(game.Player.Position), $"bad stand after corrupt dug len {dug.Length}");
            }
        }

        static byte[] Truncate(byte[] src, int len)
        {
            var b = new byte[len];
            System.Array.Copy(src, b, len);
            return b;
        }

        static byte[] WithInt(byte[] src, int offset, int value)
        {
            var b = (byte[])src.Clone();
            var v = System.BitConverter.GetBytes(value);
            System.Array.Copy(v, 0, b, offset, 4);
            return b;
        }

        [UnityTest]
        public IEnumerator OutOfRangeValues_Clamped()
        {
            yield return Start();
            var save = Clone(game.ExportState());
            save.money = -50;
            save.change = 7.5f;
            for (int i = 0; i < save.toolTiers.Length; i++) save.toolTiers[i] = 99;
            save.bagTier = 99;
            save.bagIds = new[] { "copper", "unknown_ore", "pebble" };
            save.bagCounts = new[] { 100000, 5, -3 };
            save.playTime = -10f;
            LogAssert.ignoreFailingMessages = true;
            yield return Start(save, game.ExportDug());
            LogAssert.ignoreFailingMessages = false;
            Assert.AreEqual(0, game.Progress.Money);
            Assert.That(game.Progress.Change, Is.InRange(0f, 1f));
            Assert.IsNotNull(game.Progress.CurrentTool);
            Assert.LessOrEqual(game.Progress.OwnedTier("pickaxe"), 5);
            Assert.LessOrEqual(game.Bag.Fill01, 1f);
            Assert.GreaterOrEqual(game.PlayTime, 0f);
        }

        [UnityTest]
        public IEnumerator SaveStore_BrokenEmptyOldKind_LoadsNull()
        {
            LogAssert.ignoreFailingMessages = true;
            File.WriteAllText(SaveStore.FilePath, "");
            Assert.IsNull(SaveStore.Load());
            File.WriteAllText(SaveStore.FilePath, "{ \"version\": 2, \"kind\": \"ug\", \"game\": ");
            Assert.IsNull(SaveStore.Load());
            File.WriteAllText(SaveStore.FilePath, "{ \"version\": 1, \"game\": \"{}\" }");
            Assert.IsNull(SaveStore.Load(), "old version-1 envelope accepted");
            File.WriteAllText(SaveStore.FilePath, "{ \"version\": " + SaveFile.CurrentVersion + ", \"kind\": \"m1\", \"game\": \"{}\" }");
            Assert.IsNull(SaveStore.Load(), "other kind accepted");
            LogAssert.ignoreFailingMessages = false;

            yield return Start();
            Assert.IsTrue(SaveStore.Write(JsonUtility.ToJson(game.ExportState()), game.ExportDug(), "qa"));
            var file = SaveStore.Load();
            Assert.IsNotNull(file);
            Assert.AreEqual("ug", file.kind);
            Assert.IsFalse(File.Exists(SaveStore.FilePath + ".tmp"));
            Assert.AreEqual(game.ExportDug(), SaveStore.WorldOf(file));
        }
    }
}
