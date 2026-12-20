using System.Collections;
using System.Linq;
using Game.App;
using Game.Gameplay;
using Game.Systems;
using Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public class UgVerticalDigTests : InputTestFixture
    {
        Keyboard keyboard;
        UgGame game;
        GameUi ui;

        public override void Setup()
        {
            base.Setup();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 120;
            keyboard = InputSystem.AddDevice<Keyboard>();
        }

        public override void TearDown()
        {
            if (ui != null)
            {
                UiFocus.Close(ui.Shop);
                UiFocus.Close(ui.Pause);
                UiFocus.Close(ui.Map);
            }
            if (game != null) game.Shutdown();
            if (GameBootstrap.Instance != null) Object.DestroyImmediate(GameBootstrap.Instance.gameObject);
            GameTime.NormalScale = 1f;
            Time.timeScale = 1f;
            SaveStore.EnabledOverride = null;
            game = null;
            ui = null;
            Application.targetFrameRate = -1;
            base.TearDown();
        }

        IEnumerator Boot()
        {
            SaveStore.EnabledOverride = false;
            SceneManager.LoadScene("Boot");
            float t = 0f;
            while ((UgApp.Instance == null || UgApp.Instance.Game == null) && t < 10f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(UgApp.Instance, "UgApp not started");
            game = UgApp.Instance.Game;
            ui = UgApp.Instance.Ui;
            yield return Frames(3);
        }

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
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

        IEnumerator Hold(ButtonControl button, float seconds)
        {
            Press(button, queueEventOnly: true);
            yield return Seconds(seconds);
            Release(button, queueEventOnly: true);
            yield return Frames(2);
        }

        Vector3 Stand(int x, int y, int z)
        {
            float cs = game.World.cellSize;
            return new Vector3((x + 0.5f) * cs, y * cs + 0.1f, (z + 0.5f) * cs);
        }

        int Floor => game.World.zoneFloor;

        Vector3Int TunnelStart()
        {
            game.Hooks.TeleportToStrongWall();
            var c = game.Hooks.StartColumn();
            return new Vector3Int(c.x, Floor, game.World.startRoom.yMax + 1);
        }

        void DigDown(int x, int z0, int z1, int depth)
        {
            game.Hooks.Dig(new Vector3Int(x, Floor - depth, z0), new Vector3Int(x, Floor - depth, z1));
            if (depth > 1) game.Hooks.Dig(new Vector3Int(x, Floor - depth + 1, z0), new Vector3Int(x, Floor - depth + 1, z1));
        }

        [UnityTest]
        public IEnumerator OneMeterStep_WalksUp()
        {
            yield return Boot();
            var t = TunnelStart();
            DigDown(t.x, t.z + 2, t.z + 6, 1);
            yield return Frames(3);
            game.Player.Teleport(Stand(t.x, Floor - 1, t.z + 4), 180f, 0f);
            yield return Seconds(0.4f);
            float y0 = game.Player.Position.y;
            yield return Hold(keyboard.wKey, 1.5f);
            Assert.Greater(game.Player.Position.y - y0, 0.8f, $"did not step up 1m: y {y0:0.00} -> {game.Player.Position.y:0.00} z {game.Player.Position.z:0.0}");
        }

        [UnityTest]
        public IEnumerator TwoMeterStep_Blocks()
        {
            yield return Boot();
            var t = TunnelStart();
            DigDown(t.x, t.z + 2, t.z + 6, 2);
            yield return Frames(3);
            game.Player.Teleport(Stand(t.x, Floor - 2, t.z + 4), 180f, 0f);
            yield return Seconds(0.4f);
            float y0 = game.Player.Position.y;
            yield return Hold(keyboard.wKey, 1.5f);
            Assert.Less(game.Player.Position.y - y0, 0.5f, "walked up a 2m wall without jumping");
        }

        [UnityTest]
        public IEnumerator DugStairs_ClimbOutOfPit()
        {
            yield return Boot();
            var t = TunnelStart();
            int z0 = t.z + 3;
            DigDown(t.x, z0, z0, 3);
            game.Hooks.Dig(new Vector3Int(t.x, Floor - 3, z0), new Vector3Int(t.x, Floor - 1, z0));
            DigDown(t.x, z0 - 1, z0 - 1, 2);
            DigDown(t.x, z0 - 2, z0 - 2, 1);
            yield return Frames(3);
            game.Player.Teleport(Stand(t.x, Floor - 3, z0), 180f, 0f);
            yield return Seconds(0.5f);
            Assert.AreEqual(game.World.surfaceDepth + 3f, game.PlayerDepth, 0.6f, "not at pit bottom");
            yield return Hold(keyboard.wKey, 1.6f);
            Assert.Less(game.PlayerDepth, game.World.surfaceDepth + 0.6f, $"stairs did not lead out, depth {game.PlayerDepth:0.0} pos {game.Player.Position} pit z {z0}");
        }

        [UnityTest]
        public IEnumerator Fall_NoDamage_ShakeSlowByHeight()
        {
            yield return Boot();
            var t = TunnelStart();
            int z = t.z + 3;
            game.Hooks.Dig(new Vector3Int(t.x, Floor - 6, z), new Vector3Int(t.x, Floor, z));
            yield return Frames(3);
            float landed = -1f;
            game.Landed += h => landed = h;
            game.Player.Teleport(Stand(t.x, Floor, z), 0f, 0f);
            float s = 0f;
            while (landed < 0f && s < 3f)
            {
                s += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.Greater(landed, 4.5f, "Landed not fired with fall height");
            Assert.AreEqual(landed, game.LastFallHeight, 0.01f);
            Assert.IsTrue(game.IsLandingSlow, "no landing slow after 6m fall");
            Assert.IsTrue(GameInput.Player.enabled);
            Assert.IsFalse(UiFocus.IsAnyOpen, "fall opened a menu");
            yield return Seconds(2f);
            Assert.IsFalse(game.IsLandingSlow, "landing slow did not end");

            landed = -1f;
            DigDown(t.x, t.z + 6, t.z + 6, 1);
            game.Player.Teleport(Stand(t.x, Floor, t.z + 6), 0f, 0f);
            yield return Seconds(1f);
            Assert.Less(game.LastFallHeight, 2f);
            Assert.IsFalse(game.IsLandingSlow, "1m drop should not slow");
        }

        [UnityTest]
        public IEnumerator ReturnKey_HoldR_GoesToNearestBase()
        {
            yield return Boot();
            Assert.IsFalse(game.CanReturnToBase, "return offered while standing at the base");
            Assert.IsTrue(game.Hooks.TeleportToDepth("first", 45f));
            yield return Seconds(0.4f);
            Assert.IsTrue(game.CanReturnToBase, "cannot return from 45m pit");
            yield return Hold(keyboard.rKey, 0.3f);
            Assert.Greater(game.PlayerDepth, 40f, "short tap returned already");
            yield return Hold(keyboard.rKey, game.ReturnHoldSeconds + 1.2f);
            yield return Seconds(0.6f);
            var s = game.World.startSpawn;
            var p = game.Player.Position;
            Assert.Less(new Vector2(p.x - s.x, p.z - s.z).magnitude, 6f, $"not returned to start base: {p}");
            Assert.IsTrue(game.ValidStand(p), "returned into rock");
            Assert.AreEqual(game.World.surfaceDepth, game.PlayerDepth, 1f);
        }

        [UnityTest]
        public IEnumerator HighTierTools_SoldOnlyAtCavernBase()
        {
            yield return Boot();
            game.Hooks.SetToolTier("pickaxe", 4);
            game.Hooks.SetMoney(100000);
            var atStart = game.Hooks.ShopEntries("start");
            var p = atStart.FirstOrDefault(o => o.id == "tool:pickaxe");
            Assert.IsNotNull(p, "pickaxe offer missing");
            Assert.AreEqual(OfferState.Locked, p.state, "pickaxe 5 buyable at start base");
            StringAssert.Contains("공동", p.reason);
            Assert.IsTrue(atStart.All(o => !string.IsNullOrEmpty(o.section)), "offer without section");
            var cav = game.Hooks.ShopEntries(game.Balance.underground.cavern.id).First(o => o.id == "tool:pickaxe");
            Assert.AreEqual(OfferState.Available, cav.state, "pickaxe 5 not buyable at cavern base");
            game.Hooks.TeleportToStart();
            yield return Frames(3);
            Assert.AreNotEqual(PurchaseResult.Success, game.TryPurchase("tool:pickaxe"), "bought pickaxe 5 at start base");
            Assert.AreEqual(4, game.Progress.OwnedTier("pickaxe"));
        }

        [UnityTest]
        public IEnumerator Depth_HudValues_RecordEvent_MapDepth()
        {
            yield return Boot();
            Assert.AreEqual(300, game.GoalDepth);
            Assert.AreEqual(game.World.surfaceDepth, game.PlayerDepth, 0.5f, "start depth");
            CollectionAssert.AreEqual(new[] { "first", "cavern1", "crystal", "deep" }, game.Zones.Select(z => z.id).ToArray());
            Assert.IsTrue(game.Zones[0].entered);
            int record = 0;
            game.DepthRecord += m => record = Mathf.Max(record, m);
            Assert.IsTrue(game.Hooks.TeleportToDepth("first", 42f));
            yield return Seconds(0.6f);
            Assert.AreEqual(40, record, "DepthRecord 40 not fired");
            Assert.GreaterOrEqual(game.MaxDepth, 41f);
            var meters = new float[game.MapWidth * game.MapDepth];
            game.CopyMapDepth(meters);
            Assert.GreaterOrEqual(meters.Max(), 41f, "map depth missing the pit");
            game.Hooks.TeleportToStart();
            yield return Seconds(0.3f);
            Assert.GreaterOrEqual(game.MaxDepth, 41f, "max depth dropped after climbing up");
        }

        [UnityTest]
        public IEnumerator Save_VerticalDug_RestoresDepthAndHoles()
        {
            SaveStore.EnabledOverride = false;
            game = UgGame.StartGame(new UgOptions { seed = 7 });
            yield return Frames(3);
            Assert.IsTrue(game.Hooks.TeleportToDepth("first", 48f));
            yield return Seconds(0.6f);
            var cell = Vector3Int.FloorToInt(game.Player.Position / game.World.cellSize);
            Assert.IsFalse(game.Field.IsSolid(cell), "pit cell still solid");
            float max = game.MaxDepth;
            var save = JsonUtility.FromJson<UgSave>(JsonUtility.ToJson(game.ExportState()));
            var dug = game.ExportDug();
            Assert.Less(dug.Length, 4096, "dug blob too big for a few cells");
            game.Shutdown();
            yield return null;
            game = UgGame.StartGame(new UgOptions { seed = save.seed, save = save, dug = dug });
            yield return Seconds(0.6f);
            Assert.IsTrue(game.DugRestored, "dug not restored");
            Assert.IsFalse(game.Field.IsSolid(cell), "pit refilled after load");
            Assert.AreEqual(max, game.MaxDepth, 0.5f);
            Assert.AreEqual(48f, game.PlayerDepth, 1.5f, "player not back in the pit");
            Assert.IsTrue(game.ValidStand(game.Player.Position));
        }

        [UnityTest]
        public IEnumerator PortableShop_B_SellsAnywhereOnlyWhenOwned()
        {
            yield return Boot();
            Assert.IsTrue(game.Hooks.TeleportToDepth("first", 45f));
            yield return Seconds(0.4f);
            Press(keyboard.bKey, queueEventOnly: true);
            yield return Frames(3);
            Release(keyboard.bKey, queueEventOnly: true);
            yield return Frames(3);
            Assert.IsFalse(ui.IsShopOpen, "portable shop opened without owning it");
            game.Hooks.SetGearTier("shop", 1);
            Press(keyboard.bKey, queueEventOnly: true);
            yield return Frames(3);
            Release(keyboard.bKey, queueEventOnly: true);
            yield return Frames(3);
            Assert.IsTrue(ui.IsShopOpen, "B did not open the portable shop");
            Assert.IsFalse(GameInput.Player.enabled, "player input left on in portable shop");
            Press(keyboard.escapeKey, queueEventOnly: true);
            yield return Frames(3);
            Release(keyboard.escapeKey, queueEventOnly: true);
            yield return Frames(3);
            Assert.IsFalse(ui.IsShopOpen, "ESC did not close the portable shop");
            Assert.IsFalse(ui.IsPaused, "ESC on portable shop paused");
        }
    }
}
