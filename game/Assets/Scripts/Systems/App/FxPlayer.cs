using System;
using System.Collections.Generic;
using Game.Gameplay;
using Game.Systems;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.App
{
    [Serializable]
    public sealed class FxLayer
    {
        public string material = "";
        public string mesh = "";
        public string mode = "billboard";
        public int count = 1;
        public float[] speed = { 0f, 0f };
        public float cone = 180f;
        public float[] size = { 0.1f, 0.1f };
        public float[] life = { 0.5f, 0.5f };
        public float gravity;
        public float grow = 1f;
        public float bright = 1f;
        public float alpha = 1f;
        public float delay;
        public float spread;
        public bool faceNormal;
        public bool toBag;
        public int minTier;
        public float avoidCamera;
        public string colorName = "";
        public float[] colorValue;
    }

    [Serializable]
    public sealed class FxRecipe
    {
        public string id;
        public float repeat;
        public float[] tierScale;
        public List<FxLayer> layers = new List<FxLayer>();
        public FxPulse screen;
        public FxPulse spill;
    }

    public sealed class FxPulse
    {
        public float amount;
        public float seconds;
        public float[] color;
        public string colorName;
    }

    public sealed class FxPlayer : MonoBehaviour
    {
        public const string Resource = "Fx/recipes";
        public const int MaxParticles = 1500;
        public const int MaxSystems = 48;
        public static readonly Vector3 BagLocal = new Vector3(0.32f, -0.26f, 0.6f);

        readonly Dictionary<string, FxRecipe> recipes = new Dictionary<string, FxRecipe>();
        readonly Dictionary<string, ParticleSystem> systems = new Dictionary<string, ParticleSystem>();
        readonly List<Pending> pending = new List<Pending>();
        readonly Dictionary<string, float> lastRepeat = new Dictionary<string, float>();
        readonly List<(ParticleSystem system, float distance)> avoiders = new List<(ParticleSystem, float)>();
        ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[256];
        public int AvoidSkipped { get; private set; }
        public int AvoidKilled { get; private set; }
        Mesh quad;
        Transform bagSpace;

        public int RecipeCount => recipes.Count;
        public int SystemCount => systems.Count;
        public int PlayCount { get; private set; }
        public string LastPlayed { get; private set; } = "";
        public static FxPlayer Instance { get; private set; }

        struct Pending
        {
            public float at;
            public FxLayer layer;
            public Vector3 point;
            public Vector3 normal;
            public Color rock;
            public Color mineral;
            public Color next;
            public float scale;
            public float tier;
        }

        public static FxPlayer Create(Transform parent)
        {
            var go = new GameObject("FxPlayer");
            go.transform.SetParent(parent, false);
            return go.AddComponent<FxPlayer>();
        }

        void Awake()
        {
            Instance = this;
            Load();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool Has(string id)
        {
            return id != null && recipes.ContainsKey(id);
        }

        public float RepeatOf(string id)
        {
            return recipes.TryGetValue(id, out var r) ? r.repeat : 0f;
        }

        public void Load()
        {
            recipes.Clear();
            var asset = Resources.Load<TextAsset>(Resource);
            if (asset == null)
            {
                Debug.Log("[FxPlayer] no recipes");
                return;
            }
            try
            {
                var root = MiniJson.Parse(asset.text) as Dictionary<string, object>;
                if (root != null && root.TryGetValue("effects", out var list) && list is List<object> effects)
                {
                    foreach (var item in effects)
                    {
                        var recipe = ParseRecipe(item as Dictionary<string, object>);
                        if (recipe != null && !string.IsNullOrEmpty(recipe.id)) recipes[recipe.id] = recipe;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[FxPlayer] bad recipes: " + e.Message);
            }
            Debug.Log($"[FxPlayer] recipes {recipes.Count}");
        }

        static FxPulse ParsePulse(Dictionary<string, object> d, string key, string amountKey)
        {
            if (!d.TryGetValue(key, out var v) || !(v is Dictionary<string, object> p)) return null;
            var pulse = new FxPulse { amount = Num(p, amountKey, 0f), seconds = Mathf.Max(0.05f, Num(p, "seconds", 0.5f)) };
            if (p.TryGetValue("color", out var c))
            {
                if (c is string name) pulse.colorName = name;
                else pulse.color = Nums(p, "color");
            }
            return pulse;
        }

        static Color PulseColor(FxPulse pulse, Color rock, Color mineral, Color next)
        {
            switch (pulse.colorName)
            {
                case "zoneNext": return next;
                case "rock": return rock;
                case "mineral": return mineral;
            }
            if (pulse.color != null && pulse.color.Length >= 3) return new Color(pulse.color[0], pulse.color[1], pulse.color[2], 1f);
            return Color.white;
        }

        static FxRecipe ParseRecipe(Dictionary<string, object> d)
        {
            if (d == null) return null;
            var recipe = new FxRecipe { id = Str(d, "id"), repeat = Num(d, "repeat", 0f), tierScale = Nums(d, "tierScale") };
            recipe.screen = ParsePulse(d, "screen", "exposure");
            recipe.spill = ParsePulse(d, "spill", "power");
            if (d.TryGetValue("layers", out var layers) && layers is List<object> list)
            {
                foreach (var item in list)
                {
                    if (!(item is Dictionary<string, object> l)) continue;
                    var layer = new FxLayer
                    {
                        material = Str(l, "material"),
                        mesh = Str(l, "mesh"),
                        mode = Str(l, "mode", "billboard"),
                        count = Mathf.Max(0, Mathf.RoundToInt(Num(l, "count", 1f))),
                        speed = Nums(l, "speed") ?? new[] { 0f, 0f },
                        cone = Num(l, "cone", 180f),
                        size = Nums(l, "size") ?? new[] { 0.1f, 0.1f },
                        life = Nums(l, "life") ?? new[] { 0.5f, 0.5f },
                        gravity = Num(l, "gravity", 0f),
                        grow = Num(l, "grow", 1f),
                        bright = Num(l, "bright", 1f),
                        alpha = Num(l, "alpha", 1f),
                        delay = Num(l, "delay", 0f),
                        spread = Num(l, "spread", 0f),
                        faceNormal = Bool(l, "faceNormal"),
                        toBag = Bool(l, "toBag"),
                        minTier = Mathf.RoundToInt(Num(l, "minTier", 0f)),
                        avoidCamera = Num(l, "avoidCamera", 0f),
                    };
                    if (l.TryGetValue("color", out var c))
                    {
                        if (c is string s) layer.colorName = s;
                        else layer.colorValue = Nums(l, "color");
                    }
                    recipe.layers.Add(layer);
                }
            }
            return recipe;
        }

        static string Str(Dictionary<string, object> d, string key, string fallback = "")
        {
            return d.TryGetValue(key, out var v) && v is string s ? s : fallback;
        }

        static float Num(Dictionary<string, object> d, string key, float fallback)
        {
            return d.TryGetValue(key, out var v) && v is double n ? (float)n : fallback;
        }

        static bool Bool(Dictionary<string, object> d, string key)
        {
            return d.TryGetValue(key, out var v) && v is bool b && b;
        }

        static float[] Nums(Dictionary<string, object> d, string key)
        {
            if (!d.TryGetValue(key, out var v) || !(v is List<object> list)) return null;
            var result = new float[list.Count];
            for (var i = 0; i < list.Count; i++) result[i] = list[i] is double n ? (float)n : 0f;
            return result;
        }

        public void ClearAll()
        {
            foreach (var ps in systems.Values) if (ps != null) ps.Clear(true);
        }

        public bool PlayRepeating(string id, Vector3 point, Vector3 normal, Color rock, Color mineral, float scale = 1f)
        {
            var repeat = RepeatOf(id);
            lastRepeat.TryGetValue(id, out var last);
            if (Time.time - last < repeat) return false;
            lastRepeat[id] = Time.time;
            return Play(id, point, normal, rock, mineral, scale);
        }

        public bool Play(string id, Vector3 point, Vector3 normal, Color rock, Color mineral, float scale = 1f, int tier = 1, Color? next = null, float pulse = 1f)
        {
            if (!recipes.TryGetValue(id, out var recipe)) return false;
            if (normal.sqrMagnitude < 0.0001f) normal = Vector3.up;
            normal.Normalize();
            var tierFactor = 1f;
            if (recipe.tierScale != null && recipe.tierScale.Length > 0) tierFactor = recipe.tierScale[Mathf.Clamp(tier - 1, 0, recipe.tierScale.Length - 1)];
            var zone = next ?? Color.white;
            foreach (var layer in recipe.layers)
            {
                if (layer.minTier > 0 && tier < layer.minTier) continue;
                var p = new Pending { at = Time.time + layer.delay, layer = layer, point = point, normal = normal, rock = rock, mineral = mineral, next = zone, scale = scale, tier = tierFactor };
                if (layer.delay <= 0f) Emit(p);
                else pending.Add(p);
            }
            if (recipe.screen != null && recipe.screen.amount != 0f) FxSignals.Screen(recipe.screen.amount * tierFactor * pulse, recipe.screen.seconds, PulseColor(recipe.screen, rock, mineral, zone));
            if (recipe.spill != null && recipe.spill.amount != 0f) FxSignals.Spill(recipe.spill.amount * tierFactor * pulse, recipe.spill.seconds, PulseColor(recipe.spill, rock, mineral, zone));
            PlayCount++;
            LastPlayed = id;
            return true;
        }

        void LateUpdate()
        {
            if (avoiders.Count == 0) return;
            var main = Camera.main;
            if (main == null) return;
            var eye = main.transform.position;
            foreach (var (system, distance) in avoiders)
            {
                var alive = system.particleCount;
                if (alive == 0) continue;
                if (buffer.Length < alive) buffer = new ParticleSystem.Particle[Mathf.NextPowerOfTwo(alive)];
                var n = system.GetParticles(buffer, alive);
                var d2 = distance * distance;
                var changed = false;
                for (var i = 0; i < n; i++)
                {
                    if ((buffer[i].position - eye).sqrMagnitude >= d2) continue;
                    buffer[i].remainingLifetime = 0f;
                    AvoidKilled++;
                    changed = true;
                }
                if (changed) system.SetParticles(buffer, n);
            }
        }

        void Update()
        {
            for (var i = pending.Count - 1; i >= 0; i--)
            {
                if (Time.time < pending[i].at) continue;
                var p = pending[i];
                pending.RemoveAt(i);
                Emit(p);
            }
        }

        void Emit(Pending p)
        {
            var layer = p.layer;
            var system = SystemFor(layer, p.tier);
            if (system == null) return;
            var color = ColorFor(layer, p.rock, p.mineral, p.next);
            color.a *= layer.alpha;
            var count = Mathf.Max(layer.count > 0 ? 1 : 0, Mathf.RoundToInt(layer.count * Mathf.Sqrt(p.scale) * p.tier));
            var faceRotation = Quaternion.LookRotation(p.normal).eulerAngles;
            Transform cam = null;
            if (layer.toBag)
            {
                var main = Camera.main;
                if (main == null) return;
                cam = main.transform;
            }
            var viewer = Camera.main;
            var eye = viewer != null ? viewer.transform.position : Vector3.positiveInfinity;
            var avoid2 = layer.avoidCamera * layer.avoidCamera;
            for (var i = 0; i < count; i++)
            {
                var size = Range(layer.size) * p.scale * (layer.toBag ? Mathf.Sqrt(p.tier) : 1f);
                var life = Mathf.Max(0.02f, Range(layer.life));
                var speed = Range(layer.speed) * Mathf.Sqrt(p.scale);
                var position = p.point + (layer.spread > 0f ? UnityEngine.Random.insideUnitSphere * layer.spread * p.scale : Vector3.zero);
                var dir = Cone(p.normal, layer.cone);
                var velocity = dir * speed;
                if (cam != null)
                {
                    var localStart = cam.InverseTransformPoint(position);
                    var toBag = (BagLocal - localStart) / life;
                    velocity = toBag + cam.InverseTransformDirection(dir) * speed * 0.3f;
                    position = localStart;
                }
                var e = new ParticleSystem.EmitParams
                {
                    position = position,
                    velocity = velocity,
                    startSize = size,
                    startLifetime = life,
                    startColor = color,
                };
                if (avoid2 > 0f && cam == null && (position - eye).sqrMagnitude < avoid2)
                {
                    AvoidSkipped++;
                    continue;
                }
                if (layer.faceNormal) e.rotation3D = faceRotation;
                else if (layer.mode == "mesh") e.rotation3D = UnityEngine.Random.insideUnitSphere * 180f;
                system.Emit(e, 1);
            }
        }

        static float Range(float[] v)
        {
            if (v == null || v.Length == 0) return 0f;
            return v.Length == 1 ? v[0] : UnityEngine.Random.Range(v[0], v[1]);
        }

        static Vector3 Cone(Vector3 normal, float cone)
        {
            if (cone >= 179f) return UnityEngine.Random.onUnitSphere;
            var angle = UnityEngine.Random.Range(0f, cone * 0.5f);
            var spin = UnityEngine.Random.Range(0f, 360f);
            var tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var axis = Quaternion.AngleAxis(spin, normal) * tangent;
            return Quaternion.AngleAxis(angle, axis) * normal;
        }

        static Color ColorFor(FxLayer layer, Color rock, Color mineral, Color next)
        {
            if (layer.colorValue != null && layer.colorValue.Length >= 3)
            {
                return new Color(layer.colorValue[0], layer.colorValue[1], layer.colorValue[2], layer.colorValue.Length > 3 ? layer.colorValue[3] : 1f);
            }
            switch (layer.colorName)
            {
                case "rock": return rock;
                case "mineral": return mineral;
                case "zoneNext": return next;
                default: return Color.white;
            }
        }

        ParticleSystem SystemFor(FxLayer layer, float tierFactor)
        {
            var bright = layer.bright * (layer.toBag ? tierFactor : 1f);
            var key = $"{layer.material}|{layer.mesh}|{layer.mode}|{layer.grow:0.##}|{layer.gravity:0.##}|{bright:0.##}|{layer.faceNormal}|{layer.toBag}|{layer.avoidCamera:0.##}";
            if (systems.TryGetValue(key, out var existing)) return existing;
            if (systems.Count >= MaxSystems) return null;
            var go = new GameObject("Fx_" + key);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = MaxParticles;
            main.gravityModifier = layer.toBag ? 0f : layer.gravity;
            main.startSpeed = 0f;
            main.startRotation3D = layer.faceNormal || layer.mode == "mesh";
            if (layer.toBag)
            {
                if (bagSpace == null && Camera.main != null) bagSpace = Camera.main.transform;
                main.simulationSpace = ParticleSystemSimulationSpace.Custom;
                main.customSimulationSpace = bagSpace;
            }
            else
            {
                main.simulationSpace = ParticleSystemSimulationSpace.World;
            }
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            if (layer.mode == "mesh") sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)));
            else sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, Mathf.Max(0.01f, layer.grow))));
            if (layer.mode != "mesh")
            {
                var fade = ps.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
                fade.color = gradient;
            }
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.alignment = ParticleSystemRenderSpace.World;
            if (layer.mode == "mesh")
            {
                var mesh = !string.IsNullOrEmpty(layer.mesh) ? Resources.Load<Mesh>("Fx/" + layer.mesh) : null;
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = mesh != null ? mesh : Graybox.Cube;
                renderer.sharedMaterial = Graybox.Get(Color.white);
            }
            else
            {
                var source = Resources.Load<Material>("Fx/" + layer.material);
                Material material = null;
                if (source != null)
                {
                    material = new Material(source);
                    if (material.HasProperty("_Boost")) material.SetFloat("_Boost", material.GetFloat("_Boost") * bright);
                }
                renderer.sharedMaterial = material;
                if (layer.faceNormal)
                {
                    renderer.renderMode = ParticleSystemRenderMode.Mesh;
                    renderer.mesh = Quad();
                    renderer.alignment = ParticleSystemRenderSpace.World;
                }
                else if (layer.mode == "stretch")
                {
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.velocityScale = 0.05f;
                    renderer.lengthScale = 2f;
                }
                else
                {
                    renderer.renderMode = ParticleSystemRenderMode.Billboard;
                }
            }
            ps.Play();
            systems[key] = ps;
            if (layer.avoidCamera > 0f && !layer.toBag) avoiders.Add((ps, layer.avoidCamera));
            return ps;
        }

        Mesh Quad()
        {
            if (quad != null) return quad;
            quad = new Mesh { name = "FxQuad" };
            quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            quad.RecalculateNormals();
            quad.RecalculateBounds();
            return quad;
        }
    }
}
