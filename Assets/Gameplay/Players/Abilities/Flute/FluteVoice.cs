namespace Game50033
{
    using System;
    using System.Threading;
    using UnityEngine;

    /// <summary>
    /// Configures pitch, filtering, fade-in and duration for Flute SFX.
    /// All adjustments are applied during playback without modifying the original recordings.
    /// </summary>
    [Serializable]
    public sealed class FluteVoiceShaping
    {
        [Tooltip("Pitch adjustment in semitones. -12 = one octave lower, 0 = original pitch, lowering the pitch also increases playback duration.")]
        [Range(-24f, 0f)] public float pitchSemitones;

        [Tooltip("Low-pass cutoff in Hz to reduce harsh high frequencies")]
        [Range(0f, 22000f)] public float lowPassHz;

        [Tooltip("Fade-in duration in milliseconds to soften the start of each note")]
        [Range(0f, 100f)] public float fadeInMs;

        [Tooltip("Maximum playback duration in seconds, 0 = play the entire clip.")]
        [Min(0f)] public float maxSeconds;

        [Tooltip("Fade-out duration in milliseconds when a note reaches its duration limit or is replaced by another note.")]
        [Range(0f, 300f)] public float fadeOutMs = 80f;

        public float Pitch => Mathf.Pow(2f, pitchSemitones / 12f);
    }

    [RequireComponent(typeof(AudioSource))]
    public sealed class FluteVoice : MonoBehaviour
    {
        private const float UnfilteredHz = 22000f;

        private readonly object _gate = new();
        private AudioSource _source;
        private AudioLowPassFilter _filter;
        private AudioSource _template;
        private FluteVoice _partner; // Alternate source for crossfading between notes
        private FluteVoice _latest;  // Source playing the latest note

        // Audio thread state protected by _gate.
        private bool _armed;    // Note is active.
        private bool _started;  // First audible sample has been detected
        private bool _finished; // Note has ended and the source needs to be stopped
        private long _position; // Frames elapsed since the note became audible
        private int _fadeInFrames;
        private long _fadeOutStart = long.MaxValue;
        private int _fadeOutFrames;

        public bool IsPlaying => NoteIsPlaying || (_partner != null && _partner.NoteIsPlaying);
        private bool NoteIsPlaying => _source != null && _source.isPlaying;

        public static FluteVoice Create(Transform parent, string voiceName, AudioSource template)
        {
            var go = new GameObject(voiceName);
            go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            if (template != null)
            {
                source.outputAudioMixerGroup = template.outputAudioMixerGroup;
                source.ignoreListenerPause = template.ignoreListenerPause;
            }
            // the filter is added before the voice, to ensure that the fades are applied to the filtered sound.
            go.AddComponent<AudioLowPassFilter>();
            var voice = go.AddComponent<FluteVoice>();
            voice._template = template;
            return voice;
        }

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _filter = GetComponent<AudioLowPassFilter>();
        }

        public bool Play(SoundCue cue, FluteVoiceShaping shaping, float level)
        {
            if (cue == null || cue.IsEmpty || _source == null || SoundCue.IsChangingScene) return false;
            shaping ??= new FluteVoiceShaping();

            var current = _latest != null ? _latest : this;
            var next = this;
            if (current.NoteIsPlaying)
            {
                if (_partner == null) _partner = Create(transform.parent, name + " (alt)", _template);
                next = current == this ? _partner : this;
                current.StopNote(shaping.fadeOutMs * 0.001f);
            }
            if (!next.PlayNote(cue, shaping, level)) return false;
            _latest = next;
            return true;
        }

        private bool PlayNote(SoundCue cue, FluteVoiceShaping shaping, float level)
        {
            var rate = AudioSettings.outputSampleRate;
            var fadeOutFrames = Mathf.RoundToInt(shaping.fadeOutMs * 0.001f * rate);
            // Stop the old clip before starting the next note
            _source.Stop();
            lock (_gate)
            {
                _armed = true;
                _started = false;
                _finished = false;
                _position = 0;
                _fadeInFrames = Mathf.RoundToInt(shaping.fadeInMs * 0.001f * rate);
                _fadeOutFrames = fadeOutFrames;
                _fadeOutStart = shaping.maxSeconds > 0f
                    ? Math.Max(0L, Mathf.RoundToInt(shaping.maxSeconds * rate) - (long)fadeOutFrames)
                    : long.MaxValue;
            }

            _filter.cutoffFrequency = shaping.lowPassHz > 0f ? shaping.lowPassHz : UnfilteredHz;
            _filter.lowpassResonanceQ = 1f;
            _filter.enabled = shaping.lowPassHz > 0f;

            gameObject.SetActive(true);
            if (!cue.PlayOn(_source, level)) return false;
            _source.pitch = shaping.Pitch;
            return true;
        }

        public void Stop(float fadeSeconds)
        {
            StopNote(fadeSeconds);
            if (_partner != null) _partner.StopNote(fadeSeconds);
        }

        internal void Suspend()
        {
            SuspendNote();
            if (_partner != null) _partner.SuspendNote();
            _latest = null;
        }

        private void SuspendNote()
        {
            if (!gameObject.activeSelf) return;
            lock (_gate)
            {
                _armed = false;
                _started = false;
                _finished = false;
            }
            _source.Stop();
            _source.clip = null;
            // Suspend the voice and filter during scene changes
            gameObject.SetActive(false);
        }

        private void StopNote(float fadeSeconds)
        {
            if (_source == null || !_source.isPlaying) return;
            var stopImmediately = false;
            var frames = Mathf.Max(1, Mathf.RoundToInt(fadeSeconds * AudioSettings.outputSampleRate));
            lock (_gate)
            {
                if (!_armed || !_started || fadeSeconds <= 0f)
                {
                    _armed = false;
                    stopImmediately = true;
                }
                // Unlimited notes need an explicit fade end
                else if (_fadeOutStart == long.MaxValue || _position + frames < _fadeOutStart + _fadeOutFrames)
                {
                    _fadeOutStart = _position;
                    _fadeOutFrames = frames;
                }
            }
            // Release the lock before stopping the source
            if (stopImmediately) _source.Stop();
        }

        private void Update()
        {
            bool finished;
            lock (_gate)
            {
                finished = _finished;
                if (finished) _finished = false;
            }
            if (finished && _source != null) _source.Stop();
        }

        // this section is to ensure that the note's first audible sample appears first before fade is applied.
        private void OnAudioFilterRead(float[] data, int channels)
        {
            // Skip busy buffers on the audio thread
            if (!Monitor.TryEnter(_gate))
            {
                Array.Clear(data, 0, data.Length);
                return;
            }
            try
            {
                if (_finished || !_armed)
                {
                    Array.Clear(data, 0, data.Length);
                    return;
                }

                var frames = data.Length / channels;
                for (var frame = 0; frame < frames; frame++)
                {
                    var index = frame * channels;
                    if (!_started)
                    {
                        if (!HasSignal(data, index, channels)) continue;
                        _started = true;
                    }

                    var gain = 1f;
                    if (_position < _fadeInFrames) gain = _position / (float)_fadeInFrames;
                    if (_position >= _fadeOutStart)
                    {
                        var remaining = 1f - (_position - _fadeOutStart) / (float)Math.Max(1, _fadeOutFrames);
                        if (remaining <= 0f)
                        {
                            _armed = false;
                            _finished = true;
                            Array.Clear(data, index, data.Length - index);
                            return;
                        }
                        gain *= remaining;
                    }
                    for (var channel = 0; channel < channels; channel++) data[index + channel] *= gain;
                    _position++;
                }
            }
            finally
            {
                Monitor.Exit(_gate);
            }
        }

        private static bool HasSignal(float[] data, int index, int channels)
        {
            for (var channel = 0; channel < channels; channel++)
            {
                if (data[index + channel] != 0f) return true;
            }
            return false;
        }
    }
}
