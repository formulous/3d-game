using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Systems.Audio
{
    public sealed class Sfx : MonoBehaviour
    {
        public const int Voices = 16;
        public const float MinInterval = 0.035f;

        static Sfx instance;
        static readonly int KindCount = Enum.GetValues(typeof(SfxKind)).Length;
        static readonly int[] plays = new int[KindCount];

        readonly Dictionary<int, AudioClip> clips = new Dictionary<int, AudioClip>();
        readonly float[] lastPlayed = new float[KindCount];
        AudioSource[] sources;
        int next;

        public static int PlayCount(SfxKind kind) => plays[(int)kind];
        public static bool Muted => GameSettings.EffectiveVolume <= 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            Array.Clear(plays, 0, plays.Length);
        }

        public static int Variants(SfxKind kind)
        {
            switch (kind)
            {
                case SfxKind.Hit: return 4;
                case SfxKind.Break: return 3;
                case SfxKind.Pickup: return 5;
                default: return 1;
            }
        }

        public static void Play(SfxKind kind, float volume = 1f, float pitch = 1f)
        {
            plays[(int)kind]++;
            if (Muted) return;
            Host().PlayInternal(kind, volume, pitch);
        }

        public static void Prewarm()
        {
            if (Muted) return;
            var host = Host();
            foreach (SfxKind kind in Enum.GetValues(typeof(SfxKind)))
            {
                for (var v = 0; v < Variants(kind); v++) host.Clip(kind, v);
            }
        }

        static Sfx Host()
        {
            if (instance != null) return instance;
            var go = new GameObject("Sfx");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<Sfx>();
            instance.sources = new AudioSource[Voices];
            for (var i = 0; i < Voices; i++)
            {
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                instance.sources[i] = source;
            }
            return instance;
        }

        AudioClip Clip(SfxKind kind, int variant)
        {
            var key = (int)kind * 16 + variant;
            if (!clips.TryGetValue(key, out var clip))
            {
                clip = SfxSynth.Create(kind, variant);
                clips[key] = clip;
            }
            return clip;
        }

        void PlayInternal(SfxKind kind, float volume, float pitch)
        {
            var now = Time.unscaledTime;
            if (now - lastPlayed[(int)kind] < MinInterval) return;
            lastPlayed[(int)kind] = now;
            var variant = UnityEngine.Random.Range(0, Variants(kind));
            var source = sources[next];
            next = (next + 1) % sources.Length;
            source.Stop();
            source.clip = Clip(kind, variant);
            source.volume = Mathf.Clamp01(volume) * GameSettings.EffectiveVolume;
            source.pitch = pitch;
            source.Play();
        }

        void OnDestroy()
        {
            foreach (var clip in clips.Values)
            {
                if (clip != null) Destroy(clip);
            }
            clips.Clear();
            if (instance == this) instance = null;
        }
    }
}
