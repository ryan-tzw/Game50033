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
        public Material auraMaterial, spriteMaterial, combustionMaterial, sparkMaterial;
        [Tooltip("REV sheet material. The original field still supplies the shape, noise and colour.")]
        public Material layeredAuraMaterial;
        [Tooltip("hit/electric are legacy frames and no longer drawn. beam is the in-flight RES tail, ring is the aura shockwave")]
        public Sprite[] hit, beam, ring, electric;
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

        [Header("Burst timing / presentation seconds")]
        [Range(.02f, .1f)] public float fillSeconds = .09f;
        [Range(.01f, .07f)] public float transferSeconds = .07f;
        [Range(.09f, .15f)] public float eruptionSeconds = .105f;
        [Range(.11f, .2f)] public float structureGoneSeconds = .125f;
        [Range(.25f, .3f)] public float primaryEndSeconds = .3f;
        [Range(.3f, .4f)] public float residualEndSeconds = .38f;
        public Color whiteGold = new(1, .88f, .62f, 1);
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
        [Header("Pixel discharge: CC0 pvfx-foundry sheets (see Art/Unified/Pixel/PROVENANCE.txt)")]
        [Tooltip("plays at the contact point")]
        public Texture2D contactSheet;
        [Tooltip("plays at the field centre on eruption")]
        public Texture2D flashSheet;
        public Vector2Int contactCell = new(64, 64), flashCell = new(48, 48);
        public int sheetColumns = 8, contactFirstFrame = 1, contactFrameCount = 6, flashFirstFrame = 1, flashFrameCount = 6;
        [Range(1, 4)] public float contactGain = 1.5f, flashGain = 1.4f;
        public float impactSize = 1, flashSize = 2.2f, combustionImpactSeconds = .17f;
        [Header("Angular pixel sparks")]
        [Range(0, 30)] public int residualSparkCount = 12;
        public Vector2 sparkSpeed = new(2.2f, 4.4f), sparkLifetime = new(.14f, .26f), sparkSize = new(.045f, .085f);
        [Range(0, .5f)] public float sparkGoldFraction = .2f;
        public float sparkGravity = 1.2f, sparkStretch = .07f;
        [Range(0, .4f)] public float shockwaveStrength = .14f;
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
