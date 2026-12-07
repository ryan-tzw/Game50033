namespace Game50033
{
    using System;
    using UnityEngine;

    public enum ReverberationGlyph { Amp, Burst, Encore, Reprise, Sustain }

    /// <summary>visuals shared by every REV, RES attack and activation</summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Resonance Visuals", fileName = "ResonanceVisuals")]
    public sealed class ResonanceVisualTuning : ScriptableObject
    {
        public ColorSettings colors = new();
        public RenderingSettings rendering = new();
        public ReceptorSettings receptor = new();
        public AttackAccentSettings attackAccent = new();
        public ActivationSettings activation = new();
        public SustainSettings sustain = new();
        public MotifSettings motif = new();
        public HitEffect damageFeedback;
        [Header("Unified RES / REV presentation")]
        [Tooltip("Off uses the fallback presentation")]
        public bool useUnifiedPresentation;
        public ResonanceUnifiedTuning unified;
        internal bool UnifiedEnabled => useUnifiedPresentation && unified != null;
        [Header("Fallback presentation assets")]
        [HideInInspector]
        [Tooltip("Off uses the fallback receptor, motifs and footprint activation")]
        public bool useCentreArtwork;
        public ResonanceCentreVisual ampCentre;
        public ResonanceCentreVisual burstCentre;
        public ResonanceCentreVisual encoreCentre;
        public ResonanceCentreVisual repriseCentre;
        public ResonanceCentreVisual sustainCentre;

        internal ResonanceCentreVisual CentreArtwork(ReverberationGlyph glyph)
        {
            if (!useCentreArtwork) return null;
            switch (glyph)
            {
                case ReverberationGlyph.Amp: return ampCentre;
                case ReverberationGlyph.Burst: return burstCentre;
                case ReverberationGlyph.Encore: return encoreCentre;
                case ReverberationGlyph.Reprise: return repriseCentre;
                default: return sustainCentre;
            }
        }

        [Serializable]
        public sealed class MotifSettings
        {
            [Min(0.1f)] public float fieldSize = 0.85f;
            [Min(0.1f)] public float attackSize = 0.5f;
            [Min(0f)] public float height = 0.45f;
            [Min(0.005f)] public float lineWidth = 0.018f;
            [Min(0f)] public float hover = 0.07f;
            [Range(0f, 1f)] public float bandAlpha = 0.4f;
            [Min(0f)] public float bandSpeed = 0.35f;
            [Min(0.05f)] public float bandHeight = 0.4f;
            [Min(0.1f)] public float bandReach = 0.9f;
            [Range(0, 32)] public int fragmentCount = 14;
            [Range(0, 24)] public int streakCount = 9;
            public Vector2 fragmentSpeed = new(1.3f, 3.4f);
            public Vector2 fragmentLifetime = new(0.25f, 0.65f);
            public Vector2 fragmentSize = new(0.07f, 0.2f);
            public Sprite fragment;
            public Sprite streak;
            public Texture2D musicNotes;
            [Min(1)] public int noteFrames = 24;
            [Min(1)] public int noteColumns = 8;
            [Min(1)] public int noteCellSize = 48;
            [Min(0.01f)] public float noteFrameDuration = 0.025f;
            [Min(0.1f)] public float noteScale = 0.85f;
        }

        [Serializable]
        public sealed class ColorSettings
        {
            [Tooltip("Unconsumed REV.")]
            public Color rev = new(0.1f, 0.88f, 1f, 1f);
            [Tooltip("RES-capable attacks.")]
            public Color res = new(1f, 0.886f, 0.482f, 1f);
            [Tooltip("Successful activation.")]
            public Color activation = new(1f, 0.97f, 0.82f, 1f);
        }

        [Serializable]
        public sealed class RenderingSettings
        {
            [Tooltip("Unlit, vertex-coloured sprite material (the HitEffect one works).")]
            public Material material;
            public string layer = "PixelWorldVFX";
            public int sortingOrder = 50;
            [Min(0f)] public float groundHeight = 0.08f;
        }

        [Serializable]
        public struct GlyphSprites
        {
            public Sprite outline;
            public Sprite filled;
        }

        [Serializable]
        public sealed class ReceptorSettings
        {
            [Tooltip("Add a universal hollow receptor circle to each available REV. Off keeps the authored footprint look.")]
            public bool showReceptor;
            [Tooltip("Universal hollow receptor shared by every REV effect.")]
            public Sprite ringOutline;
            public Sprite ringFilled;
            public GlyphSprites amp;
            public GlyphSprites burst;
            public GlyphSprites encore;
            public GlyphSprites reprise;
            public GlyphSprites sustain;
            [Tooltip("Receptor diameter as a fraction of the footprint diameter.")]
            [Range(0.2f, 1f)] public float footprintFraction = 0.6f;
            [Min(0.1f)] public float maxDiameter = 1.6f;
            [Tooltip("Glyph diameter relative to the receptor.")]
            [Range(0.2f, 1f)] public float glyphScale = 0.55f;
            [Tooltip("Show the effect glyph inside an available REV. Off keeps every REV a plain hollow circle.")]
            public bool showGlyph;
            [Tooltip("Show the filled effect glyph briefly after a successful activation.")]
            public bool showGlyphOnActivation;
            [Range(0f, 1f)] public float ringAlpha = 0.85f;
            [Range(0f, 1f)] public float glyphAlpha = 0.8f;
            [Min(0f)] public float pulseSpeed = 2.2f;
            [Range(0f, 0.3f)] public float pulseAmount = 0.06f;
            [Min(0f)] public float fadeInDuration = 0.15f;
            [Min(0f)] public float expiryFadeDuration = 1f;
            [Header("Ambient particles")]
            public Sprite particleSprite;
            [Min(0f)] public float particleRate = 2f;
            [Min(0.05f)] public float particleLifetime = 1.2f;
            [Min(0.01f)] public float particleSize = 0.08f;
            [Min(0f)] public float particleRise = 0.25f;
        }

        [Serializable]
        public sealed class AttackAccentSettings
        {
            [Tooltip("Show shape-following gold accents on RES-capable attacks.")]
            public bool show;
            [Tooltip("Filled symbol travelling with the attack. Leave empty for none.")]
            public Sprite token;
            [Min(0.05f)] public float size = 0.45f;
            [Range(0f, 1f)] public float alpha = 0.9f;
            [Tooltip("Pale white-gold centre as a fraction of the token. Zero for a flat token.")]
            [Range(0f, 0.9f)] public float coreScale = 0.45f;
            [Min(0f)] public float pulseSpeed = 8f;
            [Range(0f, 0.5f)] public float pulseAmount = 0.12f;
            [Header("Trail")]
            public Sprite trailSprite;
            [Tooltip("Particles per world unit travelled.")]
            [Min(0f)] public float trailRate = 6f;
            [Min(0.05f)] public float trailLifetime = 0.25f;
            [Min(0.01f)] public float trailSize = 0.14f;
            [Min(0.01f)] public float carryPulseDuration = 0.18f;
            [Min(1f)] public float carryPulseScale = 1.5f;
            [Min(0.01f)] public float areaDuration = 0.1f;
            [Min(0.005f)] public float edgeWidth = 0.035f;
        }

        [Serializable]
        public sealed class ActivationSettings
        {
            [Tooltip("The RES symbol travels into the receptor over this time.")]
            [Min(0.01f)] public float completeDuration = 0.14f;
            [Tooltip("Filled white-gold symbol scale punch.")]
            [Min(1f)] public float snapScale = 1.12f;
            [Min(0.01f)] public float snapDuration = 0.08f;
            [Tooltip("Time the filled symbol lingers and fades after the snap.")]
            [Min(0f)] public float holdDuration = 0.12f;
            [Header("Footprint outline")]
            [Tooltip("The REV's own outline starts this much larger and contracts onto the footprint.")]
            [Min(1f)] public float convergeScale = 1.5f;
            [Min(0.005f)] public float outlineWidth = 0.07f;
            [Range(0f, 1f)] public float fillAlpha = 0.9f;
            [Min(0.01f)] public float releaseDuration = 0.3f;
            [Min(1f)] public float releaseScale = 1.5f;
            [Range(0.1f, 1f)] public float deliveryFlashScale = 0.45f;
            [Header("Impact flash")]
            [Tooltip("Horizontal strip of equally wide frames, played once.")]
            public Texture2D flashStrip;
            [Min(1)] public int flashFrameCount = 11;
            [Min(0.01f)] public float flashFrameDuration = 0.011f;
            [Min(0.01f)] public float flashScale = 1.4f;
            [Min(1f)] public float pixelsPerUnit = 50f;
            [Header("Shockwave")]
            public Sprite shockwaveSprite;
            [Min(0.01f)] public float shockwaveDuration = 0.3f;
            [Min(0.01f)] public float shockwaveStartDiameter = 0.4f;
            [Min(0.01f)] public float shockwaveEndDiameter = 3f;
            [Range(0f, 1f)] public float shockwaveAlpha = 0.8f;
            [Header("Radial particles")]
            public Sprite particleSprite;
            [Range(0, 32)] public int particleCount = 12;
            [Min(0.05f)] public float particleLifetime = 0.35f;
            [Min(0f)] public float particleSpeed = 2.4f;
            [Min(0.01f)] public float particleSize = 0.16f;
        }

        [Serializable]
        public sealed class SustainSettings
        {
            [Tooltip("Energy of an activated Sustain field.")]
            public Color fieldColor = new(1f, 0.88f, 0.4f, 1f);
            public Color backgroundColor = new(0.3f, 0.24f, 0.05f, 1f);
            [Tooltip("Spinning outline marking a Sustain field that has already been activated.")]
            public Sprite ring;
            [Range(0f, 1f)] public float ringAlpha = 0.9f;
            [Tooltip("Degrees per second.")]
            public float ringSpin = 60f;
            [Range(0.5f, 1.2f)] public float ringFraction = 0.95f;
            [Min(0f)] public float fadeDuration = 0.5f;
        }

        [NonSerialized] private Sprite[] _flashFrames;
        [NonSerialized] private Texture2D _flashSource;
        [NonSerialized] private Sprite[] _noteFrames;

        internal int Layer
        {
            get
            {
                var layer = LayerMask.NameToLayer(rendering.layer);
                return layer < 0 ? 0 : layer;
            }
        }

        internal GlyphSprites GetGlyph(ReverberationGlyph glyph)
        {
            switch (glyph)
            {
                case ReverberationGlyph.Amp: return receptor.amp;
                case ReverberationGlyph.Burst: return receptor.burst;
                case ReverberationGlyph.Encore: return receptor.encore;
                case ReverberationGlyph.Reprise: return receptor.reprise;
                default: return receptor.sustain;
            }
        }

        /// <summary>Flat sprite lying on the ground plane, tinted per instance.</summary>
        internal SpriteRenderer CreateGroundSprite(string objectName, Transform parent, Sprite sprite, int orderOffset)
        {
            var go = new GameObject(objectName) { layer = Layer };
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = rendering.material;
            renderer.sprite = sprite;
            renderer.sortingOrder = rendering.sortingOrder + orderOffset;
            return renderer;
        }

        /// <summary>Stopped, world-space particle emitter using one of the selected sprites.</summary>
        internal ParticleSystem CreateParticles(string objectName, Transform parent, Sprite sprite, float lifetime, float size)
        {
            var go = new GameObject(objectName) { layer = Layer };
            go.transform.SetParent(parent, false);
            var particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = Mathf.Max(0.1f, lifetime);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = lifetime;
            main.startSize = size;
            main.maxParticles = 96;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var shrink = particles.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = rendering.material;
            renderer.sortingOrder = rendering.sortingOrder + 2;
            if (sprite != null)
            {
                var block = new MaterialPropertyBlock();
                block.SetTexture("_MainTex", sprite.texture);
                renderer.SetPropertyBlock(block);
            }
            return particles;
        }

        /// <summary>One shared activation sequence at the receptor: flash, shockwave and radial particles.</summary>
        internal void PlayActivationBurst(Vector3 ground, bool includeShockwave = true)
        {
            if (rendering.material == null) return;
            var settings = activation;
            ground.y = rendering.groundHeight;
            PlayFragments(ground);
            if (motif.musicNotes != null)
            {
                if (_noteFrames == null || _noteFrames.Length != motif.noteFrames)
                {
                    _noteFrames = new Sprite[motif.noteFrames];
                    for (var i = 0; i < _noteFrames.Length; i++)
                    {
                        var x = i % motif.noteColumns * motif.noteCellSize;
                        var y = motif.musicNotes.height - (i / motif.noteColumns + 1) * motif.noteCellSize;
                        _noteFrames[i] = Sprite.Create(motif.musicNotes, new Rect(x, y, motif.noteCellSize, motif.noteCellSize),
                            new Vector2(0.5f, 0.5f), activation.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                    }
                }
                HitSpriteAnimation.Spawn(ground + Vector3.up * (motif.height + 0.2f), _noteFrames,
                    motif.noteFrameDuration, motif.noteScale, Color.white, rendering.material, Layer);
            }

            if (settings.flashStrip != null)
            {
                PrepareFlashFrames();
                HitSpriteAnimation.Spawn(ground + Vector3.up * 0.3f, _flashFrames, settings.flashFrameDuration,
                    settings.flashScale, colors.activation, rendering.material, Layer);
            }

            if (includeShockwave && settings.shockwaveSprite != null) ResonanceShockwave.Spawn(this, ground);

            if (settings.particleSprite != null && settings.particleCount > 0)
            {
                var particles = CreateParticles("Resonance burst", null, settings.particleSprite,
                    settings.particleLifetime, settings.particleSize);
                particles.transform.position = ground;
                var main = particles.main;
                main.startSpeed = settings.particleSpeed;
                main.startColor = colors.activation;
                main.stopAction = ParticleSystemStopAction.Destroy;
                var shape = particles.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Hemisphere;
                shape.radius = 0.15f;
                shape.rotation = new Vector3(90f, 0f, 0f);
                var velocity = particles.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                // unity needs all three velocity curves in the same mode
                velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                velocity.y = new ParticleSystem.MinMaxCurve(0.7f, 2.5f);
                velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                particles.Emit(settings.particleCount);
                particles.Play();
            }
        }

        internal void PlayFragments(Vector3 position)
        {
            foreach (var sprite in new[] { motif.fragment, motif.streak })
            {
                if (sprite == null) continue;
                var ps = CreateParticles("Harmonic fragments", null, sprite, 0.65f, 0.12f);
                ps.transform.position = position + Vector3.up * motif.height;
                var main = ps.main;
                main.startColor = colors.activation;
                main.startSpeed = new ParticleSystem.MinMaxCurve(motif.fragmentSpeed.x, motif.fragmentSpeed.y);
                main.startLifetime = new ParticleSystem.MinMaxCurve(motif.fragmentLifetime.x, motif.fragmentLifetime.y);
                main.startSize = new ParticleSystem.MinMaxCurve(motif.fragmentSize.x, motif.fragmentSize.y);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = 0.18f;
                main.stopAction = ParticleSystemStopAction.Destroy;
                var shape = ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Hemisphere;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                shape.radius = 0.18f;
                ps.Emit(sprite == motif.streak ? motif.streakCount : motif.fragmentCount);
                ps.Play();
            }
        }

        private void PrepareFlashFrames()
        {
            var settings = activation;
            if (settings.flashStrip == null) return;
            if (_flashSource != settings.flashStrip || _flashFrames == null || _flashFrames.Length != settings.flashFrameCount)
            {
                _flashSource = settings.flashStrip;
                var count = Mathf.Max(1, settings.flashFrameCount);
                var width = _flashSource.width / count;
                _flashFrames = new Sprite[count];
                for (var i = 0; i < count; i++)
                    _flashFrames[i] = Sprite.Create(_flashSource, new Rect(i * width, 0, width, _flashSource.height),
                        new Vector2(0.5f, 0.5f), settings.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            }
        }

        internal void PlayDamage(Vector3 point, Vector3 direction, float actualDamage)
        {
            if (actualDamage > 0f) damageFeedback?.Play(new HitEffectRequest(point, direction, actualDamage, HitEffectRequest.Type.Resonance), false);
        }

        internal void PlayDeliveryFlash(Vector3 ground)
        {
            if (UnifiedEnabled)
            {
                ResonanceUnifiedVisual.PlayDelivery(this, ground);
                return;
            }
            // reuse the flash frames without another burst or audio event
            PrepareFlashFrames();
            if (rendering.material == null || activation.flashStrip == null || _flashFrames == null || _flashFrames.Length == 0) return;
            ground.y = rendering.groundHeight + 0.15f;
            HitSpriteAnimation.Spawn(ground, _flashFrames, activation.flashFrameDuration,
                activation.flashScale * activation.deliveryFlashScale, colors.activation, rendering.material, Layer);
        }
    }
}
