namespace Game50033
{
    using UnityEngine;

    [CreateAssetMenu(menuName = "Game50033/Tuning/Boss 3", fileName = "Boss3Tuning")]
    public sealed class Boss3Tuning : ScriptableObject
    {
        internal const float SpiralLandingPoseDuration = 0.15f;

        [System.Serializable]
        public struct ElectricalImpact
        {
            [Tooltip("Visual radius in world units. The slam and kunai shockwaves use their damage radius instead.")]
            [Min(0.01f)] public float radius;
            [Tooltip("HDR brightness multiplier for the flash, arcs and shockwave.")]
            [Min(0f)] public float intensity;
            [Tooltip("Total impact lifetime. The initial flash lasts one quarter of this, up to 0.085 seconds.")]
            [Min(0.01f)] public float duration;
            [Tooltip("Maximum random angular offset of each spark from its radial direction.")]
            [Range(0f, 45f)] public float directionVariation;
        }

        [System.Serializable]
        public struct DoorDustBurst
        {
            [Min(0), Tooltip("Particles emitted on each side of the doorway.")]
            public int countPerSide;
            [Min(0f), Tooltip("Multiplier on the randomized puff size.")]
            public float sizeMultiplier;
            [Min(0f), Tooltip("Speed away from the doorway, in world units per second.")]
            public float outwardSpeed;
            [Min(0f), Tooltip("Speed along the wall toward the ends of the doorway.")]
            public float sidewaysSpeed;
            [Tooltip("Vertical speed in world units per second. Positive rises, negative falls.")]
            public float verticalSpeed;
        }

        [Header("Encounter")]
        [Min(1f)] public float maxHealth = 30000f;
        [Tooltip("Health at the phase-two transition, between zero and Max Health.")]
        [Min(0f)] public float phaseTwoHealth = 20000f;

        [Header("Phase 2 Transition")]
        [Min(0f), Tooltip("At this distance or farther, dash to the centre. Zero always uses ground movement.")]
        public float phaseDashDistance = 6f;
        [Min(0.1f), Tooltip("Failsafe for a blocked centre approach, in seconds.")]
        public float phaseApproachTimeout = 4f;
        [Min(0.01f)] public float phasePoundRiseDuration = 0.1f;
        [Min(0f)] public float phasePoundApexDuration = 0.6f;
        [Min(0f), Tooltip("Extra height reached halfway through the apex hang, in world units.")]
        public float phasePoundApexDriftHeight = 0.12f;
        [Min(0.01f)] public float phasePoundDropDuration = 0.1f;
        [Min(0f)] public float phasePoundHopHeight = 0.65f;
        [Min(0.01f)] public float phaseChargeDuration = 1.35f;
        [Min(0.01f)] public float phasePoundRecovery = 0.5f;
        [Min(0f), Tooltip("Seconds spent idle after the transition recovery, before Phase 2 movement and attacks.")]
        public float phasePostTransitionIdle = 1.5f;
        [Min(0f)] public float phasePoundPushRadius = 5f;
        [Min(0.01f)] public float phasePoundPushDuration = 0.24f;
        [Min(0.1f), Tooltip("Outward speed of the cosmetic dust front in world units per second.")]
        public float phasePoundDustExpansionSpeed = 17f;
        [Min(0f), Tooltip("Opacity and puff size of the ground-pound dust. Zero disables the dust.")]
        public float phasePoundDustIntensity = 1.3f;
        [Min(0f)] public float phasePoundShake = 0.085f;
        [Min(0f)] public float phaseSurgeShake = 0.14f;
        [Min(0f)] public float phaseShakeDuration = 0.24f;
        public Material phaseLightningMaterial;

        [Header("Phase 2 Overcharge")]
        [Min(0.1f), Tooltip("How far the one-shot overload arcs extend from the torso in world units.")]
        public float phaseOverloadBurstReach = 2.5f;
        [Min(0f), Tooltip("Brightness of the one-shot overload discharge. Zero disables the burst and sprite flash.")]
        public float phaseOverloadBurstBrightness = 2.2f;
        [Min(0.01f), Tooltip("Maximum lifetime in seconds of the main overload arcs and sparks. The sprite flash and residual sparks use separate timings.")]
        public float phaseOverloadBurstDuration = 0.30f;
        [Min(0f), Tooltip("Maximum time the last sparks linger after their initial flight. Zero removes the residual tail.")]
        public float phaseOverloadResidualDuration = 0.4f;
        [Min(0f), Tooltip("Brightness of the persistent blue silhouette and cyan armour accents.")]
        public float phaseOverchargeIntensity = 0.7f;
        [Min(0f), Tooltip("Average body arcs per second while fully overcharged.")]
        public float phaseOverchargeArcRate = 3f;
        [Min(0f), Tooltip("Average outward sparks per second while fully overcharged.")]
        public float phaseOverchargeSparkRate = 4f;
        [Range(0f, 1f), Tooltip("Fraction of the persistent effect retained under active channel glow.")]
        public float phaseOverchargeDuringChannel = 0.22f;

        [Header("Death Cinematic")]
        public bool playDeathCinematic;
        [Min(0f), Tooltip("Ground displacement away from the attacker before wall clearance is applied.")]
        public float deathKnockbackDistance = 2.6f;
        [Min(0f), Tooltip("Extra visual height at the apex of the knockdown.")]
        public float deathHopHeight = 0.65f;
        [Min(0.1f), Tooltip("Playback rate of the knockdown and death clips before global slow motion is applied.")]
        public float deathAnimationSpeed = 1f;
        [Range(0.05f, 1f)] public float deathSlowTimeScale = 0.35f;
        [Min(0f), Tooltip("Real-time seconds to hold the killing blow at the slow-motion scale.")]
        public float deathSlowHoldDuration = 1f;
        [Min(0f), Tooltip("Real-time seconds to return to full speed after the hold. Zero restores full speed immediately after the hold.")]
        public float deathSlowRecoveryDuration = 1f;
        [Range(0.1f, 1f), Tooltip("Fraction of the gameplay camera's orthographic size during the close-up.")]
        public float deathCameraSizeScale = 0.65f;
        [Min(0f)] public float deathCameraPanDuration = 0.26f;
        [Min(0f)] public float deathCameraReturnDuration = 0.35f;
        [Min(0f)] public float deathLandingShakeAmplitude = 0.12f;
        [Min(0f)] public float deathLandingShakeDuration = 0.18f;
        [Min(0f)] public float deathSparkIntensity = 0.55f;

        [Header("Arena Entrance")]
        [Min(0.1f)] public float introWalkSpeed = 1.8f;
        [Min(0.4f)] public float introPlayerSpacing = 0.72f;
        [Min(0.1f)] public float introCameraSize = 2.65f;
        [Min(0f)] public float introRevealDuration = 1.1f;
        [Min(0f), Tooltip("Total time for the door's closing anticipation and slam.")]
        public float doorCloseDuration = 1.05f;
        [Tooltip("Door travel over normalized close time. The first lift overshoots and settles at 20% before the final slam.")]
        public AnimationCurve doorCloseCurve = new(
            new Keyframe(0f, 0f), new Keyframe(0.17f, 0.27f), new Keyframe(0.66f, 0.20f),
            new Keyframe(0.84f, 0.20f), new Keyframe(1f, 1f, 5f, 0f));
        public DoorDustBurst doorFloorDust = new()
            { countPerSide = 6, sizeMultiplier = 0.7f, outwardSpeed = 0.9f, sidewaysSpeed = 0.6f, verticalSpeed = 1f };
        public DoorDustBurst doorSeamDust = new()
            { countPerSide = 18, sizeMultiplier = 1f, outwardSpeed = 1.4f, sidewaysSpeed = 0.9f, verticalSpeed = -1f };
        [Min(0.01f)] public float doorDustLifetime = 0.43f;
        public Color doorDustColor = new(0.70f, 0.65f, 0.57f, 0.75f);

        [Header("Positioning Movement")]
        [Min(0.01f)] public float walkSpeed = 3.1f;
        [Min(0.01f)] public float runSpeed = 5.2f;
        [Tooltip("Start running beyond this distance to the current positioning destination.")]
        [Min(0.01f)] public float runStartDistance = 3.5f;
        [Tooltip("Return to walking at this distance. Maximum is Run Start Distance minus 0.01.")]
        [Min(0f)] public float runStopDistance = 1.5f;

        [Header("Repositioning Dash")]
        [Min(0f), Tooltip("Seconds spent gathering energy before departure. Zero dashes immediately.")]
        public float dashAnticipationDuration = 0.2f;
        [Min(0), Tooltip("Number of cyan-white streaks converging on the boss during anticipation.")]
        public int dashStreakCount = 10;
        [Min(0.1f), Tooltip("Starting radius of the inward effect in world units.")]
        public float dashConvergenceRadius = 1.15f;
        [Range(0f, 1f), Tooltip("Opacity of the inward ground dust. Zero hides the dust during anticipation.")]
        public float dashInwardDustIntensity = 0.65f;
        [Min(0f), Tooltip("Peak emission added to cyan armour highlights just before departure.")]
        public float dashGlowIntensity = 0.40f;
        [Min(0.01f)] public float dashConcealmentDuration = 0.067f;
        [Min(0.01f)] public float dashDustDuration = 0.35f;
        [Min(0.01f)] public float dashDustWidth = 0.62f;
        public Color dashDustColor = new(0.77f, 0.69f, 0.59f, 0.92f);
        public Material dashDustMaterial;

        [Header("Warning Pulse")]
        [Tooltip("Minimum and peak red brightness for beam, orb and spiral warnings. Peak must be at least the minimum.")]
        [UnityEngine.Serialization.FormerlySerializedAs("spiralWarningGlow")]
        public Vector2 warningGlow = new(1.7f, 3.4f);
        [UnityEngine.Serialization.FormerlySerializedAs("spiralWarningPulseHz")]
        [Min(0f)] public float warningPulseHz = 3.6f;

        [Min(1)] public int beamDamage = 1;
        [InspectorName("Post-Attack Idle"), Min(0f), Tooltip("Seconds spent idle after this attack’s recovery. Zero skips the idle window.")]
        public float beamPostAttackIdle = 0.75f;
        [Tooltip("Horizontal distance to the perimeter cast point at which Bouncing Arc starts with a dash. Zero disables it.")]
        [Min(0f)] public float beamDashStartDistance = 4f;
        [Min(0.01f)] public float beamWidth = 0.36f;
        [Min(1f)] public float beamSpeed = 200f;
        [Tooltip("Number of wall reflections before the beam stops at its next wall contact.")]
        [Range(0, 12)] public int maxRicochets = 3;
        [Min(0.01f)] public float telegraphDuration = 0.8f;
        [Min(0f)] public float dissipationDuration = 0.16f;
        [Min(0f)] public float recoveryDuration = 0.5f;

        [Header("Lightning Flashes")]
        [Tooltip("Minimum and maximum side-flash duration. Both are nonnegative and limited by Lightning Flash Interval.")]
        public Vector2 lightningFlashDuration = new(0.025f, 0.055f);
        [Min(0.05f)] public float lightningFlashInterval = 0.095f;
        [Min(0f)] public float beamSideFlashReach = 0.75f;

        [Tooltip("Angle each branch turns away from the incoming beam at the embedded kunai.")]
        [Range(1f, 89f)] public float refractionAngle = 30f;
        [Tooltip("Number of wall reflections per branch before that branch stops at its next wall contact.")]
        [Range(0, 12)] public int refractionBranchRicochets = 2;

        [Tooltip("Maximum number of distinct embedded kunai visited by the beam. With fewer than two reachable anchors, it uses normal Bouncing Arc.")]
        [Range(2, 8)] public int ricochetNetworkAnchorCount = 4;

        [Min(1)] public int sparkDamage = 1;
        [Min(0.01f)] public float sparkRadius = 0.2f;
        [Min(0.01f)] public float sparkSpeed = 5f;
        [Min(0f)] public float sparkTurnRate = 105f;
        [Range(0f, 90f), Tooltip("Phase 2 launch offset on each side of the direct orb, in degrees.")]
        public float sparkPhaseTwoSpreadAngle = 30f;
        [Min(0.01f)] public float sparkLifetime = 3f;
        [Min(0.01f)] public float sparkTelegraphDuration = 0.6f;
        [Min(0f)] public float sparkRecoveryDuration = 0.55f;
        [InspectorName("Post-Attack Idle"), Min(0f), Tooltip("Seconds spent idle after this attack’s recovery. Zero skips the idle window.")]
        public float sparkPostAttackIdle = 0.75f;

        [Header("Homing Spark Warning")]
        [Min(0.01f)] public float sparkWarningRadius = 0.55f;
        [Tooltip("Starting radius of the outer ring, relative to the inner ring.")]
        [Min(1f)] public float sparkWarningOutlineStartScale = 1.6f;
        [Tooltip("Flash starts on the launch frame and lasts this many seconds. Zero skips the flash.")]
        [Min(0f)] public float sparkWarningFlashDuration = BossWarningRing.DefaultDuration;
        [Tooltip("Peak red brightness of the flash. Set above the warning pulse peak for a stronger flash.")]
        [Min(0f)] public float sparkWarningFlashIntensity = 5.5f;
        [Tooltip("Time for the warning rings to fade starting at launch. The fade and flash run together.")]
        [Min(0f)] public float sparkWarningFadeDuration = BossWarningRing.DefaultDuration;

        [Header("Homing Spark Trail")]
        [Min(0.01f)] public float sparkTrailDuration = 0.30f;
        [Min(0.01f)] public float sparkTrailWidth = 0.68f;
        [Range(0f, 1f)] public float sparkTrailIntensity = 0.8f;

        [Header("Homing Spark End Effects")]
        [Min(0.01f)] public float sparkFizzleDuration = 0.28f;
        public ElectricalImpact sparkImpact = new() { radius = 1.05f, intensity = 1.9f, duration = 0.36f, directionVariation = 23f };

        [Header("Homing Spark Positioning")]
        [Min(0f), Tooltip("Preferred minimum ground distance to every living player.")]
        public float sparkMinimumCastDistance = 7f;
        [Min(0.25f), Tooltip("World-space spacing between candidate positions sampled across the arena.")]
        public float sparkCandidateSpacing = 2f;
        [Min(0f), Tooltip("Estimated seconds of ground movement allowed while tethered. Also sets the base search radius for untethered movement. Zero casts in place.")]
        public float sparkRepositionTimeBudget = 2f;
        [Min(0f), Tooltip("Minimum ground distance from the boss's destination to the arena wall.")]
        public float sparkWallInset = 1f;
        [Min(0f), Tooltip("Multiplies the tethered search radius for untethered casts.")]
        public float sparkUntetheredRangeMultiplier = 2f;
        [Min(0f), Tooltip("Required gain in ground distance to the nearest living player before repositioning.")]
        public float sparkMinimumPositionImprovement = 1f;

        [Tooltip("At this distance or closer, skip the ground approach and start the jump.")]
        [Min(0f)] public float spiralCloseRange = 1.4f;
        [Tooltip("At this distance or farther, attempt a dash before the jump. Minimum is Spiral Close Range.")]
        [Min(0f)] public float spiralDashStartDistance = 2.5f;
        [Tooltip("Horizontal gap to leave after running or dashing. Maximum is Spiral Close Range.")]
        [UnityEngine.Serialization.FormerlySerializedAs("spiralDashStopDistance")]
        [Min(0f)] public float spiralApproachGap = 0.7f;
        [Range(1, 48)] public int spiralShotCount = 14;
        [Min(1)] public int spiralDamage = 1;
        [Min(0.01f)] public float spiralRadius = 0.16f;
        [Min(0.01f)] public float spiralSpeed = 5.75f;
        [Min(0.05f)] public float spiralLifetime = 3f;
        [Min(0.05f)] public float spiralShotInterval = 0.14f;
        [Range(1f, 180f)] public float spiralDegreesPerShot = 32f;
        [Tooltip("Time from jump start to first bolt. Minimum is rise plus apex hold plus drop plus the 0.15-second landing pose.")]
        [Min(0.05f)] public float spiralTelegraphDuration = 1.35f;
        [Tooltip("Time each bolt's warning stays visible before it fires. Maximum is Spiral Telegraph Duration.")]
        [Min(0.05f)] public float spiralBoltWarningLead = 0.4f;
        [Min(0f)] public float spiralRecoveryDuration = 0.65f;
        [InspectorName("Post-Attack Idle"), Min(0f), Tooltip("Seconds spent idle after this attack’s recovery. Zero skips the idle window.")]
        public float spiralPostAttackIdle = 0.75f;
        [Min(1)] public int spiralLandingDamage = 1;
        [Min(0.1f)] public float spiralLandingRadius = 1.4f;

        [Header("Spiral Surge Jump")]
        [Min(0f)] public float spiralJumpHeight = 0.82f;
        [Min(0.01f)] public float spiralRiseDuration = 0.05f;
        [Min(0f)] public float spiralApexHoldDuration = 0.8f;
        [Tooltip("Extra visual height reached during the apex hold, in world units. Set to zero for a flat hold.")]
        [Min(0f)] public float spiralApexDriftHeight = 0.12f;
        [Tooltip("Fraction of the apex hold spent rising. The rest is spent falling back to the slam height.")]
        [Range(0.05f, 0.95f)] public float spiralApexPeakFraction = 0.5f;
        [Min(0.01f)] public float spiralDropDuration = 0.05f;

        [Header("Spiral Surge VFX")]
        [Min(0.01f)] public float spiralBoltLength = 0.74f;
        [Min(0.01f)] public float spiralTrailDuration = 0.25f;
        [Min(0.01f)] public float spiralTrailWidth = 0.56f;
        public ElectricalImpact slamImpact = new() { radius = 1.8f, intensity = 2.3f, duration = 0.40f, directionVariation = 20f };
        public ElectricalImpact spiralBoltImpact = new() { radius = 0.57f, intensity = 1.35f, duration = 0.30f, directionVariation = 25f };

        [Tooltip("Bolts per active Phase 2 tether. Zero disables kunai volleys. Discordance does not change this count.")]
        [Min(0)] public int spiralKunaiShotCount = 3;
        [Tooltip("Seconds after the boss fires its first bolt before a kunai can fire.")]
        [Min(0f)] public float spiralKunaiStartDelay = 0.35f;
        [Min(0.05f)] public float spiralKunaiShotInterval = 0.36f;
        [Min(0.01f)] public float spiralKunaiSpeed = 6f;
        [Tooltip("Kunai bolt visuals, hitbox and warning width relative to the boss’s bolts.")]
        [Range(0.1f, 1f)] public float spiralKunaiBoltWidthScale = 0.8f;
        [Tooltip("Degrees to rotate between successive bolts from the same kunai.")]
        [Range(-180f, 180f)] public float spiralKunaiDegreesPerShot = 65f;
        [Tooltip("First bolt's yaw offset in degrees. Zero points away from the boss's locked landing point.")]
        [Range(-180f, 180f)] public float spiralKunaiInitialAngle;
        [Tooltip("Minimum seconds each kunai bolt's warning is visible before the bolt fires.")]
        [Min(0.05f)] public float spiralKunaiWarningLead = 0.6f;

        [Min(1)] public int knifeBlastDamage = 1;
        [Min(0.01f)] public float knifeBlastRadius = 0.62f;
        [Min(0.01f)] public float knifeSpeed = 14f;
        [Tooltip("Maximum distance from the arena centre at which Electric Knives can start.")]
        [Min(0.05f)] public float knifeCentralCastRadius = 3f;
        [Tooltip("Preferred minimum separation between a filler kunai and any other kunai.")]
        [Min(0f)] public float knifeFillerSpacing = 2f;
        [Tooltip("Minimum clearance between a filler landing point and the arena wall.")]
        [Min(0f)] public float knifeFillerWallClearance = 1.2f;
        [InspectorName("Filler Placement Spread"), Tooltip("Base sampling radius for filler kunai measured from the arena centre.")]
        [Min(0.01f)] public float knifeThrowRadius = 6.5f;
        [Tooltip("Maximum forward drift on the jump if the boss has just finished approaching the centre.")]
        [Min(0f)] public float knifeApproachDrift = 0.75f;
        [Tooltip("Total time from release to recovery end, including the post-release hold and drop. Minimum is the sum of those two durations.")]
        [Min(0f)] public float knifeRecoveryDuration = 0.55f;
        [InspectorName("Post-Attack Idle"), Min(0f), Tooltip("Seconds spent idle after this attack’s recovery. Zero skips the idle window.")]
        public float knifePostAttackIdle = 0.75f;
        [Tooltip("Seconds the batch stays embedded after the last kunai lands.")]
        [Min(0.01f)] public float knifeAnchorLifetime = 30f;

        [Min(0.05f)] public float knifeRecallWarningDuration = 0.85f;
        [Min(0.05f)] public float knifeExpiryWarningDuration = 0.85f;
        [Min(0.05f)] public float knifeOverloadRadius = 1.1f;
        [Min(1)] public int knifeOverloadDamage = 1;
        [Min(0.05f)] public float knifeRecallRadius = 0.24f;
        [Min(1)] public int knifeRecallDamage = 1;
        [Min(0.1f)] public float knifeRecallSpeed = 17f;
        [Min(0f)] public float knifeRecallPostAttackIdle = 0.75f;
        public KunaiRecallAttack knifeRecallPrefab;
        public ElectricalImpact knifeOverloadImpact = new() { radius = 1.1f, intensity = 1.8f, duration = 0.36f, directionVariation = 22f };

        [Header("Electric Knives Targeting")]
        [Min(0.01f)] public float knifeTargetingDuration = 0.75f;
        [Tooltip("Time between the lock-on flash and the throw. Independent of the flash duration.")]
        [Min(0.01f)] public float knifeLockReactionDuration = 0.30f;
        [Tooltip("Pulse frequency at the start and end of tracking, in Hz. End must be at least the start.")]
        public Vector2 knifeTrackingPulseHz = new(2f, 7f);
        [Tooltip("Starting radius of the closing ring relative to the damage circle. The ring closes onto the damage radius at lock-on.")]
        [Min(1f)] public float knifeLockOutlineStartScale = 1.6f;
        [Min(3.9f)] public float knifeLockFlashIntensity = 5.5f;
        [Tooltip("Time for the outline to return from white to red, starting at lock-on. Zero skips the flash.")]
        [Min(0f)] public float knifeLockFlashDuration = BossWarningRing.DefaultDuration;
        [Tooltip("Time for the outline to fade, starting at lock-on. The filled circle stays visible until impact.")]
        [Min(0f)] public float knifeLockFadeDuration = BossWarningRing.DefaultDuration;
        [Range(0f, 45f)] public float knifeAngularVariation = 15f;
        [Range(0f, 1f)] public float knifeRadiusVariation = 0.20f;

        [Header("Electric Knives Jump")]
        [Min(0f)] public float knifeJumpHeight = 0.82f;
        [Min(0.01f)] public float knifeRiseDuration = 0.10f;
        [Tooltip("Fraction of the pre-release apex spent on frame 02.")]
        [Range(0f, 1f)] public float knifeFrame02HoldFraction = 2f / 3f;
        [Range(0f, 1f)] public float knifeApexDriftFraction = 0.08f;
        [Min(0.01f)] public float knifePostReleaseHold = 0.36f;
        [Min(0.01f)] public float knifeDropDuration = 0.18f;

        [Header("Electric Knives Impact")]
        public ElectricalImpact knifeImpact = new() { radius = 0.86f, intensity = 1.8f, duration = 0.36f, directionVariation = 22f };

        [Range(1, 4)] public int chainLinkCount = 2;
        public Boss3TetherNetwork tetherNetworkPrefab;
        [Min(0.01f)] public float chainTelegraphDuration = 0.8f;
        [Tooltip("Full width of the warning and damage lane, in world units.")]
        [Min(0.01f)] public float chainWidth = 0.36f;
        [Min(1)] public int chainDamage = 1;

        [Header("Embedded Kunai VFX")]
        [Min(0.1f), Tooltip("Typical maximum reach for outward sparks and ground arcs, in world units.")]
        public float kunaiDischargeReach = 0.78f;
        [Min(0.01f), Tooltip("Length of the soft glow around the embedded blade tip, in world units.")]
        public float kunaiGroundGlowReach = 0.45f;
        [Range(0f, 1f), Tooltip("Ground glow and discharge brightness without a live tether.")]
        public float kunaiUntetheredBrightness = 0.40f;
        [Range(0f, 1f), Tooltip("Discharge rate without a live tether, relative to the active rate.")]
        public float kunaiUntetheredRate = 0.30f;
        [Range(0f, 1f), Tooltip("Peak opacity of the localized glow around the blade tip before a surge.")]
        public float kunaiGroundGlowOpacity = 0.60f;
        [ColorUsage(false, true), Tooltip("HDR tint for the localized ground glow.")]
        public Color kunaiGroundGlowTint = new(0.13f, 0.83f, 2.15f);
        [Min(0f), Tooltip("Average sparks per second per conducting kunai. Zero disables sparks.")]
        public float kunaiSparkRate = 8f;
        [Min(0f), Tooltip("Average ground arcs per second per conducting kunai. Zero disables arcs.")]
        public float kunaiArcRate = 4f;
        [Min(0f), Tooltip("Average blade arcs per second per conducting kunai. Zero disables blade arcs.")]
        public float kunaiBladeArcRate = 5f;
        [Min(0f), Tooltip("Seconds for the visual surge to decay after a conductive attack uses the anchor.")]
        public float kunaiSurgeDuration = 0.24f;
        [Min(0f), Tooltip("Extra ground glow opacity and discharge rate at the start of a surge. One doubles the usual intensity.")]
        public float kunaiSurgeStrength = 1f;

        [Min(0.05f)] public float lightningDashWarningDuration = 0.8f;
        [Min(0.1f)] public float lightningDashSpeed = 22f;
        [Min(0f), Tooltip("Desired minimum travel in an open lane. Walls and other obstacles may shorten it.")]
        public float lightningDashMinimumDistance = 3.5f;
        [Min(0.01f), Tooltip("Radius of the contact damage around the moving boss. The warning lane is twice this wide.")]
        public float lightningDashContactRadius = 0.50f;
        [Min(1)] public int lightningDashDamage = 1;
        [Min(0f)] public float lightningDashRecoveryDuration = 0.4f;
        [InspectorName("Post-Attack Idle"), Min(0f), Tooltip("Seconds spent idle after this attack’s recovery. Zero skips the idle window.")]
        public float lightningDashPostAttackIdle = 0.75f;
        [Header("Endpoint Slash")]
        [Range(1f, 180f)] public float lightningDashSlashAngle = 120f;
        [Min(0.05f)] public float lightningDashSlashReach = 1.85f;
        [Range(0f, 0.95f), Tooltip("Inner radius as a fraction of the slash reach.")]
        public float lightningDashSlashInnerFraction = 0.23f;
        [Min(1)] public int lightningDashSlashDamage = 1;
        [Min(0.01f)] public float lightningDashSlashEffectDuration = 0.18f;
        [Header("Speed Trail")]
        [Min(0.05f)] public float lightningDashAfterimageSpacing = 0.85f;
        [Min(0.01f)] public float lightningDashAfterimageLifetime = 0.20f;
        [Range(0f, 1f)] public float lightningDashAfterimageOpacity = 0.74f;
        [Min(0.01f)] public float lightningDashStreakLength = 1.7f;
        public Material lightningDashAfterimageMaterial;
        [Header("Sprite Squash and Stretch")]
        [Range(0f, 0.5f), Tooltip("Fraction of sprite height removed at full dash speed.")]
        public float lightningDashSquash = 0.17f;
        [Range(0f, 0.5f), Tooltip("Fraction of sprite width added at full dash speed.")]
        public float lightningDashStretch = 0.12f;
        [Min(0f), Tooltip("Seconds to ease back to the normal silhouette from slash frame 03. The pose resets when attack recovery ends.")]
        public float lightningDashScaleRecoveryDuration = 0.16f;
        [Header("Electrical Shroud")]
        public Material lightningDashShroudMaterial;
        [Min(0.05f)] public float lightningDashShroudNose = 1.27f;
        [Min(0.05f)] public float lightningDashShroudTail = 2.8f;
        [Min(0.05f)] public float lightningDashShroudHalfWidth = 1.18f;
        [Min(0f)] public float lightningDashShroudHeight = 0.74f;
        [Min(0f)] public float lightningDashShroudFlowSpeed = 9f;
        [Min(0f)] public float lightningDashShroudFadeDuration = 0.32f;
        [Min(0f)] public float lightningDashShroudReleaseDistance = 2.15f;
        [Min(1f)] public float lightningDashShroudReleaseExpansion = 1.65f;

        [Range(2, 8)] public int stormWheelSpokeCount = 4;
        [Tooltip("Horizontal distance to the arena centre at which Storm Wheel starts with a dash. Zero disables it.")]
        [Min(0f)] public float stormWheelDashStartDistance = 6f;
        [Min(0f), Tooltip("Maximum spoke reach in world units. Zero lets each spoke reach the arena wall.")]
        public float stormWheelSpokeLength;
        [Min(0.01f)] public float stormWheelSpokeWidth = 0.5f;
        [Tooltip("Degrees per second. Positive turns clockwise when viewed from above.")]
        [Range(-360f, 360f)] public float stormWheelRotationSpeed = 45f;
        [Min(0.09f)] public float stormWheelTelegraphDuration = 1.5f;
        [Min(0.01f)] public float stormWheelActiveDuration = 3f;
        [Min(0f)] public float stormWheelRecoveryDuration = 0.4f;
        [InspectorName("Post-Attack Idle"), Min(0f), Tooltip("Seconds spent idle after this attack’s recovery. Zero skips the idle window.")]
        public float stormWheelPostAttackIdle = 0.75f;
        [Min(1)] public int stormWheelDamage = 1;

        [Header("Electrical Channelling")]
        [Min(0f), Tooltip("Maximum sustained vibration in world units, before short surges.")]
        public float channelShakeAmplitude = 0.033f;
        [Min(0f)] public float channelShakeFrequency = 26f;
        [Min(0f)] public float channelEmissionIntensity = 0.62f;
        [Min(0f)] public float channelPulseFrequency = 4f;
        [Min(0f), Tooltip("Body and ground discharges per second at full charge.")]
        public float channelArcDensity = 15f;
        [Min(0f), Tooltip("Rising sparks per second at full charge.")]
        public float channelSparkRate = 38f;
        [Min(0f), Tooltip("Floating motes per second at full charge.")]
        public float channelMoteRate = 19f;
        [Range(0f, 1f), Tooltip("Intensity of the widening glow above the boss.")]
        public float channelGlowIntensity = 0.76f;
        [Min(0f), Tooltip("Glow half-width at the floor, in world units.")]
        public float channelGlowBottomRadius = 0.48f;
        [Min(0f), Tooltip("Glow half-width at the top, in world units.")]
        public float channelGlowTopRadius = 1.4f;
        [Min(0.01f), Tooltip("Height of the vertical glow, in world units.")]
        public float channelGlowHeight = 3.08f;
        public Material channelMoteMaterial;

        [InspectorName("Spokes Per Kunai"), Range(1, 4), Tooltip("Evenly spaced beams around each live tether anchor.")]
        public int stormWheelKunaiSpokesPerAnchor = 1;
        [Range(0.05f, 1f), Tooltip("Kunai beam reach, relative to the main wheel's reach in the same direction.")]
        public float stormWheelKunaiLengthScale = 0.4f;
        [Range(0.05f, 1f), Tooltip("Kunai beam warning, visual and damage width, relative to a main spoke.")]
        public float stormWheelKunaiWidthScale = 0.75f;
        [Range(-180f, 180f), Tooltip("Starting yaw of the first spoke at each tether anchor, relative to the first main spoke.")]
        public float stormWheelKunaiStartAngle = 30f;

        [Min(0.05f), Tooltip("Seconds from takeoff to the first strike. Minimum is the Spiral Surge rise plus drop.")]
        public float staticGridWindup = 1.5f;
        [Range(1, 24), Tooltip("Number of beats in the sequence. Multiply by Strike Interval for its total duration.")]
        public int staticGridStrikeCount = 8;
        [Min(0.10f)] public float staticGridStrikeInterval = 0.5f;
        [Min(0.01f), Tooltip("Seconds each beat can damage. Maximum is Strike Interval.")]
        public float staticGridDamageWindow = 0.1f;
        [Min(0f), Tooltip("Seconds the boss stays idle after the lightning sequence.")]
        public float staticGridRecovery = 2f;
        [Range(2, 16)] public int staticGridColumns = 10;
        [Range(2, 16)] public int staticGridRows = 8;
        [Min(1)] public int staticGridDamage = 1;
        [Min(0.1f), Tooltip("Distance from arena centre where the jump can start drifting in.")]
        public float staticGridCentreApproach = 1.8f;
        [Range(0f, 1f), Tooltip("Opacity multiplier for the Static Grid floor warning.")]
        public float staticGridWarningFillOpacity = 0.5f;
        [Range(0f, 1f), Tooltip("Brightness swing relative to the shared pulse. Zero holds at the shared midpoint.")]
        public float staticGridWarningPulseAmplitude = 1f;
        [Header("Static Grid Lightning")]
        [Min(0.5f)] public float staticGridBoltHeight = 4.5f;
        [Min(0.03f)] public float staticGridBoltWidth = 0.36f;
        [Min(0f)] public float staticGridStrikeIntensity = 1.65f;
        [Min(0f), Tooltip("Camera shake strength when the opening slam and first lightning strike hit together.")]
        public float staticGridFirstStrikeShake = 0.12f;
        [Min(0f), Tooltip("Camera shake strength for each strike after the opening slam.")]
        public float staticGridFollowupStrikeShake = 0.08f;
        [Min(0f), Tooltip("Seconds for each strike's camera shake to settle. Zero disables the shake.")]
        public float staticGridShakeDuration = 0.18f;
        [Min(0.01f)] public float staticGridBoltHold = 0.05f;
        [Min(0.01f)] public float staticGridBoltFade = 0.05f;
        [Min(0.01f)] public float staticGridGroundArcDuration = 0.2f;
        [Min(0.01f)] public float staticGridSparkDuration = 0.3f;

        private void OnValidate()
        {
            phaseTwoHealth = Mathf.Clamp(phaseTwoHealth, 0f, maxHealth);
            runStopDistance = Mathf.Clamp(runStopDistance, 0f, Mathf.Max(0f, runStartDistance - 0.01f));
            warningGlow.x = Mathf.Max(0f, warningGlow.x);
            warningGlow.y = Mathf.Max(warningGlow.x, warningGlow.y);
            lightningFlashDuration.x = Mathf.Clamp(lightningFlashDuration.x, 0f, lightningFlashInterval);
            lightningFlashDuration.y = Mathf.Clamp(lightningFlashDuration.y, lightningFlashDuration.x, lightningFlashInterval);
            spiralDashStartDistance = Mathf.Max(spiralCloseRange, spiralDashStartDistance);
            spiralApproachGap = Mathf.Clamp(spiralApproachGap, 0f, spiralCloseRange);
            spiralTelegraphDuration = Mathf.Max(spiralTelegraphDuration,
                spiralRiseDuration + spiralApexHoldDuration + spiralDropDuration + SpiralLandingPoseDuration);
            spiralBoltWarningLead = Mathf.Clamp(spiralBoltWarningLead, 0.05f, spiralTelegraphDuration);
            staticGridWindup = Mathf.Max(staticGridWindup, spiralRiseDuration + spiralDropDuration);
            staticGridDamageWindow = Mathf.Clamp(staticGridDamageWindow, 0.01f, staticGridStrikeInterval);
            knifeRecoveryDuration = Mathf.Max(knifeRecoveryDuration, knifePostReleaseHold + knifeDropDuration);
            knifeTrackingPulseHz.x = Mathf.Max(0f, knifeTrackingPulseHz.x);
            knifeTrackingPulseHz.y = Mathf.Max(knifeTrackingPulseHz.x, knifeTrackingPulseHz.y);
        }

        internal Vector4 GetWarningPulseColor(float elapsed, float amplitudeScale = 1f)
        {
            var pulse = 0.5f - 0.5f * amplitudeScale * Mathf.Cos(elapsed * warningPulseHz * 2f * Mathf.PI);
            var red = Mathf.Lerp(warningGlow.x, warningGlow.y, pulse);
            return new Vector4(red, red * 0.035f, red * 0.055f, 0.90f);
        }
    }
}
