namespace Game50033
{
    using UnityEngine;

    // appearance only
    public sealed class ResonanceCentreArtwork : ScriptableObject
    {
        public ReverberationGlyph glyph;
        public Color whiteGold;
        public float fillSeconds;
        public float holdSeconds;
        public float settleSeconds;
        public float idleMotion;
        public int particleCount;
        public float referenceDiameter;
        public float backgroundTintScale;
        public float particleLifetime;
        public float Duration => fillSeconds + holdSeconds + settleSeconds;
    }
}
