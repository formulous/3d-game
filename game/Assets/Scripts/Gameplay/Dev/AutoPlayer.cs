using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Game.Systems;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class AutoPlayer : MonoBehaviour
    {
        public const string Flag = "-m0Autoplay";

        M0Game game;
        string shotDir;
        float speed = 1f;
        bool stress;
        float limit = 1200f;
        float startTime;
        int frames;
        float frameSum;
        float frameMax;
        int slowFrames;
        int sells;
        int breaks;
        int bounces;
        int collapsedTotal;
        int biggestCollapse;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, Flag) < 0) return;
            var game = M0Game.StartGame();
            var bot = game.gameObject.AddComponent<AutoPlayer>();
            bot.game = game;
            bot.shotDir = Arg(args, "-m0Shots");
            bot.stress = Array.IndexOf(args, "-m0Stress") >= 0;
            if (float.TryParse(Arg(args, "-m0Speed"), out var s)) bot.speed = Mathf.Clamp(s, 0.1f, 20f);
            if (float.TryParse(Arg(args, "-m0Limit"), out var l)) bot.limit = l;
        }

        static string Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        void Start()
        {
            game.ChunkHit += report =>
            {
                if (report.result == HitResult.Break) breaks++;
                if (report.result == HitResult.Bounce) bounces++;
            };
            game.Collapsed += count =>
            {
                collapsedTotal += count;
                if (count > biggestCollapse) biggestCollapse = count;
            };
            StartCoroutine(Run());
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            frames++;
            frameSum += dt;
            if (dt > frameMax) frameMax = dt;
            if (dt > 1f / 30f) slowFrames++;
        }

        void ResetFrames()
        {
            frames = 0;
            frameSum = 0f;
            frameMax = 0f;
            slowFrames = 0;
        }

        string FrameReport()
        {
            float avg = frames > 0 ? frameSum / frames : 0f;
            return "frames=" + frames + " avgMs=" + (avg * 1000f).ToString("0.0") + " maxMs=" + (frameMax * 1000f).ToString("0.0") + " over33ms=" + slowFrames;
        }

        float Elapsed => Time.time - startTime;

        void Log(string message)
        {
            Debug.Log("[M0Auto] t=" + Elapsed.ToString("0.0") + " " + message);
        }

        void Shot(string label)
        {
            if (string.IsNullOrEmpty(shotDir)) return;
            Directory.CreateDirectory(shotDir);
            ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, label + ".png"));
        }

        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            Shot("01-start");
            yield return new WaitForSecondsRealtime(0.5f);
            GameTime.NormalScale = speed;
            startTime = Time.time;
            ResetFrames();
            Log("start seed=" + game.Room.Seed + " chunks=" + game.Room.Chunks.Count + " minerals=" + game.Room.MineralChunksTotal + " speed=" + speed);

            bool shotMining = false;
            bool shotCollapse = false;
            bool shotBounce = false;
            while (game.Progress.OwnedTier("drill") == 0 && Elapsed < limit)
            {
                var tool = game.Progress.CurrentTool;
                if (!shotBounce)
                {
                    var hard = FindHard(tool);
                    if (hard != null)
                    {
                        yield return Face(hard);
                        game.Hooks.StrikeAimed();
                        yield return null;
                        Shot("02-bounce");
                        yield return new WaitForSeconds(0.5f);
                        shotBounce = true;
                    }
                }
                var target = PickTarget(tool);
                if (target == null)
                {
                    Log("no target, regenerate");
                    game.RegenerateRoom();
                    yield return new WaitForSeconds(1f);
                    continue;
                }
                yield return Face(target);
                float interval = 1f / tool.hitsPerSecond;
                int guard = 0;
                int before = collapsedTotal;
                while (!target.IsBroken && !target.IsFalling && guard++ < 60)
                {
                    game.Player.LookAt(target.Position);
                    if (!game.Hooks.StrikeAimed()) break;
                    if (!shotMining && guard == 2)
                    {
                        shotMining = true;
                        Shot("03-mining");
                    }
                    yield return new WaitForSeconds(interval);
                }
                if (!shotCollapse && collapsedTotal > before)
                {
                    shotCollapse = true;
                    yield return new WaitForSeconds(0.25f);
                    Shot("04-collapse");
                }
                if (target.mineral.DropsOre || collapsedTotal > before) yield return new WaitForSeconds(1.1f);
                if (game.Bag.Fill01 >= 0.85f || (game.Pieces.ActiveCount > 0 && Stuck()))
                {
                    yield return SellAndBuy();
                }
            }
            Log("drill owned=" + (game.Progress.OwnedTier("drill") > 0) + " sells=" + sells + " breaks=" + breaks + " bounces=" + bounces + " collapsed=" + collapsedTotal + " biggest=" + biggestCollapse + " strikes=" + game.Mining.Strikes);
            Log("play frames " + FrameReport());

            GameTime.NormalScale = 1f;
            if (game.Progress.OwnedTier("drill") == 0) game.Hooks.SetToolTier("drill", 1);
            yield return DrillPhase();
            if (stress) yield return StressPhase();
            Log("done piecesDroppedByLimit=" + game.Pieces.DroppedByLimit);
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        bool Stuck()
        {
            MineralDef lightest = null;
            foreach (var mineral in game.Balance.minerals)
            {
                if (!mineral.DropsOre) continue;
                if (lightest == null || mineral.weight < lightest.weight) lightest = mineral;
            }
            return lightest != null && !game.Bag.CanAdd(lightest);
        }

        IEnumerator SellAndBuy()
        {
            yield return new WaitForSeconds(3f);
            var c = game.CounterPosition;
            game.Player.Teleport(new Vector3(c.x, 0.1f, c.z + 1.4f), 180f, 10f);
            yield return new WaitForSeconds(1f);
            float weight = game.Bag.Weight;
            int earned = game.SellAll();
            sells++;
            Log("sell #" + sells + " weight=" + weight.ToString("0") + " earned=" + earned + " money=" + game.Progress.Money);
            bool bought = true;
            while (bought)
            {
                bought = false;
                UpgradeOffer best = null;
                foreach (var offer in game.GetOffers())
                {
                    if (offer.state != OfferState.Available) continue;
                    if (best == null || offer.price < best.price) best = offer;
                }
                if (best != null && game.TryPurchase(best.id) == PurchaseResult.Success)
                {
                    bought = true;
                    Log("buy " + best.label + " price=" + best.price + " money=" + game.Progress.Money);
                }
            }
            yield return new WaitForSeconds(3f);
        }

        IEnumerator DrillPhase()
        {
            ResetFrames();
            int before = breaks;
            float t0 = Time.time;
            bool shot = false;
            while (Time.time - t0 < 20f)
            {
                var tool = game.Progress.CurrentTool;
                var target = PickTarget(tool);
                if (target == null) break;
                yield return Face(target);
                float interval = 1f / tool.hitsPerSecond;
                int guard = 0;
                while (!target.IsBroken && !target.IsFalling && guard++ < 80 && Time.time - t0 < 20f)
                {
                    game.Player.LookAt(target.Position);
                    if (!game.Hooks.StrikeAimed()) break;
                    yield return new WaitForSeconds(interval);
                }
                if (!shot)
                {
                    shot = true;
                    Shot("05-drill");
                }
            }
            Log("drill 20s breaks=" + (breaks - before) + " " + FrameReport());
        }

        IEnumerator StressPhase()
        {
            game.RegenerateRoom();
            yield return new WaitForSeconds(1f);
            var c = game.SpawnPosition;
            game.Player.Teleport(c, 0f, -5f);
            yield return new WaitForSeconds(0.5f);
            ResetFrames();
            int before = collapsedTotal;
            var bottom = new List<Chunk>();
            foreach (var chunk in game.Room.Chunks)
            {
                if (chunk.cell.y == 0) bottom.Add(chunk);
            }
            foreach (var chunk in bottom)
            {
                int guard = 0;
                while (!chunk.IsBroken && !chunk.IsFalling && guard++ < 50) game.Hooks.Strike(chunk);
            }
            Log("stress broke bottom=" + bottom.Count + " collapsing=" + (collapsedTotal - before) + " falling=" + game.Room.FallingCount);
            yield return new WaitForSeconds(0.35f);
            Shot("06-stress");
            yield return new WaitForSeconds(5f);
            Log("stress 5s pieces=" + game.Pieces.ActiveCount + " " + FrameReport());
            Shot("07-after-stress");
            yield return new WaitForSeconds(0.5f);
        }

        IEnumerator Face(Chunk target)
        {
            var room = game.Room;
            var stand = game.Player.Position;
            bool found = false;
            var offsets = SupportSolver.NeighborOffsets;
            for (int i = 0; i < offsets.Count && !found; i++)
            {
                var o = offsets[i];
                if (o.y != 0) continue;
                var n = target.cell + o;
                if (!room.InBounds(n) || room.ChunkAt(n) != null) continue;
                for (int dist = 2; dist >= 1 && !found; dist--)
                {
                    var cell = target.cell + o * dist;
                    cell.y = 0;
                    if (!room.InBounds(cell) || room.ChunkAt(cell) != null) continue;
                    if (room.ChunkAt(cell + Vector3Int.up) != null) continue;
                    stand = room.CellCenter(cell);
                    stand.y = 0.1f;
                    found = true;
                }
            }
            if (found) game.Player.Teleport(stand, game.Player.Yaw, 0f);
            game.Player.LookAt(target.Position);
            yield return new WaitForSeconds(0.8f);
            game.Player.LookAt(target.Position);
        }

        Chunk FindHard(ToolDef tool)
        {
            foreach (var chunk in game.Room.Chunks)
            {
                if (chunk.IsBroken || chunk.IsFalling) continue;
                if (MiningRules.CanBreak(tool.grade, chunk.mineral.hardness)) continue;
                if (chunk.cell.y == 1 && HorizontallyExposed(chunk)) return chunk;
            }
            return null;
        }

        bool HorizontallyExposed(Chunk chunk)
        {
            var offsets = SupportSolver.NeighborOffsets;
            for (int i = 0; i < offsets.Count; i++)
            {
                if (offsets[i].y != 0) continue;
                var n = chunk.cell + offsets[i];
                if (game.Room.InBounds(n) && game.Room.ChunkAt(n) == null) return true;
            }
            return false;
        }

        Chunk PickTarget(ToolDef tool)
        {
            Chunk best = null;
            float bestScore = float.MaxValue;
            var from = game.Player.Position;
            foreach (var chunk in game.Room.Chunks)
            {
                if (chunk.IsBroken || chunk.IsFalling) continue;
                if (!MiningRules.CanBreak(tool.grade, chunk.mineral.hardness)) continue;
                if (chunk.cell.y > 2 || !HorizontallyExposed(chunk)) continue;
                float score = (chunk.Position - from).magnitude;
                if (chunk.mineral.DropsOre)
                {
                    score -= 4f * chunk.mineral.value * chunk.mineral.pieces / Mathf.Max(1f, chunk.mineral.durability);
                }
                else
                {
                    if (!HidesOre(chunk, tool)) continue;
                    score += 6f;
                }
                if (score < bestScore)
                {
                    bestScore = score;
                    best = chunk;
                }
            }
            return best;
        }

        bool HidesOre(Chunk chunk, ToolDef tool)
        {
            var offsets = SupportSolver.NeighborOffsets;
            for (int i = 0; i < offsets.Count; i++)
            {
                var n = game.Room.ChunkAt(chunk.cell + offsets[i]);
                if (n != null && n.mineral.DropsOre && MiningRules.CanBreak(tool.grade, n.mineral.hardness)) return true;
            }
            return false;
        }
    }
}
