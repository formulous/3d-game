using System;
using UnityEngine;

namespace Game.Systems.Audio
{
    public enum SfxKind
    {
        Hit,
        Bounce,
        Break,
        Collapse,
        Pickup,
        Sell,
        Buy,
        Area,
        Record,
        Return,
        Land,
        Ending,
        UiClick,
    }

    public static class SfxSynth
    {
        public const int Rate = 44100;

        public static AudioClip Create(SfxKind kind, int variant = 0)
        {
            var random = new System.Random(((int)kind + 1) * 7919 + variant * 104729);
            float[] data;
            switch (kind)
            {
                case SfxKind.Hit: data = Hit(random); break;
                case SfxKind.Bounce: data = Bounce(random); break;
                case SfxKind.Break: data = Break(random); break;
                case SfxKind.Collapse: data = Collapse(random); break;
                case SfxKind.Pickup: data = Pickup(variant); break;
                case SfxKind.Sell: data = Sell(); break;
                case SfxKind.Buy: data = Buy(); break;
                case SfxKind.Area: data = Area(); break;
                case SfxKind.Record: data = Record(); break;
                case SfxKind.Return: data = Return(random); break;
                case SfxKind.Land: data = Land(random); break;
                case SfxKind.Ending: data = Ending(); break;
                default: data = Click(); break;
            }
            Normalize(data, 0.85f);
            var clip = AudioClip.Create($"sfx_{kind}_{variant}", data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float[] Buffer(float seconds)
        {
            return new float[Mathf.Max(1, Mathf.CeilToInt(seconds * Rate))];
        }

        static float Noise(System.Random random)
        {
            return (float)(random.NextDouble() * 2.0 - 1.0);
        }

        static float Env(float t, float attack, float decay)
        {
            if (t < attack) return t / attack;
            return Mathf.Exp(-(t - attack) / decay);
        }

        static float Tone(float t, float freq)
        {
            return Mathf.Sin(2f * Mathf.PI * freq * t);
        }

        static void LowPass(float[] data, float cutoff)
        {
            var rc = 1f / (2f * Mathf.PI * cutoff);
            var dt = 1f / Rate;
            var a = dt / (rc + dt);
            var y = 0f;
            for (var i = 0; i < data.Length; i++)
            {
                y += a * (data[i] - y);
                data[i] = y;
            }
        }

        static void Normalize(float[] data, float peak)
        {
            var max = 0f;
            foreach (var v in data) max = Mathf.Max(max, Mathf.Abs(v));
            if (max <= 0f) return;
            var k = peak / max;
            for (var i = 0; i < data.Length; i++) data[i] *= k;
        }

        static float[] Hit(System.Random random)
        {
            var data = Buffer(0.16f);
            var body = 160f + (float)random.NextDouble() * 40f;
            for (var i = 0; i < data.Length; i++)
            {
                var t = (float)i / Rate;
                var click = Noise(random) * Env(t, 0.001f, 0.012f);
                var thump = Tone(t, body * (1f - t * 1.5f)) * Env(t, 0.002f, 0.05f);
                data[i] = click * 0.8f + thump;
            }
            LowPass(data, 3200f);
            return data;
        }

        static float[] Bounce(System.Random random)
        {
            var data = Buffer(0.35f);
            for (var i = 0; i < data.Length; i++)
            {
                var t = (float)i / Rate;
                var ring = (Tone(t, 1480f) + 0.6f * Tone(t, 2210f) + 0.3f * Tone(t, 3390f)) * Env(t, 0.001f, 0.09f);
                var click = Noise(random) * Env(t, 0.0005f, 0.004f);
                data[i] = ring * 0.5f + click * 0.6f;
            }
            return data;
        }

        static float[] Break(System.Random random)
        {
            var data = Buffer(0.45f);
            for (var i = 0; i < data.Length; i++)
            {
                var t = (float)i / Rate;
                var crack = Noise(random) * Env(t, 0.001f, 0.06f);
                var grains = (random.NextDouble() < 0.02 * Mathf.Exp(-t * 8f) ? Noise(random) * 2f : 0f);
                var low = Tone(t, 90f) * Env(t, 0.003f, 0.08f);
                data[i] = crack + grains + low * 0.9f;
            }
            LowPass(data, 2400f);
            return data;
        }

        static float[] Collapse(System.Random random)
        {
            var data = Buffer(1.6f);
            for (var i = 0; i < data.Length; i++)
            {
                var t = (float)i / Rate;
                var rumble = Noise(random) * Env(t, 0.05f, 0.5f);
                var knocks = random.NextDouble() < 0.004 * Mathf.Exp(-t * 2f) ? Noise(random) * 3f : 0f;
                data[i] = rumble + knocks;
            }
            LowPass(data, 420f);
            return data;
        }

        static float[] Pickup(int variant)
        {
            var data = Buffer(0.14f);
            var f0 = 880f * Mathf.Pow(2f, (variant % 5) / 12f);
            for (var i = 0; i < data.Length; i++)
            {
                var t = (float)i / Rate;
                data[i] = Tone(t, f0 * (1f + t * 3f)) * Env(t, 0.004f, 0.04f);
            }
            return data;
        }

        static float[] Notes(float[] freqs, float step, float decay, float tail)
        {
            var data = Buffer(step * freqs.Length + tail);
            for (var n = 0; n < freqs.Length; n++)
            {
                var start = Mathf.FloorToInt(n * step * Rate);
                for (var i = start; i < data.Length; i++)
                {
                    var t = (float)(i - start) / Rate;
                    data[i] += (Tone(t, freqs[n]) + 0.3f * Tone(t, freqs[n] * 2f)) * Env(t, 0.005f, decay);
                }
            }
            return data;
        }

        static float[] Sell()
        {
            return Notes(new[] { 1318.5f, 1975.5f }, 0.07f, 0.12f, 0.3f);
        }

        static float[] Buy()
        {
            return Notes(new[] { 523.3f, 659.3f, 784f, 1046.5f }, 0.075f, 0.18f, 0.45f);
        }

        static float[] Record()
        {
            return Notes(new[] { 784f, 1174.7f }, 0.11f, 0.22f, 0.5f);
        }

        static float[] Area()
        {
            var data = Buffer(2.6f);
            var chord = new[] { 220f, 277.2f, 329.6f, 440f };
            for (var i = 0; i < data.Length; i++)
            {
                var t = (float)i / Rate;
                var env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 2.6f));
                var v = 0f;
                foreach (var f in chord) v += Tone(t, f) + 0.2f * Tone(t, f * 2.003f);
                data[i] = v * env * env;
            }
            return data;
        }

        static float[] Ending()
        {
            var freqs = new[] { 261.6f, 329.6f, 392f, 523.3f, 659.3f, 784f, 1046.5f };
            var data = Notes(freqs, 0.22f, 1.2f, 3f);
            var pad = Buffer(data.Length / (float)Rate);
            for (var i = 0; i < pad.Length; i++)
            {
                var t = (float)i / Rate;
                var env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / (pad.Length / (float)Rate)));
                pad[i] = (Tone(t, 130.8f) + Tone(t, 196f) * 0.7f) * env * 0.6f;
            }
            for (var i = 0; i < data.Length; i++) data[i] += pad[i];
            return data;
        }

        static float[] Return(System.Random random)
        {
            var data = Buffer(0.7f);
            for (var i = 0; i < data.Length; i++)
            {
                var t = (float)i / Rate;
                var env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.7f));
                data[i] = (Noise(random) * 0.5f + Tone(t, 300f + t * 900f) * 0.5f) * env;
            }
            LowPass(data, 1800f);
            return data;
        }

        static float[] Land(System.Random random)
        {
            var data = Buffer(0.3f);
            for (var i = 0; i < data.Length; i++)
            {
                var t = (float)i / Rate;
                data[i] = (Noise(random) * 0.6f + Tone(t, 70f)) * Env(t, 0.002f, 0.07f);
            }
            LowPass(data, 900f);
            return data;
        }

        static float[] Click()
        {
            var data = Buffer(0.05f);
            for (var i = 0; i < data.Length; i++)
            {
                var t = (float)i / Rate;
                data[i] = Tone(t, 1800f) * Env(t, 0.001f, 0.01f);
            }
            return data;
        }
    }
}
