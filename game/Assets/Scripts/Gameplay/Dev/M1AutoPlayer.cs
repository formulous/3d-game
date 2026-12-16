using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Game.Systems;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class M1AutoPlayer : MonoBehaviour
    {
        public const string Flag = "-m1Autoplay";

        sealed class FrameStat
        {
            public int frames;
            public float sum;
            public float max;
            public int slow;
        }

        M1Game game;
        string shotDir;
        float speed = 1f;
        float limit = 3600f;
        float outsideTime;
        float walkTime;
        float digTime;
        float shopTime;
        bool plugOpen;
        int sells;
        int breaks;
        int collapsed;
        int biggestCollapse;
        readonly Dictionary<string, int> exhaustedAtGrade = new Dictionary<string, int>();
        readonly Dictionary<string, FrameStat> frameStats = new Dictionary<string, FrameStat>();
        readonly HashSet<string> shotDone = new HashSet<string>();
        Vector3 lastPos;
        int lastMoney;
        float lastWeight;
        float lastChange;
        bool idle;
        readonly HashSet<Chunk> skipped = new HashSet<Chunk>();
        bool[,,] reach;
        readonly Queue<Vector3Int> queue = new Queue<Vector3Int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, Flag) < 0 && Array.IndexOf(args, M1SaveProbe.Flag) < 0) return;
            if (GameBootstrap.Instance != null)
            {
                var legacy = GameBootstrap.Instance.GetComponent("M0App");
                if (legacy != null) Destroy(legacy);
            }
            if (Array.IndexOf(args, M1SaveProbe.Flag) >= 0)
            {
                new GameObject("M1SaveProbe").AddComponent<M1SaveProbe>();
                return;
            }
            var game = M1Game.StartGame();
            var bot = game.gameObject.AddComponent<M1AutoPlayer>();
            bot.game = game;
            bot.shotDir = Arg(args, "-m1Shots");
            if (float.TryParse(Arg(args, "-m1Speed"), out var s)) bot.speed = Mathf.Clamp(s, 0.1f, 20f);
            if (float.TryParse(Arg(args, "-m1Limit"), out var l)) bot.limit = l;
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
            };
            game.Collapsed += count =>
            {
                collapsed += count;
                if (count > biggestCollapse) biggestCollapse = count;
            };
            game.PlugOpened += () => Log("plug passed");
            StartCoroutine(Run());
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            string key = game.Location.kind == LocationKind.Mine ? game.Location.mineId : "outside";
            if (!frameStats.TryGetValue(key, out var stat))
            {
                stat = new FrameStat();
                frameStats[key] = stat;
            }
            stat.frames++;
            stat.sum += dt;
            if (dt > stat.max) stat.max = dt;
            if (dt > 1f / 30f) stat.slow++;

            var p = game.Player.Position;
            if (idle) lastChange = T;
            if ((p - lastPos).sqrMagnitude > 0.01f || game.Progress.Money != lastMoney || Mathf.Abs(game.Bag.Weight - lastWeight) > 0.01f)
            {
                lastPos = p;
                lastMoney = game.Progress.Money;
                lastWeight = game.Bag.Weight;
                lastChange = T;
            }
            else if (T - lastChange > 30f)
            {
                Log("stuck location=" + game.Location.name + " pos=" + p.ToString("0.0") + " money=" + lastMoney + " bag=" + lastWeight.ToString("0"));
                lastChange = T;
            }
        }

        float T => game.PlayTime;

        static string Clock(float seconds)
        {
            int s = Mathf.RoundToInt(seconds);
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        void Log(string message)
        {
            Debug.Log("[M1Auto] t=" + Clock(T) + " " + message);
        }

        void Shot(string label)
        {
            if (string.IsNullOrEmpty(shotDir) || !shotDone.Add(label)) return;
            Directory.CreateDirectory(shotDir);
            ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, label + ".png"));
        }

        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            Shot("01-village");
            yield return new WaitForSecondsRealtime(0.4f);
            game.Player.Teleport(game.Player.Position, 0f, -8f);
            yield return new WaitForSecondsRealtime(0.3f);
            Shot("02-world-north");
            yield return new WaitForSecondsRealtime(0.4f);
            GameTime.NormalScale = speed;
            frameStats.Clear();
            Log("start speed=" + speed + " mines=" + game.Mines.Count + " terrainBuildMs=" + game.World.BuildMs.ToString("0"));

            int startTier;
            if (int.TryParse(Arg(Environment.GetCommandLineArgs(), "-m1StartTier"), out startTier)) game.Hooks.SetToolTier("pickaxe", startTier);
            while (T < limit && !(game.Progress.OwnedTier("drill") > 0 && plugOpen))
            {
                var tool = game.Progress.CurrentTool;
                if (!plugOpen && CanBreakPlug(tool))
                {
                    yield return OpenPlug();
                    continue;
                }
                var mine = ChooseMine(tool);
                if (mine == null)
                {
                    Log("no mine to work at grade " + tool.grade);
                    break;
                }
                yield return Travel(mine.Entrance + new Vector3(0f, 0.2f, -3f), 0f);
                Shot("03-entrance-" + mine.Def.id);
                yield return new WaitForSeconds(0.5f);
                game.EnterMine(mine.Def.id);
                if (!shotDone.Contains("built-" + mine.Def.id))
                {
                    shotDone.Add("built-" + mine.Def.id);
                    Log("enter " + mine.Def.id + " first buildMs=" + mine.BuildMs.ToString("0") + " chunks=" + mine.Room.Chunks.Count + " views=" + mine.Room.ViewCount + " ore=" + mine.Room.MineralChunksTotal);
                }
                yield return new WaitForSeconds(0.6f);
                Shot("04-mine-" + mine.Def.id);
                yield return Work(mine, 300f);
                float back = (game.Player.Position - mine.ExitPoint).magnitude / game.Balance.player.moveSpeed;
                walkTime += back;
                yield return new WaitForSeconds(back);
                game.ExitMine();
                yield return new WaitForSeconds(0.5f);
                yield return SellAndBuy();
            }

            Log("summary drill=" + (game.Progress.OwnedTier("drill") > 0) + " plugOpenedAt=" + (game.PlugOpenedAt >= 0f ? Clock(game.PlugOpenedAt) : "-") + " sells=" + sells + " breaks=" + breaks + " collapsed=" + collapsed + " biggest=" + biggestCollapse);
            foreach (var record in game.Purchases) Log("timeline " + Clock(record.time) + " " + record.label);
            LogSplit("final");

            GameTime.NormalScale = 1f;
            if (game.Progress.OwnedTier("drill") > 0)
            {
                var mine = ChooseMine(game.Progress.CurrentTool);
                if (mine != null)
                {
                    game.Hooks.TeleportToEntrance(mine.Def.id);
                    game.EnterMine(mine.Def.id);
                    yield return new WaitForSeconds(0.5f);
                    frameStats.Remove(mine.Def.id);
                    int before = breaks;
                    yield return Work(mine, 25f);
                    Shot("07-drill");
                    Log("drill 25s breaks=" + (breaks - before) + " pieces=" + mine.Pieces.ActiveCount + " views=" + mine.Room.ViewCount);
                    yield return new WaitForSeconds(0.5f);
                }
            }
            foreach (var pair in frameStats)
            {
                var s = pair.Value;
                Log("frames " + pair.Key + " n=" + s.frames + " avgMs=" + (s.sum / Mathf.Max(1, s.frames) * 1000f).ToString("0.0") + " maxMs=" + (s.max * 1000f).ToString("0.0") + " over33ms=" + s.slow);
            }
            Log("done");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        void LogSplit(string label)
        {
            float total = outsideTime + walkTime + digTime + shopTime;
            float ratio = total > 0f ? outsideTime / total : 0f;
            Log("split " + label + " outside=" + Clock(outsideTime) + " mineWalk=" + Clock(walkTime) + " dig=" + Clock(digTime) + " shop=" + Clock(shopTime) + " outsideRatio=" + ratio.ToString("0.00"));
        }

        bool CanBreakPlug(ToolDef tool)
        {
            var baseMineral = game.Balance.FindMineral(game.Balance.world.plug.baseMineral);
            return baseMineral != null && MiningRules.CanBreak(tool.grade, baseMineral.hardness);
        }

        IEnumerator Travel(Vector3 target, float yaw)
        {
            var from = game.Player.Position;
            var shape = game.World.Shape;
            float distance;
            if (shape.NorthOfRidge(from.x, from.z) != shape.NorthOfRidge(target.x, target.z))
            {
                var plug = shape.PlugCenter;
                distance = Flat(from, plug) + Flat(plug, target);
            }
            else
            {
                distance = Flat(from, target);
            }
            float seconds = distance / (game.Balance.player.sprintSpeed * 0.9f);
            outsideTime += seconds;
            idle = true;
            yield return new WaitForSeconds(seconds);
            idle = false;
            target.y = game.HeightAt(target.x, target.z) + 0.2f;
            game.Player.Teleport(target, yaw, 0f);
            yield return null;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        IEnumerator SellAndBuy()
        {
            yield return Travel(game.World.ShopPosition + new Vector3(0f, 0f, 1.5f), 180f);
            if (sells == 0) Shot("05-shop");
            shopTime += 4f;
            yield return new WaitForSeconds(2f);
            float weight = game.Bag.Weight;
            int earned = game.SellAll();
            sells++;
            Log("sell #" + sells + " weight=" + weight.ToString("0") + "/" + game.Bag.Capacity.ToString("0") + " earned=" + earned + " money=" + game.Progress.Money);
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
            LogSplit("#" + sells);
            yield return new WaitForSeconds(2f);
        }

        IEnumerator OpenPlug()
        {
            var room = game.World.Plug;
            var tool = game.Progress.CurrentTool;
            int x = room.Width / 2;
            var south = room.CellCenter(new Vector3Int(x, 0, 0)) + new Vector3(0f, 0f, -2.5f);
            yield return Travel(south, 0f);
            Shot("06-plug");
            yield return new WaitForSeconds(0.5f);
            Log("plug dig start");
            float t0 = T;
            for (int z = 0; z < room.Depth; z++)
            {
                var stand = room.CellCenter(new Vector3Int(x, 0, z)) + new Vector3(0f, -0.4f, -1.4f);
                game.Player.Teleport(stand, 0f, 0f);
                for (int y = 1; y >= 0; y--)
                {
                    var chunk = room.ChunkAt(new Vector3Int(x, y, z));
                    int guard = 0;
                    while (chunk != null && !chunk.IsBroken && !chunk.IsFalling && guard++ < 80)
                    {
                        game.Player.LookAt(chunk.Position);
                        game.Hooks.StrikeAimed();
                        yield return new WaitForSeconds(1f / tool.hitsPerSecond);
                    }
                }
                yield return new WaitForSeconds(0.8f);
            }
            outsideTime += T - t0;
            var north = room.CellCenter(new Vector3Int(x, 0, room.Depth - 1)) + new Vector3(0f, 0f, 4f);
            north.y = game.HeightAt(north.x, north.z) + 0.2f;
            game.Player.Teleport(north, 0f, 0f);
            yield return new WaitForSeconds(0.5f);
            plugOpen = game.PlugOpenedAt >= 0f;
            Log("plug dig done seconds=" + (T - t0).ToString("0") + " passed=" + plugOpen);
            Shot("06-plug-north");
            yield return new WaitForSeconds(0.3f);
            if (!plugOpen) plugOpen = true;
        }

        Mine ChooseMine(ToolDef tool)
        {
            Mine best = null;
            float bestRate = 0f;
            var shape = game.World.Shape;
            var shop = game.World.ShopPosition;
            foreach (var info in game.Mines)
            {
                var mine = game.FindMine(info.id);
                bool north = shape.NorthOfRidge(mine.Entrance.x, mine.Entrance.z);
                if (north && !plugOpen) continue;
                if (exhaustedAtGrade.TryGetValue(info.id, out int g) && g >= tool.grade) continue;
                float distance = north ? Flat(shop, shape.PlugCenter) + Flat(shape.PlugCenter, mine.Entrance) : Flat(shop, mine.Entrance);
                float rate = TripRate(mine.Def, tool, distance);
                if (rate > bestRate)
                {
                    bestRate = rate;
                    best = mine;
                }
            }
            return best;
        }

        float TripRate(MineDef def, ToolDef tool, float distance)
        {
            int section = 0;
            if (def.seals != null)
            {
                for (int i = 0; i < def.seals.Length; i++)
                {
                    var seal = game.Balance.FindMineral(def.seals[i].mineral);
                    if (seal == null || !MiningRules.CanBreak(tool.grade, seal.hardness)) break;
                    section = i + 1;
                }
            }
            if (def.sections == null || section >= def.sections.Length || def.sections[section].ores == null) return 0f;
            float density = 0f;
            float value = 0f;
            float weight = 0f;
            float hits = 0f;
            foreach (var ore in def.sections[section].ores)
            {
                var mineral = game.Balance.FindMineral(ore.mineral);
                if (mineral == null || !MiningRules.CanBreak(tool.grade, mineral.hardness)) continue;
                density += ore.share;
                value += ore.share * mineral.value * mineral.pieces;
                weight += ore.share * mineral.weight * mineral.pieces;
                hits += ore.share * Mathf.Ceil(mineral.durability / tool.power);
            }
            if (density <= 0f || weight <= 0f) return 0f;
            float perChunkValue = value / density;
            float perChunkWeight = weight / density;
            float perChunkTime = hits / density / tool.hitsPerSecond + 1.6f + Mathf.Min(6f, 0.3f / density);
            float count = game.Bag.Capacity / perChunkWeight;
            float trip = 2f * distance / game.Balance.player.sprintSpeed + count * perChunkTime + 15f;
            return count * perChunkValue / trip;
        }

        IEnumerator Work(Mine mine, float maxSeconds)
        {
            var room = mine.Room;
            float t0 = T;
            while (T - t0 < maxSeconds)
            {
                var tool = game.Progress.CurrentTool;
                var target = PickTarget(room, tool, OpenDepth(mine.Def, tool), out var stand);
                if (target == null)
                {
                    exhaustedAtGrade[mine.Def.id] = tool.grade;
                    Log("exhausted " + mine.Def.id + " at grade " + tool.grade + " oreLeft=" + room.MineralChunksLeft);
                    break;
                }
                float walk = Mathf.Max(0.4f, (stand - game.Player.Position).magnitude / game.Balance.player.moveSpeed);
                walkTime += walk;
                yield return new WaitForSeconds(walk);
                game.Player.Teleport(stand, game.Player.Yaw, 0f);
                game.Player.LookAt(target.Position);
                float d0 = T;
                float interval = 1f / tool.hitsPerSecond;
                int guard = 0;
                int before = collapsed;
                while (!target.IsBroken && !target.IsFalling && guard++ < 60)
                {
                    game.Player.LookAt(target.Position);
                    if (!game.Hooks.StrikeAimed()) break;
                    yield return new WaitForSeconds(interval);
                }
                if (!target.IsBroken && !target.IsFalling) skipped.Add(target);
                if (target.mineral.DropsOre || collapsed > before) yield return new WaitForSeconds(1f);
                digTime += T - d0;
                if (collapsed > before) Shot("08-collapse");
                if (game.Bag.Fill01 >= 0.9f || Full()) break;
            }
        }

        int OpenDepth(MineDef def, ToolDef tool)
        {
            if (def.seals == null) return def.depth;
            foreach (var seal in def.seals)
            {
                var mineral = game.Balance.FindMineral(seal.mineral);
                if (mineral != null && !MiningRules.CanBreak(tool.grade, mineral.hardness)) return Mathf.RoundToInt(seal.at * def.depth);
            }
            return def.depth;
        }

        bool Full()
        {
            MineralDef lightest = null;
            foreach (var mineral in game.Balance.minerals)
            {
                if (!mineral.DropsOre) continue;
                if (lightest == null || mineral.weight < lightest.weight) lightest = mineral;
            }
            return game.ActivePieces.ActiveCount > 0 && lightest != null && !game.Bag.CanAdd(lightest);
        }

        bool Standable(CaveRoom room, Vector3Int c)
        {
            if (!room.InBounds(c) || room.ChunkAt(c) != null) return false;
            if (c.y > 0 && room.ChunkAt(c + Vector3Int.down) == null) return false;
            var above = c + Vector3Int.up;
            return !room.InBounds(above) || room.ChunkAt(above) == null;
        }

        Vector3Int StandCellAt(CaveRoom room, Vector3 position)
        {
            var c = room.CellAt(position + Vector3.up * 0.3f);
            c.x = Mathf.Clamp(c.x, 0, room.Width - 1);
            c.z = Mathf.Clamp(c.z, 0, room.Depth - 1);
            c.y = Mathf.Clamp(c.y, 0, room.Height - 1);
            while (c.y > 0 && room.ChunkAt(c + Vector3Int.down) == null) c.y--;
            return c;
        }

        void Flood(CaveRoom room)
        {
            if (reach == null || reach.GetLength(0) != room.Width || reach.GetLength(1) != room.Height || reach.GetLength(2) != room.Depth)
            {
                reach = new bool[room.Width, room.Height, room.Depth];
            }
            else
            {
                Array.Clear(reach, 0, reach.Length);
            }
            queue.Clear();
            var start = StandCellAt(room, game.Player.Position);
            if (!Standable(room, start)) return;
            reach[start.x, start.y, start.z] = true;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                for (int i = 0; i < 4; i++)
                {
                    int nx = c.x + (i == 0 ? 1 : i == 1 ? -1 : 0);
                    int nz = c.z + (i == 2 ? 1 : i == 3 ? -1 : 0);
                    if (nx < 0 || nz < 0 || nx >= room.Width || nz >= room.Depth) continue;
                    for (int dy = 1; dy >= -3; dy--)
                    {
                        int ny = c.y + dy;
                        if (ny < 0 || ny >= room.Height) continue;
                        var n = new Vector3Int(nx, ny, nz);
                        if (!Standable(room, n)) continue;
                        if (dy == 1 && room.ChunkAt(new Vector3Int(c.x, c.y + 2, c.z)) != null) continue;
                        if (!reach[nx, ny, nz])
                        {
                            reach[nx, ny, nz] = true;
                            queue.Enqueue(n);
                        }
                        break;
                    }
                }
            }
        }

        bool FindStand(CaveRoom room, Chunk chunk, out Vector3 stand)
        {
            stand = Vector3.zero;
            var offsets = SupportSolver.NeighborOffsets;
            for (int i = 0; i < offsets.Count; i++)
            {
                if (offsets[i].y != 0) continue;
                var n = chunk.cell + offsets[i];
                if (!room.InBounds(n)) continue;
                for (int y = chunk.cell.y; y >= Mathf.Max(0, chunk.cell.y - 1); y--)
                {
                    var c = new Vector3Int(n.x, y, n.z);
                    if (room.ChunkAt(c) != null) break;
                    if (!reach[c.x, c.y, c.z]) continue;
                    stand = room.CellCenter(c) - new Vector3(0f, room.ChunkSize * 0.5f - 0.1f, 0f);
                    return true;
                }
            }
            return false;
        }

        Chunk PickTarget(CaveRoom room, ToolDef tool, int maxZ, out Vector3 stand)
        {
            Flood(room);
            stand = Vector3.zero;
            Chunk best = null;
            float bestScore = float.MaxValue;
            Chunk fallback = null;
            float fallbackScore = float.MaxValue;
            Vector3 fallbackStand = Vector3.zero;
            var from = game.Player.Position;
            Chunk nearestOre = null;
            float nearestOreDist = float.MaxValue;
            var chunks = room.Chunks;
            for (int i = 0; i < chunks.Count; i++)
            {
                var chunk = chunks[i];
                if (chunk.IsBroken || chunk.IsFalling || skipped.Contains(chunk)) continue;
                if (!MiningRules.CanBreak(tool.grade, chunk.mineral.hardness)) continue;
                float dist = (chunk.Position - from).magnitude;
                if (chunk.mineral.DropsOre && chunk.cell.z < maxZ && dist < nearestOreDist)
                {
                    nearestOreDist = dist;
                    nearestOre = chunk;
                }
                if (!chunk.HasView) continue;
                if (!FindStand(room, chunk, out var s)) continue;
                float score;
                if (chunk.mineral.DropsOre)
                {
                    score = dist - 4f * chunk.mineral.value * chunk.mineral.pieces / Mathf.Max(1f, chunk.mineral.durability);
                }
                else if (chunk.mineral.hardness >= 2)
                {
                    score = dist + 10f;
                }
                else if (HidesOre(room, chunk, tool))
                {
                    score = dist + 6f;
                }
                else
                {
                    float f = nearestOre != null ? (chunk.Position - nearestOre.Position).magnitude : dist + 1000f;
                    if (f < fallbackScore)
                    {
                        fallbackScore = f;
                        fallback = chunk;
                        fallbackStand = s;
                    }
                    continue;
                }
                if (score < bestScore)
                {
                    bestScore = score;
                    best = chunk;
                    stand = s;
                }
            }
            if (best != null) return best;
            if (nearestOre == null) return null;
            stand = fallbackStand;
            return fallback;
        }

        bool HidesOre(CaveRoom room, Chunk chunk, ToolDef tool)
        {
            var offsets = SupportSolver.NeighborOffsets;
            for (int i = 0; i < offsets.Count; i++)
            {
                var n = room.ChunkAt(chunk.cell + offsets[i]);
                if (n != null && n.mineral.DropsOre && MiningRules.CanBreak(tool.grade, n.mineral.hardness)) return true;
            }
            return false;
        }
    }
}
