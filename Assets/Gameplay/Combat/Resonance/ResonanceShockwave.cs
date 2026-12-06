namespace Game50033
{
    using UnityEngine;

    // expanding ground ring from the activation burst, removes itself
    public sealed class ResonanceShockwave : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private ResonanceVisualTuning.ActivationSettings _settings;
        private Color _color;
        private float _startedAt;

        internal static void Spawn(ResonanceVisualTuning tuning, Vector3 ground)
        {
            var wave = new GameObject("Resonance shockwave") { layer = tuning.Layer };
            wave.transform.position = ground;
            var shockwave = wave.AddComponent<ResonanceShockwave>();
            shockwave._settings = tuning.activation;
            shockwave._color = tuning.colors.activation;
            shockwave._renderer = tuning.CreateGroundSprite("Ring", wave.transform, tuning.activation.shockwaveSprite, 1);
            shockwave._startedAt = Time.time;
            shockwave.Apply(0f);
        }

        private void Update()
        {
            var progress = (Time.time - _startedAt) / Mathf.Max(0.01f, _settings.shockwaveDuration);
            if (progress >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            Apply(progress);
        }

        private void Apply(float progress)
        {
            var eased = 1f - (1f - progress) * (1f - progress);
            var diameter = Mathf.Lerp(_settings.shockwaveStartDiameter, _settings.shockwaveEndDiameter, eased);
            var sprite = _renderer.sprite;
            _renderer.transform.localScale = Vector3.one * (diameter / Mathf.Max(0.0001f, sprite.bounds.size.x));
            var color = _color;
            color.a = _settings.shockwaveAlpha * (1f - progress);
            _renderer.color = color;
        }
    }
}
