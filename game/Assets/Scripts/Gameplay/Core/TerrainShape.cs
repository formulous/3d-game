using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class TerrainShape
    {
        public struct Pad
        {
            public float x;
            public float z;
            public float radius;
            public float y;
        }

        readonly WorldDef def;
        readonly List<Pad> pads = new List<Pad>();
        readonly float ox;
        readonly float oz;

        public float CanyonY { get; }
        public Vector3 PlugCenter { get; }
        public IReadOnlyList<Pad> Pads => pads;

        public TerrainShape(WorldDef def, MineDef[] mines)
        {
            this.def = def;
            var rng = new System.Random(def.seed);
            ox = (float)rng.NextDouble() * 500f;
            oz = (float)rng.NextDouble() * 500f;
            AddPad(def.village.x, def.village.z, def.villageRadius);
            if (mines != null)
            {
                foreach (var mine in mines) AddPad(mine.entrance.x, mine.entrance.z, 9f);
            }
            float pz = RidgeZ(def.passX);
            CanyonY = Base(def.passX, pz);
            PlugCenter = new Vector3(def.passX, CanyonY, pz);
        }

        void AddPad(float x, float z, float radius)
        {
            pads.Add(new Pad { x = x, z = z, radius = radius, y = Base(x, z) });
        }

        public float RiverZ(float x)
        {
            return def.riverZ + def.riverAmp * Mathf.Sin(x / Mathf.Max(1f, def.riverWave));
        }

        public float RidgeZ(float x)
        {
            return def.ridgeZ + def.ridgeAmp * Mathf.Sin(x / Mathf.Max(1f, def.ridgeWave) + 1.3f);
        }

        public float Base(float x, float z)
        {
            float s = Mathf.Max(1f, def.hillScale);
            float n1 = Mathf.PerlinNoise((x + ox) / s + 100f, (z + oz) / s + 100f);
            float n2 = Mathf.PerlinNoise((x + ox) / (s * 0.37f) + 300f, (z + oz) / (s * 0.37f) + 300f);
            return def.waterLevel + 3f + def.hillHeight * (n1 * 0.75f + n2 * 0.35f);
        }

        public float PadHeight(float x, float z)
        {
            float h = Base(x, z);
            for (int i = 0; i < pads.Count; i++)
            {
                var pad = pads[i];
                float dx = x - pad.x;
                float dz = z - pad.z;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                if (dist >= pad.radius + 10f) continue;
                h = Mathf.Lerp(h, pad.y, 1f - Smooth(pad.radius, pad.radius + 10f, dist));
            }
            return h;
        }

        public float RidgeMask(float x, float z)
        {
            float d = Mathf.Abs(z - RidgeZ(x));
            return 1f - Smooth(def.ridgeHalfWidth, def.ridgeHalfWidth + 5f, d);
        }

        public float PassMask(float x)
        {
            return 1f - Smooth(def.passHalfWidth, def.passHalfWidth + 4f, Mathf.Abs(x - def.passX));
        }

        public bool InRiver(float x, float z)
        {
            return Mathf.Abs(z - RiverZ(x)) < def.riverWidth * 0.5f + 2f;
        }

        public float HeightAt(float x, float z)
        {
            float h = PadHeight(x, z);

            float riverDist = Mathf.Abs(z - RiverZ(x));
            float river = 1f - Smooth(def.riverWidth * 0.5f, def.riverWidth * 0.5f + 8f, riverDist);
            h = Mathf.Lerp(h, def.waterLevel - 1.1f, river);

            float ridgeDist = Mathf.Abs(z - RidgeZ(x));
            float pass = PassMask(x);
            float wide = 1f - Smooth(def.ridgeHalfWidth + 6f, def.ridgeHalfWidth + 14f, ridgeDist);
            h = Mathf.Lerp(h, CanyonY, wide * pass);
            h += def.ridgeHeight * RidgeMask(x, z) * (1f - pass);

            float r = Mathf.Sqrt(x * x + z * z);
            h += def.borderHeight * Smooth(def.radius - 18f, def.radius - 6f, r);
            return h;
        }

        public static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        public Vector3 NormalAt(float x, float z)
        {
            const float e = 0.75f;
            float dx = HeightAt(x + e, z) - HeightAt(x - e, z);
            float dz = HeightAt(x, z + e) - HeightAt(x, z - e);
            return new Vector3(-dx, 2f * e, -dz).normalized;
        }

        public bool NorthOfRidge(float x, float z)
        {
            return z > RidgeZ(x);
        }
    }
}
