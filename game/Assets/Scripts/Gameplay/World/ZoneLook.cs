using System;
using UnityEngine;

namespace Game.Gameplay
{
    [Serializable]
    public sealed class ZoneLight
    {
        public float[] lampColor;
        public float lampIntensity = 1f;
        public float ambient = 0.04f;
        public float[] ambientSky;
        public float[] ambientGround;
        public float[] spaceColor;
        public float spaceIntensity;
        public float[] fogColor;
        public float fogDensity;
        public float[] shaftColor;
        public float shaftIntensity;
    }

    [Serializable]
    public sealed class ZoneLookEntry
    {
        public string id;
        public ZoneLight light;
    }

    [Serializable]
    public sealed class ZoneLookFile
    {
        public float blendSeconds = 1.5f;
        public ZoneLookEntry[] zones;
    }

    public sealed class ZoneLook
    {
        static readonly int LampColorId = Shader.PropertyToID("_UgLampColor");
        static readonly int CavernColorId = Shader.PropertyToID("_UgCavernColor");
        static readonly int SkyId = Shader.PropertyToID("_LookAmbientSky");
        static readonly int GroundId = Shader.PropertyToID("_LookAmbientGround");
        static readonly int FogId = Shader.PropertyToID("_LookFog");
        static readonly int ShaftId = Shader.PropertyToID("_LookShaft");

        readonly ZoneLookFile file;
        Vector4 lamp;
        Vector4 sky;
        Vector4 ground;
        Vector4 space;
        Vector4 fog;
        Vector4 shaft;
        bool started;

        public bool Loaded => file != null && file.zones != null && file.zones.Length > 0;
        public float FogDensity => fog.w;

        public ZoneLook()
        {
            var text = Resources.Load<TextAsset>("Look/zones");
            if (text == null) return;
            try
            {
                file = JsonUtility.FromJson<ZoneLookFile>(text.text);
            }
            catch (Exception)
            {
                file = null;
            }
        }

        static Vector4 Rgb(float[] c, float scale, float a)
        {
            if (c == null || c.Length < 3) return new Vector4(scale, scale, scale, a);
            return new Vector4(c[0] * scale, c[1] * scale, c[2] * scale, a);
        }

        ZoneLight Find(string id)
        {
            ZoneLight fallback = null;
            foreach (var zone in file.zones)
            {
                if (zone == null || zone.light == null) continue;
                if (zone.id == id) return zone.light;
                if (zone.id == "default" || fallback == null) fallback = zone.light;
            }
            return fallback;
        }

        public void Tick(string zoneId, float dt, float dim)
        {
            if (!Loaded) return;
            var light = Find(zoneId);
            if (light == null) return;
            float t = started ? 1f - Mathf.Exp(-3f * dt / Mathf.Max(0.05f, file.blendSeconds)) : 1f;
            started = true;
            lamp = Vector4.Lerp(lamp, Rgb(light.lampColor, light.lampIntensity, light.ambient), t);
            sky = Vector4.Lerp(sky, Rgb(light.ambientSky, 1f, 1f), t);
            ground = Vector4.Lerp(ground, Rgb(light.ambientGround, 1f, 1f), t);
            space = Vector4.Lerp(space, Rgb(light.spaceColor, light.spaceIntensity, 1f), t);
            fog = Vector4.Lerp(fog, Rgb(light.fogColor, 1f, light.fogDensity), t);
            shaft = Vector4.Lerp(shaft, Rgb(light.shaftColor, 1f, light.shaftIntensity), t);
            Shader.SetGlobalVector(LampColorId, new Vector4(lamp.x * dim, lamp.y * dim, lamp.z * dim, lamp.w));
            Shader.SetGlobalVector(SkyId, sky);
            Shader.SetGlobalVector(GroundId, ground);
            Shader.SetGlobalVector(CavernColorId, space);
            Shader.SetGlobalVector(FogId, fog);
            Shader.SetGlobalVector(ShaftId, shaft);
        }

        public static void Reset()
        {
            Shader.SetGlobalVector(SkyId, Vector4.zero);
            Shader.SetGlobalVector(GroundId, Vector4.zero);
            Shader.SetGlobalVector(FogId, Vector4.zero);
            Shader.SetGlobalVector(ShaftId, Vector4.zero);
        }
    }
}
