using UnityEngine;

namespace Game50033
{
    [CreateAssetMenu(menuName = "Crescendo/Bosses/Discordance Visuals")]
    public sealed class DiscordanceVisualTuning : ScriptableObject
    {
        [Header("Ink")]
        public Color darkInk = new Color(.18f, .08f, .25f);
        public Color violetInk = new Color(.49f, .275f, .682f);
        public Color brightInk = new Color(.75f, .43f, .89f);
        public Color lilacInk = new Color(.89f, .70f, .96f);
        public Color sweepInk = new Color(.953f, .894f, .812f);
        [Min(0f)] public float stageOneIntensity = .45f;
        [Min(0f)] public float stageTwoIntensity = .95f;
        [Min(0f)] public float overchargedIntensity = 1.42f;
        [Min(0f)] public float motionSpeed = 1f;

        [Header("Meter")]
        [Min(0f)] public float meterSpray = 1f;
        [Tooltip("Size multiplier for the main particles falling from the meter.")]
        [Min(0f)] public float meterFleckSize = 1.6f;
        [Tooltip("Size multiplier for the fragments released when a meter particle splits.")]
        [Min(0f)] public float meterFleckFragmentSize = 1.3f;
        [Min(0f)] public float meterOverprintOffset = 1.45f;
        [Min(0f)] public float stageTwoShake = .65f;
        [Min(0f)] public float overchargedShake = 1.7f;
        [Header("Resonance Meter Feedback")]
        public bool showResonanceFlight = true;
        public Color resonanceGold = new Color(1f, .76f, .33f);
        [Min(.01f)] public float resonanceFlightDuration = .68f;
        [Min(0f)] public float flightBend = 80f;
        [Range(1f, 4f)] public float flightAcceleration = 2f;
        [Min(1f)] public float sparkleDiameter = 76f;
        [Range(.1f, 1f)] public float sparkleArrivalScale = .72f;
        [Tooltip("Screen-space glow intensity for the travelling sparkle.")]
        [Min(0f)] public float sparkleGlowIntensity = 1.35f;
        public float sparkleSpinSpeed = 420f;
        [Min(0f)] public float sparkleTrailDuration = .16f;
        [Range(0, 64)] public int sparkleTrailParticleCount = 28;
        [Range(0f, 1f)] public float sparkleTrailSpacingRandomness = .85f;
        [Tooltip("Minimum and maximum trail particle diameter in UI units.")]
        public Vector2 sparkleTrailSizeRange = new Vector2(1.5f, 6f);
        [Range(0f, 1f)] public float sparkleTrailOpacity = .65f;
        [Range(0f, 1f)] public float sparkleRibbonOpacity = .48f;
        [Min(0f)] public float launchFlashStrength = 1.1f;

        [Header("Resonance Meter Impact")]
        [Min(.01f)] public float meterReductionDuration = .25f;
        [Min(.01f)] public float meterImpactDuration = .16f;
        [Min(0f)] public float meterImpactIntensity = 1.35f;
        [Min(0f)] public float meterImpactSize = 68f;
        [Range(0, 32)] public int impactBurstParticleCount = 12;
        [Min(0f)] public float impactBurstSpread = 42f;
        [Min(0f)] public float impactStreakLength = 15f;
        [Min(0f)] public float impactShakeAmplitude = 2.5f;
        [Min(0f)] public float impactShakeDuration = .11f;
        [Min(0f)] public float meterFlareWidth = 24f;
        [Min(0f)] public float residualSparkleLifetime = .23f;

        [Header("Boss Aura")]
        public Material auraMaterial;
        [Tooltip("I = 1, II = 2, Max = 3, Off = 4. This applies to all visual stage controls.")]
        [Range(1, 4)] public int outlineStage = 1;
        [Tooltip("Width in reference pixels, mapped to the boss sprite scale.")]
        [Min(0f)] public float outlineWidth = 1.7f;
        [Range(0f, 1f)] public float outlineOpacity = .72f;
        [Range(1, 4)] public int glowStage = 1;
        [Min(0f)] public float glowStrength = 1.55f;

        [Header("Angular Shards")]
        [Range(1, 4)] public int shardStage = 1;
        [Min(0f)] public float shardDensity = 1.4f;
        [Min(0f)] public float shardRate = 1.75f;
        [Min(0f)] public float shardSize = 1.2f;
        [Min(0f)] public float shardSpread = .8f;
        public Color shardViolet = new Color(.32f, .16f, .48f);
        public Color shardPlum = new Color(.12f, .10f, .16f);

        [Header("Erupting Ink")]
        [Range(1, 4)] public int inkStage = 2;
        [Min(0f)] public float inkDensity = .8f;
        [Min(0f)] public float inkStrength = .85f;
        [Min(0f)] public float inkWidth = .85f;

        [Header("Overprints and Travelling Wisps")]
        [Range(1, 4)] public int printStage = 2;
        [Min(0f)] public float printOpacity = .85f;
        [Range(1, 4)] public int ribbonStage = 2;
        [Min(0f)] public float ribbonWidth = .8f;
        [Range(0f, 1f)] public float ribbonOpacity = .8f;

        [Header("Pressure Volume")]
        public Material volumeMaterial;
        [Range(1, 4)] public int shellStage = 3;
        [Min(0f)] public float shellDensity = .8f;
        [Min(.01f)] public float shellSize = .96f;
        [Range(0f, 1f)] public float shellTexture = 1f;
        [Min(0f)] public float shellDetailScale = .41f;
        [Range(0, 8)] public int shellBands = 4;
        [Range(0f, 1f)] public float shellTaper = 1f;
        [Min(0f)] public float shellRim = .04f;
        [Min(0f)] public float shellReach = 1f;
        [Min(0f)] public float shellBreakup = .8f;
        [Min(0f)] public float shellWispSpread = 1.15f;
        [Min(0f)] public float shellAgitation = 1.05f;
        [Min(0f)] public float shellEdge = 1f;
        [Min(.01f)] public float shellSoft = .27f;
        [Min(0f)] public float shellFlow = 1.05f;
        [Tooltip("Strength of the purple foreground tint on the boss sprite.")]
        [Range(0f, 1f)] public float tint = .75f;

        [Header("Boss Stage Impact")]
        [Min(0f)] public float impactStrength = .8f;
        [Min(0f)] public float impactSize = .9f;
        [Min(0f)] public float impactPattern = 1f;
        [Min(.01f)] public float impactDuration = .6f;

        [Header("Feedback")]
        [Min(.01f)] public float thresholdPulseDuration = .55f;
        [Min(0f)] public float thresholdPulseStrength = 1f;
        [Min(.01f)] public float resonanceDuration = .8f;
        [Range(0f, 1f)] public float resonanceSuppression = .88f;

        internal float Intensity(int level) => level switch
        {
            1 => stageOneIntensity,
            2 => stageTwoIntensity,
            >= 3 => overchargedIntensity,
            _ => 0f
        };

        internal void ShardColors(int index, out Color fill, out Color backing)
        {
            var dark = index % 5 < 2;
            fill = dark ? shardViolet : index % 3 == 0 ? lilacInk : brightInk;
            backing = dark ? brightInk : shardPlum;
        }
    }
}
