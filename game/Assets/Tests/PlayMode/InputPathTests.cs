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
        M1Game game;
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
            while ((M1App.Instance == null || M1App.Instance.Game == null) && t < 10f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(M1App.Instance, "M1App not started");
            game = M1App.Instance.Game;
            ui = M1App.Instance.Ui;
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
            game.Hooks.TeleportToVillage();
            yield return Frames(3);
            Assert.IsTrue(game.AtShop, "teleport to shop failed");
        }

        IEnumerator WaitTransition()
        {
            float t = 0f;
            yield return null;
            while (ScreenFader.IsTransitioning && t < 5f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return Frames(2);
        }

        bool FaceBreakableChunk()
        {
            var mineId = game.Mines[0].id;
            if (game.Location.kind != LocationKind.Mine) game.EnterMine(mineId);
            var room = game.Hooks.Room(game.Location.mineId);
            var dirs = new[] { Vector3Int.right, Vector3Int.left, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };
            int grade = game.Progress.CurrentTool.grade;
            foreach (var chunk in room.Chunks)
            {
                if (chunk.IsBroken || chunk.cell.y != 1) continue;
                if (!MiningRules.CanBreak(grade, chunk.mineral.hardness)) continue;
                foreach (var d in dirs)
                {
                    bool clear = true;
                    for (int step = 1; step <= 2 && clear; step++)
                    {
                        for (int y = 0; y <= 2; y++)
                        {
                            var c = new Vector3Int(chunk.cell.x + d.x * step, y, chunk.cell.z + d.z * step);
                            if (!room.InBounds(c) || room.ChunkAt(c) != null && !room.ChunkAt(c).IsBroken) clear = false;
                        }
                    }
                    if (!clear) continue;
                    var stand = room.CellCenter(chunk.cell + d * 2);
                    stand.y = room.CellCenter(new Vector3Int(chunk.cell.x, 0, chunk.cell.z)).y - room.ChunkSize * 0.5f + 0.1f;
                    game.Player.Teleport(stand, 0f, 0f);
                    game.Player.LookAt(chunk.Position);
                    return true;
                }
            }
            return false;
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
            game.Player.Teleport(game.VillagePosition + new Vector3(40f, 0f, 40f), 0f, 0f);
            var p = game.Player.Position;
            game.Player.Teleport(new Vector3(p.x, game.HeightAt(p.x, p.z) + 0.3f, p.z), 0f, 0f);
            yield return Frames(3);
            Assert.IsFalse(game.AtShop);
            Assert.IsNull(game.Focus);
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
            yield return Click(ShopView.BuyButtonPrefix + "tool:drill");
            Assert.AreEqual(money, game.Progress.Money);
            Assert.AreEqual(0, game.Progress.OwnedTier("drill"));

            game.Hooks.SetMoney(game.Progress.FindOffer("tool:pickaxe").price);
            yield return Frames(2);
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
            var p0 = game.Player.Position;
            yield return Hold(keyboard.wKey, 0.5f);
            float walk = Vector3.Distance(p0, game.Player.Position);
            game.Player.Teleport(p0, 0f, 0f);
            yield return Frames(3);
            Press(keyboard.leftShiftKey, queueEventOnly: true);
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
        public IEnumerator E_EntersAndExitsMine()
        {
            yield return Boot();
            var mineId = game.Mines[0].id;
            game.Hooks.TeleportToEntrance(mineId);
            yield return Frames(3);
            Assert.IsNotNull(game.Focus, "no focus at entrance");
            Assert.AreEqual(InteractKind.MineEntrance, game.Focus.kind);
            yield return Tap(keyboard.eKey);
            yield return WaitTransition();
            Assert.AreEqual(LocationKind.Mine, game.Location.kind, "E did not enter mine");
            Assert.AreEqual(mineId, game.Location.mineId);
            Assert.IsTrue(GameInput.Player.enabled, "input not back after enter");
            Assert.IsFalse(UiFocus.IsAnyOpen);

            float t = 0f;
            while ((game.Focus == null || game.Focus.kind != InteractKind.MineExit) && t < 3f)
            {
                Set(mouse.delta, new Vector2(30f, 0f), queueEventOnly: true);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(game.Focus, "exit not found by turning around");
            Assert.AreEqual(InteractKind.MineExit, game.Focus.kind);
            yield return Tap(keyboard.eKey);
            yield return WaitTransition();
            Assert.AreEqual(LocationKind.Outside, game.Location.kind, "E did not exit mine");
            Assert.IsTrue(GameInput.Player.enabled);
        }

        [UnityTest]
        public IEnumerator Transition_SpamInputs_NoDoubleSwap()
        {
            yield return Boot();
            var mineId = game.Mines[0].id;
            game.Hooks.TeleportToEntrance(mineId);
            yield return Frames(3);
            int changes = 0;
            game.LocationChanged += () => changes++;
            Press(keyboard.eKey, queueEventOnly: true);
            yield return null;
            Release(keyboard.eKey, queueEventOnly: true);
            yield return null;
            Assert.IsTrue(ScreenFader.IsTransitioning, "transition not started");
            for (int i = 0; i < 6; i++)
            {
                var key = i % 3 == 0 ? keyboard.eKey : i % 3 == 1 ? keyboard.tabKey : keyboard.escapeKey;
                Press(key, queueEventOnly: true);
                yield return null;
                Release(key, queueEventOnly: true);
                yield return null;
            }
            yield return WaitTransition();
            Assert.AreEqual(LocationKind.Mine, game.Location.kind);
            Assert.AreEqual(1, changes, "location changed more than once");
            Assert.IsFalse(ScreenFader.IsTransitioning);
            yield return Frames(5);
            if (ui.IsPaused) yield return Tap(keyboard.escapeKey);
            if (ui.IsMapOpen) yield return Tap(keyboard.tabKey);
            Assert.IsFalse(UiFocus.IsAnyOpen, "menu stuck open after transition");
            Assert.IsTrue(GameInput.Player.enabled, "player input stuck off after transition");
        }

        [UnityTest]
        public IEnumerator AtPlug_NoShopPrompt()
        {
            yield return Boot();
            var room = game.World.Plug;
            var south = room.CellCenter(new Vector3Int(room.Width / 2, 0, 0)) + new Vector3(0f, 0f, -2.5f);
            south.y = game.HeightAt(south.x, south.z) + 0.2f;
            game.Player.Teleport(south, 0f, 0f);
            yield return Seconds(0.5f);
            Debug.Log($"[QAProbe] plug south={south} shopDist={Vector3.Distance(south, game.World.ShopPosition)} focus={(game.Focus != null ? game.Focus.kind.ToString() : "null")} prompt='{ui.Hud.Prompt}' location={game.Location.name}");
            Assert.IsFalse(game.AtShop, "shop focus at plug");
            Assert.IsFalse(ui.Hud.Prompt.Contains("가게"), "shop prompt at plug: " + ui.Hud.Prompt);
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
    }
}
