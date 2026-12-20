using System.Collections.Generic;
using Game.Systems;
using UnityEngine;

namespace Game.Gameplay
{
    public enum AimState
    {
        None,
        Breakable,
        TooHard
    }

    public struct AimInfo
    {
        public AimState state;
        public Chunk chunk;
        public string mineralName;
        public int hardness;
        public float durability01;
    }

    public sealed class MiningTool
    {
        readonly BalanceData data;
        readonly Progression progress;
        readonly PlayerController player;
        readonly System.Func<IReadOnlyList<CaveRoom>> rooms;
        readonly Effects fx;
        readonly Feel feel;
        readonly Transform holder;
        readonly List<Chunk> targets = new List<Chunk>();
        Transform model;
        ToolDef modelTool;
        bool artModel;
        float swing = -1f;
        bool impactDone;
        float cooldown;
        float holdTimer;
        float recoil;
        bool drilling;
        Chunk aimed;

        public AimInfo Aim { get; private set; }
        public int Strikes { get; private set; }

        internal MiningTool(BalanceData data, Progression progress, PlayerController player, System.Func<IReadOnlyList<CaveRoom>> rooms, Effects fx, Feel feel)
        {
            this.data = data;
            this.progress = progress;
            this.player = player;
            this.rooms = rooms;
            this.fx = fx;
            this.feel = feel;
            holder = new GameObject("ToolHolder").transform;
            holder.SetParent(player.Camera.transform, false);
            RebuildModel();
        }

        internal void Tick(float dt)
        {
            var tool = progress.CurrentTool;
            if (tool == null) return;
            if (tool != modelTool) RebuildModel();
            Aim = ReadAim(tool, out _, out _);
            if (Aim.chunk != aimed)
            {
                if (aimed != null) aimed.Room.SetAim(aimed, false);
                aimed = Aim.chunk;
                if (aimed != null) aimed.Room.SetAim(aimed, true);
            }
            bool pressed = GameInput.Mine != null && GameInput.Mine.enabled && GameInput.Mine.IsPressed();
            cooldown = Mathf.Max(0f, cooldown - dt);
            recoil = Mathf.Lerp(recoil, 0f, 1f - Mathf.Exp(-10f * dt));
            if (tool.IsHold) TickHold(tool, pressed, dt);
            else TickStrike(tool, pressed, dt);
            Pose(tool);
        }

        void TickStrike(ToolDef tool, bool pressed, float dt)
        {
            drilling = false;
            if (planted)
            {
                fuseLeft -= dt;
                if (fuseLeft <= 0f)
                {
                    planted = false;
                    var first = plantedChunk != null && !plantedChunk.IsBroken && !plantedChunk.IsFalling ? plantedChunk : plantedRoom.ChunkAtPoint(plantedPoint - plantedNormal * (plantedRoom.ChunkSize * 0.1f));
                    Detonate(tool, first, plantedRoom, plantedPoint, plantedNormal);
                    plantedChunk = null;
                }
            }
            if (swing < 0f)
            {
                if (!pressed || cooldown > 0f || planted) return;
                swing = 0f;
                impactDone = false;
            }
            swing += dt * tool.hitsPerSecond;
            if (!impactDone && swing >= data.feel.swingImpact)
            {
                impactDone = true;
                if (tool.fuse > 0f) Plant(tool);
                else Impact(tool);
            }
            if (swing >= 1f) swing = -1f;
        }

        void TickHold(ToolDef tool, bool pressed, float dt)
        {
            swing = -1f;
            drilling = pressed;
            if (!pressed)
            {
                holdTimer = 0f;
                return;
            }
            holdTimer += dt;
            float interval = 1f / Mathf.Max(0.1f, tool.hitsPerSecond);
            int guard = 0;
            while (holdTimer >= interval && guard++ < 4)
            {
                holdTimer -= interval;
                Impact(tool);
            }
        }

        internal void Dispose()
        {
            if (holder != null) Object.Destroy(holder.gameObject);
        }

        internal bool ImpactNow()
        {
            var tool = progress.CurrentTool;
            return tool != null && Impact(tool);
        }

        public event System.Action<Vector3, Vector3, float> ChargePlanted;
        bool planted;
        float fuseLeft;
        Chunk plantedChunk;
        CaveRoom plantedRoom;
        Vector3 plantedPoint;
        Vector3 plantedNormal;

        void Plant(ToolDef tool)
        {
            var aim = ReadAim(tool, out var hit, out _);
            if (aim.chunk == null)
            {
                Impact(tool);
                return;
            }
            planted = true;
            fuseLeft = tool.fuse;
            plantedChunk = aim.chunk;
            plantedRoom = aim.chunk.Room;
            plantedPoint = hit.point;
            plantedNormal = hit.normal;
            ChargePlanted?.Invoke(hit.point, hit.normal, tool.fuse);
        }

        bool Impact(ToolDef tool)
        {
            var aim = ReadAim(tool, out var hit, out bool hitSomething);
            var f = data.feel;
            if (aim.chunk == null)
            {
                if (hitSomething && !tool.IsHold)
                {
                    fx.Sparks(hit.point, hit.normal, f.sparksBounce / 3);
                    feel.AddTrauma(f.shakeHit * 0.5f);
                }
                return false;
            }
            return Detonate(tool, aim.chunk, aim.chunk.Room, hit.point, hit.normal);
        }

        bool Detonate(ToolDef tool, Chunk first, CaveRoom room, Vector3 hitPoint, Vector3 hitNormal)
        {
            var f = data.feel;
            room.ChunksNear(hitPoint, tool.radius, tool.maxTargets, first, targets);
            if (targets.Count == 0) return false;
            bool anyBreak = false;
            bool anyDamage = false;
            for (int i = 0; i < targets.Count; i++)
            {
                var chunk = targets[i];
                var point = i == 0 && chunk == first ? hitPoint : chunk.Position + (player.EyePosition - chunk.Position).normalized * (room.ChunkSize * 0.5f);
                var result = Apply(chunk, tool, point, i == 0 && chunk == first ? hitNormal : -player.Forward);
                anyBreak |= result == HitResult.Break;
                anyDamage |= result == HitResult.Damage;
            }
            if (anyBreak) room.SolveCollapse(tool.grade);

            if (tool.IsHold)
            {
                feel.AddTrauma(f.shakeDrill);
                if (anyBreak)
                {
                    feel.Hitstop(f.hitstopDrillBreak);
                    feel.AddTrauma(f.shakeBreak * 0.5f);
                }
                else if (!anyDamage)
                {
                    feel.AddTrauma(f.shakeBounce * 0.3f);
                    feel.Kick(f.kickBounce * 0.3f);
                    recoil = 0.6f;
                }
                return true;
            }
            if (anyBreak)
            {
                feel.Hitstop(f.hitstopBreak);
                feel.AddTrauma(f.shakeBreak);
                feel.Kick(f.kickHit);
            }
            else if (anyDamage)
            {
                feel.Hitstop(f.hitstopHit);
                feel.AddTrauma(f.shakeHit);
                feel.Kick(f.kickHit);
            }
            else
            {
                feel.Hitstop(f.hitstopBounce);
                feel.AddTrauma(f.shakeBounce);
                feel.Kick(f.kickBounce);
                recoil = 1f;
                cooldown = f.bounceRecover;
            }
            return true;
        }

        internal HitResult Apply(Chunk chunk, ToolDef tool, Vector3 point, Vector3 normal)
        {
            Strikes++;
            return chunk.Room.Strike(chunk, tool, point, normal);
        }

        AimInfo ReadAim(ToolDef tool, out RaycastHit hit, out bool hitSomething)
        {
            var info = new AimInfo();
            hitSomething = Physics.Raycast(player.EyePosition, player.Forward, out hit, tool.reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (!hitSomething) return info;
            Chunk chunk = null;
            var list = rooms();
            for (int i = 0; i < list.Count && chunk == null; i++)
            {
                chunk = list[i].ChunkAtPoint(hit.point - hit.normal * (list[i].ChunkSize * 0.1f));
            }
            if (chunk == null) return info;
            info.chunk = chunk;
            info.mineralName = chunk.mineral.name;
            info.hardness = chunk.mineral.hardness;
            info.durability01 = chunk.durability / Mathf.Max(0.0001f, chunk.mineral.durability);
            info.state = MiningRules.CanBreak(tool.grade, chunk.mineral.hardness) ? AimState.Breakable : AimState.TooHard;
            return info;
        }

        void Pose(ToolDef tool)
        {
            if (model == null) return;
            var rest = new Vector3(0.36f, -0.34f, 0.6f);
            if (tool.IsHold)
            {
                var jitter = drilling ? Random.insideUnitSphere * 0.008f : Vector3.zero;
                holder.localPosition = rest + jitter + new Vector3(0f, 0f, -0.12f * recoil);
                holder.localRotation = Quaternion.Euler(-4f - 10f * recoil, -6f, 0f);
                if (drilling && !artModel) model.GetChild(1).Rotate(0f, 0f, 1400f * Time.deltaTime, Space.Self);
                return;
            }
            float angle = 0f;
            float impact = Mathf.Clamp(data.feel.swingImpact, 0.05f, 0.9f);
            if (swing >= 0f)
            {
                if (swing < impact)
                {
                    float t = swing / impact;
                    angle = Mathf.Lerp(-55f, 40f, t * t);
                }
                else
                {
                    float t = (swing - impact) / (1f - impact);
                    angle = Mathf.Lerp(40f, 0f, Mathf.SmoothStep(0f, 1f, t));
                }
            }
            angle -= 55f * recoil;
            holder.localPosition = rest + new Vector3(0f, 0.05f * recoil, -0.15f * recoil);
            holder.localRotation = Quaternion.Euler(angle, -12f, 0f);
        }

        void RebuildModel()
        {
            if (model != null) Object.Destroy(model.gameObject);
            modelTool = progress.CurrentTool;
            if (modelTool == null) return;
            model = new GameObject("ToolModel").transform;
            model.SetParent(holder, false);
            artModel = false;
            var prefab = Resources.Load<GameObject>("Tools/" + modelTool.family + "_" + modelTool.tier);
            if (prefab != null)
            {
                var art = Object.Instantiate(prefab, model, false);
                art.name = "Art";
                foreach (var renderer in art.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                foreach (var collider in art.GetComponentsInChildren<Collider>()) Object.Destroy(collider);
                art.transform.localScale = Vector3.one * 0.5f;
                art.transform.localPosition = modelTool.IsHold ? new Vector3(0.04f, -0.1f, 0f) : new Vector3(0.08f, -0.32f, 0.1f);
                art.transform.localRotation = modelTool.IsHold ? Quaternion.identity : Quaternion.Euler(0f, 0f, -8f);
                artModel = true;
                return;
            }
            model.localScale = Vector3.one * 0.7f;
            float shade = Mathf.Clamp01(0.45f + 0.18f * (modelTool.tier - 1));
            var metal = new Color(shade, shade, shade + 0.02f);
            var handle = new Color(0.3f, 0.3f, 0.3f);
            if (modelTool.IsHold)
            {
                Graybox.Box("Body", model, new Vector3(0f, 0f, 0f), new Vector3(0.13f, 0.15f, 0.42f), handle, false, false);
                Graybox.Box("Bit", model, new Vector3(0f, 0f, 0.36f), new Vector3(0.05f, 0.05f, 0.32f), metal, false, false);
                Graybox.Box("Grip", model, new Vector3(0f, -0.13f, -0.12f), new Vector3(0.06f, 0.16f, 0.06f), handle, false, false);
            }
            else
            {
                Graybox.Box("Handle", model, new Vector3(0f, 0.1f, 0f), new Vector3(0.045f, 0.62f, 0.045f), handle, false, false);
                Graybox.Box("Head", model, new Vector3(0f, 0.4f, 0.02f), new Vector3(0.06f, 0.07f, 0.44f), metal, false, false);
            }
        }
    }
}
