using UnityEngine;

namespace Game50033
{
    [CreateAssetMenu(menuName = "Crescendo/Boss 3/Club Lighting")]
    public sealed class Boss3ClubLightingTuning : ScriptableObject
    {
        public enum ActivationPattern { Continuous, AlternatingPairs, Chase, BeatPulse }

        [Header("Movement Choreography")]
        [Min(0f), Tooltip("Target motion in degrees per second.")] public float movementSpeed = 22f;
        [Tooltip("Maximum sweep travel on X and Z, in world units.")] public Vector2 sweepRange = new(1.65f, 1.15f);
        [Tooltip("Radii of the orbit traced by the spotlight target points.")] public Vector2 orbitRadii = new(5.4f, 3.4f);
        [Min(0.1f)] public float minimumPatternDuration = 8f;
        [Min(0.1f)] public float maximumPatternDuration = 16f;
        [Min(0f)] public float patternBlendDuration = 2f;
        [Range(5f, 90f)] public float outerSpotAngle = 33f;
        [Range(0.1f, 0.95f)] public float innerAngleFraction = 0.70f;
        [Min(0.1f), Tooltip("Range of each fixture during the club show, in world units.")]
        public float spotlightRange = 19f;
        [Range(5f, 80f), Tooltip("Maximum tilt from vertical. Keeps beams from grazing the floor at shallow angles.")]
        public float maximumTilt = 24f;

        [Header("Activation Choreography")]
        public ActivationPattern[] activationPatterns =
        {
            ActivationPattern.Continuous, ActivationPattern.AlternatingPairs,
            ActivationPattern.Chase, ActivationPattern.BeatPulse
        };
        [Min(0.1f)] public float minimumActivationPatternDuration = 8f;
        [Min(0.1f)] public float maximumActivationPatternDuration = 16f;
        [Min(0.1f), Tooltip("Time between steps during Alternating Pairs and Chase.")]
        public float activationStepInterval = 1f;
        [Min(0.1f), Tooltip("Minimum time between switches, including both edges of a beat pulse.")]
        public float minimumSwitchInterval = 0.5f;
        [Min(0.1f), Tooltip("How long Beat Pulse holds all four lights on. The minimum switch interval also applies.")]
        public float beatPulseDuration = 0.5f;
        [Range(0.001f, 1f), Tooltip("Bass rise above its recent level required for a beat. Lower values detect smaller beats.")]
        public float beatThreshold = 0.055f;
        [Min(0f), Tooltip("Fixed intensity for each spotlight when switched on.")]
        public float activeIntensity = 90f;

        [Header("Colour and Neon Audio")]
        public Color[] phase1Palette =
        {
            new(0.58f, 0.46f, 1f), new(0.40f, 0.78f, 1f),
            new(0.92f, 0.43f, 0.9f), new(0.47f, 0.64f, 1f)
        };
        public Color[] phase2Palette =
        {
            new(0.53f, 0.29f, 1f), new(0.20f, 0.85f, 1f),
            new(1f, 0.28f, 0.83f), new(0.33f, 0.60f, 1f)
        };
        [Min(1), Tooltip("Number of the lowest spectrum bands averaged into the pulse.")] public int bassBands = 3;
        [Min(0f)] public float audioSensitivity = 1.28f;
        [Min(0.1f)] public float pulseRise = 9f;
        [Min(0.1f)] public float pulseDecay = 4f;
        [Min(0f)] public float neonEmissionStrength = 0.16f;

        [Header("Phase Two")]
        [Min(0f)] public float phaseBlendDuration = 1.6f;
        [Min(0f)] public float phase2MovementMultiplier = 1.45f;
        [Min(0f)] public float phase2PulseMultiplier = 1.25f;

        [Header("Atmospheric Beams")]
        [Range(0f, 1f)] public float beamOpacity = 0.19f;
        [Range(0.05f, 1f)] public float beamSoftness = 0.75f;
        [Min(0.1f), Tooltip("Maximum beam length, in world units. The spotlight's range also applies.")]
        public float beamLength = 17f;
        [Range(0f, 1f)] public float noiseStrength = 0.3f;
    }
}
