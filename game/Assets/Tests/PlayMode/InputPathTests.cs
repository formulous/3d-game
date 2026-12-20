using System.Collections;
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
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public class InputPathTests : InputTestFixture
    {
        Keyboard keyboard;
        Mouse mouse;
        UgGame game;
        GameUi ui;
        int hits;

        public override void Setup()
        {
            base.Setup();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 120;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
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
            Assert.IsNotNull(game);
            Assert.IsNotNull(ui);
            game.ChunkHit += _ => hits++;
            hits = 0;
            yield return Frames(3);
        }

        static void AssertCursorLocked(bool locked)
        {
            Assert.AreEqual(!locked, Cursor.visible, "cursor visibility");
            if (!Application.isBatchMode) Assert.AreEqual(locked ? CursorLockMode.Locked : CursorLockMode.None, Cursor.lockState);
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

        IEnumerator Tap(ButtonControl button)
        {
            Press(button, queueEventOnly: true);
            yield return null;
            yield return null;
            Release(button, queueEventOnly: true);
            yield return null;
            yield return null;
        }

        IEnumerator Hold(ButtonControl button, float seconds)
        {
            Press(button, queueEventOnly: true);
            yield return Seconds(seconds);
            Release(button, queueEventOnly: true);
            yield return Frames(2);
        }

        IEnumerator GoToCounter()
        {
            game.Hooks.TeleportToStart();
            yield return Frames(3);
            Assert.IsTrue(game.AtShop, "teleport to shop failed");
        }

        bool FaceBreakableChunk()
        {
            game.Hooks.TeleportToStart();
            var eye = game.World.startSpawn + Vector3.up * 1.6f;
            int grade = game.Progress.CurrentTool.grade;
            Chunk best = null;
            float bestDist = float.MaxValue;
            foreach (var chunk in game.Field.Chunks)
            {
                if (chunk.IsBroken || chunk.IsFalling || !game.Field.IsExposed(chunk)) continue;
                if (!MiningRules.CanBreak(grade, chunk.mineral.hardness)) continue;
                float d = Vector3.Distance(eye, chunk.Position);
                if (Mathf.Abs(chunk.Position.y - eye.y) > 0.8f || d > 2.6f || d >= bestDist) continue;
                best = chunk;
                bestDist = d;
            }
            if (best == null) return false;
            game.Player.LookAt(best.Position);
            return true;
        }

        IEnumerator OpenRunway()
        {
            game.Hooks.TeleportToStrongWall();
            var room = game.World.startRoom;
            int cx = room.xMin + room.width / 2;
            for (int dx = -1; dx <= 1; dx++) game.Hooks.Dig(new Vector3Int(cx + dx, game.World.zoneFloor, room.yMin), new Vector3Int(cx + dx, game.World.zoneFloor, game.World.wallBand.yMin - 1));
            float cs = game.World.cellSize;
            game.Player.Teleport(new Vector3((cx + 0.5f) * cs, game.World.zoneFloor * cs + 0.1f, (room.yMin + 0.5f) * cs), 0f, 0f);
            yield return Seconds(0.3f);
        }

        Vector2 ScreenPos(string buttonName)
        {
            foreach (var b in ui.GetComponentsInChildren<Button>(false))
            {
                if (b.name != buttonName) continue;
                var rt = (RectTransform)b.transform;
                return RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
            }
            Assert.Fail("button not found: " + buttonName);
            return Vector2.zero;
        }

        IEnumerator Click(string buttonName)
        {
            var pos = ScreenPos(buttonName);
            Set(mouse.position, pos, queueEventOnly: true);
            yield return Frames(2);
            Press(mouse.leftButton, queueEventOnly: true);
            yield return Frames(2);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return Frames(2);
        }

        [UnityTest]
        public IEnumerator Start_PlayerInputOn_CursorLocked()
        {
            yield return Boot();
            Assert.IsNotNull(InputSystem.actions, "project-wide actions missing");
            Assert.IsTrue(GameInput.Player.enabled);
            Assert.IsTrue(GameInput.System.enabled);
            Assert.IsFalse(UiFocus.IsAnyOpen);
            AssertCursorLocked(true);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator Keyboard_Move_Jump_Look()
        {
            yield return Boot();
            yield return OpenRunway();
            var start = game.Player.Position;
            yield return Hold(keyboard.wKey, 0.4f);
            Assert.Greater(Vector3.Distance(start, game.Player.Position), 0.5f, "W did not move");

            yield return Seconds(0.3f);
            float ground = game.Player.Position.y;
            Press(keyboard.spaceKey, queueEventOnly: true);
            yield return Frames(2);
            Release(keyboard.spaceKey, queueEventOnly: true);
            float top = ground;
            float t = 0f;
            while (t < 0.5f)
            {
                t += Time.deltaTime;
                top = Mathf.Max(top, game.Player.Position.y);
                yield return null;
            }
            Assert.Greater(top - ground, 0.5f, "Space did not jump");

            float yaw = game.Player.Yaw;
            for (int i = 0; i < 5; i++)
            {
                Set(mouse.delta, new Vector2(40f, 0f), queueEventOnly: true);
                yield return null;
            }
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(yaw, game.Player.Yaw)), 5f, "mouse delta did not rotate");
        }

        [UnityTest]
        public IEnumerator LeftClick_Mines()
        {
            yield return Boot();
            Assert.IsTrue(FaceBreakableChunk(), "no breakable chunk found");
            yield return Frames(3);
            Assert.AreEqual(AimState.Breakable, game.Aim);
            yield return Hold(mouse.leftButton, 1.2f);
            Assert.Greater(hits, 0, "left click did not hit");
        }

        [UnityTest]
        public IEnumerator E_OpensAndClosesShop_AtCounter()
        {
            yield return Boot();
            yield return GoToCounter();
            yield return Tap(keyboard.eKey);
            Assert.IsTrue(ui.IsShopOpen, "E did not open shop");
            Assert.IsFalse(GameInput.Player.enabled, "player input still on while shop open");
            AssertCursorLocked(false);
            Assert.AreEqual(1f, Time.timeScale, "shop should not pause");

            yield return Frames(10);
            Assert.IsTrue(ui.IsShopOpen, "shop closed by itself");

            yield return Tap(keyboard.eKey);
            Assert.IsFalse(ui.IsShopOpen, "E did not close shop");
            yield return Frames(10);
            Assert.IsFalse(ui.IsShopOpen, "shop reopened after E close");
            Assert.IsTrue(GameInput.Player.enabled, "player input not back");
            AssertCursorLocked(true);

            yield return Tap(keyboard.eKey);
            Assert.IsTrue(ui.IsShopOpen, "E did not reopen shop");
        }

        [UnityTest]
        public IEnumerator E_FarFromCounter_DoesNothing()
        {
            yield return Boot();
            game.Hooks.TeleportToStrongWall();
            yield return Frames(3);
            Assert.IsFalse(game.AtShop);
            Assert.IsTrue(game.Focus == null || game.Focus.kind != InteractKind.Shop);
            yield return Tap(keyboard.eKey);
            Assert.IsFalse(ui.IsShopOpen);
            Assert.IsFalse(UiFocus.IsAnyOpen);
        }

        [UnityTest]
        public IEnumerator Esc_ClosesShop_ThenPauses_ThenResumes()
        {
            yield return Boot();
            yield return GoToCounter();
            yield return Tap(keyboard.eKey);
            Assert.IsTrue(ui.IsShopOpen);

            yield return Tap(keyboard.escapeKey);
            Assert.IsFalse(ui.IsShopOpen, "ESC did not close shop");
            Assert.IsFalse(ui.IsPaused, "ESC on shop should not pause");
            AssertCursorLocked(true);

            yield return Tap(keyboard.escapeKey);
            Assert.IsTrue(ui.IsPaused, "ESC did not pause");
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsFalse(GameInput.Player.enabled);
            AssertCursorLocked(false);

            yield return Tap(keyboard.eKey);
            Assert.IsFalse(ui.IsShopOpen, "E opened shop while paused");

            yield return Tap(keyboard.escapeKey);
            Assert.IsFalse(ui.IsPaused, "ESC did not resume");
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsTrue(GameInput.Player.enabled);
            AssertCursorLocked(true);
        }

        [UnityTest]
        public IEnumerator ShopOpen_BlocksMoveLookMine()
        {
            yield return Boot();
            yield return GoToCounter();
            yield return Tap(keyboard.eKey);
            Assert.IsTrue(ui.IsShopOpen);
            yield return Seconds(0.5f);
            var pos = game.Player.Position;
            float yaw = game.Player.Yaw;
            int before = hits;
            yield return Hold(keyboard.wKey, 0.3f);
            for (int i = 0; i < 5; i++)
            {
                Set(mouse.delta, new Vector2(40f, 0f), queueEventOnly: true);
                yield return null;
            }
            yield return Hold(mouse.leftButton, 0.5f);
            var moved = game.Player.Position - pos;
            moved.y = 0f;
            Assert.Less(moved.magnitude, 0.05f, "moved while shop open");
            Assert.AreEqual(yaw, game.Player.Yaw, 0.01f, "looked while shop open");
            Assert.AreEqual(before, hits, "mined while shop open");
        }

        [UnityTest]
        public IEnumerator Pause_BlocksMoveLookMine()
        {
            yield return Boot();
            Assert.IsTrue(FaceBreakableChunk());
            yield return Frames(3);
            yield return Tap(keyboard.escapeKey);
            Assert.IsTrue(ui.IsPaused);
            var pos = game.Player.Position;
            float yaw = game.Player.Yaw;
            int before = hits;
            yield return Hold(keyboard.wKey, 0.3f);
            for (int i = 0; i < 5; i++)
            {
                Set(mouse.delta, new Vector2(40f, 0f), queueEventOnly: true);
                yield return null;
            }
            yield return Hold(mouse.leftButton, 0.5f);
            Assert.Less(Vector3.Distance(pos, game.Player.Position), 0.05f);
            Assert.AreEqual(yaw, game.Player.Yaw, 0.01f);
            Assert.AreEqual(before, hits);
        }

        [UnityTest]
        public IEnumerator Shop_MouseClick_SellAll_And_Close()
        {
            yield return Boot();
            var copper = game.Balance.FindMineral("copper");
            Assert.IsNotNull(copper);
            for (int i = 0; i < 5; i++) game.Bag.TryAdd(copper);
            int expected = game.Bag.SellValue;
            Assert.Greater(expected, 0);
            yield return GoToCounter();
            yield return Tap(keyboard.eKey);
            Assert.IsTrue(ui.IsShopOpen);
            yield return Frames(2);

            int money = game.Progress.Money;
            yield return Click(ShopView.SellAllButton);
            Assert.AreEqual(money + expected, game.Progress.Money, "mouse click on sell-all did not sell");
            Assert.AreEqual(0f, game.Bag.Weight);

            int before = hits;
            yield return Click(ShopView.CloseButton);
            Assert.IsFalse(ui.IsShopOpen, "mouse click on close did not close");
            Assert.IsTrue(GameInput.Player.enabled);
            yield return Frames(10);
            Assert.AreEqual(before, hits);
            Assert.IsFalse(GameInput.Mine.IsPressed(), "close click leaked into Mine");
        }

        [UnityTest]
        public IEnumerator Shop_MouseClick_Buy_DisabledButtonIgnored()
        {
            yield return Boot();
            yield return GoToCounter();
            yield return Tap(keyboard.eKey);
            yield return Frames(2);
            int money = game.Progress.Money;
            yield return ShowTabFor("bag");
            yield return Click(ShopView.BuyButtonPrefix + "bag");
            Assert.AreEqual(money, game.Progress.Money);
            Assert.AreEqual(1, game.Progress.BagTier, "disabled bag button bought");

            game.Hooks.SetMoney(game.Progress.FindOffer("tool:pickaxe").price);
            yield return Frames(2);
            yield return ShowTabFor("tool:pickaxe");
            yield return Click(ShopView.BuyButtonPrefix + "tool:pickaxe");
            Assert.AreEqual(2, game.Progress.OwnedTier("pickaxe"), "mouse click on buy did not purchase");
            Assert.AreEqual(0, game.Progress.Money);
        }

        [UnityTest]
        public IEnumerator Pause_MouseClick_Resume()
        {
            yield return Boot();
            yield return Tap(keyboard.escapeKey);
            Assert.IsTrue(ui.IsPaused);
            yield return Click(PauseView.ResumeButton);
            Assert.IsFalse(ui.IsPaused, "resume click did not resume");
            Assert.AreEqual(1f, Time.timeScale);
            AssertCursorLocked(true);
            Assert.IsFalse(GameInput.Mine.IsPressed(), "resume click leaked into Mine");
        }

        [UnityTest]
        public IEnumerator Esc_DuringHitstop_StaysPaused()
        {
            yield return Boot();
            Assert.IsTrue(FaceBreakableChunk());
            yield return Frames(3);
            Press(mouse.leftButton, queueEventOnly: true);
            float t = 0f;
            int before = hits;
            while (hits == before && t < 2f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.Greater(hits, before);
            Press(keyboard.escapeKey, queueEventOnly: true);
            yield return Frames(2);
            Release(keyboard.escapeKey, queueEventOnly: true);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return Seconds(0.3f);
            Assert.IsTrue(ui.IsPaused);
            Assert.AreEqual(0f, Time.timeScale, "hitstop restored time while paused");
            yield return Tap(keyboard.escapeKey);
            yield return Seconds(0.3f);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator FocusRegain_KeepsCursorStateOfMenu()
        {
            yield return Boot();
            yield return Tap(keyboard.escapeKey);
            Assert.IsTrue(ui.IsPaused);
            ui.SendMessage("OnApplicationFocus", false);
            ui.SendMessage("OnApplicationFocus", true);
            yield return Frames(2);
            AssertCursorLocked(false);
            Assert.AreEqual(0f, Time.timeScale);
            yield return Tap(keyboard.escapeKey);
            ui.SendMessage("OnApplicationFocus", true);
            yield return Frames(2);
            AssertCursorLocked(true);
        }

        [UnityTest]
        public IEnumerator UncappedFrameRate_JumpWorks()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            yield return Boot();
            yield return Seconds(0.5f);
            float dtSum = 0f;
            int grounded = 0;
            for (int i = 0; i < 120; i++)
            {
                dtSum += Time.deltaTime;
                if (game.Player.IsGrounded) grounded++;
                yield return null;
            }
            float fps = 120f / dtSum;
            Assert.Greater(fps, 2000f, "frame rate not high enough to reproduce BUG-003");
            Assert.Greater(grounded, 100, "not grounded at " + fps.ToString("0") + "fps");
            float ground = game.Player.Position.y;
            Press(keyboard.spaceKey, queueEventOnly: true);
            yield return Frames(2);
            Release(keyboard.spaceKey, queueEventOnly: true);
            float top = ground;
            float t = 0f;
            while (t < 0.5f)
            {
                t += Time.deltaTime;
                top = Mathf.Max(top, game.Player.Position.y);
                yield return null;
            }
            Assert.Greater(top - ground, 0.5f, "Space did not jump at " + fps.ToString("0") + "fps");
        }

        [UnityTest]
        public IEnumerator Sprint_IsFaster()
        {
            yield return Boot();
            yield return OpenRunway();
            var p0 = game.Player.Position;
            yield return Hold(keyboard.wKey, 0.5f);
            float walk = Vector3.Distance(p0, game.Player.Position);
            game.Player.Teleport(p0, 0f, 0f);
            yield return Frames(3);
            Press(keyboard.leftShiftKey, queueEventOnly: true);
            yield return Frames(2);
            yield return Hold(keyboard.wKey, 0.5f);
            Release(keyboard.leftShiftKey, queueEventOnly: true);
            float run = Vector3.Distance(p0, game.Player.Position);
            Assert.Greater(run, walk * 1.2f, $"sprint {run:0.00} vs walk {walk:0.00}");
        }

        [UnityTest]
        public IEnumerator Tab_OpensAndClosesMap()
        {
            yield return Boot();
            yield return Tap(keyboard.tabKey);
            Assert.IsTrue(ui.IsMapOpen, "Tab did not open map");
            Assert.AreEqual(1f, Time.timeScale, "map should not pause");
            float played = game.PlayTime;
            yield return Seconds(0.5f);
            Assert.Greater(game.PlayTime, played + 0.3f, "play time stopped while map open");
            Assert.IsFalse(GameInput.Player.enabled);
            AssertCursorLocked(false);
            yield return Frames(10);
            Assert.IsTrue(ui.IsMapOpen, "map closed by itself");
            yield return Tap(keyboard.tabKey);
            Assert.IsFalse(ui.IsMapOpen, "Tab did not close map");
            yield return Frames(5);
            Assert.IsFalse(ui.IsMapOpen, "map reopened");
            Assert.IsTrue(GameInput.Player.enabled);
            AssertCursorLocked(true);
            yield return Tap(keyboard.tabKey);
            Assert.IsTrue(ui.IsMapOpen);
            yield return Tap(keyboard.escapeKey);
            Assert.IsFalse(ui.IsMapOpen, "ESC did not close map");
            Assert.IsFalse(ui.IsPaused, "ESC on map should not pause");
        }

        [UnityTest]
        public IEnumerator CavernBase_E_OpensSameShop()
        {
            yield return Boot();
            game.Hooks.SetToolTier("pickaxe", 4);
            game.Hooks.TeleportToCavern();
            yield return Seconds(0.5f);
            BaseInfo cavern = null;
            foreach (var b in game.Bases) if (b.active && b != game.Bases[0]) cavern = b;
            Assert.IsNotNull(cavern, "no cavern base after opening wall");
            Assert.IsTrue(game.Hooks.TeleportToBase(cavern.id));
            yield return Frames(3);
            Assert.IsTrue(game.AtShop, "no shop focus at cavern base");
            Assert.AreEqual(cavern.id, game.Focus.id);
            yield return Tap(keyboard.eKey);
            Assert.IsTrue(ui.IsShopOpen, "E did not open shop at cavern base");
            Assert.IsNotNull(ScreenPosOrNull(ShopView.BuyButtonPrefix + "tool:pickaxe"), "pickaxe offer missing at cavern base");
            yield return Tap(keyboard.eKey);
            Assert.IsFalse(ui.IsShopOpen);
        }

        IEnumerator ShowTabFor(string offerId)
        {
            var offer = game.Progress.FindOffer(offerId);
            Assert.IsNotNull(offer, "offer missing: " + offerId);
            if (string.IsNullOrEmpty(offer.section) || ScreenPosOrNull(ShopView.TabButtonPrefix + offer.section) == null) yield break;
            yield return Click(ShopView.TabButtonPrefix + offer.section);
            yield return Frames(2);
        }

        Vector2? ScreenPosOrNull(string buttonName)
        {
            foreach (var b in ui.GetComponentsInChildren<Button>(false)) if (b.name == buttonName) return Vector2.zero;
            return null;
        }

        [UnityTest]
        public IEnumerator StrongWall_LowTierBounces_OpeningKeepsControl()
        {
            yield return Boot();
            game.Hooks.TeleportToStrongWall();
            yield return Seconds(0.4f);
            var wallCell = new Vector3Int(Mathf.FloorToInt(game.Player.Position.x), game.World.zoneFloor + 1, game.World.wallBand.yMin);
            var wall = game.Field.ChunkAt(wallCell);
            Assert.IsNotNull(wall, "no strong wall chunk in front");
            game.Player.LookAt(wall.Position);
            yield return Frames(3);
            Assert.AreEqual(AimState.TooHard, game.Aim, "tier 1 should bounce on strong wall");
            yield return Hold(mouse.leftButton, 1.0f);
            Assert.IsFalse(wall.IsBroken);
            Assert.GreaterOrEqual(game.StrongWallFoundAt, 0f, "wall not marked found");

            game.Hooks.SetToolTier("pickaxe", 4);
            int areas = 0;
            game.AreaEntered += _ => areas++;
            game.Hooks.TeleportToCavern();
            yield return Seconds(0.3f);
            Assert.AreEqual(1, areas, "AreaEntered not fired once");
            Assert.IsTrue(GameInput.Player.enabled, "input taken on cavern entry");
            Assert.IsFalse(UiFocus.IsAnyOpen, "menu opened on cavern entry");
            AssertCursorLocked(true);
            var p = game.Player.Position;
            yield return Hold(keyboard.wKey, 0.4f);
            Assert.Greater(Vector3.Distance(p, game.Player.Position), 0.5f, "cannot move right after cavern entry");
            yield return Tap(keyboard.escapeKey);
            Assert.IsTrue(ui.IsPaused, "ESC during banner did not pause");
            yield return Tap(keyboard.escapeKey);
            Assert.IsFalse(ui.IsPaused);
        }

        [UnityTest]
        public IEnumerator Ceiling_NotDiggable_FloorDiggable_LimitIsBedrock()
        {
            yield return Boot();
            game.Hooks.SetToolTier("pickaxe", 5);
            game.Hooks.TeleportToStart();
            yield return Seconds(0.4f);
            float down = 0f, up = 0f;
            foreach (float pitch in new[] { 89f, -89f })
            {
                game.Player.Teleport(game.Player.Position, 0f, pitch);
                yield return Frames(3);
                if (game.Aim == AimState.Breakable) down = pitch;
                else if (game.Aim == AimState.None) up = pitch;
            }
            Assert.AreNotEqual(0f, down, "floor under the start room not diggable");
            Assert.AreNotEqual(0f, up, "ceiling of the start room should have nothing to dig");
            game.Player.Teleport(game.Player.Position, 0f, up);
            yield return Frames(3);
            int before = hits;
            yield return Hold(mouse.leftButton, 0.8f);
            Assert.AreEqual(before, hits, "hit something looking up from the start room");

            float limit = game.AreaLimitDepth("first");
            Assert.AreEqual(50f, limit, 0.5f, "first zone limit depth");
            Assert.IsTrue(game.Hooks.TeleportToDepth("first", limit), "TeleportToDepth failed");
            yield return Seconds(0.5f);
            Assert.AreEqual(limit, game.PlayerDepth, 1.2f, "not at limit depth");
            game.Player.Teleport(game.Player.Position, 0f, down);
            yield return Frames(3);
            Assert.AreEqual(AimState.None, game.Aim, "bedrock under the limit should not be a chunk");
            float y = game.Player.Position.y;
            before = hits;
            yield return Hold(mouse.leftButton, 0.8f);
            Assert.AreEqual(before, hits, "hit bedrock under the limit");
            Assert.AreEqual(y, game.Player.Position.y, 0.15f, "fell through the limit");
        }

        [UnityTest]
        public IEnumerator F6_DoesNothing()
        {
            yield return Boot();
            game.Hooks.TeleportToStrongWall();
            yield return Frames(3);
            var dug = game.ExportDug();
            int mapVersion = game.MapVersion;
            yield return Tap(keyboard.f6Key);
            yield return Frames(5);
            Assert.AreEqual(dug, game.ExportDug(), "F6 changed the dug state");
            Assert.AreEqual(mapVersion, game.MapVersion, "F6 changed the map");
            Assert.IsFalse(UiFocus.IsAnyOpen);
        }

        [UnityTest]
        public IEnumerator F3_TogglesFps()
        {
            yield return Boot();
            bool was = GameSettings.ShowFps;
            yield return Tap(keyboard.f3Key);
            Assert.AreNotEqual(was, GameSettings.ShowFps);
            yield return Tap(keyboard.f3Key);
            Assert.AreEqual(was, GameSettings.ShowFps);
        }

        [UnityTest]
        public IEnumerator Charge_PlantsThenDetonatesAfterFuse()
        {
            yield return Boot();
            game.Hooks.SetToolTier("pickaxe", 5);
            game.Hooks.SetToolTier("drill", 5);
            game.Hooks.SetToolTier("charge", 1);
            Assert.AreEqual("charge", game.Progress.CurrentTool.family);
            float fuse = game.Progress.CurrentTool.fuse;
            Assert.Greater(fuse, 0.2f, "charge has no fuse");
            Assert.IsTrue(FaceBreakableChunk(), "no chunk to plant on");
            yield return Frames(3);
            int planted = 0;
            float plantedAt = -1f, firstHitAt = -1f;
            game.ChargePlanted += (p, n, f) => { planted++; if (plantedAt < 0f) plantedAt = Time.time; };
            game.ChunkHit += _ => { if (firstHitAt < 0f) firstHitAt = Time.time; };
            Press(mouse.leftButton, queueEventOnly: true);
            float t = 0f;
            while (t < fuse + 1.0f) { t += Time.unscaledDeltaTime; yield return null; }
            Release(mouse.leftButton, queueEventOnly: true);
            yield return Frames(3);
            Assert.GreaterOrEqual(planted, 1, "ChargePlanted not fired");
            Assert.Greater(firstHitAt, 0f, "charge never detonated");
            Assert.GreaterOrEqual(firstHitAt - plantedAt, fuse * 0.8f, $"detonated before the fuse: {firstHitAt - plantedAt:0.00}s");
            Assert.LessOrEqual(planted, 2, "planted again while the fuse was burning");
        }
    }
}
