using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay
{
    public static class SupportSolver
    {
        static readonly Vector3Int[] Neighbors =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0),
            new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0),
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1)
        };

        public static IReadOnlyList<Vector3Int> NeighborOffsets => Neighbors;

        public static List<Vector3Int> FindUnsupported(bool[,,] present, bool[,,] anchor, int overhangLimit)
        {
            int w = present.GetLength(0);
            int h = present.GetLength(1);
            int d = present.GetLength(2);
            var dist = new int[w, h, d];
            var queue = new Queue<Vector3Int>();

            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < d; z++)
                {
                    bool grounded = true;
                    for (int y = 0; y < h; y++)
                    {
                        dist[x, y, z] = -1;
                        if (!present[x, y, z])
                        {
                            grounded = false;
                            continue;
                        }
                        if (anchor != null && anchor[x, y, z]) grounded = true;
                        if (grounded)
                        {
                            dist[x, y, z] = 0;
                            queue.Enqueue(new Vector3Int(x, y, z));
                        }
                    }
                }
            }

            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                int cd = dist[c.x, c.y, c.z];
                if (cd >= overhangLimit) continue;
                for (int i = 0; i < Neighbors.Length; i++)
                {
                    var n = c + Neighbors[i];
                    if (n.x < 0 || n.y < 0 || n.z < 0 || n.x >= w || n.y >= h || n.z >= d) continue;
                    if (!present[n.x, n.y, n.z] || dist[n.x, n.y, n.z] >= 0) continue;
                    dist[n.x, n.y, n.z] = cd + 1;
                    queue.Enqueue(n);
                }
            }

            var result = new List<Vector3Int>();
            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < d; z++)
                {
                    for (int y = 0; y < h; y++)
                    {
                        if (present[x, y, z] && dist[x, y, z] < 0) result.Add(new Vector3Int(x, y, z));
                    }
                }
            }
            return result;
        }
    }
}
