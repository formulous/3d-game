using Game.Systems;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class Feel
    {
        readonly FeelDef def;
        Transform pivot;
        float stopLeft;
        float slowLeft;
        float slowScale = 1f;
        float trauma;
        float kick;

        public float Trauma => trauma;
        public bool InHitstop => stopLeft > 0f;

        public Feel(FeelDef def)
        {
            this.def = def;
        }

        public void Bind(Transform shakePivot)
        {
            pivot = shakePivot;
        }

        public void Hitstop(float seconds)
        {
            if (seconds <= 0f || UiFocus.IsPaused) return;
            stopLeft = Mathf.Max(stopLeft, seconds);
            Time.timeScale = GameTime.NormalScale * def.hitstopScale;
        }

        public void Slow(float seconds, float scale)
        {
            if (seconds <= 0f || UiFocus.IsPaused) return;
            slowLeft = Mathf.Max(slowLeft, seconds);
            slowScale = Mathf.Clamp(scale, 0.05f, 1f);
            if (stopLeft <= 0f) Time.timeScale = GameTime.NormalScale * slowScale;
        }

        public void AddTrauma(float amount)
        {
            trauma = Mathf.Clamp01(trauma + amount);
        }

        public void Kick(float degrees)
        {
            kick = Mathf.Max(kick, degrees);
        }

        public void Tick(float unscaledDt)
        {
            if (stopLeft > 0f)
            {
                stopLeft -= unscaledDt * Mathf.Max(1f, GameTime.NormalScale);
                if (stopLeft <= 0f) RestoreTime();
            }
            else if (slowLeft > 0f)
            {
                slowLeft -= unscaledDt * Mathf.Max(1f, GameTime.NormalScale);
                if (slowLeft <= 0f) RestoreTime();
            }
            if (UiFocus.IsPaused) return;
            trauma = Mathf.Max(0f, trauma - def.shakeDecay * unscaledDt);
            kick = Mathf.Lerp(kick, 0f, 1f - Mathf.Exp(-def.kickRecover * unscaledDt));
            if (pivot == null) return;
            float power = trauma * trauma;
            float t = Time.unscaledTime * def.shakeFrequency;
            float nx = Mathf.PerlinNoise(t, 3.1f) * 2f - 1f;
            float ny = Mathf.PerlinNoise(t, 17.7f) * 2f - 1f;
            float nz = Mathf.PerlinNoise(t, 41.3f) * 2f - 1f;
            pivot.localPosition = new Vector3(nx, ny, 0f) * (def.shakeOffset * power);
            pivot.localRotation = Quaternion.Euler(nx * def.shakeAngle * power - kick, ny * def.shakeAngle * power, nz * def.shakeAngle * power);
        }

        public void Cancel()
        {
            if (stopLeft > 0f || slowLeft > 0f)
            {
                slowLeft = 0f;
                RestoreTime();
            }
            trauma = 0f;
            kick = 0f;
        }

        void RestoreTime()
        {
            stopLeft = 0f;
            Time.timeScale = UiFocus.IsPaused ? 0f : GameTime.NormalScale * (slowLeft > 0f ? slowScale : 1f);
        }
    }
}
