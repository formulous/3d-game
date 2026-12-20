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

        static readonly Vector2Int[] Steps = { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, -1) };

        struct Move
        {
            public Vector3Int to;
            public float cost;
            public int digs;
            public Vector3Int d0;
            public Vector3Int d1;
            public Vector3Int d2;
        }

        UgGame game;
        UgWorld world => game.World;
        CaveRoom field => game.Field;
        System.Random rng;
        string shotDir;
        float speed = 1f;
        float limit = 3600f;
        int startTier;
        public int startSector;
        float travelTime;
        float walkTime;
        float digTime;
        float shopTime;
        int sells;
        int breaks;
        readonly HashSet<string> failedOffers = new HashSet<string>();
        int backTries;
        int bestChain;
        int bigCombos;
        int heavyLands;
        int stallBreaks;
        int stalls;
        float stallAt;
        Vector3Int stallCell;
        int collapsed;
        int biggestCollapse;
        int exploreSteps;
        int oreBreaks;
        int warps;
        bool travelling;
        bool leakSeen;
        float leakFrom;
        bool bagFull;
        bool idle;
        float tripFarthest;
        Vector2Int heading;
        bool hasHeading;
        bool headingDown;
        int headingLeft;
        Vector3Int frontier;
        bool hasFrontier;
        string endReason = "시간 초과";
        readonly Dictionary<string, FrameStat> frameStats = new Dictionary<string, FrameStat>();
        readonly HashSet<string> shotDone = new HashSet<string>();
        readonly HashSet<Chunk> skipped = new HashSet<Chunk>();
        readonly Dictionary<int, float> cost = new Dictionary<int, float>();
        readonly Dictionary<int, int> previous = new Dictionary<int, int>();
        readonly Dictionary<int, Chunk> goals = new Dictionary<int, Chunk>();
        readonly List<long> heap = new List<long>();
        readonly List<float> heapCost = new List<float>();
        readonly List<Vector3Int> path = new List<Vector3Int>();
        readonly Move[] moveBuffer = new Move[12];
        Vector3 lastPos;
        int lastMoney;
        float lastWeight;
        float lastChange;
        int planCount;
        float planMaxMs;
        int pulsePlans;
        float pulsePlanMs;
        int pulseExpanded;
        float pulseAt;
        int pulseFrame;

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

        public bool Finished { get; private set; }
        bool testMode;

        public static UgAutoPlayer StartForTest(int seed, float speed, float limit, int startTier, string shots)
        {
            var game = UgGame.StartGame(new UgOptions { seed = seed });
            var bot = game.gameObject.AddComponent<UgAutoPlayer>();
            bot.game = game;
            bot.speed = Mathf.Clamp(speed, 0.1f, 20f);
            bot.limit = limit;
            bot.startTier = startTier;
            bot.shotDir = shots;
            bot.testMode = true;
            return bot;
        }

        static string Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        void Start()
        {
            rng = new System.Random(world.seed * 7919 + 13);
            game.MapSectorChanged += () =>
            {
                skipped.Clear();
                hasFrontier = false;
                hasHeading = false;
                leakSeen = false;
                wallSought = false;
                sectorStart = T;
                SetLeak();
                Log("sector " + game.Sector + " loaded at=" + Clock(T) + " loadMs=" + game.SectorLoadMs.ToString("0") + " worldMs=" + game.SectorWorldMs.ToString("0") + " chunks=" + field.SolidCount + " views=" + field.ViewCount);
            };
            game.StrongFloorOpened += () => Log("floor passed at=" + Clock(T));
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
            game.Discovered += d => Log("discovery " + d.id + " '" + d.name + "' " + d.index + "/" + d.total + " at=" + Clock(T));
            game.CollapseCombo += (chain, total) =>
            {
                if (chain > bestChain) bestChain = chain;
                if (total >= 30) bigCombos++;
            };
            game.ChunksLanded += (point, height, count) => heavyLands++;
            game.HeartStage += (stage, stages, point) => Log("heart stage " + stage + "/" + stages + " at=" + Clock(T));
            game.StrongWallFound += () => Log("wall found at=" + Clock(T) + " dist=" + Flat(game.Player.Position, world.startSpawn).ToString("0") + "m breaks=" + breaks);
            game.StrongWallOpened += () => Log("wall passed at=" + Clock(T));
            game.AreaEntered += area => Log("area entered " + area.id + " '" + area.name + "' at=" + Clock(T));
            game.NewOreFound += mineral => Log("new ore " + mineral.id + " at=" + Clock(T));
            game.DepthRecord += mark => Log("depth record " + mark + "m at=" + Clock(T));
            game.LimitReached += id => Log("limit reached " + id + " at=" + Clock(T));
            game.HeartstoneMined += () => endReason = "심장석";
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
            if (Time.frameCount == planFrame + 1) return;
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
            if (s >= 3600) return (s / 3600) + ":" + (s / 60 % 60).ToString("00") + ":" + (s % 60).ToString("00");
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
            string file = Path.Combine(shotDir, label + ".png");
            if (Game.Systems.OffscreenCapture.Preferred) Game.Systems.OffscreenCapture.Save(file);
            else ScreenCapture.CaptureScreenshot(file);
        }

        IEnumerator Pose(string label, float yaw, float pitch)
        {
            if (string.IsNullOrEmpty(shotDir) || shotDone.Contains(label)) yield break;
            float scale = GameTime.NormalScale;
            GameTime.NormalScale = 1f;
            Time.timeScale = 1f;
            game.Player.Teleport(game.Player.Position, yaw, pitch);
            idle = true;
            if (testMode)
            {
                yield return null;
                yield return null;
                Shot(label);
                yield return null;
            }
            else
            {
                yield return new WaitForSecondsRealtime(0.35f);
                Shot(label);
                yield return new WaitForSecondsRealtime(0.35f);
            }
            idle = false;
            GameTime.NormalScale = scale;
            Time.timeScale = scale;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        int Key(Vector3Int c)
        {
            return (c.z * world.height + c.y) * world.width + c.x;
        }

        Vector3Int Cell(int key)
        {
            int x = key % world.width;
            int rest = key / world.width;
            return new Vector3Int(x, rest % world.height, rest / world.height);
        }

        Vector3Int Here()
        {
            var p = game.Player.Position;
            float cs = world.cellSize;
            int x = Mathf.Clamp(Mathf.FloorToInt(p.x / cs), 0, world.width - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt(p.z / cs), 0, world.depth - 1);
            int y = Mathf.FloorToInt((p.y + 0.3f) / cs);
            int stand = game.StandY(x, z, y + 1);
            return new Vector3Int(x, stand >= 0 ? stand : y, z);
        }

        float HitSeconds(float durability)
        {
            var tool = game.Progress.CurrentTool;
            return Mathf.Ceil(durability / Mathf.Max(0.01f, tool.power)) / Mathf.Max(0.1f, tool.hitsPerSecond);
        }

        bool InColumn(int x, int y, int z)
        {
            return x >= 0 && z >= 0 && x < world.width && z < world.depth && world.open[x, z] && y >= world.ground[x, z] && y < world.ceil[x, z];
        }

        float DigCost(Vector3Int c, bool allowDig)
        {
            if (!InColumn(c.x, c.y, c.z)) return Blocked;
            var mineral = field.MineralAt(c);
            if (mineral == null) return 0f;
            if (!allowDig) return Blocked;
            if (!MiningRules.CanBreak(game.Progress.CurrentTool.grade, mineral.hardness)) return Blocked;
            if (game.WallOpenedAt < 0f && world.kind[c.x, c.z] == UgColumn.Wall && !wallRun) return Blocked;
            return HitSeconds(mineral.durability) + 0.15f;
        }

        bool wallRun;
        bool wallSought;
        int planFrame = -10;
        float sectorStart;

        bool Supported(int x, int y, int z)
        {
            return y <= world.ground[x, z] || field.IsSolid(new Vector3Int(x, y - 1, z));
        }

        int LandY(int x, int y, int z)
        {
            int g = world.ground[x, z];
            while (y > g && !field.IsSolid(new Vector3Int(x, y - 1, z))) y--;
            return y;
        }

        int Moves(Vector3Int c, bool allowDig)
        {
            int n = 0;
            float step = 1f / game.Balance.player.moveSpeed;
            foreach (var s in Steps)
            {
                int x = c.x + s.x;
                int z = c.z + s.y;
                if (x < 0 || z < 0 || x >= world.width || z >= world.depth || !world.open[x, z]) continue;
                var feet = new Vector3Int(x, c.y, z);
                var head = new Vector3Int(x, c.y + 1, z);
                float a = DigCost(feet, allowDig);
                float b = DigCost(head, allowDig);
                if (a < Blocked && b < Blocked)
                {
                    int land = LandY(x, c.y, z);
                    if (c.y - land <= 90)
                    {
                        var m = new Move { to = new Vector3Int(x, land, z), cost = step + a + b + (c.y - land) * 0.08f };
                        if (a > 0f) m.d0 = feet;
                        if (b > 0f) m.d1 = head;
                        m.digs = (a > 0f ? 1 : 0) | (b > 0f ? 2 : 0);
                        moveBuffer[n++] = m;
                    }
                    if (allowDig && land == c.y)
                    {
                        var below = new Vector3Int(x, c.y - 1, z);
                        float d = DigCost(below, true);
                        if (d > 0f && d < Blocked)
                        {
                            int land2 = LandY(x, c.y - 1, z);
                            var m = new Move { to = new Vector3Int(x, land2 == c.y - 1 ? c.y - 1 : land2, z), cost = step + a + b + d + 0.1f, d2 = below };
                            if (a > 0f) m.d0 = feet;
                            if (b > 0f) m.d1 = head;
                            m.digs = (a > 0f ? 1 : 0) | (b > 0f ? 2 : 0) | 4;
                            moveBuffer[n++] = m;
                        }
                    }
                }
                var up1 = new Vector3Int(x, c.y + 1, z);
                var up2 = new Vector3Int(x, c.y + 2, z);
                var over = new Vector3Int(c.x, c.y + 2, c.z);
                if (field.IsSolid(feet))
                {
                    float u1 = DigCost(up1, allowDig);
                    float u2 = DigCost(up2, allowDig);
                    float o = DigCost(over, allowDig);
                    if (u1 < Blocked && u2 < Blocked && o < Blocked)
                    {
                        var m = new Move { to = up1, cost = step * 1.5f + u1 + u2 + o };
                        if (u1 > 0f) m.d0 = up1;
                        if (u2 > 0f) m.d1 = up2;
                        if (o > 0f) m.d2 = over;
                        m.digs = (u1 > 0f ? 1 : 0) | (u2 > 0f ? 2 : 0) | (o > 0f ? 4 : 0);
                        moveBuffer[n++] = m;
                    }
                }
            }
            return n;
        }

        void HeapPush(int key, float value)
        {
            heap.Add(key);
            heapCost.Add(value);
            int i = heap.Count - 1;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (heapCost[parent] <= heapCost[i]) break;
                (heap[parent], heap[i]) = (heap[i], heap[parent]);
                (heapCost[parent], heapCost[i]) = (heapCost[i], heapCost[parent]);
                i = parent;
            }
        }

        int HeapPop(out float value)
        {
            int top = (int)heap[0];
            value = heapCost[0];
            int last = heap.Count - 1;
            heap[0] = heap[last];
            heapCost[0] = heapCost[last];
            heap.RemoveAt(last);
            heapCost.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int l = i * 2 + 1;
                int r = l + 1;
                int m = i;
                if (l < heap.Count && heapCost[l] < heapCost[m]) m = l;
                if (r < heap.Count && heapCost[r] < heapCost[m]) m = r;
                if (m == i) break;
                (heap[m], heap[i]) = (heap[i], heap[m]);
                (heapCost[m], heapCost[i]) = (heapCost[i], heapCost[m]);
                i = m;
            }
            return top;
        }

        bool Plan(Vector3Int from, bool allowDig, Func<Vector3Int, bool> goal, Vector3Int? toward, int cap, out Vector3Int reached)
        {
            float t0 = Time.realtimeSinceStartup;
            cost.Clear();
            previous.Clear();
            heap.Clear();
            heapCost.Clear();
            path.Clear();
            reached = from;
            float step = 1f / game.Balance.player.moveSpeed;
            int start = Key(from);
            cost[start] = 0f;
            HeapPush(start, 0f);
            bool found = false;
            int expanded = 0;
            var moves = new Move[12];
            while (heap.Count > 0 && expanded < cap)
            {
                int key = HeapPop(out float f);
                var c = Cell(key);
                float g = cost[key];
                float h = toward.HasValue ? step * (Mathf.Abs(c.x - toward.Value.x) + Mathf.Abs(c.z - toward.Value.z) + Mathf.Abs(c.y - toward.Value.y) * 0.5f) : 0f;
                if (f > g + h + 0.0001f) continue;
                if (goal(c))
                {
                    reached = c;
                    found = true;
                    break;
                }
                expanded++;
                int n = Moves(c, allowDig);
                Array.Copy(moveBuffer, moves, n);
                for (int i = 0; i < n; i++)
                {
                    int next = Key(moves[i].to);
                    float ng = g + moves[i].cost;
                    if (cost.TryGetValue(next, out float old) && old <= ng) continue;
                    cost[next] = ng;
                    previous[next] = key;
                    float nh = toward.HasValue ? step * (Mathf.Abs(moves[i].to.x - toward.Value.x) + Mathf.Abs(moves[i].to.z - toward.Value.z) + Mathf.Abs(moves[i].to.y - toward.Value.y) * 0.5f) : 0f;
                    HeapPush(next, ng + nh);
                }
            }
            if (found)
            {
                int at = Key(reached);
                path.Add(reached);
                while (at != start && previous.TryGetValue(at, out int before))
                {
                    at = before;
                    path.Add(Cell(at));
                }
                path.Reverse();
            }
            planCount++;
            float ms = (Time.realtimeSinceStartup - t0) * 1000f;
            if (ms > planMaxMs) planMaxMs = ms;
            pulsePlans++;
            pulsePlanMs += ms;
            pulseExpanded += expanded;
            if (Time.realtimeSinceStartup - pulseAt > 15f)
            {
                Log("pulse plans=" + pulsePlans + " planMs=" + pulsePlanMs.ToString("0") + " expanded=" + pulseExpanded + " frames=" + (Time.frameCount - pulseFrame) + " cap=" + cap + " found=" + found + " from=" + from + " toward=" + (toward.HasValue ? toward.Value.ToString() : "-") + " breaks=" + breaks + " skipped=" + skipped.Count + " goals=" + goals.Count);
                pulseAt = Time.realtimeSinceStartup;
                pulseFrame = Time.frameCount;
                pulsePlans = 0;
                pulsePlanMs = 0f;
                pulseExpanded = 0;
            }
            if (ms > 150f) Log("slow plan ms=" + ms.ToString("0") + " expanded=" + expanded + " found=" + found + " from=" + from + " toward=" + (toward.HasValue ? toward.Value.ToString() : "-") + " dig=" + allowDig);
            if (ms > 8f) planFrame = Time.frameCount;
            return found;
        }

        float PlannedCost(Vector3Int c)
        {
            return cost.TryGetValue(Key(c), out float value) ? value : Blocked;
        }

        IEnumerator Break(Vector3Int cell, Action<bool> done)
        {
            var chunk = field.ChunkAt(cell);
            if (chunk == null)
            {
                done(true);
                yield break;
            }
            yield return Break(chunk, done);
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
                float before = chunk.durability;
                game.Hooks.StrikeAimed();
                if (!chunk.IsBroken && !chunk.IsFalling && chunk.durability >= before) game.Hooks.Strike(chunk);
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

        IEnumerator WaitFalls()
        {
            int guard = 0;
            while (field.FallingCount > 0 && guard++ < 200) yield return new WaitForSeconds(0.05f);
        }

        IEnumerator StepTo(Vector3Int from, Vector3Int to, bool allowDig, Action<bool> done)
        {
            bool up = to.y > from.y;
            var cells = new List<Vector3Int>();
            if (up)
            {
                cells.Add(new Vector3Int(from.x, from.y + 2, from.z));
                cells.Add(new Vector3Int(to.x, to.y + 1, to.z));
                cells.Add(to);
            }
            else
            {
                cells.Add(new Vector3Int(to.x, from.y + 1, to.z));
                cells.Add(new Vector3Int(to.x, from.y, to.z));
                for (int y = from.y - 1; y >= to.y; y--) cells.Add(new Vector3Int(to.x, y, to.z));
            }
            foreach (var cell in cells)
            {
                if (!field.IsSolid(cell)) continue;
                if (!allowDig)
                {
                    done(false);
                    yield break;
                }
                travelling = false;
                bool result = false;
                yield return Break(cell, r => result = r);
                if (!result)
                {
                    done(false);
                    yield break;
                }
                if (field.FallingCount > 0) yield return WaitFalls();
            }
            int land = game.StandY(to.x, to.z, Mathf.Max(from.y, to.y) + 1);
            if (land < 0 || land > from.y + 1)
            {
                done(false);
                yield break;
            }
            float step = 1f / game.Balance.player.moveSpeed;
            if (travelling) travelTime += step;
            else walkTime += step;
            yield return new WaitForSeconds(step);
            game.Player.Teleport(game.StandPoint(to.x, land, to.z), game.Player.Yaw, 0f);
            tripFarthest = Mathf.Max(tripFarthest, Flat(game.Player.Position, HomeBase().position));
            done(true);
        }

        IEnumerator Follow(bool allowDig, Action<bool> done)
        {
            bool ok = true;
            var route = new List<Vector3Int>(path);
            for (int i = 1; i < route.Count && ok; i++)
            {
                var here = Here();
                bool result = false;
                yield return StepTo(here, route[i], allowDig, r => result = r);
                ok = result;
                if (ok && Here() != route[i] && Here().y != route[i].y) break;
                if (bagFull && !travelling) break;
            }
            done(ok);
        }

        BaseInfo HomeBase()
        {
            if (game.CavernEnteredAt >= 0f)
            {
                foreach (var info in game.Bases)
                {
                    if (info.active && info.id == game.Ug.cavern.id) return info;
                }
            }
            return game.NearestBase ?? game.Bases[0];
        }

        IEnumerator GoTo(Vector3Int target, bool allowDig, Action<bool> done)
        {
            if (!Plan(Here(), allowDig, c => c == target, target, 40000, out _))
            {
                done(false);
                yield break;
            }
            bool result = false;
            yield return Follow(allowDig, r => result = r);
            done(result);
        }

        Chunk ChooseTarget(out Vector3Int stand, out bool isTrace)
        {
            stand = default;
            isTrace = false;
            goals.Clear();
            var here = Here();
            int grade = game.Progress.CurrentTool.grade;
            var chunks = field.Chunks;
            float cs = world.cellSize;
            for (int i = 0; i < chunks.Count; i++)
            {
                var chunk = chunks[i];
                if (!chunk.HasView || chunk.IsBroken || chunk.IsFalling || skipped.Contains(chunk)) continue;
                if (!MiningRules.CanBreak(grade, chunk.mineral.hardness)) continue;
                var c = chunk.cell;
                if (Mathf.Abs(c.x - here.x) > 16 || Mathf.Abs(c.z - here.z) > 16 || Mathf.Abs(c.y - here.y) > 12) continue;
                if (game.WallOpenedAt < 0f && c.z >= world.wallBand.yMin) continue;
                if (game.CavernEnteredAt >= 0f && c.z < world.wallBand.yMax + 1) continue;
                bool lit = leakFrom > 0f && game.WallFoundAt < 0f && c.z >= leakFrom && c.x >= world.wallBand.xMin && c.x < world.wallBand.xMax && world.kind[c.x, c.z] == UgColumn.Zone;
                if (lit && !leakSeen)
                {
                    leakSeen = true;
                    Log("leak seen at=" + Clock(T) + " dist=" + (world.wallBand.yMin - c.z) + "m");
                }
                bool trace = !chunk.mineral.IsOre;
                if (trace && chunk.Trace == null) continue;
                if (trace && chunk.Trace.id == world.data.minerals[world.wallIndex].id) continue;
                if (trace && !MiningRules.CanBreak(grade, chunk.Trace.hardness)) continue;
                for (int dy = -2; dy <= 1; dy++)
                {
                    AddGoal(new Vector3Int(c.x, c.y + dy + 0, c.z) + new Vector3Int(1, 0, 0), chunk);
                    AddGoal(new Vector3Int(c.x, c.y + dy, c.z) + new Vector3Int(-1, 0, 0), chunk);
                    AddGoal(new Vector3Int(c.x, c.y + dy, c.z) + new Vector3Int(0, 0, 1), chunk);
                    AddGoal(new Vector3Int(c.x, c.y + dy, c.z) + new Vector3Int(0, 0, -1), chunk);
                }
                AddGoal(new Vector3Int(c.x, c.y + 1, c.z), chunk);
                AddGoal(new Vector3Int(c.x, c.y - 2, c.z), chunk);
            }
            if (goals.Count == 0) return null;
            if (!Plan(here, true, c => goals.ContainsKey(Key(c)), null, 6000, out stand))
            {
                foreach (var pair in goals) skipped.Add(pair.Value);
                return null;
            }
            var best = goals[Key(stand)];
            isTrace = !best.mineral.IsOre;
            return best;
        }

        void AddGoal(Vector3Int stand, Chunk chunk)
        {
            if (!InColumn(stand.x, stand.y, stand.z)) return;
            int key = Key(stand);
            if (goals.TryGetValue(key, out var old) && (old.mineral.IsOre || !chunk.mineral.IsOre)) return;
            goals[key] = chunk;
        }

        bool PickHeading(Vector3Int from)
        {
            var world = this.world;
            float bestScore = float.MinValue;
            bool any = false;
            var best = Steps[0];
            bool bestDown = false;
            int depthLeft = from.y - world.ground[from.x, from.z];
            foreach (var dir in Steps)
            {
                for (int down = 0; down < 2; down++)
                {
                    if (down == 1 && depthLeft <= 1) continue;
                    int n = Moves(from, true);
                    bool can = false;
                    for (int i = 0; i < n; i++)
                    {
                        var m = moveBuffer[i];
                        if (m.to.x - from.x != dir.x || m.to.z - from.z != dir.y) continue;
                        if (down == 1 ? (m.digs & 4) != 0 : m.to.y == from.y) can = true;
                    }
                    if (!can) continue;
                    float score = (float)rng.NextDouble() * 4f;
                    for (int k = 1; k <= 8; k++)
                    {
                        int x = from.x + dir.x * k;
                        int z = from.z + dir.y * k;
                        int y = from.y - (down == 1 ? k : 0);
                        if (!InColumn(x, y, z)) break;
                        if (field.IsSolid(new Vector3Int(x, y, z))) score += 0.6f;
                    }
                    if (down == 1) score += 2.5f * Mathf.Clamp01(depthLeft / 6f);
                    if (hasHeading && dir.x * heading.x + dir.y * heading.y < 0) score -= 3f;
                    if (game.CavernEnteredAt >= 0f && dir.y < 0 && from.z < world.wallBand.yMax + 6) score -= 20f;
                    if (leakSeen && game.WallFoundAt < 0f && dir.y > 0) score += down == 1 ? 0f : 6f;
                    if (score <= bestScore) continue;
                    bestScore = score;
                    best = dir;
                    bestDown = down == 1;
                    any = true;
                }
            }
            hasHeading = any;
            heading = best;
            headingDown = bestDown;
            headingLeft = rng.Next(5, 11);
            return any;
        }

        IEnumerator Explore(Action<bool> done)
        {
            var here = Here();
            if (hasFrontier && (Mathf.Abs(frontier.x - here.x) + Mathf.Abs(frontier.z - here.z) + Mathf.Abs(frontier.y - here.y)) > 3)
            {
                bool reached = false;
                travelling = true;
                yield return GoTo(frontier, true, r => reached = r);
                travelling = false;
                hasFrontier = false;
                here = Here();
                if (bagFull)
                {
                    done(true);
                    yield break;
                }
            }
            if (!hasHeading || headingLeft <= 0)
            {
                if (!PickHeading(here))
                {
                    done(false);
                    yield break;
                }
            }
            int n = Moves(here, true);
            Move? chosen = null;
            for (int i = 0; i < n; i++)
            {
                var m = moveBuffer[i];
                if (m.to.x - here.x != heading.x || m.to.z - here.z != heading.y) continue;
                bool isDown = (m.digs & 4) != 0;
                if (headingDown ? isDown : m.to.y == here.y && !isDown) chosen = m;
            }
            if (!chosen.HasValue)
            {
                hasHeading = false;
                done(true);
                yield break;
            }
            bool ok = false;
            yield return StepTo(here, chosen.Value.to, true, r => ok = r);
            if (!ok) hasHeading = false;
            headingLeft--;
            exploreSteps++;
            frontier = Here();
            hasFrontier = true;
            done(true);
        }

        bool ShouldReturn()
        {
            if (bagFull || game.Bag.Weight >= game.Bag.Capacity * 0.92f) return true;
            if (game.Bag.SellValue < 200) return false;
            int cheapest = int.MaxValue;
            foreach (var offer in game.OffersAt(HomeBase().id))
            {
                if (offer.state == OfferState.NotEnoughMoney && offer.price < cheapest) cheapest = offer.price;
            }
            return cheapest != int.MaxValue && game.Progress.Money + game.Bag.SellValue >= cheapest;
        }

        Vector3Int CellOf(Vector3 p)
        {
            float cs = world.cellSize;
            return new Vector3Int(Mathf.FloorToInt(p.x / cs), Mathf.FloorToInt((p.y + 0.05f) / cs), Mathf.FloorToInt(p.z / cs));
        }

        IEnumerator SellAndBuy()
        {
            var home = HomeBase();
            var stand = game.StandNear(home.position);
            var target = CellOf(stand);
            float before = travelTime;
            float distance = 0f;
            travelling = true;
            bagFull = false;
            bool arrived = false;
            if (Plan(Here(), true, c => c == target, target, 40000, out _) && PlannedCost(target) < 40f)
            {
                distance = path.Count - 1;
                yield return Follow(true, r => arrived = r);
                arrived &= Here() == target;
            }
            if (!arrived)
            {
                distance = Vector3.Distance(game.Player.Position, stand);
                float hold = game.ReturnHoldSeconds;
                travelTime += hold;
                idle = true;
                yield return new WaitForSeconds(hold);
                idle = false;
                if (game.NearestBase == home) game.ReturnToNearestBase();
                else game.Player.Teleport(stand, game.Player.Yaw, 0f);
                warps++;
            }
            else
            {
                game.Player.Teleport(stand, game.Player.Yaw, 0f);
            }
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
            Log("trip #" + sells + " returnTime=" + (travelTime - before).ToString("0.0") + "s returnDist=" + distance.ToString("0") + "m farthest=" + tripFarthest.ToString("0") + "m dug=" + breaks + " depth=" + game.MaxDepth.ToString("0") + "m" + (arrived ? "" : " warp"));
            tripFarthest = 0f;
            failedOffers.Clear();
            bool bought = true;
            while (bought)
            {
                bought = false;
                UpgradeOffer best = null;
                foreach (var offer in game.OffersAt(home.id))
                {
                    if (offer.state != OfferState.Available || failedOffers.Contains(offer.id)) continue;
                    if (best == null || offer.price < best.price) best = offer;
                }
                var purchase = best != null ? game.TryPurchase(best.id) : PurchaseResult.Success;
                if (best != null && purchase != PurchaseResult.Success)
                {
                    failedOffers.Add(best.id);
                    Log("buy failed " + best.id + " '" + best.label + "' price=" + best.price + " money=" + game.Progress.Money + " result=" + purchase + " base=" + home.id);
                    bought = true;
                    continue;
                }
                if (best != null)
                {
                    bought = true;
                    Log("buy " + best.label + " price=" + best.price + " money=" + game.Progress.Money);
                    foreach (var unlock in best.unlocks) Log("unlock " + unlock + " at=" + Clock(T));
                    skipped.Clear();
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

        void SetLeak()
        {
            var wallDef = game.Ug.wall;
            leakFrom = world.wallBand.yMin - wallDef.leakRange * (1f - Mathf.Pow(0.25f, 1f / Mathf.Max(0.05f, wallDef.leakCurve)));
        }

        bool BoughtOut()
        {
            foreach (var offer in game.OffersAt(HomeBase().id))
            {
                if (offer.state == OfferState.Available || offer.state == OfferState.NotEnoughMoney) return false;
            }
            return true;
        }

        IEnumerator FloorRun()
        {
            travelling = true;
            if (!Plan(Here(), true, c => world.hole[c.x, c.z], new Vector3Int(world.pitCenter.x, world.plateTop, world.pitCenter.y), 200000, out _))
            {
                Log("pit path not found");
                travelling = false;
                yield return new WaitForSeconds(1f);
                yield break;
            }
            bool ok = false;
            yield return Follow(true, r => ok = r);
            travelling = false;
            var here = Here();
            if (!world.hole[here.x, here.z]) yield break;
            int sector = game.Sector;
            for (int y = here.y - 1; y >= 0 && game.Sector == sector; y--)
            {
                bool broke = false;
                yield return Break(new Vector3Int(here.x, y, here.z), r => broke = r);
                if (!broke) yield break;
            }
            if (game.Sector != sector) yield break;
            game.Player.Teleport(new Vector3((here.x + 0.5f) * world.cellSize, -2.5f * world.cellSize, (here.z + 0.5f) * world.cellSize), 0f, 0f);
            yield return null;
            yield return null;
            yield return new WaitForSeconds(1.5f);
        }

        IEnumerator HeartRun()
        {
            travelling = true;
            var heart = world.heartCell;
            int Dist(Vector3Int c) => Mathf.Abs(c.x - heart.x) + Mathf.Abs(c.z - heart.z) + Mathf.Abs(c.y - heart.y);
            bool At(Vector3Int c) => c.y == heart.y && Mathf.Abs(c.x - heart.x) + Mathf.Abs(c.z - heart.z) == 1;
            int guard = 0;
            while (!At(Here()) && guard++ < 200 && !ShouldReturn())
            {
                int now = Dist(Here());
                int want = Mathf.Max(1, now - 6);
                bool planned = Plan(Here(), true, c => At(c) || (want > 1 && Dist(c) <= want), heart, 120000, out _);
                if (!planned)
                {
                    Log("heart path not found dist=" + now);
                    travelling = false;
                    yield return new WaitForSeconds(1f);
                    yield break;
                }
                bool ok = false;
                yield return Follow(true, r => ok = r);
                if (!ok) break;
            }
            travelling = false;
            var here = Here();
            if (here.y != heart.y || Mathf.Abs(here.x - heart.x) + Mathf.Abs(here.z - heart.z) != 1) yield break;
            yield return Pose("11-heartstone", Mathf.Atan2(heart.x - here.x, heart.z - here.z) * Mathf.Rad2Deg, 10f);
            bool broke = false;
            yield return Break(heart, r => broke = r);
            Log("heartstone mined=" + broke + " at=" + Clock(T));
            for (int i = 0; i < 900 && broke && endReason != "심장석"; i++) yield return null;
        }

        IEnumerator Run()
        {
            AudioListener.volume = 0f;
            yield return null;
            yield return Pose("01-start-room", world.startYaw, 5f);
            yield return Pose("01-start-room-wall", world.startYaw + 180f, 0f);
            GameTime.NormalScale = speed;
            Time.timeScale = speed;
            frameStats.Clear();
            if (startTier > 0) game.Hooks.SetToolTier("pickaxe", startTier);
            string batchEnv = Environment.GetEnvironmentVariable("UGBOT_BATCH");
            if (!string.IsNullOrEmpty(batchEnv) && int.TryParse(batchEnv, out int batchSize)) game.Balance.feel.collapseBatch = batchSize;
            if (startSector > 0)
            {
                game.Hooks.SetToolTier("pickaxe", 5);
                game.Hooks.SetToolTier("drill", 5);
                game.Hooks.SetToolTier("charge", Mathf.Clamp(startTier, 1, 5));
                if (startTier >= 5) game.Hooks.SetMoney(5000000);
                game.Hooks.SetBagTier(7);
                foreach (var id in new[] { "boots", "magnet", "lamp", "detector" }) game.Hooks.SetGearTier(id, 3);
                game.Hooks.SetGearTier("shop", 1);
                game.Hooks.SetGearTier("elevator", 1);
                game.Hooks.EnterSector(startSector);
                yield return null;
            }
            Log("start seed=" + world.seed + " speed=" + speed + " buildMs=" + game.BuildMs.ToString("0") + " chunks=" + field.SolidCount + " views=" + field.ViewCount + " shellQuads=" + game.ShellQuads + " size=" + world.width + "x" + world.height + "x" + world.depth);

            SetLeak();
            int nothing = 0;
            bool drillDone = false;
            while (T < limit && game.HeartstoneAt < 0f)
            {
                var tool = game.Progress.CurrentTool;
                var gate = world.data.minerals[world.wallIndex];
                bool canGate = MiningRules.CanBreak(tool.grade, gate.hardness);
                if (game.CavernEntered && !shotDone.Contains("08-cavern") && !string.IsNullOrEmpty(shotDir))
                {
                    yield return Pose("08-cavern-entrance", 0f, 8f);
                    yield return Pose("08-cavern", 0f, 12f);
                    yield return Pose("08-cavern-level", 0f, 0f);
                }
                if (game.Progress.OwnedTier("drill") > 0 && !drillDone)
                {
                    drillDone = true;
                    Log("drill bought at=" + Clock(T));
                    if (limit <= 3600f) break;
                }
                if (ShouldReturn())
                {
                    yield return SellAndBuy();
                    continue;
                }
                bool cavernIn = game.CavernEnteredAt >= 0f;
                if (cavernIn && game.InCavern && world.HasHeart && MiningRules.CanBreak(tool.grade, world.data.minerals[world.heartIndex].hardness))
                {
                    yield return HeartRun();
                    continue;
                }
                if (cavernIn && game.InCavern && world.pitRadius > 0 && game.Sector + 1 < game.SectorCount && MiningRules.CanBreak(tool.grade, world.data.minerals[world.plateIndex].hardness) && BoughtOut())
                {
                    yield return FloorRun();
                    continue;
                }
                if (game.WallFoundAt >= 0f && canGate && !cavernIn && BoughtOut())
                {
                    wallRun = true;
                    travelling = true;
                    float t0 = T;
                    int goalZ = world.wallBand.yMax + 1;
                    var from = Here();
                    var toward = new Vector3Int(Mathf.Clamp(from.x, world.wallBand.xMin + 2, world.wallBand.xMax - 3), from.y, goalZ);
                    bool planned = Plan(from, true, c => c.z >= goalZ, toward, 60000, out _);
                    if (planned)
                    {
                        yield return Pose("06-wall-front", 0f, 0f);
                        bool ok = false;
                        yield return Follow(true, r => ok = r);
                        Log("wall dig seconds=" + (T - t0).ToString("0") + " passed=" + (game.WallOpenedAt >= 0f));
                        yield return Pose("07-wall-open", 0f, -2f);
                    }
                    wallRun = false;
                    travelling = false;
                    if (game.CavernEnteredAt >= 0f || game.Player.Position.z > world.wallBand.yMax * world.cellSize) continue;
                    if (!planned)
                    {
                        Log("wall path not found");
                        yield return new WaitForSeconds(1f);
                    }
                }

                if (game.WallFoundAt < 0f && !cavernIn && !wallSought && (leakSeen || T - sectorStart > 200f))
                {
                    wallSought = true;
                    var band = world.wallBand;
                    var from = Here();
                    int goalZ = band.yMin - 1;
                    if (Plan(from, true, c => c.z == goalZ && c.x >= band.xMin && c.x < band.xMax, new Vector3Int(Mathf.Clamp(from.x, band.xMin, band.xMax - 1), from.y, goalZ), 80000, out _))
                    {
                        bool reachedWall = false;
                        yield return Follow(true, r => reachedWall = r);
                    }
                    continue;
                }
                if (breaks != stallBreaks || (Here() - stallCell).sqrMagnitude > 16)
                {
                    stallBreaks = breaks;
                    stallCell = Here();
                    stallAt = T;
                }
                else if (T - stallAt > 25f)
                {
                    stalls++;
                    Log("stalled at=" + Clock(T) + " cell=" + stallCell + " count=" + stalls + " -> return to base");
                    stallAt = T;
                    skipped.Clear();
                    hasHeading = false;
                    hasFrontier = false;
                    game.Player.Teleport(game.StandNear(HomeBase().position), game.Player.Yaw, 0f);
                    warps++;
                    yield return null;
                    if (stalls > 40)
                    {
                        endReason = "진행 불가(제자리)";
                        break;
                    }
                    continue;
                }
                var chunk = ChooseTarget(out var stand, out bool isTrace);
                if (leakSeen) yield return Pose("03-leak", 0f, 0f);
                if (chunk != null)
                {
                    nothing = 0;
                    bool there = false;
                    yield return Follow(true, r => there = r);
                    if (bagFull) continue;
                    if (!there || chunk.IsBroken || chunk.IsFalling)
                    {
                        if (!there) skipped.Add(chunk);
                        continue;
                    }
                    if ((chunk.Position - game.Player.EyePosition).magnitude > tool.reach + 0.6f)
                    {
                        skipped.Add(chunk);
                        continue;
                    }
                    bool broke = false;
                    game.Player.LookAt(chunk.Position);
                    if (!isTrace && oreBreaks == 0) yield return Pose("04-vein", game.Player.Yaw, game.Player.Pitch);
                    yield return Break(chunk, r => broke = r);
                    if (!broke) skipped.Add(chunk);
                    if (field.FallingCount > 0) yield return WaitFalls();
                    var now = Here();
                    game.Player.Teleport(game.StandPoint(now.x, now.y, now.z), game.Player.Yaw, 0f);
                    travelling = false;
                    if (game.MaxDepth > world.surfaceDepth + 6f) yield return Pose("02-stairs", game.Player.Yaw + 180f, -20f);
                    continue;
                }

                bool explored = false;
                yield return Explore(r => explored = r);
                travelling = false;
                if (!explored)
                {
                    nothing++;
                    hasFrontier = false;
                    if (nothing > 30)
                    {
                        nothing = 0;
                        stalls++;
                        Log("nothing to dig at=" + Clock(T) + " cell=" + Here() + " count=" + stalls + " -> return to base");
                        if (stalls > 40)
                        {
                            endReason = "진행 불가(팔 곳 없음)";
                            break;
                        }
                        skipped.Clear();
                        hasHeading = false;
                        game.Player.Teleport(game.StandNear(HomeBase().position), game.Player.Yaw, 0f);
                        warps++;
                        yield return null;
                        continue;
                    }
                    yield return new WaitForSeconds(0.5f);
                }
                else
                {
                    nothing = 0;
                }
            }

            Log("summary drill=" + (game.Progress.OwnedTier("drill") > 0) + " wallFoundAt=" + Clock(game.StrongWallFoundAt) + " wallOpenedAt=" + Clock(game.StrongWallOpenedAt) + " areaEnteredAt=" + Clock(game.AreaEnteredAt) + " sells=" + sells + " warps=" + warps + " breaks=" + breaks + " oreBreaks=" + oreBreaks + " exploreSteps=" + exploreSteps + " collapsed=" + collapsed + " biggest=" + biggestCollapse + " maxDepth=" + game.MaxDepth.ToString("0") + " views=" + field.ViewCount + " piecesLeft=" + game.Pieces.ActiveCount + " droppedByLimit=" + game.Pieces.DroppedByLimit + " collapseFindMs=" + field.MaxCollapseFindMs.ToString("0") + " collapseApplyMs=" + field.MaxCollapseApplyMs.ToString("0") + " discoveries=" + game.DiscoveryCount + " bestChain=" + bestChain + " bigCombos=" + bigCombos + " heavyLands=" + heavyLands);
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
                    var chunk = ChooseTarget(out var stand, out bool isTrace);
                    if (chunk == null) break;
                    bool there = false;
                    bagFull = false;
                    yield return Follow(true, r => there = r);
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
            Log("bot planning calls=" + planCount + " maxMs=" + planMaxMs.ToString("0.0") + " (봇 자체 계산, 8ms 넘는 프레임은 프레임 수치에서 뺌)");
            Log("end seed=" + world.seed + " reason=" + endReason);
            Log("done");
            Finished = true;
            if (testMode) yield break;
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }
    }
}
