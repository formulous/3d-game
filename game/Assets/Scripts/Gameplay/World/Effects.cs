using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Gameplay
{
    public sealed class Effects
    {
        readonly ParticleSystem heavy;
        readonly ParticleSystem light;
        readonly FeelDef feel;

        public Effects(Transform parent, FeelDef feel)
        {
            this.feel = feel;
            heavy = Create("Chips", parent, 1.6f);
            light = Create("Dust", parent, -0.04f);
        }

        static ParticleSystem Create(string name, Transform parent, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 3000;
            main.gravityModifier = gravity;
            main.startSpeed = 0f;
            main.startRotation3D = true;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Graybox.Cube;
            renderer.sharedMaterial = Graybox.Get(Color.white);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.alignment = ParticleSystemRenderSpace.World;
            ps.Play();
            return ps;
        }

        public void Chips(Vector3 point, Vector3 normal, Color color, int count)
        {
            Burst(heavy, point, normal, color, count, feel.chipSpeed, 0.05f, 0.13f, 0.35f, 0.7f, 0.08f);
        }

        public void Sparks(Vector3 point, Vector3 normal, int count)
        {
            Burst(heavy, point, normal, new Color(1f, 0.97f, 0.85f), count, feel.chipSpeed * 2.2f, 0.03f, 0.075f, 0.14f, 0.32f, 0.03f);
        }

        public void Dust(Vector3 point, Color color, int count, float spread)
        {
            var tint = Color.Lerp(color, Color.white, 0.35f);
            for (int i = 0; i < count; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = point + Random.insideUnitSphere * spread,
                    velocity = Random.insideUnitSphere * 0.9f + Vector3.up * 0.25f,
                    startSize = Random.Range(0.14f, 0.3f),
                    startLifetime = Random.Range(0.6f, 1.3f),
                    startColor = tint,
                    rotation3D = Random.insideUnitSphere * 180f
                };
                light.Emit(p, 1);
            }
        }

        void Burst(ParticleSystem ps, Vector3 point, Vector3 normal, Color color, int count, float speed, float sizeMin, float sizeMax, float lifeMin, float lifeMax, float spread)
        {
            for (int i = 0; i < count; i++)
            {
                var dir = (normal * 0.9f + Random.insideUnitSphere).normalized;
                var p = new ParticleSystem.EmitParams
                {
                    position = point + Random.insideUnitSphere * spread,
                    velocity = dir * speed * Random.Range(0.35f, 1f),
                    startSize = Random.Range(sizeMin, sizeMax),
                    startLifetime = Random.Range(lifeMin, lifeMax),
                    startColor = color,
                    rotation3D = Random.insideUnitSphere * 180f
                };
                ps.Emit(p, 1);
            }
        }
    }
}
