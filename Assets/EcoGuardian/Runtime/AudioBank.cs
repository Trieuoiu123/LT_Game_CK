using System.Collections.Generic;
using UnityEngine;

namespace EcoGuardian
{
    /// <summary>
    /// Cached SFX trigger bank wrapping a single AudioSource.
    /// Gracefully falls back (or skips silently) when optional audio clips are not yet imported.
    /// </summary>
    public sealed class AudioBank
    {
        readonly AudioSource source;
        readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        bool enabled = true;

        public AudioBank(AudioSource sfxSource)
        {
            source = sfxSource;
        }

        public void SetEnabled(bool sfxEnabled)
        {
            enabled = sfxEnabled;
        }

        public void PlayUiClick() => PlayWithFallback("ui_click", null, 0.45f);
        public void PlayPlant() => PlayWithFallback("plant", null, 0.90f);
        public void PlayUpgrade() => PlayWithFallback("upgrade", "plant", 0.95f);
        public void PlaySell() => PlayWithFallback("sell", "hit", 0.60f);
        public void PlayKill() => PlayWithFallback("hit", null, 0.85f);
        public void PlayWaveStart() => PlayWithFallback("wave", null, 0.90f);
        public void PlayWaveClear() => PlayWithFallback("wave_clear", "wave", 0.70f);
        public void PlayVictory() => PlayWithFallback("victory", "wave", 1.00f);
        public void PlayDefeat() => PlayWithFallback("defeat", "hit", 0.90f);
        public void PlaySkill() => PlayWithFallback("skill", "plant", 0.90f);
        public void PlayRepair() => PlayWithFallback("repair", "plant", 0.85f);

        public void Play(string clipName, float volume = 1f)
        {
            PlayWithFallback(clipName, null, volume);
        }

        void PlayWithFallback(string primary, string fallback, float volume)
        {
            if (!enabled || source == null) return;
            var clip = GetClip(primary);
            if (clip == null && !string.IsNullOrEmpty(fallback))
                clip = GetClip(fallback);
            if (clip != null)
                source.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        AudioClip GetClip(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!cache.TryGetValue(name, out var clip))
            {
                clip = Resources.Load<AudioClip>("Audio/" + name);
                cache[name] = clip;
            }
            return clip;
        }
    }
}
