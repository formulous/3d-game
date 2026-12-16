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
        M0Game game;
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
            }
            if (game != null) game.Shutdown();
            if (GameBootstrap.Instance != null) Object.DestroyImmediate(GameBootstrap.Instance.gameObject);
            GameTime.NormalScale = 1f;
            Time.timeScale = 1f;
            game = null;
            ui = null;
            Application.targetFrameRate = -1;
            base.TearDown();
        }

        IEnumerator Boot()
        {
            SceneManager.LoadScene("Boot");
            float t = 0f;
            while ((M0App.Instance == null || M0App.Instance.Game == null) && t < 10f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(M0App.Instance, "M0App not started");
            game = M0App.Instance.Game;
            ui = M0App.Instance.Ui;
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
            game.Player.Teleport(game.CounterPosition + new Vector3(0f, 0.1f, 1.2f), 180f, 0f);
            yield return Frames(3);
            Assert.IsTrue(game.AtCounter, "teleport to counter failed");
        }

        bool FaceBreakableChunk()
        {
            var room = game.Room;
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
                    stand.y = game.SpawnPosition.y;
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
            Assert.IsFalse(game.AtCounter);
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
            Assert.Less(Vector3.Distance(pos, game.Player.Position), 0.05f, "moved while shop open");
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

            game.Hooks.SetMoney(90);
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
