using UnityEngine;

namespace Game50033
{
    // Shared envelopes for the HUD and world presentation. The encounter owns the actual values.
    internal sealed class DiscordanceVisualFeedback
    {
        private BossDiscordance _meter;
        private float _riseAt = float.NegativeInfinity;
        private float _releaseAt = float.NegativeInfinity;

        internal float Before { get; private set; }
        internal float After { get; private set; }
        internal Vector3 Origin { get; private set; }
        internal float PulseProgress(float duration) => Mathf.Clamp01((Time.time - _riseAt) / duration);
        internal float ReleaseProgress(float duration) => Mathf.Clamp01((Time.time - _releaseAt) / duration);
        internal static float Ease(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        internal static float Hash(float seed) => Mathf.Repeat(Mathf.Sin(seed * 127.1f + 19.3f) * 43758.5453f, 1f);

        internal void Bind(BossDiscordance meter)
        {
            if (_meter != null)
            {
                _meter.LevelChanged -= LevelChanged;
                _meter.ResonanceReduced -= Reduced;
                _meter.PresentationCleared -= Clear;
            }
            Clear();
            _meter = meter;
            if (_meter == null) return;
            _meter.LevelChanged += LevelChanged;
            _meter.ResonanceReduced += Reduced;
            _meter.PresentationCleared += Clear;
        }

        private void LevelChanged(int previous, int current) => TrackLevel(previous, current, _meter.IsActive);

        internal void TrackLevel(int previous, int current, bool active)
        {
            if (current > previous && active) _riseAt = Time.time;
            else if (current < previous) _riseAt = float.NegativeInfinity;
        }

        private void Reduced(float before, float after, Vector3 origin) =>
            RecordReduction(before / _meter.Maximum, after / _meter.Maximum, origin);

        internal void RecordReduction(float beforeFraction, float afterFraction, Vector3 origin)
        {
            Before = beforeFraction;
            After = afterFraction;
            Origin = origin;
            _releaseAt = Time.time;
            _riseAt = float.NegativeInfinity;
        }

        private void Clear()
        {
            _riseAt = _releaseAt = float.NegativeInfinity;
            Before = After = 0f;
            Origin = default;
        }
    }
}
