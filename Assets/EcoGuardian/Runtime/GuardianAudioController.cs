using System.Collections.Generic;
using UnityEngine;

namespace EcoGuardian
{
    /// <summary>
    /// Modular audio controller managing dual-channel (A/B) BGM crossfading (1.2s),
    /// independent forest/stream ambience layering, PlayerPrefs-persisted volume controls,
    /// and safe fallbacks when optional clips are missing.
    /// Extra AudioSources live on a child GameObject so GuardianGame keeps exactly 2 AudioSources.
    /// </summary>
    public sealed class GuardianAudioController
    {
        public const string PrefMusicVolume = "EcoGuardian.MusicVolume";
        public const string PrefSfxVolume = "EcoGuardian.SfxVolume";
        public const float CrossfadeDuration = 1.2f;

        const float BaseMusicGain = 0.55f;
        const float BaseAmbienceGain = 0.34f;
        const float AmbienceFadeSpeed = 1.25f;

        readonly AudioBank audioBank;
        readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        readonly AudioSource bgmA;
        readonly AudioSource bgmB;
        readonly AudioSource ambienceSource;
        readonly AudioSource streamAmbienceSource;

        AudioSource activeBgm;
        AudioSource fadingBgm;
        string currentTrack;

        bool musicEnabled = true;
        bool sfxEnabled = true;
        bool ambienceTargetActive;
        float streamBlendFactor = 0.25f;

        bool isCrossfading;
        float crossfadeTimer;
        float fadeStartWeight;
        float ambienceWeight;

        public float MusicVolume { get; private set; }
        public float SfxVolume { get; private set; }
        public string CurrentTrack => currentTrack;

        float EffectiveMusicVolume => musicEnabled ? MusicVolume * BaseMusicGain : 0f;
        float EffectiveAmbienceVolume => sfxEnabled ? SfxVolume * BaseAmbienceGain : 0f;

        public GuardianAudioController(Transform host, AudioSource primaryBgmSource, AudioBank bank)
        {
            audioBank = bank;
            bgmA = ConfigureLoopSource(primaryBgmSource);

            if (host != null)
            {
                var channelsObj = new GameObject("AudioChannels");
                channelsObj.transform.SetParent(host, false);
                bgmB = ConfigureLoopSource(channelsObj.AddComponent<AudioSource>());
                ambienceSource = ConfigureLoopSource(channelsObj.AddComponent<AudioSource>());
                streamAmbienceSource = ConfigureLoopSource(channelsObj.AddComponent<AudioSource>());
            }

            activeBgm = bgmA;
            fadingBgm = bgmB;

            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMusicVolume, 0.65f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfxVolume, 0.85f));
            audioBank?.SetVolume(SfxVolume);
        }

        static AudioSource ConfigureLoopSource(AudioSource src)
        {
            if (src == null) return null;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            return src;
        }

        public void SetMusicEnabled(bool enabled)
        {
            if (musicEnabled == enabled) return;
            musicEnabled = enabled;
            if (!musicEnabled)
            {
                isCrossfading = false;
                if (bgmA != null) { bgmA.volume = 0f; bgmA.Stop(); }
                if (bgmB != null) { bgmB.volume = 0f; bgmB.Stop(); }
                return;
            }

            if (activeBgm != null && activeBgm.clip != null)
            {
                activeBgm.volume = EffectiveMusicVolume;
                if (!activeBgm.isPlaying) activeBgm.Play();
            }
            else if (!string.IsNullOrEmpty(currentTrack))
            {
                SetMusicTrack(currentTrack, true);
            }
        }

        public void SetSfxEnabled(bool enabled)
        {
            sfxEnabled = enabled;
            audioBank?.SetEnabled(enabled);
            if (!sfxEnabled)
            {
                ambienceWeight = 0f;
                StopAmbienceSources();
            }
            else
            {
                ApplyAmbienceVolumes();
            }
        }

        public void SetMusicVolume(float volume)
        {
            MusicVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(PrefMusicVolume, MusicVolume);
            PlayerPrefs.Save();
            if (!isCrossfading && activeBgm != null)
                activeBgm.volume = EffectiveMusicVolume;
        }

        public void SetSfxVolume(float volume)
        {
            SfxVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(PrefSfxVolume, SfxVolume);
            PlayerPrefs.Save();
            audioBank?.SetVolume(SfxVolume);
            ApplyAmbienceVolumes();
        }

        public void SetMusicTrack(string trackName, bool immediate = false)
        {
            if (string.IsNullOrEmpty(trackName)) return;

            bool alreadySelected = trackName == currentTrack;
            if (alreadySelected && (activeBgm == null || activeBgm.isPlaying || !musicEnabled || activeBgm.clip == null))
                return;

            currentTrack = trackName;
            var clip = ResolveMusicClip(trackName);

            if (immediate || fadingBgm == null)
            {
                isCrossfading = false;
                if (fadingBgm != null) { fadingBgm.volume = 0f; fadingBgm.Stop(); }
                if (activeBgm != null)
                {
                    if (activeBgm.clip != clip) activeBgm.clip = clip;
                    activeBgm.volume = EffectiveMusicVolume;
                    if (musicEnabled && clip != null)
                    {
                        if (!activeBgm.isPlaying) activeBgm.Play();
                    }
                    else
                    {
                        activeBgm.Stop();
                    }
                }
                return;
            }

            // Record previous active weight so mid-fade track changes never pop.
            float eff = EffectiveMusicVolume;
            float prevWeight = (eff > 0.0001f && activeBgm != null && activeBgm.isPlaying)
                ? Mathf.Clamp01(activeBgm.volume / eff)
                : 0f;

            var oldActive = activeBgm;
            activeBgm = fadingBgm;
            fadingBgm = oldActive;
            fadeStartWeight = prevWeight;

            activeBgm.clip = clip;
            activeBgm.volume = 0f;
            if (musicEnabled && clip != null)
                activeBgm.Play();
            else
                activeBgm.Stop();

            crossfadeTimer = 0f;
            isCrossfading = true;
        }

        public void SetGameplayAmbience(bool active, float streamBlend = 0.25f)
        {
            ambienceTargetActive = active;
            streamBlendFactor = Mathf.Clamp01(streamBlend);
        }

        public void Tick(float unscaledDt)
        {
            if (unscaledDt < 0f) unscaledDt = 0f;

            UpdateMusicCrossfade(unscaledDt);
            UpdateAmbience(unscaledDt);
        }

        void UpdateMusicCrossfade(float unscaledDt)
        {
            float targetVol = EffectiveMusicVolume;
            if (!isCrossfading)
            {
                if (activeBgm != null)
                    activeBgm.volume = targetVol;
                return;
            }

            crossfadeTimer += unscaledDt;
            float rawT = Mathf.Clamp01(crossfadeTimer / CrossfadeDuration);
            float smoothT = rawT * rawT * (3f - 2f * rawT);

            if (activeBgm != null)
                activeBgm.volume = targetVol * smoothT;
            if (fadingBgm != null)
                fadingBgm.volume = targetVol * fadeStartWeight * (1f - smoothT);

            if (rawT >= 1f)
            {
                isCrossfading = false;
                if (fadingBgm != null)
                {
                    fadingBgm.volume = 0f;
                    fadingBgm.Stop();
                }
                if (activeBgm != null)
                    activeBgm.volume = targetVol;
            }
        }

        void UpdateAmbience(float unscaledDt)
        {
            float targetWeight = (ambienceTargetActive && sfxEnabled) ? 1f : 0f;
            ambienceWeight = Mathf.MoveTowards(ambienceWeight, targetWeight, unscaledDt * AmbienceFadeSpeed);

            if (ambienceWeight > 0.001f)
            {
                EnsureAmbienceLoop(ambienceSource, "forest");
                EnsureAmbienceLoop(streamAmbienceSource, "ambience_stream");
                ApplyAmbienceVolumes();
            }
            else
            {
                StopAmbienceSources();
            }
        }

        void EnsureAmbienceLoop(AudioSource src, string clipName)
        {
            if (src == null) return;
            if (src.clip == null)
                src.clip = GetClip(clipName);
            if (src.clip != null && !src.isPlaying)
                src.Play();
        }

        void ApplyAmbienceVolumes()
        {
            float baseVol = EffectiveAmbienceVolume * ambienceWeight;
            if (ambienceSource != null)
                ambienceSource.volume = ambienceSource.clip != null ? baseVol : 0f;
            if (streamAmbienceSource != null)
                streamAmbienceSource.volume = streamAmbienceSource.clip != null ? baseVol * streamBlendFactor : 0f;
        }

        void StopAmbienceSources()
        {
            if (ambienceSource != null) { ambienceSource.volume = 0f; ambienceSource.Stop(); }
            if (streamAmbienceSource != null) { streamAmbienceSource.volume = 0f; streamAmbienceSource.Stop(); }
        }

        AudioClip ResolveMusicClip(string trackName)
        {
            var clip = GetClip(trackName);
            if (clip != null) return clip;
            if (trackName != "forest") return GetClip("forest");
            return null;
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
