using System.Collections.Generic;
using Game.Gameplay;
using Game.Systems;
using UnityEngine;

namespace Game.App
{
    public sealed class UgFx : MonoBehaviour
    {
        public const int CurtainMinimum = 8;
        public const string LookResource = "Look/zones";

        UgGame game;
        FxPlayer fx;
        Vector3 lastBreak;
        Color lastRock = Color.gray;
        int lastBreakFrame = -100;
        int chargeFrame = -1;
        Vector3 wallGate;
        Vector3 floorGate;
        bool hasWall;
        bool hasFloor;
        readonly Dictionary<string, Color> zoneSpace = new Dictionary<string, Color>();

        public int Plays => fx != null ? fx.PlayCount : 0;
        public readonly Dictionary<string, int> Counts = new Dictionary<string, int>();

        public void Bind(UgGame target, FxPlayer player)
        {
            Unbind();
            game = target;
            fx = player;
            if (game == null || fx == null) return;
            LoadZoneColors();
            game.ChunkHit += OnHit;
            game.Collapsed += OnCollapsed;
            game.StrongWallOpened += OnWallOpened;
            game.StrongFloorOpened += OnFloorOpened;
            game.Breached += OnBreached;
            game.PiecePicked += OnPicked;
        }

        public void Unbind()
        {
            if (game == null) return;
            game.ChunkHit -= OnHit;
            game.Collapsed -= OnCollapsed;
            game.StrongWallOpened -= OnWallOpened;
            game.StrongFloorOpened -= OnFloorOpened;
            game.Breached -= OnBreached;
            game.PiecePicked -= OnPicked;
            if (boundField != null) boundField.CellOpened -= OnCellOpened;
            boundField = null;
            game = null;
        }

        void OnDestroy()
        {
            Unbind();
        }

        void LoadZoneColors()
        {
            zoneSpace.Clear();
            var asset = Resources.Load<TextAsset>(LookResource);
            if (asset == null) return;
            try
            {
                if (!(MiniJson.Parse(asset.text) is Dictionary<string, object> root) || !root.TryGetValue("zones", out var zones) || !(zones is List<object> list)) return;
                foreach (var item in list)
                {
                    if (!(item is Dictionary<string, object> zone) || !zone.TryGetValue("id", out var id) || !(id is string name)) continue;
                    if (!zone.TryGetValue("light", out var light) || !(light is Dictionary<string, object> l)) continue;
                    var color = ColorOf(l, "spaceColor") ?? ColorOf(l, "shaftColor");
                    if (color.HasValue) zoneSpace[name] = color.Value;
                }
            }
            catch (System.FormatException e)
            {
                Debug.LogWarning("[UgFx] look file: " + e.Message);
            }
        }

        static Color? ColorOf(Dictionary<string, object> d, string key)
        {
            if (!d.TryGetValue(key, out var v) || !(v is List<object> list) || list.Count < 3) return null;
            float F(int i) => list[i] is double n ? (float)n : 0f;
            var c = new Color(F(0), F(1), F(2), 1f);
            var max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            return max > 1f ? c / max : c;
        }

        public Color NextZoneColor(int offset)
        {
            var zones = game.Zones;
            var index = game.Sector * 2 + offset;
            if (index >= 0 && index < zones.Count && zoneSpace.TryGetValue(zones[index].id, out var color)) return color;
            return new Color(1f, 0.85f, 0.55f, 1f);
        }

        void Count(string id)
        {
            Counts.TryGetValue(id, out var n);
            Counts[id] = n + 1;
        }

        public bool Play(string id, Vector3 point, Vector3 normal, Color rock, Color mineral, float scale = 1f, int tier = 1, Color? next = null, float pulse = 1f)
        {
            if (fx == null || !fx.Play(id, point, normal, rock, mineral, scale, tier, next, pulse)) return false;
            Count(id);
            return true;
        }

        Vector3 Eye => game.Player.EyePosition;

        void OnHit(HitReport report)
        {
            if (report.chunk == null) return;
            var tool = game.Progress.CurrentTool;
            var rock = report.chunk.mineral != null ? report.chunk.mineral.Color : Color.gray;
            if (report.result == HitResult.Break)
            {
                lastBreak = report.chunk.Position;
                lastRock = rock;
                lastBreakFrame = Time.frameCount;
            }
            if (tool != null && tool.family == "charge" && chargeFrame != Time.frameCount && !tool.IsHold)
            {
                chargeFrame = Time.frameCount;
                var center = report.chunk.Position;
                var scale = Mathf.Max(0.5f, tool.radius * 0.5f);
                var pulse = 1f;
                if (report.chunk.mineral != null && report.chunk.mineral.id == HeartMineral && report.result != HitResult.Break)
                {
                    var stage = HeartStageOf(report.chunk);
                    scale *= HeartBlastScale(stage);
                    pulse = HeartBlastScale(stage) * 0.5f;
                    LastHeartBlastScale = scale;
                }
                Play("charge_blast", center, (Eye - center).normalized, rock, rock, scale, 1, null, pulse);
            }
        }

        public const string HeartMineral = "heartstone";
        public float LastHeartBlastScale { get; private set; }

        int HeartStageOf(Chunk chunk)
        {
            var stages = Mathf.Max(1, game.Balance.feel.heartStages);
            var damage = 1f - chunk.durability / Mathf.Max(0.0001f, chunk.mineral.durability);
            return Mathf.Clamp(Mathf.FloorToInt(damage * stages + 0.01f), 0, stages - 1);
        }

        public static float HeartBlastScale(int stage)
        {
            return Mathf.Clamp(0.18f + 0.1f * stage, 0.18f, 0.6f);
        }

        void OnCollapsed(int count)
        {
            if (count < CurtainMinimum) return;
            var center = Time.frameCount - lastBreakFrame <= 2 ? lastBreak : game.Player.Position + game.Player.Camera.transform.forward * 3f;
            Play("collapse_curtain", center + Vector3.up * 0.5f, Vector3.up, lastRock, lastRock, Mathf.Clamp(count / 16f, 0.8f, 2f));
        }

        public const int BreakFrames = 3;
        public Vector3 LastBreachPoint { get; private set; }

        bool RecentBreak => Time.frameCount - lastBreakFrame <= BreakFrames;

        CaveRoom boundField;
        Vector3 wallCell;
        Vector3 floorCell;
        int wallCellFrame = -100;
        int floorCellFrame = -100;
        bool pendingWall;
        bool pendingFloor;

        void WatchField()
        {
            var field = game != null ? game.Field : null;
            if (field == boundField) return;
            if (boundField != null) boundField.CellOpened -= OnCellOpened;
            boundField = field;
            if (boundField != null) boundField.CellOpened += OnCellOpened;
        }

        void OnCellOpened(Vector3Int cell)
        {
            var world = game.World;
            if (cell.x < 0 || cell.z < 0 || cell.x >= world.kind.GetLength(0) || cell.z >= world.kind.GetLength(1)) return;
            if (world.kind[cell.x, cell.z] == UgColumn.Wall && cell.z == world.wallBand.yMax - 1)
            {
                wallCell = boundField.CellCenter(cell);
                wallCellFrame = Time.frameCount;
            }
            if (world.hole[cell.x, cell.z] && cell.y == world.cavernLimit)
            {
                floorCell = boundField.CellCenter(cell);
                floorCellFrame = Time.frameCount;
            }
        }

        void LateUpdate()
        {
            if (game == null) return;
            if (pendingWall)
            {
                pendingWall = false;
                PlayWall();
            }
            if (pendingFloor)
            {
                pendingFloor = false;
                PlayFloor();
            }
        }

        public const float BreachScalePerCell = 0.06f;
        int breachFrame = -1;
        public int BreachEvents { get; private set; }

        void OnBreached(UgGame.BreachInfo info)
        {
            breachFrame = Time.frameCount;
            pendingWall = false;
            pendingFloor = false;
            BreachEvents++;
            var scale = 1f + Mathf.Max(0, info.cleared - 1) * BreachScalePerCell;
            LastBreachPoint = info.point;
            if (info.floor)
            {
                Play("floor_breach", info.point, Vector3.up, lastRock, lastRock, scale, 1, NextZoneColor(2));
                return;
            }
            var normal = info.normal;
            var toEye = Eye - info.point;
            toEye.y = 0f;
            if (Vector3.Dot(normal, toEye) < 0f) normal = -normal;
            Play("wall_breach", info.point, normal.normalized, lastRock, lastRock, scale, 1, NextZoneColor(1));
        }

        void OnWallOpened()
        {
            if (breachFrame != Time.frameCount) pendingWall = true;
        }

        void OnFloorOpened()
        {
            if (breachFrame != Time.frameCount) pendingFloor = true;
        }

        void PlayWall()
        {
            var fresh = Time.frameCount - wallCellFrame <= BreakFrames;
            if (!fresh && !RecentBreak && !hasWall) return;
            var point = fresh ? wallCell : RecentBreak ? lastBreak : wallGate;
            var normal = Eye - point;
            normal.y = 0f;
            if (normal.sqrMagnitude < 0.0001f) normal = -game.Player.Camera.transform.forward;
            LastBreachPoint = point;
            Play("wall_breach", point, normal.normalized, lastRock, lastRock, 1f, 1, NextZoneColor(1));
        }

        void PlayFloor()
        {
            var fresh = Time.frameCount - floorCellFrame <= BreakFrames;
            if (!fresh && !RecentBreak && !hasFloor) return;
            var point = fresh ? floorCell : RecentBreak ? lastBreak : floorGate;
            LastBreachPoint = point;
            Play("floor_breach", point, Vector3.up, lastRock, lastRock, 1f, 1, NextZoneColor(2));
        }

        void OnPicked(MineralDef mineral)
        {
            if (mineral == null || !mineral.IsOre) return;
            var cam = game.Player.Camera.transform;
            var point = cam.position + cam.forward * 0.9f - cam.up * 0.25f;
            Play("pickup", point, -cam.forward, mineral.Color, mineral.Color, 1f, Mathf.Clamp(mineral.tier, 1, 4));
        }

        void Update()
        {
            WatchField();
            if (game == null || fx == null || game.Player == null) return;
            TrackGates();
            TickDrill();
            TickZone();
        }

        void TrackGates()
        {
            if (game.World == null || !game.NextGate(out var position, out var label, out _)) return;
            var world = game.World;
            var minerals = game.Balance.minerals;
            var wallName = world.wallIndex >= 0 && world.wallIndex < minerals.Length ? minerals[world.wallIndex].name : null;
            var heartName = world.heartIndex >= 0 && world.heartIndex < minerals.Length ? minerals[world.heartIndex].name : null;
            if (label == heartName) return;
            if (label == wallName)
            {
                wallGate = position;
                hasWall = true;
            }
            else
            {
                floorGate = position;
                hasFloor = true;
            }
        }

        public const string EmbersZone = "deep";

        void TickZone()
        {
            var area = game.CurrentArea;
            if (area == null || area.id != EmbersZone || !fx.Has("deep_embers")) return;
            if (fx.PlayRepeating("deep_embers", game.Player.Position, Vector3.up, Color.white, Color.white)) Count("deep_embers");
        }

        void TickDrill()
        {
            var tool = game.Progress.CurrentTool;
            if (tool == null || !tool.IsHold || GameInput.Mine == null || !GameInput.Mine.enabled || !GameInput.Mine.IsPressed()) return;
            var chunk = game.AimInfo.chunk;
            if (chunk == null || chunk.IsBroken) return;
            var toEye = (Eye - chunk.Position).normalized;
            var contact = chunk.Position + toEye * 0.5f;
            var rock = chunk.mineral != null ? chunk.mineral.Color : Color.gray;
            if (fx.PlayRepeating("drill_stream", contact, toEye, rock, rock)) Count("drill_stream");
        }
    }
}
