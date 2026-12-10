namespace Game50033
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Audio;
    using UnityEngine.SceneManagement;
    using Object = UnityEngine.Object;

    /// Defines a sound effect with optional clip variants, volume and pitch variation,
    /// Configurable through the Inspector and handles audio playback
    [Serializable]
    public sealed class SoundCue
    {
        // the lower the priority the more important it is.
        private const int NormalPriority = 128;
        private const int ImportantPriority = 32;
        private static readonly Dictionary<AudioSource, bool> OneShots = new();
        private static readonly List<AudioSource> DestroyedSources = new();
        private static bool _changingScene;
        internal static bool IsChangingScene => _changingScene;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSceneAudio()
        {
            OneShots.Clear();
            DestroyedSources.Clear();
            _changingScene = false;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private static void ForgetDestroyedSources()
        {
            DestroyedSources.Clear();
            foreach (var pair in OneShots)
                if (pair.Key == null) DestroyedSources.Add(pair.Key);
            foreach (var source in DestroyedSources) OneShots.Remove(source);
            DestroyedSources.Clear();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) _changingScene = false;
        }

        internal static void CancelSceneTransition() => _changingScene = false;

        internal static void BeginSceneTransition()
        {
            _changingScene = true;
            foreach (var encounter in Object.FindObjectsByType<EncounterAudio>(FindObjectsSortMode.None))
                encounter.enabled = false;
            MusicManager.Current?.StopImmediately();
            ForgetDestroyedSources();
            foreach (var source in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var owned = OneShots.TryGetValue(source, out var transition);
                if (owned && transition) continue;
                source.Stop();
                source.clip = null;
                if (!owned) continue;
                Object.Destroy(source.gameObject);
                OneShots.Remove(source);
            }
        }

        [Tooltip("One of the files would be picked at random per play")]
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 0.7f;
        [Tooltip("Base pitch. 1 = normal, below 1 = lower and slower, above 1 = higher and faster.")]
        [Range(0.5f, 2f)] public float pitch = 1f;
        [Tooltip("Random pitch, plus or minus this fraction")]
        [Range(0f, 0.1f)] public float pitchVariation = 0.02f;
        [Tooltip("Minimum time between sound plays to prevent audio spam from rapid hits or ticks.")]
        [Min(0f)] public float minInterval = 0.05f;
        [Tooltip("Prioritises Resonance, blocks, parries")]

        public bool important;

        [NonSerialized] private float _lastPlayedAt = float.NegativeInfinity;
        [NonSerialized] private int _lastIndex = -1;

        public bool IsEmpty => clips == null || clips.Length == 0;

        // length of the longest clip
        public float LongestClip
        {
            get
            {
                var longest = 0f;
                if (clips == null) return longest;
                foreach (var clip in clips)
                    if (clip != null) longest = Mathf.Max(longest, clip.length);
                return longest;
            }
        }

        /// Plays the sound using the existing AudioSource's mixer, volume and pause settings.
        public bool Play(AudioSource anchor)
        {
            if (anchor == null) return false;
            return Play(anchor.outputAudioMixerGroup, anchor.volume, anchor.ignoreListenerPause);
        }

        public bool Play(AudioMixerGroup output, float level = 1f, bool ignoreListenerPause = false)
            => PlayOneShot(output, level, ignoreListenerPause, transition: false);

        // Transition swish carries across scenes
        public bool PlayTransition(AudioMixerGroup output, float level = 1f)
            => PlayOneShot(output, level, ignoreListenerPause: false, transition: true);

        private bool PlayOneShot(AudioMixerGroup output, float level, bool ignoreListenerPause, bool transition)
        {
            if (IsEmpty || (_changingScene && !transition)) return false;

            var now = Time.unscaledTime;
            if (now < _lastPlayedAt) _lastPlayedAt = float.NegativeInfinity; // Reset timestamp from previous play session
            if (now - _lastPlayedAt < minInterval) return false;

            var clip = Pick();
            if (clip == null) return false;
            _lastPlayedAt = now;

            var go = new GameObject("SFX " + clip.name);

            if (transition) Object.DontDestroyOnLoad(go);
            var source = go.AddComponent<AudioSource>();
            ForgetDestroyedSources();
            OneShots[source] = transition;
            Configure(source, clip, output, level, ignoreListenerPause);
            source.pitch = pitch * (1f + UnityEngine.Random.Range(-pitchVariation, pitchVariation));
            source.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.01f, source.pitch) + 0.1f);
            return true;
        }

        /// Plays sounds using an existing AudioSource
        /// Used for sounds that need to be stopped when an action ends or is cancelled
        public bool PlayOn(AudioSource source, float level = 1f, bool loop = false)
        {
            if (source == null || IsEmpty || _changingScene) return false;
            var clip = Pick();
            if (clip == null) return false;
            Configure(source, clip, source.outputAudioMixerGroup, level, source.ignoreListenerPause);
            source.loop = loop;
            source.pitch = pitch;
            source.Play();
            return true;
        }

        private void Configure(AudioSource source, AudioClip clip, AudioMixerGroup output, float level, bool ignoreListenerPause)
        {
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume * level);
            source.spatialBlend = 0f;
            source.playOnAwake = false;
            source.loop = false;
            source.outputAudioMixerGroup = output;
            source.ignoreListenerPause = ignoreListenerPause;
            source.priority = important ? ImportantPriority : NormalPriority;
        }

        internal void PlayEcho(AudioSource source)
        {
            if (IsEmpty || source == null || !source.isActiveAndEnabled || _changingScene) return;
            var clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip == null) return;
            var echo = new GameObject("Replay echo " + clip.name).AddComponent<AudioSource>();
            ForgetDestroyedSources();
            OneShots[echo] = false;
            Configure(echo, clip, source.outputAudioMixerGroup, source.volume * 0.45f, false);
            echo.pitch = pitch;
            echo.PlayDelayed(0.1f);
            Object.Destroy(echo.gameObject, clip.length / Mathf.Max(0.01f, pitch) + 0.2f);
        }

        private AudioClip Pick()
        {
            var count = clips.Length;
            var index = UnityEngine.Random.Range(0, count);

            // to make sure variants alternate rather than repeating the same one back to back.
            if (count > 1 && index == _lastIndex) index = (index + 1) % count;
            _lastIndex = index;
            return clips[index];
        }
    }
}
