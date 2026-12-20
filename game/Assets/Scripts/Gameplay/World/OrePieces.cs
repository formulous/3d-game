using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Gameplay
{
    public sealed class OrePieces
    {
        sealed class Piece
        {
            public GameObject go;
            public Transform tr;
            public Rigidbody body;
            public MeshRenderer renderer;
            public BoxCollider collider;
            public MeshFilter filter;
            public MineralDef mineral;
            public float age;
            public bool attracted;
            public float speed;
        }

        const int IgnoreRaycastLayer = 2;

        readonly PickupDef def;
        readonly Transform root;
        readonly List<Piece> active = new List<Piece>();
        readonly Stack<Piece> pool = new Stack<Piece>();
        Collider playerCollider;
        float reserved;

        internal float FloorY;
        internal float MagnetScale = 1f;
        float surgeLeft;
        float surgeScale = 1f;

        internal void Surge(float seconds, float scale)
        {
            surgeLeft = Mathf.Max(surgeLeft, seconds);
            surgeScale = Mathf.Max(1f, scale);
        }

        public int ActiveCount => active.Count;
        public int DroppedByLimit { get; private set; }
        public int CollectedTotal { get; private set; }
        internal System.Action<MineralDef> Picked;

        internal OrePieces(PickupDef def, Transform parent)
        {
            this.def = def;
            root = new GameObject("OrePieces").transform;
            root.SetParent(parent, false);
        }

        internal void BindPlayer(Collider collider)
        {
            playerCollider = collider;
        }

        internal void Spawn(MineralDef mineral, Vector3 position, Vector3 velocity)
        {
            if (active.Count >= def.maxPieces)
            {
                DroppedByLimit++;
                int victim = -1;
                float oldest = -1f;
                for (int i = 0; i < active.Count; i++)
                {
                    var other = active[i];
                    if (other.attracted || other.mineral.IsOre) continue;
                    if (other.age > oldest)
                    {
                        oldest = other.age;
                        victim = i;
                    }
                }
                if (victim < 0 && mineral.IsOre)
                {
                    for (int i = 0; i < active.Count; i++)
                    {
                        if (active[i].attracted || active[i].age <= oldest) continue;
                        oldest = active[i].age;
                        victim = i;
                    }
                }
                if (victim < 0) return;
                Release(victim);
            }
            var piece = pool.Count > 0 ? pool.Pop() : Create();
            piece.mineral = mineral;
            piece.age = 0f;
            piece.attracted = false;
            piece.speed = 0f;
            var look = ChunkLook.For(mineral);
            if (look != null && look.pieceMesh != null && look.material != null)
            {
                piece.filter.sharedMesh = look.pieceMesh;
                piece.renderer.sharedMaterial = look.material;
                piece.tr.localScale = Vector3.one;
                piece.collider.size = Vector3.one * def.pieceSize;
            }
            else
            {
                piece.filter.sharedMesh = Graybox.Cube;
                piece.renderer.sharedMaterial = mineral.HasFleck ? Graybox.Get(mineral.Color, mineral.FleckColor, mineral.fleckAmount) : Graybox.Get(mineral.Color);
                piece.tr.localScale = Vector3.one * def.pieceSize;
                piece.collider.size = Vector3.one;
            }
            var away = position - eye;
            if (eyeKnown && away.sqrMagnitude < 1.2f * 1.2f)
            {
                piece.tr.localScale *= 0.55f;
                var side = new Vector3(away.x, 0f, away.z);
                side = side.sqrMagnitude > 0.0001f ? side.normalized : Vector3.forward;
                position += side * (1.2f - away.magnitude) + Vector3.down * 0.25f;
                velocity = new Vector3(velocity.x * 0.4f, Mathf.Min(velocity.y, 1f), velocity.z * 0.4f) + side * 1.5f;
            }
            piece.tr.SetPositionAndRotation(position, Random.rotation);
            piece.go.SetActive(true);
            piece.collider.enabled = true;
            piece.body.isKinematic = false;
            piece.body.linearVelocity = velocity;
            piece.body.angularVelocity = Random.insideUnitSphere * 8f;
            if (playerCollider != null) Physics.IgnoreCollision(piece.collider, playerCollider, true);
            active.Add(piece);
        }

        Piece Create()
        {
            var go = new GameObject("Ore");
            go.layer = IgnoreRaycastLayer;
            go.transform.SetParent(root, false);
            go.transform.localScale = Vector3.one * def.pieceSize;
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = Graybox.Cube;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.On;
            var collider = go.AddComponent<BoxCollider>();
            var body = go.AddComponent<Rigidbody>();
            body.mass = 0.5f;
            body.linearDamping = 0.2f;
            body.angularDamping = 0.6f;
            return new Piece { go = go, tr = go.transform, body = body, renderer = renderer, collider = collider, filter = filter };
        }

        Vector3 eye;
        bool eyeKnown;

        internal bool Tick(float dt, Vector3 target, Bag bag)
        {
            eye = target + Vector3.up * 0.7f;
            eyeKnown = true;
            bool rejected = false;
            surgeLeft = Mathf.Max(0f, surgeLeft - dt);
            float reach = def.magnetRadius * MagnetScale * (surgeLeft > 0f ? surgeScale : 1f);
            float magnet2 = reach * reach;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var piece = active[i];
                var position = piece.tr.position;
                if (piece.attracted)
                {
                    piece.speed += def.magnetAccel * dt;
                    position = Vector3.MoveTowards(position, target, piece.speed * dt);
                    piece.tr.position = position;
                    if ((position - target).sqrMagnitude <= def.collectRadius * def.collectRadius)
                    {
                        reserved = Mathf.Max(0f, reserved - piece.mineral.weight);
                        if (bag.TryAdd(piece.mineral))
                        {
                            CollectedTotal++;
                            Picked?.Invoke(piece.mineral);
                            Release(i);
                        }
                        else
                        {
                            Drop(piece);
                        }
                    }
                    continue;
                }
                piece.age += dt;
                if (position.y < FloorY - 5f)
                {
                    piece.tr.position = new Vector3(position.x, FloorY + 1f, position.z);
                    piece.body.linearVelocity = Vector3.zero;
                }
                if (piece.age < def.pickupDelay) continue;
                if ((position - target).sqrMagnitude > magnet2) continue;
                if (!bag.CanAdd(piece.mineral, reserved))
                {
                    rejected = true;
                    continue;
                }
                reserved += piece.mineral.weight;
                piece.attracted = true;
                piece.speed = def.magnetSpeed;
                piece.body.isKinematic = true;
                piece.collider.enabled = false;
            }
            return rejected;
        }

        internal int CollectAll(Bag bag)
        {
            int collected = 0;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var piece = active[i];
                if (piece.attracted) reserved = Mathf.Max(0f, reserved - piece.mineral.weight);
                if (bag.TryAdd(piece.mineral))
                {
                    collected++;
                    CollectedTotal++;
                    Picked?.Invoke(piece.mineral);
                    Release(i);
                }
                else if (piece.attracted)
                {
                    Drop(piece);
                }
            }
            return collected;
        }

        internal void MoveOutOf(CaveRoom room, Vector3 safe)
        {
            foreach (var piece in active)
            {
                if (room.ChunkAtPoint(piece.tr.position) == null) continue;
                var offset = Random.insideUnitCircle * 1.2f;
                piece.tr.position = safe + new Vector3(offset.x, 0.6f + Random.value, offset.y);
                if (!piece.attracted) piece.body.linearVelocity = Vector3.zero;
            }
        }

        void Drop(Piece piece)
        {
            piece.attracted = false;
            piece.age = 0f;
            piece.body.isKinematic = false;
            piece.collider.enabled = true;
            piece.body.linearVelocity = Vector3.zero;
            if (playerCollider != null) Physics.IgnoreCollision(piece.collider, playerCollider, true);
        }

        void Release(int index)
        {
            var piece = active[index];
            active.RemoveAt(index);
            piece.go.SetActive(false);
            pool.Push(piece);
        }

        internal void Clear()
        {
            for (int i = active.Count - 1; i >= 0; i--) Release(i);
            reserved = 0f;
        }
    }
}
