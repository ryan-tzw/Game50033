namespace Game50033
{
    using System;
    using System.Collections;
    using UnityEngine;

    // Keeps music playing between scenes
    [DefaultExecutionOrder(-950)]
    [DisallowMultipleComponent]
    public sealed class MusicManager : MonoBehaviour
    {
        [SerializeField] private AudioSource firstSource;
        [SerializeField] private AudioSource secondSource;
        [SerializeField, Min(0f)] private float crossfadeSeconds = 0.5f;
        private static MusicManager _current;
        private AudioSource _target;
        private float _targetVolume = 1f;
        private float _firstLevel, _secondLevel;
        private float _encounterRevealGain = 1f;
        private Coroutine _fade;
        private Coroutine _prepare;

        public static MusicManager Current => _current;

        internal bool IsPlaying(AudioClip clip)
        {
            if (!clip || AudioListener.pause) return false;
            return IsAudible(firstSource, clip) || IsAudible(secondSource, clip);
        }

        private static bool IsAudible(AudioSource source, AudioClip clip) =>
            source && source.clip == clip && source.isPlaying && !source.mute && source.volume > 0f;

        // Both sources already include their playback volume in the measured spectrum.
        internal void SampleSpectrum(float[] spectrum, float[] scratch)
        {
            Array.Clear(spectrum, 0, spectrum.Length);
            Accumulate(firstSource);
            Accumulate(secondSource);

            void Accumulate(AudioSource source)
            {
                if (!source || !source.isPlaying || source.mute || source.volume <= 0f) return;
                Array.Clear(scratch, 0, scratch.Length);
                source.GetSpectrumData(scratch, 0, FFTWindow.Hanning);
                for (var i = 0; i < spectrum.Length; i++) spectrum[i] += scratch[i];
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => _current = null;

        private void Awake()
        {
            if (_current != null && _current != this)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            _current = this;
            // Keep scene music independent of the gameplay session.
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            if (firstSource != null)
            {
                firstSource.ignoreListenerPause = false;
                _firstLevel = firstSource.volume;
            }
            if (secondSource != null)
            {
                secondSource.ignoreListenerPause = false;
                _secondLevel = secondSource.volume;
            }
        }

        internal void SetEncounterRevealGain(float gain)
        {
            _encounterRevealGain = gain;
            ApplySourceLevels();
        }

        private void ApplySourceLevels()
        {
            if (firstSource) firstSource.volume = _firstLevel * _encounterRevealGain;
            if (secondSource) secondSource.volume = _secondLevel * _encounterRevealGain;
        }

        /// Crossfades to a clip at volume 0 to 1 with the Music group on top
        public void PlayMusic(AudioClip clip, float volume = 1f) => PlayMusic(clip, volume, null);

        internal void PlayMusic(AudioClip clip, float volume, float? fadeSeconds)
        {
            if (SoundCue.IsChangingScene) return;
            if (clip == null) { StopMusic(); return; }
            if (firstSource == null || secondSource == null) return;
            CancelPreparation();
            if (clip.loadState != AudioDataLoadState.Loaded)
            {
                _prepare = StartCoroutine(PrepareMusic(clip, volume, fadeSeconds));
                return;
            }
            _targetVolume = Mathf.Clamp01(volume);
            if (_target != null && _target.clip == clip && (_target.isPlaying || AudioListener.pause))
            {
                BeginFade(fadeSeconds);
                return;
            }
            var next = firstSource.clip == clip && firstSource.isPlaying ? firstSource
                : secondSource.clip == clip && secondSource.isPlaying ? secondSource
                : _firstLevel <= _secondLevel ? firstSource : secondSource;
            if (next.clip != clip || !next.isPlaying)
            {
                next.Stop();
                next.clip = clip;
                if (next == firstSource) _firstLevel = 0f;
                else _secondLevel = 0f;
                ApplySourceLevels();
                next.Play();
            }
            _target = next;
            BeginFade(fadeSeconds);
        }

        public void StopMusic()
        {
            CancelPreparation();
            if (_target == null) return;
            _target = null;
            BeginFade();
        }

        internal void StopImmediately()
        {
            CancelPreparation();
            if (_fade != null) StopCoroutine(_fade);
            _fade = null;
            _target = null;
            _firstLevel = _secondLevel = 0f;
            SetEncounterRevealGain(1f);
            if (firstSource != null) { firstSource.Stop(); firstSource.clip = null; }
            if (secondSource != null) { secondSource.Stop(); secondSource.clip = null; }
        }

        private IEnumerator PrepareMusic(AudioClip clip, float volume, float? fadeSeconds)
        {
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            while (clip.loadState == AudioDataLoadState.Loading) yield return null;
            _prepare = null;
            if (clip.loadState != AudioDataLoadState.Loaded)
            {
                Debug.LogWarning($"Could not load music '{clip.name}'.", this);
                yield break;
            }
            PlayMusic(clip, volume, fadeSeconds);
        }

        private void CancelPreparation()
        {
            if (_prepare == null) return;
            StopCoroutine(_prepare);
            _prepare = null;
        }

        private void BeginFade(float? fadeSeconds = null)
        {
            if (_fade != null) StopCoroutine(_fade);
            _fade = StartCoroutine(Fade(fadeSeconds ?? crossfadeSeconds));
        }

        private IEnumerator Fade(float duration)
        {
            var firstVolume = _firstLevel;
            var secondVolume = _secondLevel;
            var elapsed = 0f;
            yield return null;
            do
            {
                elapsed += Time.unscaledDeltaTime;
                var t = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
                _firstLevel = Mathf.Lerp(firstVolume, _target == firstSource ? _targetVolume : 0f, t);
                _secondLevel = Mathf.Lerp(secondVolume, _target == secondSource ? _targetVolume : 0f, t);
                ApplySourceLevels();
                if (t >= 1f) break;
                yield return null;
            } while (true);
            if (_target != firstSource) { firstSource.Stop(); firstSource.clip = null; }
            if (_target != secondSource) { secondSource.Stop(); secondSource.clip = null; }
            _fade = null;
        }

        private void OnDestroy() { if (_current == this) _current = null; }
    }
}
