using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class Mine
    {
        readonly BalanceData data;
        readonly HashSet<string> seen = new HashSet<string>();

        public MineDef Def { get; }
        public int Index { get; }
        public Vector3 Entrance { get; }
        public bool Discovered { get; internal set; }
        public CaveRoom Room { get; private set; }
        public Vector3 SpawnPoint { get; private set; }
        public Vector3 ExitPoint { get; private set; }
        public float BuildMs { get; private set; }
        public IReadOnlyCollection<string> Seen => seen;
        public bool IsBuilt => Room != null;

        public bool HasSeen(string mineralId)
        {
            return seen.Contains(mineralId);
        }

        internal Transform Root { get; private set; }
        internal OrePieces Pieces { get; private set; }
        internal string pendingRemoved;
        internal float leftAt = -1f;
        internal event System.Action<Mine> SeenChanged;

        internal Mine(MineDef def, int index, Vector3 entrance, BalanceData data)
        {
            Def = def;
            Index = index;
            Entrance = entrance;
            this.data = data;
        }

        internal bool AddSeen(string mineralId)
        {
            if (!seen.Add(mineralId)) return false;
            SeenChanged?.Invoke(this);
            return true;
        }

        internal void Build(Transform parent, Effects fx, Feel feel, Collider player, int grade)
        {
            if (Room != null) return;
            float t0 = Time.realtimeSinceStartup;
            float size = data.world.chunkSize;
            float w = Def.width * size;
            float h = Def.height * size;
            float d = Def.depth * size;
            var center = new Vector3(2000f + Index * 600f, -300f, 0f);
            var origin = center - new Vector3(w * 0.5f, 0f, 0f);
            Root = new GameObject("Mine " + Def.id).transform;
            Root.SetParent(parent, false);
            RoomShell.Build(Root, origin, w, h, d);
            RoomShell.Doorway(Root, center + new Vector3(0f, 0f, 0.05f), 180f, RoomShell.MarkerColor);
            Pieces = new OrePieces(data.pickup, Root);
            Pieces.BindPlayer(player);
            Pieces.FloorY = origin.y;
            SpawnPoint = center + new Vector3(0f, 0.1f, 2.2f * size);
            ExitPoint = center + new Vector3(0f, 0f, 0.8f);
            Room = new CaveRoom(Def.id, data, _ => MineLayout.Generate(Def, data.minerals), Def.seed, origin, size, data.world.overhangLimit, false, Root, fx, Pieces, feel);
            foreach (var id in Room.SeenMinerals) AddSeen(id);
            Room.MineralSeen += mineral => AddSeen(mineral.id);
            if (!string.IsNullOrEmpty(pendingRemoved)) Room.ImportRemoved(pendingRemoved, grade);
            pendingRemoved = null;
            BuildMs = (Time.realtimeSinceStartup - t0) * 1000f;
        }
    }
}
