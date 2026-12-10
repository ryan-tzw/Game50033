using UnityEngine;

namespace Game50033
{
    [CreateAssetMenu(menuName = "Crescendo/Bosses/Mafia Fire")]
    public sealed class MafiaFireTuning : ScriptableObject
    {
        [Header("Presentation")]
        public VolumetricFireVolume volumePrefab;
        public Material boundaryMaterial;
        public BossTelegraphAppearance warningAppearance;
        public BaseTelegraphEffect molotovWarning;
        public Sprite bottle;
        public Material bottleMaterial;
        public BossAttackAudioTuning poolAudio;
        [Tooltip("Closing ring: Release Sound plays when the warning appears, Landing plays once when the ring ignites, Fire Loop plays for the hold time, then fades out.")]
        public BossAttackAudioTuning ringAudio;
        [Tooltip("Seconds the ring fire sound plays at full volume before it starts fading.")]
        [Min(0f)] public float ringAudioHoldSeconds = 10f;
        [Tooltip("Seconds the ring fire sound takes to fade to silence; 0 cuts it instantly.")]
        [Min(0f)] public float ringAudioFadeSeconds = 5f;
        [Min(.01f)] public float outlineWidth = .11f;
        [Range(0f, 1f)] public float activeFill = .11f;
        [Min(0f)] public float heightScale = .42f;
        [Min(0f)] public float densityScale = .48f;
        [Min(0f)] public float jetDensityScale = .22f;
        [Min(0f)] public float poolFadeSeconds = .65f;

        [Header("Soft Cel Shading Overrides")]
        public VolumetricFireTuning closingRingShading;
        public VolumetricFireTuning sweepShading;
        public VolumetricFireTuning poolShading;
        public VolumetricFireTuning impactShading;

        [Header("Molotov")]
        [Min(.05f)] public float flightSeconds = 1.25f;
        [Min(0f)] public float flightApex = 3.5f;
        [Min(0f)] public float flightRevolutions = 3f;
        [Range(0f, .95f)] public float apexDriftFraction = .30f;
        [Range(.01f, 1f)] public float apexSpeedFraction = .25f;
        [Min(.05f)] public float poolRadius = .75f;
        [Min(.01f)] public float poolSeconds = 3f;
        [Min(.01f)] public float burstSeconds = .18f;

        [Header("Molotov Effects")]
        public Material molotovVisualMaterial;
        [Min(0f)] public float molotovTrailSeconds = .13f;
        [Min(0f)] public float molotovTrailWidth = .15f;
        [Min(0f)] public float molotovShadowRadius = .30f;
        [Range(0f, 1f)] public float molotovShadowOpacity = .45f;
        [Range(0, 64)] public int molotovShardCount = 16;
        [Min(0f)] public float molotovShardTravel = .85f;
        [Min(.01f)] public float molotovShardSeconds = .58f;
        [Min(0f)] public float molotovShardSize = .13f;
        public Color molotovShardColor = new(.424f, .569f, .396f);

        internal float MolotovFlightSeconds => Mathf.Max(.05f, flightSeconds);

        [Header("Flamethrower")]
        [Min(1)] public int arms = 4;
        [Min(.1f)] public float armLength = 15f;
        [Min(.05f)] public float jetHalfWidth = .42f;
        [Min(.1f)] public float travelSpeed = 8f;
        [Min(.1f)] public float rotationSpeed = 17.5f;
        [Min(.05f)] public float jetHeight = .85f;
        [Min(.05f)] public float trailHeight = .36f;
        [Min(0f)] public float trailDensity = 2.15f;
        [Min(.01f)] public float trailSeconds = 1.2f;
        [Min(.01f)] public float trailFadeSeconds = .3f;

        internal VolumetricFireSweep CreateSweep(Vector3 centre, float startsAt, float angle, float duration, float arenaRadius) =>
            new(centre, startsAt, angle, duration,
                new Vector4(Mathf.Min(armLength, arenaRadius), jetHalfWidth, 2f * Mathf.PI / Mathf.Max(1, arms), Mathf.Max(.1f, travelSpeed)),
                Mathf.Max(.1f, rotationSpeed) * Mathf.Deg2Rad,
                new Vector4(trailSeconds, trailFadeSeconds, trailHeight, trailDensity));

        [Header("Phase Two")]
        public Vector2 fallbackArenaHalfSize = new(8.4f, 7.1f);
        [Min(.1f)] public float safeRadius = 5.5f;
        [Min(0f)] public float warningSeconds = 3f;
        [Min(.01f)] public float spreadSeconds = 3.5f;
        [Min(0f)] public float settleSeconds = 1f;
        [Min(.05f)] public float ringWidth = .75f;
        [Min(.05f)] public float ringHeight = .85f;
        [Min(0f)] public float ringDensity = 1.15f;
        [Min(0f)] public float ringEmission = .63f;
        [Range(0f, 1f)] public float exteriorEmbers = .7f;
        [Min(0f)] public float damageGrace = .15f;
        [Min(.02f)] public float damageInterval = .65f;
        [Min(1)] public int damage = 1;

        [Header("Ground Scorch")]
        [InspectorName("Scorch Opacity"), Range(0f, 1f)] public float scorchStrength = .68f;
        public Color scorchCharcoal = new(.17f, .115f, .10f);
        public Color scorchAsh = new(.34f, .235f, .185f);
        [Min(.01f)] public float scorchNoiseScale = .8f;
        [Range(.25f, 4f)] public float scorchPatchContrast = 1.7f;
        [Range(0f, 2f)] public float scorchHeatIntensity = .75f;
        [Min(.01f)] public float scorchCoolingSeconds = 1.6f;
        [Range(0f, 1f)] public float scorchEmberDensity = .24f;
        [Range(0f, 1f)] public float scorchFissureDensity = .26f;
        [Min(0f)] public float scorchBeyondArena = 4f;
        [Min(0f)] public float scorchFadeSeconds = 1.5f;
    }
}
