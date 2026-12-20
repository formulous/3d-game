using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Game.Systems;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class UgAutoPlayer : MonoBehaviour
    {
        public const string Flag = "-ugAutoplay";
        const float Blocked = 1e9f;

        sealed class FrameStat
        {
            public int frames;
            public float sum;
            public float max;
            public int slow;
        }

        static readonly Vector2Int[] Steps = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
        static readonly Vector2Int[] Headings =
        {
            new Vector2Int(1, 0), new Vector2Int(1, 1), new Vector2Int(0, 1), new Vector2Int(-1, 1),
            new Vector2Int(-1, 0), new Vector2Int(-1, -1), new Vector2Int(0, -1), new Vector2Int(1, -1)
        };

        UgGame game;
        UgWorld world;
        CaveRoom field;
        System.Random rng;
        string shotDir;
        float speed = 1f;
        float limit = 3600f;
        int startTier;
        float travelTime;
        float walkTime;
        float digTime;
        float shopTime;
        int sells;
        int breaks;
        int collapsed;
        int biggestCollapse;
        int exploreSteps;
        int oreBreaks;
        bool travelling;
        bool wallRun;
        bool leakSeen;
        float leakFrom;
        bool bagFull;
        bool idle;
        float tripFarthest;
        Vector2Int heading;
        bool hasHeading;
        int headingLeft;
        Vector2Int frontier;
        bool hasFrontier;
        string endReason = "시간 초과";
        readonly Dictionary<string, FrameStat> frameStats = new Dictionary<string, FrameStat>();
        readonly HashSet<string> shotDone = new HashSet<string>();
        readonly HashSet<Chunk> skipped = new HashSet<Chunk>();
        readonly HashSet<int> blockedColumns = new HashSet<int>();
        float[] cost;
        int[] previous;
        int[] heap;
        int heapCount;
        readonly List<int> path = new List<int>();
        Vector3 lastPos;
        int lastMoney;
        float lastWeight;
        float lastChange;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            bool probe = Array.IndexOf(args, UgSaveProbe.Flag) >= 0;
            if (Array.IndexOf(args, Flag) < 0 && !probe) return;
            if (GameBootstrap.Instance != null)
            {
                foreach (string legacy in new[] { "M0App", "M1App" })
                {
                    var component = GameBootstrap.Instance.GetComponent(legacy);
                    if (component != null) Destroy(component);
                }
            }
            if (probe)
            {
                var app = GameBootstrap.Instance != null ? GameBootstrap.Instance.GetComponent("UgApp") : null;
                if (app != null) Destroy(app);
                new GameObject("UgSaveProbe").AddComponent<UgSaveProbe>();
                return;
            }
            int seed = 0;
            int.TryParse(Arg(args, "-ugSeed"), out seed);
            var game = UgGame.StartGame(new UgOptions { seed = seed });
            var bot = game.gameObject.AddComponent<UgAutoPlayer>();
            bot.game = game;
            bot.shotDir = Arg(args, "-ugShots");
            if (float.TryParse(Arg(args, "-ugSpeed"), out var s)) bot.speed = Mathf.Clamp(s, 0.1f, 20f);
            if (float.TryParse(Arg(args, "-ugLimit"), out var l)) bot.limit = l;
            int.TryParse(Arg(args, "-ugStartTier"), out bot.startTier);
        }

        static string Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        void Start()
        {
            world = game.World;
            field = game.Field;
            rng = new System.Random(world.seed * 7919 + 13);
            cost = new float[world.width * world.depth];
            previous = new int[world.width * world.depth];
            heap = new int[world.width * world.depth * 4 + 16];
            game.ChunkHit += report =>
            {
                if (report.result != HitResult.Break) return;
                breaks++;
                if (report.chunk.mineral.IsOre) oreBreaks++;
            };
            game.Collapsed += count =>
            {
                collapsed += count;
                if (count > biggestCollapse) biggestCollapse = count;
            };
            game.PickupRejected += () => bagFull = true;
            game.StrongWallFound += () => Log("wall found at=" + Clock(T) + " dist=" + Flat(game.Player.Position, world.startSpawn).ToString("0") + "m breaks=" + breaks);
            game.StrongWallOpened += () => Log("wall passed at=" + Clock(T));
            game.AreaEntered += area => Log("area entered " + area.id + " '" + area.name + "' at=" + Clock(T));
            StartCoroutine(Run());
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            string key = game.CurrentArea.id;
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
                Log("stuck location=" + game.CurrentArea.name + " pos=" + p.ToString("0.0") + " money=" + lastMoney + " bag=" + lastWeight.ToString("0"));
                lastChange = T;
            }
        }

        float T => game.PlayTime;

        static string Clock(float seconds)
        {
            if (seconds < 0f) return "-";
            int s = Mathf.RoundToInt(seconds);
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        void Log(string message)
        {
            Debug.Log("[UgAuto] t=" + Clock(T) + " " + message);
        }

        void Shot(string label)
        {
            if (string.IsNullOrEmpty(shotDir) || !shotDone.Add(label)) return;
            Directory.CreateDirectory(shotDir);
            ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, label + ".png"));
        }

        IEnumerator Pose(string label, float yaw, float pitch)
        {
            if (string.IsNullOrEmpty(shotDir) || shotDone.Contains(label)) yield break;
            float scale = GameTime.NormalScale;
            GameTime.NormalScale = 1f;
            Time.timeScale = 1f;
            game.Player.Teleport(game.Player.Position, yaw, pitch);
            yield return new WaitForSecondsRealtime(0.35f);
            Shot(label);
            yield return new WaitForSecondsRealtime(0.35f);
            GameTime.NormalScale = scale;
            Time.timeScale = scale;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        int Node(int x, int z)
        {
            return z * world.width + x;
        }

        Vector2Int Column(int node)
        {
            return new Vector2Int(node % world.width, node / world.width);
        }

        Vector2Int PlayerColumn()
        {
            game.MapCellOf(game.Player.Position, out int x, out int z);
            return new Vector2Int(Mathf.Clamp(x, 0, world.width - 1), Mathf.Clamp(z, 0, world.depth - 1));
        }

        float HitSeconds(float durability)
        {
            var tool = game.Progress.CurrentTool;
            return Mathf.Ceil(durability / Mathf.Max(0.01f, tool.power)) / Mathf.Max(0.1f, tool.hitsPerSecond);
        }

        float EnterCost(int x, int z, bool allowDig)
        {
            if (!world.open[x, z] || blockedColumns.Contains(Node(x, z))) return Blocked;
            if (game.StrongWallOpenedAt < 0f && !wallRun && z >= world.wallBand.yMax) return Blocked;
            int ground = world.ground[x, z];
            if (ground + 1 >= world.ceil[x, z]) return Blocked;
            float total = 1f / game.Balance.player.moveSpeed;
            int grade = game.Progress.CurrentTool.grade;
            for (int y = ground; y <= ground + 1; y++)
            {
                var chunk = field.ChunkAt(new Vector3Int(x, y, z));
                if (chunk == null) continue;
                if (!allowDig) return Blocked;
                if (!chunk.HasView)
                {
                    if (world.kind[x, z] == UgColumn.Wall && !wallRun) return Blocked;
                    total += HitSeconds(world.kind[x, z] == UgColumn.Wall ? chunk.mineral.durability : 3f) + 0.1f;
                    continue;
                }
                if (!MiningRules.CanBreak(grade, chunk.mineral.hardness)) return Blocked;
                total += HitSeconds(chunk.durability) + 0.1f;
            }
            return total;
        }

        void HeapPush(int node)
        {
            int i = heapCount++;
            heap[i] = node;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (cost[heap[parent]] <= cost[heap[i]]) break;
                (heap[parent], heap[i]) = (heap[i], heap[parent]);
                i = parent;
            }
        }

        int HeapPop()
        {
            int top = heap[0];
            heap[0] = heap[--heapCount];
            int i = 0;
            while (true)
            {
                int left = i * 2 + 1;
                int right = left + 1;
                int best = i;
                if (left < heapCount && cost[heap[left]] < cost[heap[best]]) best = left;
                if (right < heapCount && cost[heap[right]] < cost[heap[best]]) best = right;
                if (best == i) break;
                (heap[best], heap[i]) = (heap[i], heap[best]);
                i = best;
            }
            return top;
        }

        readonly System.Diagnostics.Stopwatch planWatch = new System.Diagnostics.Stopwatch();
        float planMaxMs;
        int planCount;

        void Search(bool allowDig)
        {
            planWatch.Restart();
            SearchCore(allowDig);
            planWatch.Stop();
            float ms = (float)planWatch.Elapsed.TotalMilliseconds;
            planCount++;
            if (ms > planMaxMs) planMaxMs = ms;
        }

        void SearchCore(bool allowDig)
        {
            for (int i = 0; i < cost.Length; i++)
            {
                cost[i] = Blocked;
                previous[i] = -1;
            }
            heapCount = 0;
            var start = PlayerColumn();
            int startNode = Node(start.x, start.y);
            cost[startNode] = 0f;
            HeapPush(startNode);
            int capacity = heap.Length - 4;
            while (heapCount > 0)
            {
                int node = HeapPop();
                var c = Column(node);
                float baseCost = cost[node];
                for (int i = 0; i < Steps.Length; i++)
                {
                    int x = c.x + Steps[i].x;
                    int z = c.y + Steps[i].y;
                    if (x < 0 || z < 0 || x >= world.width || z >= world.depth) continue;
                    if (!world.open[x, z] || Mathf.Abs(world.ground[x, z] - world.ground[c.x, c.y]) > 1) continue;
                    float enter = EnterCost(x, z, allowDig);
                    if (enter >= Blocked) continue;
                    int next = Node(x, z);
                    if (baseCost + enter >= cost[next] - 0.0001f) continue;
                    cost[next] = baseCost + enter;
                    previous[next] = node;
                    if (heapCount < capacity) HeapPush(next);
                }
            }
        }

        bool BuildPath(int goal)
        {
            path.Clear();
            if (goal < 0 || cost[goal] >= Blocked) return false;
            for (int node = goal; node >= 0; node = previous[node]) path.Add(node);
            path.Reverse();
            return true;
        }

        int BestStand(Chunk chunk)
        {
            int best = -1;
            float bestCost = Blocked;
            var cell = chunk.cell;
            for (int i = -1; i < Steps.Length; i++)
            {
                int x = cell.x + (i < 0 ? 0 : Steps[i].x);
                int z = cell.z + (i < 0 ? 0 : Steps[i].y);
                if (x < 0 || z < 0 || x >= world.width || z >= world.depth || !world.open[x, z]) continue;
                int ground = world.ground[x, z];
                if (cell.y < ground || cell.y > ground + 3) continue;
                if (i < 0 && cell.y < ground + 2) continue;
                float value = cost[Node(x, z)];
                if (value < bestCost)
                {
                    bestCost = value;
                    best = Node(x, z);
                }
            }
            return best;
        }

        bool OreRemains(Chunk chunk)
        {
            var trace = chunk.Trace;
            var c = chunk.cell;
            for (int dx = -3; dx <= 3; dx++)
            {
                for (int dy = -3; dy <= 3; dy++)
                {
                    for (int dz = -3; dz <= 3; dz++)
                    {
                        var other = field.ChunkAt(new Vector3Int(c.x + dx, c.y + dy, c.z + dz));
                        if (other != null && other.mineral == trace) return true;
                    }
                }
            }
            return false;
        }

        Chunk ChooseTarget(out int stand, out bool isTrace)
        {
            stand = -1;
            isTrace = false;
            Chunk best = null;
            float bestScore = Blocked;
            int grade = game.Progress.CurrentTool.grade;
            var gate = world.data.minerals[world.wallIndex];
            var chunks = field.Chunks;
            for (int i = 0; i < chunks.Count; i++)
            {
                var chunk = chunks[i];
                if (!chunk.HasView || chunk.IsBroken || chunk.IsFalling || skipped.Contains(chunk)) continue;
                if (!MiningRules.CanBreak(grade, chunk.mineral.hardness)) continue;
                if (game.StrongWallOpenedAt < 0f && chunk.cell.z >= world.wallBand.yMax) continue;
                float penalty;
                bool trace = false;
                bool lit = leakFrom > 0f && game.StrongWallFoundAt < 0f && chunk.cell.z >= leakFrom && world.kind[chunk.cell.x, chunk.cell.z] == UgColumn.Zone && chunk.cell.x >= world.wallBand.xMin && chunk.cell.x < world.wallBand.xMax;
                if (lit && !leakSeen)
                {
                    leakSeen = true;
                    Log("leak seen at=" + Clock(T) + " dist=" + (world.wallBand.yMin - chunk.cell.z) + "m");
                }
                if (chunk.mineral.IsOre)
                {
                    penalty = -0.4f * chunk.mineral.Value / Mathf.Max(0.1f, chunk.mineral.weight);
                }
                else if (lit)
                {
                    penalty = 1f + (world.wallBand.yMin - chunk.cell.z) * 3f;
                    trace = true;
                }
                else if (chunk.Trace != null)
                {
                    if (chunk.Trace == gate)
                    {
                        if (game.StrongWallFoundAt >= 0f) continue;
                    }
                    else if (!MiningRules.CanBreak(grade, chunk.Trace.hardness) || !OreRemains(chunk))
                    {
                        continue;
                    }
                    penalty = world.traceLevel[chunk.cell.x, chunk.cell.y, chunk.cell.z] >= 2 ? 1.5f : 3f;
                    trace = true;
                }
                else
                {
                    continue;
                }
                int node = BestStand(chunk);
                if (node < 0) continue;
                float score = cost[node] + penalty;
                if (score >= bestScore) continue;
                bestScore = score;
                best = chunk;
                stand = node;
                isTrace = trace;
            }
            return best;
        }

        IEnumerator Break(Chunk chunk, Action<bool> done)
        {
            var tool = game.Progress.CurrentTool;
            if (chunk == null || chunk.IsBroken || chunk.IsFalling)
            {
                done(true);
                yield break;
            }
            if (!MiningRules.CanBreak(tool.grade, chunk.mineral.hardness))
            {
                done(false);
                yield break;
            }
            int guard = Mathf.CeilToInt(chunk.durability / Mathf.Max(0.01f, tool.power)) + 40;
            float interval = 1f / Mathf.Max(0.1f, tool.hitsPerSecond);
            bool ore = chunk.mineral.IsOre;
            while (!chunk.IsBroken && !chunk.IsFalling && guard-- > 0)
            {
                game.Player.LookAt(chunk.Position);
                game.Hooks.StrikeAimed();
                digTime += interval;
                yield return new WaitForSeconds(interval);
            }
            bool ok = chunk.IsBroken || chunk.IsFalling;
            if (ok && ore)
            {
                digTime += 0.5f;
                yield return new WaitForSeconds(0.5f);
            }
            done(ok);
        }

        IEnumerator Follow(Action<bool> done)
        {
            bool ok = true;
            for (int i = 1; i < path.Count && ok; i++)
            {
                var c = Column(path[i]);
                int ground = world.ground[c.x, c.y];
                for (int y = ground + 1; y >= ground && ok; y--)
                {
                    var chunk = field.ChunkAt(new Vector3Int(c.x, y, c.y));
                    if (chunk == null) continue;
                    travelling = false;
                    bool result = false;
                    yield return Break(chunk, r => result = r);
                    ok = result;
                }
                if (!ok || !game.Passable(c.x, c.y))
                {
                    blockedColumns.Add(path[i]);
                    ok = false;
                    break;
                }
                float step = 1f / game.Balance.player.moveSpeed;
                if (travelling) travelTime += step;
                else walkTime += step;
                yield return new WaitForSeconds(step);
                game.Player.Teleport(world.ColumnFloor(c.x, c.y) + Vector3.up * 0.1f, game.Player.Yaw, 0f);
                tripFarthest = Mathf.Max(tripFarthest, Flat(game.Player.Position, HomeBase().position));
                if (bagFull && !travelling) break;
            }
            done(ok);
        }

        BaseInfo HomeBase()
        {
            return game.NearestBase ?? game.Bases[0];
        }

        IEnumerator GoTo(int node, bool allowDig, Action<bool> done)
        {
            Search(allowDig);
            if (!BuildPath(node))
            {
                done(false);
                yield break;
            }
            bool result = false;
            yield return Follow(r => result = r);
            done(result);
        }

        bool HeadingBlocked(Vector2Int from, Vector2Int dir)
        {
            int x = from.x + dir.x;
            int z = from.y + dir.y;
            if (x < 1 || z < 1 || x >= world.width - 1 || z >= world.depth - 1 || !world.open[x, z]) return true;
            return EnterCost(x, z, true) >= Blocked;
        }

        void PickHeading(Vector2Int from)
        {
            float bestScore = float.MinValue;
            var best = Headings[0];
            bool any = false;
            foreach (var dir in Headings)
            {
                if (HeadingBlocked(from, dir)) continue;
                float score = (float)rng.NextDouble() * 5f;
                for (int k = 1; k <= 10; k++)
                {
                    int x = from.x + dir.x * k;
                    int z = from.y + dir.y * k;
                    if (x < 0 || z < 0 || x >= world.width || z >= world.depth || !world.open[x, z]) break;
                    if (game.CellAt(x, z) == MapCell.Rock) score += 1f;
                }
                if (hasHeading && dir.x * heading.x + dir.y * heading.y < 0) score -= 4f;
                if (score <= bestScore) continue;
                bestScore = score;
                best = dir;
                any = true;
            }
            hasHeading = any;
            heading = best;
            headingLeft = rng.Next(9, 17);
        }

        IEnumerator Explore(Action<bool> done)
        {
            var here = PlayerColumn();
            if (hasFrontier && (Mathf.Abs(frontier.x - here.x) + Mathf.Abs(frontier.y - here.y)) > 2)
            {
                bool reached = false;
                yield return GoTo(Node(frontier.x, frontier.y), true, r => reached = r);
                if (!reached) hasFrontier = false;
                here = PlayerColumn();
                if (bagFull)
                {
                    done(true);
                    yield break;
                }
            }
            if (!hasHeading || headingLeft <= 0 || HeadingBlocked(here, heading)) PickHeading(here);
            if (!hasHeading)
            {
                hasFrontier = false;
                done(false);
                yield break;
            }
            var next = here + heading;
            bool ok = false;
            yield return GoTo(Node(next.x, next.y), true, r => ok = r);
            if (!ok) hasHeading = false;
            headingLeft--;
            exploreSteps++;
            frontier = PlayerColumn();
            hasFrontier = true;
            done(true);
        }

        bool ShouldReturn()
        {
            if (bagFull || game.Bag.Weight >= game.Bag.Capacity * 0.92f) return true;
            if (game.Bag.SellValue < 200) return false;
            int cheapest = int.MaxValue;
            foreach (var offer in game.GetOffers())
            {
                if (offer.state == OfferState.NotEnoughMoney && offer.price < cheapest) cheapest = offer.price;
            }
            return cheapest != int.MaxValue && game.Progress.Money + game.Bag.SellValue >= cheapest;
        }

        IEnumerator SellAndBuy()
        {
            var home = HomeBase();
            var stand = game.StandNear(home.position);
            game.MapCellOf(stand, out int sx, out int sz);
            float before = travelTime;
            float distance = 0f;
            travelling = true;
            Search(false);
            if (BuildPath(Node(sx, sz)))
            {
                distance = path.Count - 1;
                bool ok = false;
                bagFull = false;
                yield return Follow(r => ok = r);
            }
            else
            {
                distance = Flat(game.Player.Position, stand);
                float seconds = distance / game.Balance.player.moveSpeed;
                travelTime += seconds;
                idle = true;
                yield return new WaitForSeconds(seconds);
                idle = false;
                Log("return path missing, moved directly dist=" + distance.ToString("0"));
            }
            game.Player.Teleport(stand, game.Player.Yaw, 0f);
            yield return null;
            if (sells == 0) yield return Pose("05-shop", Mathf.Atan2(home.position.x - stand.x, home.position.z - stand.z) * Mathf.Rad2Deg, 15f);
            shopTime += 4f;
            idle = true;
            yield return new WaitForSeconds(2f);
            float weight = game.Bag.Weight;
            int pebbles = game.Bag.CountOf("pebble");
            int earned = game.SellAll();
            sells++;
            bagFull = false;
            Log("sell #" + sells + " base=" + home.id + " weight=" + weight.ToString("0.0") + "/" + game.Bag.Capacity.ToString("0") + " pebbles=" + pebbles + " earned=" + earned + " money=" + game.Progress.Money);
            Log("trip #" + sells + " returnTime=" + (travelTime - before).ToString("0.0") + "s returnDist=" + distance.ToString("0") + "m farthest=" + tripFarthest.ToString("0") + "m dug=" + breaks);
            tripFarthest = 0f;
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
                    skipped.Clear();
                    blockedColumns.Clear();
                }
            }
            LogSplit("#" + sells);
            yield return new WaitForSeconds(2f);
            idle = false;
            travelling = true;
        }

        void LogSplit(string label)
        {
            float total = travelTime + walkTime + digTime + shopTime;
            float ratio = total > 0f ? travelTime / total : 0f;
            Log("split " + label + " outside=" + Clock(travelTime) + " mineWalk=" + Clock(walkTime) + " dig=" + Clock(digTime) + " shop=" + Clock(shopTime) + " outsideRatio=" + ratio.ToString("0.00"));
        }

        Chunk VisibleWallChunk()
        {
            Chunk best = null;
            float bestCost = Blocked;
            var band = world.wallBand;
            for (int x = band.xMin; x < band.xMax; x++)
            {
                if (game.CellAt(x, band.yMin) != MapCell.StrongWall) continue;
                float value = cost[Node(x, band.yMin - 1)];
                if (value >= bestCost) continue;
                var chunk = field.ChunkAt(new Vector3Int(x, world.ground[x, band.yMin] + 1, band.yMin));
                if (chunk == null) continue;
                bestCost = value;
                best = chunk;
            }
            return best;
        }

        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Pose("01-start-room", world.startYaw, 5f);
            yield return Pose("01-start-room-wall", world.startYaw + 180f, 0f);
            GameTime.NormalScale = speed;
            Time.timeScale = speed;
            frameStats.Clear();
            if (startTier > 0) game.Hooks.SetToolTier("pickaxe", startTier);
            Log("start seed=" + world.seed + " speed=" + speed + " buildMs=" + game.BuildMs.ToString("0") + " chunks=" + field.Chunks.Count + " views=" + field.ViewCount + " shellQuads=" + game.ShellQuads + " size=" + world.width + "x" + world.height + "x" + world.depth);

            var wallDef = game.Balance.underground.wall;
            leakFrom = world.wallBand.yMin - wallDef.leakRange * (1f - Mathf.Pow(0.25f, 1f / Mathf.Max(0.05f, wallDef.leakCurve)));
            int nothing = 0;
            while (T < limit)
            {
                if (game.Progress.OwnedTier("drill") > 0 && game.CavernEntered)
                {
                    endReason = "드릴 구매";
                    break;
                }
                if (ShouldReturn())
                {
                    yield return SellAndBuy();
                    continue;
                }
                var tool = game.Progress.CurrentTool;
                var gate = world.data.minerals[world.wallIndex];
                bool canGate = MiningRules.CanBreak(tool.grade, gate.hardness);
                if (game.StrongWallOpenedAt >= 0f && !game.CavernEntered)
                {
                    int target = -1;
                    Search(false);
                    float bestCost = Blocked;
                    for (int x = world.wallBand.xMin; x < world.wallBand.xMax; x++)
                    {
                        int node = Node(x, world.wallBand.yMax + 2);
                        if (cost[node] < bestCost)
                        {
                            bestCost = cost[node];
                            target = node;
                        }
                    }
                    bool entered = false;
                    if (target >= 0 && BuildPath(target)) yield return Follow(r => entered = r);
                    yield return new WaitForSecondsRealtime(2.5f);
                    game.Player.Teleport(world.ColumnFloor(Mathf.FloorToInt(game.Player.Position.x), world.wallBand.yMax) + Vector3.up * 0.1f, 0f, 0f);
                    yield return Pose("08-cavern-entrance", 0f, 0f);
                    yield return Pose("08-cavern", 0f, 12f);
                    yield return Pose("08-cavern-level", 0f, 0f);
                    yield return Pose("09-cavern-base", 150f, 8f);
                    if (!entered && !game.CavernEntered)
                    {
                        endReason = "진행 불가(공동 진입 실패)";
                        break;
                    }
                    continue;
                }

                Search(true);
                if (canGate && game.StrongWallFoundAt >= 0f && game.StrongWallOpenedAt < 0f)
                {
                    var wallChunk = VisibleWallChunk();
                    if (wallChunk != null)
                    {
                        int through = Node(wallChunk.cell.x, world.wallBand.yMax);
                        float began = T;
                        if (BuildPath(Node(wallChunk.cell.x, world.wallBand.yMin - 1)))
                        {
                            bool there = false;
                            yield return Follow(r => there = r);
                        }
                        yield return Pose("06-wall-front", 0f, 0f);
                        float digStart = T;
                        bool ok = false;
                        wallRun = true;
                        yield return GoTo(through, true, r => ok = r);
                        wallRun = false;
                        Log("wall dig seconds=" + (T - digStart).ToString("0") + " approach=" + (digStart - began).ToString("0") + " passed=" + (game.StrongWallOpenedAt >= 0f));
                        if (game.StrongWallOpenedAt >= 0f && !shotDone.Contains("07-wall-open"))
                        {
                            var back = game.Player.Position;
                            int viewX = wallChunk.cell.x;
                            int viewZ = world.wallBand.yMax - 3;
                            for (int offset = 0; offset < world.wallBand.width; offset++)
                            {
                                if (game.Passable(wallChunk.cell.x + offset, viewZ))
                                {
                                    viewX = wallChunk.cell.x + offset;
                                    break;
                                }
                                if (game.Passable(wallChunk.cell.x - offset, viewZ))
                                {
                                    viewX = wallChunk.cell.x - offset;
                                    break;
                                }
                            }
                            game.Player.Teleport(world.ColumnFloor(viewX, viewZ) + Vector3.up * 0.1f, 0f, 0f);
                            yield return Pose("07-wall-open", 0f, -2f);
                            game.Player.Teleport(back, 0f, 0f);
                        }
                        if (game.StrongWallOpenedAt < 0f) blockedColumns.Add(Node(wallChunk.cell.x, world.wallBand.yMin));
                        continue;
                    }
                }

                var chunk = ChooseTarget(out int stand, out bool isTrace);
                if (leakSeen) yield return Pose("03-leak", 0f, 0f);
                if (chunk != null && BuildPath(stand))
                {
                    nothing = 0;
                    bool there = false;
                    yield return Follow(r => there = r);
                    if (bagFull) continue;
                    if (!there)
                    {
                        skipped.Add(chunk);
                        continue;
                    }
                    if (isTrace) yield return Pose("03-trace", game.Player.Yaw, 0f);
                    bool broke = false;
                    game.Player.LookAt(chunk.Position);
                    if (!isTrace && oreBreaks == 0)
                    {
                        float yaw = game.Player.Yaw;
                        float pitch = game.Player.Pitch;
                        yield return Pose("04-vein", yaw, pitch);
                    }
                    yield return Break(chunk, r => broke = r);
                    if (!broke) skipped.Add(chunk);
                    travelling = false;
                    if (breaks > 40) yield return Pose("02-tunnel", game.Player.Yaw + 180f, 0f);
                    continue;
                }

                bool explored = false;
                yield return Explore(r => explored = r);
                travelling = false;
                if (!explored)
                {
                    nothing++;
                    blockedColumns.Clear();
                    if (nothing > 20)
                    {
                        endReason = "진행 불가(팔 곳 없음)";
                        break;
                    }
                    yield return new WaitForSeconds(0.5f);
                }
                else
                {
                    nothing = 0;
                }
            }

            Log("summary drill=" + (game.Progress.OwnedTier("drill") > 0) + " wallFoundAt=" + Clock(game.StrongWallFoundAt) + " wallOpenedAt=" + Clock(game.StrongWallOpenedAt) + " areaEnteredAt=" + Clock(game.AreaEnteredAt) + " sells=" + sells + " breaks=" + breaks + " oreBreaks=" + oreBreaks + " exploreSteps=" + exploreSteps + " collapsed=" + collapsed + " biggest=" + biggestCollapse + " views=" + field.ViewCount + " piecesLeft=" + game.Pieces.ActiveCount + " droppedByLimit=" + game.Pieces.DroppedByLimit);
            foreach (var record in game.Purchases) Log("timeline " + Clock(record.time) + " " + record.label);
            LogSplit("final");

            GameTime.NormalScale = 1f;
            Time.timeScale = 1f;
            if (game.Progress.OwnedTier("drill") > 0 && game.CavernEntered)
            {
                frameStats.Remove(game.CurrentArea.id);
                int before = breaks;
                float until = T + 25f;
                while (T < until)
                {
                    Search(true);
                    var chunk = ChooseTarget(out int stand, out bool isTrace);
                    if (chunk == null || !BuildPath(stand)) break;
                    bool there = false;
                    bagFull = false;
                    yield return Follow(r => there = r);
                    bool broke = false;
                    if (there) yield return Break(chunk, r => broke = r);
                    if (!broke) skipped.Add(chunk);
                }
                Shot("10-drill");
                Log("drill 25s breaks=" + (breaks - before) + " pieces=" + game.Pieces.ActiveCount + " views=" + field.ViewCount);
                yield return new WaitForSeconds(0.5f);
            }
            foreach (var pair in frameStats)
            {
                var s = pair.Value;
                Log("frames " + pair.Key + " n=" + s.frames + " avgMs=" + (s.sum / Mathf.Max(1, s.frames) * 1000f).ToString("0.0") + " maxMs=" + (s.max * 1000f).ToString("0.0") + " over33ms=" + s.slow);
            }
            Log("bot planning calls=" + planCount + " maxMs=" + planMaxMs.ToString("0.0") + " (봇 자체 계산, 프레임 수치에 포함됨)");
            Log("end seed=" + world.seed + " reason=" + endReason);
            Log("done");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }
    }
}
