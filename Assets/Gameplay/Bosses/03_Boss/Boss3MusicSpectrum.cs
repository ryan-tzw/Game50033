using System;
using UnityEngine;

namespace Game50033
{
    [DisallowMultipleComponent]
    public sealed class Boss3MusicSpectrum : MonoBehaviour
    {
        private const int SampleCount = 2048;
        private const float MinimumFrequency = 45f;
        private const float MaximumFrequency = 14000f;
        private readonly float[] _samples = new float[SampleCount];
        private readonly float[] _scratch = new float[SampleCount];
        private float[] _levels = Array.Empty<float>();
        private int[] _bandEdges = Array.Empty<int>();
        private int _sampleRate;

        public ReadOnlySpan<float> Levels => _levels;

        internal void Sample(Boss3ArenaEqualizerTuning tuning, bool paused, float deltaTime)
        {
            var bandCount = Mathf.Clamp(tuning.frequencyBands, 4, 48);
            var sampleRate = AudioSettings.outputSampleRate;
            if (_levels.Length != bandCount || _sampleRate != sampleRate)
            {
                _sampleRate = sampleRate;
                _levels = new float[bandCount];
                _bandEdges = new int[bandCount + 1];
                var nyquist = Mathf.Max(MinimumFrequency, sampleRate * 0.5f);
                var top = Mathf.Min(nyquist, MaximumFrequency);
                for (var i = 0; i <= bandCount; i++)
                {
                    var frequency = MinimumFrequency * Mathf.Pow(top / MinimumFrequency, i / (float)bandCount);
                    _bandEdges[i] = Mathf.Clamp(Mathf.RoundToInt(frequency * SampleCount / nyquist), 1, SampleCount - 1);
                }
            }

            var music = MusicManager.Current;
            if (music && !paused) music.SampleSpectrum(_samples, _scratch);
            else Array.Clear(_samples, 0, SampleCount);

            for (var i = 0; i < _levels.Length; i++)
            {
                var peak = 0f;
                var start = _bandEdges[i];
                var end = Mathf.Max(start + 1, _bandEdges[i + 1]);
                for (var j = start; j < end; j++) peak = Mathf.Max(peak, _samples[j]);
                // Leave headroom on strong beats while retaining movement in the quieter bands.
                var gain = Mathf.Max(0f, peak - 0.0001f) * tuning.sensitivity;
                var target = Mathf.Pow(gain / (1f + gain), tuning.amplitudeExponent);
                var speed = target > _levels[i] ? tuning.riseSpeed : tuning.decaySpeed;
                _levels[i] = Mathf.Lerp(_levels[i], target, 1f - Mathf.Exp(-speed * deltaTime));
            }
        }

        private void OnDisable() => Array.Clear(_levels, 0, _levels.Length);
    }
}
