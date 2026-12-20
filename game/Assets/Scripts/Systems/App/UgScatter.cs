using System.Collections.Generic;
using Game.Gameplay;
using UnityEngine;

namespace Game.App
{
    public sealed class UgScatter : MonoBehaviour
    {
        public const float RubbleChance = 0.15f;
        public const float ScreeChance = 0.6f;
        public const int MaxRubble = 350;
        public const int MaxScree = 350;
        public const int Seed = 7321;
        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly string[] RubbleNames = { "rubble_a", "rubble_b", "rubble_c" };
        static readonly Vector2Int[] Sides = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };

        UgGame game;
        CaveRoom field;
        Transform root;
        readonly Dictionary<Vector3Int, List<GameObject>> byCell = new Dictionary<Vector3Int, List<GameObject>>();
        GameObject[] rubble;
        GameObject scree;
        MaterialPropertyBlock block;

        public int RubbleCount { get; private set; }
        public int ScreeCount { get; private set; }
        public int Removed { get; private set; }

        public void Bind(UgGame target)
        {
            Unbind();
            game = target;
            if (game == null) return;
            game.MapSectorChanged += Rebuild;
            Rebuild();
        }

        public void Unbind()
        {
            if (game != null) game.MapSectorChanged -= Rebuild;
            if (field != null) field.CellOpened -= OnCellOpened;
            field = null;
            game = null;
            Clear();
        }

        void OnDestroy()
        {
            Unbind();
        }

        void Clear()
        {
            if (root != null) Destroy(root.gameObject);
            root = null;
            byCell.Clear();
            RubbleCount = 0;
            ScreeCount = 0;
        }

        void Load()
        {
            if (rubble != null) return;
            rubble = new GameObject[RubbleNames.Length];
            for (var i = 0; i < RubbleNames.Length; i++) rubble[i] = Resources.Load<GameObject>("Props/" + RubbleNames[i]);
            scree = Resources.Load<GameObject>("Props/scree");
            block = new MaterialPropertyBlock();
        }

        public void Rebuild()
        {
            Clear();
            if (game == null || game.World == null || game.Field == null) return;
            Load();
            if (field != null) field.CellOpened -= OnCellOpened;
            field = game.Field;
            field.CellOpened += OnCellOpened;
            root = new GameObject("Scatter").transform;
            root.SetParent(transform, false);
            var world = game.World;
            var width = game.MapWidth;
            var depth = game.MapDepth;
            var cells = new byte[width * depth];
            game.CopyMap(cells);
            var random = new System.Random(Seed + game.Sector * 101);
            var cs = world.cellSize;
            var screeSpots = new List<(Vector3 position, Quaternion rotation, Color tint, Vector3Int floor, Vector3Int high)>();
            var rubbleSpots = new List<(Vector3 position, Quaternion rotation, float scale, Color tint, Vector3Int floor, int kind)>();
            for (var z = 1; z < depth - 1; z++)
            {
                for (var x = 1; x < width - 1; x++)
                {
                    if (cells[z * width + x] != 2) continue;
                    var s = world.surface[x, z];
                    var floor = new Vector3Int(x, s - 1, z);
                    if (!field.IsSolid(floor)) continue;
                    var mineral = field.MineralAt(floor);
                    var tint = mineral != null ? mineral.Color : Color.gray;
                    var flat = true;
                    foreach (var side in Sides)
                    {
                        var nx = x + side.x;
                        var nz = z + side.y;
                        if (cells[nz * width + nx] != 2) { flat = false; continue; }
                        var ns = world.surface[nx, nz];
                        if (ns != s) flat = false;
                        if (ns == s + 1 && scree != null && random.NextDouble() < ScreeChance)
                        {
                            var dir = new Vector3(side.x, 0f, side.y);
                            var position = new Vector3((x + 0.5f) * cs, s * cs, (z + 0.5f) * cs) + dir * (0.5f * cs - 0.25f);
                            screeSpots.Add((position, Quaternion.LookRotation(-dir), tint, floor, new Vector3Int(nx, s, nz)));
                        }
                    }
                    if (flat && random.NextDouble() < RubbleChance)
                    {
                        var kind = random.Next(rubble.Length);
                        var offset = new Vector3((float)random.NextDouble() - 0.5f, 0f, (float)random.NextDouble() - 0.5f) * 0.4f * cs;
                        var position = new Vector3((x + 0.5f) * cs, s * cs, (z + 0.5f) * cs) + offset;
                        var scale = 0.7f + (float)random.NextDouble() * 0.6f;
                        rubbleSpots.Add((position, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), scale, tint, floor, kind));
                    }
                }
            }
            Shuffle(screeSpots, random);
            Shuffle(rubbleSpots, random);
            for (var i = 0; i < screeSpots.Count && ScreeCount < MaxScree && scree != null; i++)
            {
                var spot = screeSpots[i];
                var go = Place(scree, spot.position, spot.rotation, 1f, spot.tint);
                Track(spot.floor, go);
                Track(spot.high, go);
                ScreeCount++;
            }
            for (var i = 0; i < rubbleSpots.Count && RubbleCount < MaxRubble; i++)
            {
                var spot = rubbleSpots[i];
                var prefab = rubble[spot.kind];
                if (prefab == null) continue;
                var go = Place(prefab, spot.position, spot.rotation, spot.scale, spot.tint);
                Track(spot.floor, go);
                RubbleCount++;
            }
            Debug.Log($"[UgScatter] sector {game.Sector} rubble {RubbleCount} scree {ScreeCount}");
        }

        static void Shuffle<T>(List<T> list, System.Random random)
        {
            for (var i = list.Count - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        GameObject Place(GameObject prefab, Vector3 position, Quaternion rotation, float scale, Color tint)
        {
            var go = Instantiate(prefab, position, rotation, root);
            go.transform.localScale = prefab.transform.localScale * scale;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            block.Clear();
            block.SetColor(TintId, tint);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.SetPropertyBlock(block);
            }
            return go;
        }

        void Track(Vector3Int cell, GameObject go)
        {
            if (!byCell.TryGetValue(cell, out var list)) byCell[cell] = list = new List<GameObject>(1);
            list.Add(go);
        }

        void OnCellOpened(Vector3Int cell)
        {
            if (!byCell.TryGetValue(cell, out var list)) return;
            foreach (var go in list)
            {
                if (go == null) continue;
                Destroy(go);
                Removed++;
            }
            byCell.Remove(cell);
        }
    }
}
