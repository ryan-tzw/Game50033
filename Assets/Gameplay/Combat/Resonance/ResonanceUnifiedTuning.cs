namespace Game50033
{
    using System;
    using UnityEngine;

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
        [Tooltip("Copy of the field aura material with the cutout shader, sheet tuning is inherited live")]
        public Material layeredAuraMaterial;
        [Tooltip("hit/electric are legacy frames and no longer drawn. beam is the in-flight RES tail, ring is the aura shockwave")]
        public Sprite[] hit, beam, ring, electric;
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
        [Range(0, .5f)] public float footprintAlpha = .16f;
        public float footprintWidth = .018f;
        internal Shape Get(ReverberationGlyph glyph)
        {
            if (shapes != null) foreach (var shape in shapes) if (shape.glyph == glyph) return shape;
            return null;
        }
    }
}
