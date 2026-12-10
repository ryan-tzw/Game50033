namespace Game50033
{
    using System;
    using UnityEngine;

    public enum RevFootprintMotion { Orbit, SlowFlicker, OrbitWithSlowFlicker }

    // visual tunings
    [CreateAssetMenu(menuName = "Game50033/Tuning/Unified Resonance")]
    public sealed class ResonanceUnifiedTuning : ScriptableObject
    {
        [Serializable]
        public sealed class Shape
        {
            public ReverberationGlyph glyph;
            public Mesh[] meshes;
            public Vector3[] positions, scales;
            public Quaternion[] rotations;
            public Bounds bounds;
            public Texture2D mask;
            public Vector3[] emissionPoints;
            public float surfaceHeight;
            public float Diameter => Mathf.Max(bounds.size.x, bounds.size.z);
        }
        public Shape[] shapes;
        public Mesh fillMesh;
        public Material auraMaterial;
        [Tooltip("REV sheet material. The original field still supplies the shape, noise and colour.")]
        public Material layeredAuraMaterial;
        [Header("REV field animation")]
        [Range(0f, 1f)] public float fieldFlowStrength = 0.85f;
        [Range(0f, 0.15f)] public float fieldFlowDistortion = 0.045f;
        [Min(0f)] public float ampFieldSpeed = 1f;
        [Min(0f)] public float burstFieldSpeed = 1f;
        [Min(0f)] public float encoreFieldSpeed = 1f;
        [Min(0f)] public float repriseFieldSpeed = 1f;
        [Min(0f)] public float sustainFieldSpeed = 1f;

        [Header("REV flow strength multipliers")]
        [Range(0f, 2f)] public float ampFlowStrengthMultiplier = 1f;
        [Range(0f, 2f)] public float burstFlowStrengthMultiplier = 1f;
        [Range(0f, 2f)] public float encoreFlowStrengthMultiplier = 1f;
        [Range(0f, 2f)] public float repriseFlowStrengthMultiplier = 1f;
        [Range(0f, 2f)] public float sustainFlowStrengthMultiplier = 1f;

        [Header("REV field colour")]
        [Tooltip("Saturation of the field layers. 1 uses the original instrument tint.")]
        [Range(0f, 2f)] public float fieldSaturation = 1.2f;
        [Tooltip("How much white to mix into the moving currents. The previous value was 0.38.")]
        [Range(0f, 1f)] public float fieldFlowWhiteMix = 0.2f;

        [Header("REV field glyphs")]
        [Tooltip("Nominal glyph size in the 640 × 360 gameplay render.")]
        [Range(6f, 22f)] public float fieldGlyphSize = 12f;
        [Range(0f, 1f)] public float fieldGlyphOpacity = 0.72f;
        [Range(0f, 2f)] public float fieldGlyphIntensity = 1.2f;
        [Tooltip("Opacity mask rasterized from the Burst field glyph SVG.")]
        public Texture2D burstFieldGlyph;
        [Tooltip("Shared alpha mask atlas containing Amp, Encore, Reprise and Sustain, left to right.")]
        public Texture2D fieldGlyphAtlas;

        internal Texture2D GlyphMask(ReverberationGlyph glyph, out Rect uv)
        {
            if (glyph == ReverberationGlyph.Burst)
            {
                uv = new Rect(0f, 0f, 1f, 1f);
                return burstFieldGlyph;
            }

            int column = glyph switch
            {
                ReverberationGlyph.Amp => 0,
                ReverberationGlyph.Encore => 1,
                ReverberationGlyph.Reprise => 2,
                ReverberationGlyph.Sustain => 3,
                _ => -1
            };
            uv = new Rect(column * .25f, 0f, .25f, 1f);
            return column >= 0 ? fieldGlyphAtlas : null;
        }

        [Tooltip("How strongly the glyph follows the field's existing domain warp.")]
        [Range(0f, 1f)] public float glyphDistortionStrength = 0.3f;
        [Range(0f, 1f)] public float glyphBrightnessVariation = 0.15f;
        [Range(0f, 1f)] public float minimumGlyphBrightness = 0.85f;
        [Range(1f, 2f)] public float glyphEdgeDistortionMultiplier = 1.5f;

        [Header("REV glyph energy suppression")]
        [Tooltip("How strongly the moving energy dims behind the glyph. Zero disables suppression.")]
        [Range(0f, 1f)] public float glyphSuppressionStrength = 0.8f;
        [Tooltip("Outer radius as a multiple of the nominal glyph size.")]
        [Range(0.5f, 3f)] public float glyphSuppressionRadius = 1.5f;
        [Tooltip("Fraction of the radius over which the suppression fades out.")]
        [Range(0.05f, 1f)] public float glyphSuppressionSoftness = 0.72f;

        internal float FieldSpeed(ReverberationGlyph glyph) => glyph switch
        {
            ReverberationGlyph.Amp => ampFieldSpeed,
            ReverberationGlyph.Burst => burstFieldSpeed,
            ReverberationGlyph.Encore => encoreFieldSpeed,
            ReverberationGlyph.Reprise => repriseFieldSpeed,
            _ => sustainFieldSpeed
        };

        internal float FlowStrengthMultiplier(ReverberationGlyph glyph) => glyph switch
        {
            ReverberationGlyph.Amp => ampFlowStrengthMultiplier,
            ReverberationGlyph.Burst => burstFlowStrengthMultiplier,
            ReverberationGlyph.Encore => encoreFlowStrengthMultiplier,
            ReverberationGlyph.Reprise => repriseFlowStrengthMultiplier,
            _ => sustainFlowStrengthMultiplier
        };

        [Header("Procedural RES activation")]
        public Shader activationShader;
        [Min(0f)] public float activationIntensity = 1f;
        [Min(.01f)] public float contactDuration = .12f;
        [Min(.01f)] public float releaseDuration = .32f;
        [Min(0f)] public float burstReleaseDelay = .055f;
        [Min(.01f)] public float burstDuration = .5f;
        [Min(.01f)] public float areaAccentDuration = .28f;
        [Min(.01f)] public float replayGhostInterval = .026f;
        [Min(1f)] public float empoweredStandingIntensity = 1.3f;

        [Range(.01f, .4f)] public float transferSeconds = .24f;
        [Min(.01f)] public float impactSize = 1f, flashSize = 2.2f;
        public Color whiteGold = new(1, .88f, .62f, 1);

        [Header("REV activation identity")]
        public RevIdentitySettings revIdentity = new();

        [Serializable]
        public sealed class RevIdentitySettings
        {
            [Min(.02f)] public float ampContraction = .174f;
            [Min(.02f)] public float ampBodyEnd = .205f;
            [Min(.1f)] public float ampBeaconHeight = 1.85f;
            [Range(0f, 1f)] public float ampMoteDensity = .76f;
            [Range(.1f, 1.5f)] public float ampOrbit = .74f;
            [Min(.02f)] public float burstCharge = .16f;
            [Min(.2f)] public float burstRelease = .72f;
            [Min(0f)] public float encoreDelay = .135f;
            [Min(.02f)] public float encoreRiseTime = .34f;
            public Vector2 encoreHeight = new(.79f, .36f);
            [Min(.1f)] public float repriseTwist = .72f;
            [Tooltip("Capsule length including both caps, divided by its width.")]
            [Min(1f)] public float repriseFunnelAspect = 5f;
            [Tooltip("Maximum world-space radius of the elongated Reprise spiral.")]
            [Min(.01f)] public float repriseFunnelRadius = 1.65f;
            [Min(.05f)] public float sustainConversion = .46f;
            [Range(0, 120)] public int sustainConversionMotes = 92;
            [Min(.05f)] public float sustainPulseTime = .36f;
            [Min(0f)] public float sustainPulseReach = .48f;
            [Min(.05f)] public float sustainFlashTime = .24f;
            [Min(.02f)] public float sustainFade = .16f;
            [Range(0f, 60f)] public float sustainMotesPerSecond = 27f;
            [Min(.01f)] public float moteSize = .047f;
            [Min(0f)] public float moteIntensity = 1.35f;

            internal float BodyEnd(ReverberationGlyph glyph) => glyph switch
            {
                ReverberationGlyph.Amp => ampBodyEnd,
                ReverberationGlyph.Burst => burstCharge + .27f,
                ReverberationGlyph.Encore => encoreDelay + .43f,
                ReverberationGlyph.Reprise => .35f,
                _ => sustainConversion
            };

            internal static float Ease(float age, float start, float end) =>
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, age));

            internal bool UsesRepriseFunnel(float radius, float halfLength) =>
                (halfLength + radius) / Mathf.Max(.0001f, radius) >= repriseFunnelAspect;

            internal static float RewindScale(float age) =>
                (1f - .45f * Ease(age, .01f, .12f)) * (1f - .74f * Ease(age, .12f, .28f));

            internal float RewindAngle(float age) =>
                (1.8f * Ease(age, .01f, .12f) + 2.7f * Ease(age, .12f, .28f)) * (repriseTwist / .72f);
        }

        [Header("Revised activation")]
        public bool useRevisedActivation;
        public ActivationSettings revisedActivation = new();

        [Serializable]
        public sealed class ActivationSettings
        {
            [Range(.02f, .8f)] public float fieldRetention = .10f;
            [Range(.04f, 1f)] public float compressionDuration = .22f;
            [Range(0f, .5f)] public float releaseOverlap = .09f;
            [Range(.1f, 1.5f)] public float dissipationDuration = .62f;
            [Range(0f, .85f)] public float compressionStrength = .50f;
            [Range(1f, 8f)] public float compressionFlowSpeed = 3.5f;
            [Range(.25f, 2.5f)] public float contactSize = 1.2f;
            [Range(.1f, 3f)] public float contactIntensity = 1.25f;
            [Range(.5f, 3f)] public float strandThickness = 1.9f;
            [Range(0f, 2f)] public float strandTurbulence = 1.15f;
            [Range(3, 14)] public int ribbonCount = 10;
            [Range(.025f, .18f)] public float ribbonThickness = .085f;
            [Range(0f, .6f)] public float ribbonCurvature = .19f;
            [Range(.25f, 1.6f)] public float eruptionHeight = .95f;
            [Range(.25f, 1.5f)] public float radialSpread = .9f;
            [Range(.1f, 2f)] public float density = 1.2f;
            [Range(.1f, 2.5f)] public float emission = 1.25f;
            [Range(0f, 2f)] public float coreBrightness = 1.2f;
            [Range(.5f, 2f)] public float saturation = 1.15f;
            [Range(0f, 1f)] public float whiteCore = .48f;
            [Range(0f, 2f)] public float groundDischarge = .9f;
            [Range(0f, 1f)] public float fragmentDensity = .65f;
            [Range(.2f, 1f)] public float fragmentLifetime = .92f;

            internal float CompressionEnd => fieldRetention + compressionDuration;
            internal float ReleaseStart => Mathf.Max(fieldRetention, CompressionEnd - releaseOverlap);
            internal float FieldEnd => Mathf.Max(CompressionEnd, ReleaseStart + dissipationDuration * .32f);
        }
        [Header("Shaped energy")]
        [Range(.1f, 3)] public float intensity = 1.35f;
        [Range(0, 1)] public float bodyOpacity = .38f, currentOpacity = .8f;
        [Range(.05f, 2)] public float flowSpeed = .55f;
        [Range(1, 10)] public float noiseScale = 4;
        [Range(.1f, 3)] public float density = 1.2f;
        [Range(0, 2)] public float turbulence = .8f;
        [Range(.5f, .95f)] public float diamondInnerFraction = .79f;
        [Range(1, 16)] public float hollowEdgePixels = 8;
        [Range(0, 1)] public float hueRetention = .68f, coreWhiteness = .8f;
        [Header("Incoming RES / read-only candidate display")]
        [Range(.02f, .15f)] public float candidateSeconds = .1f;
        [Range(.01f, .3f)] public float candidateSeparationSeconds = .02f;
        public float incomingDiameter = .65f, trailWidth = .22f, trailLength = .8f;
        [Header("REV silhouette and footprint")]
        [Range(0f, 1f)] public float fieldOutlineOpacity = 0.28f;
        [Range(1, 4)] public int fieldOutlineWidth = 1;
        [Range(0.01f, 0.95f)] public float fieldOutlineThreshold = 0.15f;
        [Range(0f, 1f)] public float footprintAlpha = 0.60f;
        [Min(0.01f)] public float footprintWidth = 0.035f;
        public RevFootprintMotion footprintMotion = RevFootprintMotion.OrbitWithSlowFlicker;
        [Range(4, 40)] public int footprintOrbitCount = 22;
        [Tooltip("Distance travelled along the perimeter per second in Orbit mode.")]
        [Min(0f)] public float footprintOrbitSpeed = 0.85f;
        [Tooltip("Brightness relative to Orbit between pulses in Orbit + Slow Flicker.")]
        [Range(0f, 1f)] public float footprintOrbitFlickerMinimum = 0.18f;
        [Tooltip("Peak brightness relative to Orbit in Orbit + Slow Flicker.")]
        [Range(1f, 2.5f)] public float footprintOrbitFlickerPeak = 1.65f;
        [Tooltip("Spacing between candidate spark locations in Slow Flicker mode.")]
        [Min(0.1f)] public float footprintSpacing = 0.27f;
        [Range(0f, 1f)] public float footprintDensity = 0.58f;
        public Vector2 footprintLifetime = new(0.75f, 1.5f);
        internal Shape Get(ReverberationGlyph glyph)
        {
            if (shapes != null) foreach (var shape in shapes) if (shape.glyph == glyph) return shape;
            return null;
        }
    }
}
