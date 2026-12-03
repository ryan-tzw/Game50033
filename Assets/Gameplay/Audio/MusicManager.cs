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
            // Keep music playing when the scene changes.
            var session = FindFirstObjectByType<GameSession>();
            if (session != null) transform.SetParent(session.transform, false);
            else { transform.SetParent(null); DontDestroyOnLoad(gameObject); }
            if (firstSource != null) firstSource.ignoreListenerPause = false;
            if (secondSource != null) secondSource.ignoreListenerPause = false;
        }

        /// Crossfades to a clip at volume 0 to 1 with the Music group on top
        public void PlayMusic(AudioClip clip, float volume = 1f)
        {
            if (SoundCue.IsChangingScene) return;
            if (clip == null) { StopMusic(); return; }
            if (firstSource == null || secondSource == null) return;
            CancelPreparation();
            if (clip.loadState != AudioDataLoadState.Loaded)
            {
                _prepare = StartCoroutine(PrepareMusic(clip, volume));
                return;
            }
            _targetVolume = Mathf.Clamp01(volume);
            if (_target != null && _target.clip == clip && (_target.isPlaying || AudioListener.pause))
            {
                BeginFade();
                return;
            }
            var next = firstSource.clip == clip && firstSource.isPlaying ? firstSource
                : secondSource.clip == clip && secondSource.isPlaying ? secondSource
                : firstSource.volume <= secondSource.volume ? firstSource : secondSource;
            if (next.clip != clip || !next.isPlaying)
            {
                next.Stop();
                next.clip = clip;
                next.volume = 0f;
                next.Play();
            }
            _target = next;
            BeginFade();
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
            if (firstSource != null) { firstSource.Stop(); firstSource.clip = null; firstSource.volume = 0f; }
            if (secondSource != null) { secondSource.Stop(); secondSource.clip = null; secondSource.volume = 0f; }
        }

        private IEnumerator PrepareMusic(AudioClip clip, float volume)
        {
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            while (clip.loadState == AudioDataLoadState.Loading) yield return null;
            _prepare = null;
            if (clip.loadState != AudioDataLoadState.Loaded)
            {
                Debug.LogWarning($"Could not load music '{clip.name}'.", this);
                yield break;
            }
            PlayMusic(clip, volume);
        }

        private void CancelPreparation()
        {
            if (_prepare == null) return;
            StopCoroutine(_prepare);
            _prepare = null;
        }

        private void BeginFade()
        {
            if (_fade != null) StopCoroutine(_fade);
            _fade = StartCoroutine(Fade());
        }

        private IEnumerator Fade()
        {
            var firstVolume = firstSource.volume;
            var secondVolume = secondSource.volume;
            var elapsed = 0f;
            yield return null;
            do
            {
                elapsed += Time.unscaledDeltaTime;
                var t = crossfadeSeconds <= 0f ? 1f : Mathf.Clamp01(elapsed / crossfadeSeconds);
                firstSource.volume = Mathf.Lerp(firstVolume, _target == firstSource ? _targetVolume : 0f, t);
                secondSource.volume = Mathf.Lerp(secondVolume, _target == secondSource ? _targetVolume : 0f, t);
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
