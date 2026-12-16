using System.Collections;
using System.IO;
using Game.Gameplay;
using Game.Systems;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public class M1SaveRobustnessTests
    {
        M1Game game;
        string dir;

        [SetUp]
        public void SetUp()
        {
            SaveStore.EnabledOverride = true;
            dir = Path.Combine(Application.temporaryCachePath, "qa-save-tests");
            Directory.CreateDirectory(dir);
            SaveStore.FilePath = Path.Combine(dir, "save.json");
            if (File.Exists(SaveStore.FilePath)) File.Delete(SaveStore.FilePath);
        }

        [TearDown]
        public void TearDown()
        {
            if (game != null) game.Shutdown();
            game = null;
            SaveStore.FilePath = null;
            SaveStore.EnabledOverride = null;
            Time.timeScale = 1f;
        }

        IEnumerator Restart(M1Save save)
        {
            if (game != null) game.Shutdown();
            yield return null;
            game = M1Game.StartGame(new M1Options { save = save });
            yield return null;
            yield return null;
        }

        static M1Save Clone(M1Save save)
        {
            return JsonUtility.FromJson<M1Save>(JsonUtility.ToJson(save));
        }

        IEnumerator DigInFirstMine(int count)
        {
            var id = game.Mines[0].id;
            game.EnterMine(id);
            yield return null;
            var room = game.Hooks.Room(id);
            game.Hooks.SetToolTier("pickaxe", 5);
            int broken = 0;
            for (int guard = 0; guard < 2000 && broken < count; guard++)
            {
                Chunk target = null;
                foreach (var c in room.Chunks)
                {
                    if (!c.IsBroken && !c.IsFalling && c.mineral.DropsOre && room.IsExposed(c))
                    {
                        target = c;
                        break;
                    }
                }
                if (target == null) break;
                if (game.Hooks.Strike(target) == HitResult.Break) broken++;
            }
            yield return null;
        }

        static bool InsideWorld(M1Game g)
        {
            var p = g.Player.Position;
            var b = g.WorldBounds;
            if (p.x < b.xMin || p.x > b.xMax || p.y < -5f || p.z < b.yMin || p.z > b.yMax) return false;
            return p.y > g.HeightAt(p.x, p.z) - 0.5f;
        }

        [UnityTest]
        public IEnumerator RoundTrip_InMine_RestoresDigsAndPlace()
        {
            game = M1Game.StartGame();
            yield return null;
            yield return DigInFirstMine(5);
            var room = game.Hooks.Room(game.Location.mineId);
            int left = room.MineralChunksLeft;
            var removed = room.ExportRemoved();
            var pos = game.Player.Position;
            var save = game.ExportState();
            var json = JsonUtility.ToJson(save);

            yield return Restart(JsonUtility.FromJson<M1Save>(json));
            Assert.AreEqual(LocationKind.Mine, game.Location.kind);
            var room2 = game.Hooks.Room(game.Location.mineId);
            Assert.AreEqual(left, room2.MineralChunksLeft);
            Assert.AreEqual(removed, room2.ExportRemoved());
            Assert.Less(Vector3.Distance(pos, game.Player.Position), 0.5f);
            var a = JsonUtility.FromJson<M1Save>(json);
            var b = game.ExportState();
            a.playerPosition = b.playerPosition = Vector3.zero;
            a.playTime = b.playTime = 0f;
            Assert.AreEqual(JsonUtility.ToJson(a), JsonUtility.ToJson(b), "export after restore differs (position, playTime excluded)");
        }

        [UnityTest]
        public IEnumerator UnknownLocation_SavedInsideMine_PlayerLandsInWorld()
        {
            game = M1Game.StartGame();
            yield return null;
            yield return DigInFirstMine(1);
            var save = Clone(game.ExportState());
            save.location = "mine_removed_in_new_data";
            yield return Restart(save);
            Assert.AreEqual(LocationKind.Outside, game.Location.kind);
            yield return new WaitForSeconds(2f);
            Assert.IsTrue(InsideWorld(game), "player outside world after restore: " + game.Player.Position + " bounds " + game.WorldBounds);
        }

        [UnityTest]
        public IEnumerator DataVersionMismatch_KeepsProgressDropsDigs()
        {
            game = M1Game.StartGame();
            yield return null;
            game.Hooks.SetMoney(1234);
            game.Hooks.SetToolTier("pickaxe", 3);
            yield return DigInFirstMine(3);
            game.Hooks.SetToolTier("pickaxe", 3);
            var save = Clone(game.ExportState());
            save.dataVersion += 1;
            yield return Restart(save);
            Assert.AreEqual(1234, game.Progress.Money);
            Assert.AreEqual(3, game.Progress.OwnedTier("pickaxe"));
            var room = game.Hooks.Room(game.Mines[0].id);
            Assert.AreEqual(room.MineralChunksTotal, room.MineralChunksLeft, "digs should be dropped on data change");
            Assert.IsTrue(InsideWorld(game) || game.Location.kind == LocationKind.Mine);
        }

        [UnityTest]
        public IEnumerator GarbageFields_DoNotThrow()
        {
            game = M1Game.StartGame();
            yield return null;
            yield return DigInFirstMine(1);
            var save = Clone(game.ExportState());
            foreach (var f in save.fields) f.removed = "%%not-valid%%";
            save.location = "";
            M1Game restored = null;
            System.Exception error = null;
            game.Shutdown();
            game = null;
            yield return null;
            try
            {
                restored = M1Game.StartGame(new M1Options { save = save });
            }
            catch (System.Exception e)
            {
                error = e;
                if (M1Game.Instance != null) M1Game.Instance.Shutdown();
            }
            game = restored;
            Assert.IsNull(error, "garbage dig state throws → M1App drops the whole save: " + error);
        }

        [UnityTest]
        public IEnumerator OutOfRangeValues_Clamped()
        {
            game = M1Game.StartGame();
            yield return null;
            var save = Clone(game.ExportState());
            save.money = -50;
            for (int i = 0; i < save.toolTiers.Length; i++) save.toolTiers[i] = 99;
            save.bagTier = 99;
            save.bagIds = new[] { "copper", "unknown_ore" };
            save.bagCounts = new[] { 100000, 5 };
            save.playerPosition = new Vector3(float.NaN, 0f, 0f);
            LogAssert.ignoreFailingMessages = true;
            yield return Restart(save);
            LogAssert.ignoreFailingMessages = false;
            Assert.AreEqual(0, game.Progress.Money);
            Assert.IsNotNull(game.Progress.CurrentTool);
            Assert.LessOrEqual(game.Progress.OwnedTier("pickaxe"), 5);
            Assert.IsFalse(float.IsNaN(game.Player.Position.x), "NaN position accepted");
            Assert.LessOrEqual(game.Bag.Fill01, 1f);
        }

        [UnityTest]
        public IEnumerator SaveStore_BrokenOrEmptyFile_LoadsNull()
        {
            File.WriteAllText(SaveStore.FilePath, "");
            LogAssert.ignoreFailingMessages = true;
            Assert.IsNull(SaveStore.Load());
            File.WriteAllText(SaveStore.FilePath, "{ \"version\": 1, \"game\": ");
            Assert.IsNull(SaveStore.Load());
            File.WriteAllText(SaveStore.FilePath, "{ \"version\": 999 }");
            Assert.IsNull(SaveStore.Load());
            LogAssert.ignoreFailingMessages = false;

            game = M1Game.StartGame();
            yield return null;
            Assert.IsTrue(SaveStore.Write(JsonUtility.ToJson(game.ExportState()), "qa"));
            var file = SaveStore.Load();
            Assert.IsNotNull(file);
            Assert.IsFalse(File.Exists(SaveStore.FilePath + ".tmp"));
            var restored = JsonUtility.FromJson<M1Save>(file.game);
            Assert.AreEqual(game.Progress.Money, restored.money);
        }
    }
}
