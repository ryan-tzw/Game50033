namespace Game50033
{
    using UnityEngine;

    /// <summary>plays the centre artwork, owns only renderers and its particle release</summary>
    public sealed class ResonanceCentreVisual : MonoBehaviour
    {
        [SerializeField] private ResonanceCentreArtwork artwork;
        [SerializeField] private MeshRenderer[] parts;
        [SerializeField] private ParticleSystem release;
        private MaterialPropertyBlock _properties;
        private Color _hue;
        private float _opacity = 1f;
        private float _elapsed;
        private bool _activation;
        private bool _released;
        internal ResonanceCentreArtwork Artwork => artwork;

        internal void Present(Color hue, float opacity, float diameter)
        {
            _hue = hue;
            _opacity = Mathf.Clamp01(opacity);
            var size = Mathf.Max(0f, diameter) / Mathf.Max(0.001f, artwork.referenceDiameter);
            var inherited = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(size / Mathf.Max(0.0001f, Mathf.Abs(inherited.x)),
                size / Mathf.Max(0.0001f, Mathf.Abs(inherited.y)), size / Mathf.Max(0.0001f, Mathf.Abs(inherited.z)));
            Apply();
        }

        // only called from the successful resonance event
        internal void ActivateOnce()
        {
            transform.SetParent(null, true); // Remain in the encounter scene after the consumed REV is destroyed.
            _activation = true;
            _elapsed = 0f;
            _opacity = 1f;
            _released = false;
            if (release != null)
            {
                release.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var colors = release.colorOverLifetime;
                var gradient = colors.color.gradient;
                var keys = gradient.colorKeys;
                if (keys.Length > 0) keys[keys.Length - 1].color = _hue;
                gradient.SetKeys(keys, gradient.alphaKeys);
                colors.color = gradient;
            }
            Apply();
        }

        private void Update()
        {
            if (artwork == null) return;
            _elapsed += Time.unscaledDeltaTime; // matches the centre artwork timing
            if (_activation && !_released && _elapsed >= artwork.fillSeconds + artwork.holdSeconds)
            {
                _released = true;
                if (release != null) release.Emit(artwork.particleCount);
            }
            if (_activation && _elapsed >= artwork.Duration)
            {
                foreach (var part in parts) if (part != null) part.enabled = false;
                if (_elapsed >= Mathf.Max(artwork.Duration,
                    artwork.fillSeconds + artwork.holdSeconds + artwork.particleLifetime)) Destroy(gameObject);
                return;
            }
            Apply();
        }

        private void Apply()
        {
            if (artwork == null || parts == null) return;
            _properties ??= new MaterialPropertyBlock();
            var charge = _activation ? Mathf.Clamp01(_elapsed / Mathf.Max(0.001f, artwork.fillSeconds)) : 0f;
            var after = _activation ? Mathf.Clamp01((_elapsed - artwork.fillSeconds - artwork.holdSeconds)
                / Mathf.Max(0.001f, artwork.settleSeconds)) : 0f;
            if (after > 0f) charge = 1f - Mathf.SmoothStep(0f, 1f, after);
            if (artwork.glyph == ReverberationGlyph.Reprise)
            {
                var breath = 1f + Mathf.Sin(_elapsed * 1.8f) * artwork.idleMotion;
                Body(parts[0], charge, _hue * new Color(breath, breath, breath, 1f));
                Tint(parts[1], Color.Lerp(_hue * 1.45f, artwork.whiteGold * 1.3f, charge), 0.85f);
                Tint(parts[2], Color.Lerp(_hue, artwork.whiteGold, charge), 0.65f);
                Tint(parts[3], Color.Lerp(_hue, artwork.whiteGold, charge * 0.55f), 0.52f);
                return;
            }
            for (var i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                var delayed = artwork.glyph == ReverberationGlyph.Encore ? Mathf.Clamp01(charge * 1.3f - i * 0.2f) : charge;
                Body(part, delayed, _hue);
                Tint(part, Color.Lerp(Color.Lerp(_hue, Color.white, 0.4f), artwork.whiteGold * 1.2f, delayed), 0.8f, 1);
                var wave = Mathf.Sin(_elapsed * 1.7f - i * 0.9f) * artwork.idleMotion;
                var pulse = after > 0f ? Mathf.Sin(after * Mathf.PI) : 0f;
                part.transform.localPosition = Vector3.up * wave;
                part.transform.localScale = Vector3.one;
                switch (artwork.glyph)
                {
                    case ReverberationGlyph.Amp:
                        part.transform.localScale = new Vector3(1f + pulse * 0.13f, 1f + pulse * 0.4f, 1f + pulse * 0.13f);
                        break;
                    case ReverberationGlyph.Burst:
                        part.transform.localScale = Vector3.one * (1f - charge * 0.06f + pulse * 0.2f);
                        break;
                    case ReverberationGlyph.Encore:
                        part.transform.localPosition += Vector3.right * (pulse * (i == 0 ? 0.18f : 0.3f));
                        break;
                    default:
                        part.transform.localScale = new Vector3(1f + pulse * 0.08f, 1f + wave * 2f, 1f);
                        break;
                }
            }
        }

        private void Body(MeshRenderer part, float charge, Color energy)
        {
            _properties.Clear();
            energy.a *= _opacity;
            var background = _hue * artwork.backgroundTintScale;
            background.a *= _opacity;
            _properties.SetFloat("_Charge", charge);
            _properties.SetColor("_EnergyColor", energy);
            _properties.SetColor("_BackgroundColor", background);
            _properties.SetColor("_GoldColor", artwork.whiteGold);
            part.SetPropertyBlock(_properties, 0);
        }

        private void Tint(MeshRenderer part, Color color, float alpha, int slot = 0)
        {
            _properties.Clear();
            color.a = alpha * _opacity;
            _properties.SetColor("_BaseColor", color);
            _properties.SetColor("_Color", color);
            part.SetPropertyBlock(_properties, slot);
        }

        private void OnDisable()
        {
            if (release != null) release.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
