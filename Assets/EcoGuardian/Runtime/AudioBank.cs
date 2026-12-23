using System.Collections.Generic;
using UnityEngine;
using EcoGuardian.Core;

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
        readonly Dictionary<string, float> lastPlayedAt = new Dictionary<string, float>();
        bool enabled = true;
        float masterVolume = 1f;

        public float Volume => masterVolume;

        public AudioBank(AudioSource sfxSource)
        {
            source = sfxSource;
        }

        public void SetEnabled(bool sfxEnabled)
        {
            enabled = sfxEnabled;
        }

        public void SetVolume(float volume)
        {
            masterVolume = Mathf.Clamp01(volume);
        }

        public void PlayUiClick() => PlayWithFallback("ui_click", null, 0.40f);
        public void PlayPlant() => PlayWithFallback("plant", null, 0.75f);
        public void PlayUpgrade() => PlayWithFallback("tower_upgrade", "plant", 0.80f);
        public void PlaySell() => PlayWithFallback("tower_sell", "hit", 0.65f);
        public void PlayKill() => PlayWithFallback("enemy_die", "hit", 0.80f, 0.06f);
        public void PlayShoot(TowerKind kind)
        {
            switch (kind)
            {
                case TowerKind.Thorn:  PlayWithFallback("shoot_thorn", "hit", 0.50f, 0.07f); break;
                case TowerKind.Frost:  PlayWithFallback("shoot_frost", "hit", 0.52f, 0.08f); break;
                case TowerKind.Poison: PlayWithFallback("shoot_poison", "hit", 0.52f, 0.08f); break;
                case TowerKind.Bomb:   PlayBombExplode(); break;
            }
        }
        public void PlayProjectileHit() => PlayWithFallback("proj_hit", "hit", 0.60f, 0.07f);
        public void PlayBombExplode() => PlayWithFallback("bomb_explode", "hit", 0.85f, 0.10f);
        public void PlayAdapt() => PlayWithFallback("tower_upgrade", "plant", 0.45f, 0.25f);
        public void PlayWaveStart() => PlayWithFallback("wave", null, 0.80f);
        public void PlayBossWarning() => PlayWithFallback("boss_warning", "wave", 0.88f);
        public void PlayWaveClear() => PlayWithFallback("wave_clear", "wave", 0.65f);
        public void PlayVictory() => PlayWithFallback("victory", "wave", 0.85f);
        public void PlayDefeat() => PlayWithFallback("defeat", "hit", 0.85f);
        public void PlaySkill() => PlayWithFallback("skill_cast", "plant", 0.82f);
        public void PlayRepair() => PlayWithFallback("repair", "plant", 0.75f);

        public void Play(string clipName, float volume = 1f)
        {
            PlayWithFallback(clipName, null, volume);
        }

        void PlayWithFallback(string primary, string fallback, float volume, float minInterval = 0f)
        {
            if (!enabled || source == null) return;
            if (minInterval > 0f && !string.IsNullOrEmpty(primary))
            {
                float now = Time.unscaledTime;
                if (lastPlayedAt.TryGetValue(primary, out float prev) && now - prev < minInterval)
                    return;
                lastPlayedAt[primary] = now;
            }
            var clip = GetClip(primary);
            if (clip == null && !string.IsNullOrEmpty(fallback))
                clip = GetClip(fallback);
            if (clip != null)
                source.PlayOneShot(clip, Mathf.Clamp01(volume * masterVolume));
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
