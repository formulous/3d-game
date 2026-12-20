using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Gameplay
{
    public sealed class Effects
    {
        readonly ParticleSystem heavy;
        readonly ParticleSystem light;
        readonly ParticleSystem spark;
        readonly FeelDef feel;

        public Effects(Transform parent, FeelDef feel)
        {
            this.feel = feel;
            heavy = Create("Chips", parent, 1.6f, 0);
            light = Create("Dust", parent, -0.04f, 1);
            spark = Create("Sparks", parent, 0.9f, 2);
        }

        static ParticleSystem Create(string name, Transform parent, float gravity, int kind)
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
            var chip = Resources.Load<Mesh>("Fx/chip");
            var dustMaterial = Resources.Load<Material>("Fx/mat_dust");
            var sparkMaterial = Resources.Load<Material>("Fx/mat_spark");
            if (kind == 1 && dustMaterial != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.sharedMaterial = dustMaterial;
                main.startRotation3D = false;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.3f, 1f), new Keyframe(1f, 1.5f)));
                var fade = ps.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0.35f, 0.4f), new GradientAlphaKey(0f, 1f) });
                fade.color = gradient;
            }
            else if (kind == 2 && sparkMaterial != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.06f;
                renderer.lengthScale = 1.5f;
                renderer.sharedMaterial = sparkMaterial;
                main.startRotation3D = false;
            }
            else
            {
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = chip != null ? chip : Graybox.Cube;
                renderer.sharedMaterial = Graybox.Get(Color.white);
            }
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.alignment = ParticleSystemRenderSpace.World;
            ps.Play();
            return ps;
        }

        int burstFrame = -1;
        int burstsThisFrame;

        bool Crowded()
        {
            if (Time.frameCount != burstFrame)
            {
                burstFrame = Time.frameCount;
                burstsThisFrame = 0;
            }
            burstsThisFrame++;
            return burstsThisFrame > 4;
        }

        public void Chips(Vector3 point, Vector3 normal, Color color, int count)
        {
            if (Crowded())
            {
                Burst(heavy, point, normal, color, Mathf.Max(1, count / 4), feel.chipSpeed, 0.04f, 0.09f, 0.3f, 0.6f, 0.08f);
                return;
            }
            Burst(heavy, point, normal, color, count, feel.chipSpeed, 0.05f, 0.13f, 0.35f, 0.7f, 0.08f);
        }

        public void Sparks(Vector3 point, Vector3 normal, int count)
        {
            Burst(spark, point, normal, new Color(1f, 0.85f, 0.5f), count, feel.chipSpeed * 2.6f, 0.03f, 0.07f, 0.14f, 0.34f, 0.03f);
        }

        public void SmallSparks(Vector3 point, Vector3 normal, int count)
        {
            Burst(spark, point, normal, new Color(1f, 0.85f, 0.5f), count, feel.chipSpeed * 1.2f, 0.015f, 0.03f, 0.12f, 0.26f, 0.03f);
        }

        public void Pickup(Vector3 point, Color color)
        {
            var tint = Color.Lerp(color, Color.white, 0.3f);
            Burst(spark, point, Vector3.up, tint, 5, feel.chipSpeed * 0.9f, 0.025f, 0.05f, 0.18f, 0.35f, 0.12f);
        }

        public void Dust(Vector3 point, Color color, int count, float spread)
        {
            var tint = Color.Lerp(color, Color.white, 0.35f);
            bool crowded = Crowded();
            if (crowded) count = Mathf.Max(1, count / 4);
            for (int i = 0; i < count; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = point + Random.insideUnitSphere * spread,
                    velocity = Random.insideUnitSphere * 0.9f + Vector3.up * 0.25f,
                    startSize = crowded ? Random.Range(0.2f, 0.4f) : Random.Range(0.3f, 0.8f),
                    startLifetime = Random.Range(0.8f, 1.4f),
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
