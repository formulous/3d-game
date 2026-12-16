using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Gameplay
{
    public sealed class Outside
    {
        const int TileCells = 40;

        readonly BalanceData data;
        readonly WorldDef def;

        public Transform Root { get; }
        public TerrainShape Shape { get; }
        public CaveRoom Plug { get; }
        public OrePieces Pieces { get; }
        public Vector3 ShopPosition { get; }
        public float HeightMin { get; private set; }
        public float HeightMax { get; private set; }
        public float BuildMs { get; private set; }

        internal Outside(BalanceData data, Transform parent, Effects fx, Feel feel)
        {
            this.data = data;
            def = data.world;
            float t0 = Time.realtimeSinceStartup;
            Root = new GameObject("Outside").transform;
            Root.SetParent(parent, false);
            Shape = new TerrainShape(def, data.mines);
            BuildTerrain();
            BuildWater();
            ShopPosition = BuildVillage();
            for (int i = 0; i < data.mines.Length; i++) BuildEntrance(data.mines[i]);

            Pieces = new OrePieces(data.pickup, Root);
            Pieces.FloorY = def.waterLevel - 30f;
            var plug = def.plug;
            var layout = MineLayout.GeneratePlug(plug, data.minerals);
            float size = def.chunkSize;
            var center = Shape.PlugCenter;
            var origin = new Vector3(center.x - plug.width * size * 0.5f, center.y - 0.05f, center.z - plug.depth * size * 0.5f);
            Plug = new CaveRoom(plug.id, data, _ => MineLayout.GeneratePlug(plug, data.minerals), plug.seed, origin, size, def.overhangLimit, true, Root, fx, Pieces, feel);
            BuildMs = (Time.realtimeSinceStartup - t0) * 1000f;
        }

        public Vector3 Ground(float x, float z)
        {
            return new Vector3(x, Shape.HeightAt(x, z), z);
        }

        public Vector3 EntrancePosition(MineDef mine)
        {
            return Ground(mine.entrance.x, mine.entrance.z);
        }

        public Vector3 VillagePosition => Ground(def.village.x, def.village.z);

        void BuildTerrain()
        {
            float cell = Mathf.Max(1f, def.meshCell);
            int cells = Mathf.CeilToInt(def.radius * 2f / cell);
            int tiles = Mathf.CeilToInt(cells / (float)TileCells);
            float start = -def.radius;
            HeightMin = float.MaxValue;
            HeightMax = float.MinValue;
            var material = Graybox.Get(Color.white);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            int side = TileCells + 1;
            for (int tx = 0; tx < tiles; tx++)
            {
                for (int tz = 0; tz < tiles; tz++)
                {
                    vertices.Clear();
                    normals.Clear();
                    colors.Clear();
                    triangles.Clear();
                    for (int iz = 0; iz < side; iz++)
                    {
                        for (int ix = 0; ix < side; ix++)
                        {
                            float x = start + (tx * TileCells + ix) * cell;
                            float z = start + (tz * TileCells + iz) * cell;
                            float h = Shape.HeightAt(x, z);
                            var n = Shape.NormalAt(x, z);
                            if (h < HeightMin) HeightMin = h;
                            if (h > HeightMax) HeightMax = h;
                            vertices.Add(new Vector3(x, h, z));
                            normals.Add(n);
                            colors.Add(Shade(x, z, h, n));
                        }
                    }
                    for (int iz = 0; iz < TileCells; iz++)
                    {
                        for (int ix = 0; ix < TileCells; ix++)
                        {
                            int a = iz * side + ix;
                            int b = a + 1;
                            int c = a + side;
                            int d = c + 1;
                            triangles.Add(a);
                            triangles.Add(c);
                            triangles.Add(b);
                            triangles.Add(b);
                            triangles.Add(c);
                            triangles.Add(d);
                        }
                    }
                    var mesh = new Mesh { name = "Terrain" };
                    mesh.SetVertices(vertices);
                    mesh.SetNormals(normals);
                    mesh.SetColors(colors);
                    mesh.SetTriangles(triangles, 0);
                    mesh.RecalculateBounds();
                    var go = new GameObject("Terrain " + tx + "," + tz);
                    go.transform.SetParent(Root, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;
                }
            }
        }

        Color Shade(float x, float z, float h, Vector3 n)
        {
            float flat = TerrainShape.Smooth(0.55f, 0.9f, n.y);
            float g = Mathf.Lerp(0.16f, 0.31f, flat);
            g += 0.1f * Mathf.Clamp01((h - def.waterLevel - 12f) / 25f);
            var color = new Color(g, g, g);
            if (h < def.waterLevel + 0.4f) color = new Color(0.2f, 0.23f, 0.27f);
            var pads = Shape.Pads;
            for (int i = 0; i < pads.Count; i++)
            {
                float dx = x - pads[i].x;
                float dz = z - pads[i].z;
                if (dx * dx + dz * dz < pads[i].radius * pads[i].radius) color = new Color(0.42f, 0.42f, 0.41f);
            }
            if (Shape.RidgeMask(x, z) > 0.05f && Shape.PassMask(x) > 0.5f) color = new Color(0.3f, 0.3f, 0.33f);
            return color;
        }

        void BuildWater()
        {
            float size = def.radius * 2f;
            Graybox.Box("Water", Root, new Vector3(0f, def.waterLevel - 0.5f, 0f), new Vector3(size, 1f, size), new Color(0.36f, 0.45f, 0.55f), false, false);
        }

        Vector3 BuildVillage()
        {
            var center = VillagePosition;
            var white = RoomShell.MarkerColor;
            var house = new Color(0.62f, 0.62f, 0.6f);
            Graybox.Box("Tower", Root, center + new Vector3(-9f, 20f, -9f), new Vector3(2.2f, 40f, 2.2f), white, true, true);
            Graybox.Box("TowerCap", Root, center + new Vector3(-9f, 41f, -9f), new Vector3(5f, 2f, 5f), white, false, true);
            Graybox.Box("House1", Root, center + new Vector3(10f, 2.5f, -8f), new Vector3(7f, 5f, 6f), house, true, true);
            Graybox.Box("House2", Root, center + new Vector3(-12f, 2f, 6f), new Vector3(6f, 4f, 8f), house, true, true);
            Graybox.Box("House3", Root, center + new Vector3(12f, 3f, 9f), new Vector3(6f, 6f, 6f), house, true, true);
            var shop = center + new Vector3(0f, 0f, -6f);
            Graybox.Box("ShopCounter", Root, shop + new Vector3(0f, 0.5f, 0f), new Vector3(3f, 1f, 0.9f), white, true, true);
            Graybox.Box("ShopRoof", Root, shop + new Vector3(0f, 3.2f, -0.6f), new Vector3(4.2f, 0.3f, 2.6f), white, false, true);
            Graybox.Box("ShopPostL", Root, shop + new Vector3(-1.9f, 1.6f, -1.6f), new Vector3(0.25f, 3.2f, 0.25f), white, true, true);
            Graybox.Box("ShopPostR", Root, shop + new Vector3(1.9f, 1.6f, -1.6f), new Vector3(0.25f, 3.2f, 0.25f), white, true, true);
            return shop + new Vector3(0f, 0f, 1.2f);
        }

        void BuildEntrance(MineDef mine)
        {
            var p = EntrancePosition(mine);
            RoomShell.Doorway(Root, p, 0f, RoomShell.MarkerColor);
            Graybox.Box("Mound", Root, p + new Vector3(0f, 1.9f, 2.6f), new Vector3(6f, 3.8f, 4f), new Color(0.3f, 0.3f, 0.31f), true, true);
            bool second = mine.tierLabel != null && mine.tierLabel.Contains("2");
            Graybox.Box("Beacon", Root, p + new Vector3(0f, 17f, 3f), new Vector3(0.7f, 34f, 0.7f), RoomShell.MarkerColor, false, false);
            if (second)
            {
                Graybox.Box("BeaconBar", Root, p + new Vector3(0f, 32f, 3f), new Vector3(7f, 0.7f, 0.7f), RoomShell.MarkerColor, false, false);
                Graybox.Box("BeaconBar2", Root, p + new Vector3(0f, 28f, 3f), new Vector3(4.5f, 0.7f, 0.7f), RoomShell.MarkerColor, false, false);
            }
            else
            {
                Graybox.Box("BeaconCap", Root, p + new Vector3(0f, 34.5f, 3f), new Vector3(2.2f, 2.2f, 2.2f), RoomShell.MarkerColor, false, false);
            }
        }
    }
}
