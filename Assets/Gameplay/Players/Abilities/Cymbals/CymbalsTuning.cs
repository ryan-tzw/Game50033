namespace Game50033
{
    using System;
    using Examples;
    using UnityEngine;
    using UnityEngine.Serialization;

    [CreateAssetMenu(menuName = "Game50033/Tuning/Cymbals", fileName = "CymbalsTuning")]
    public sealed class CymbalsTuning : ScriptableObject
    {
        public ComboSettings combo = new();
        [InspectorName("Throw")] public ThrowSettings cymbalThrow = new();
        public CrashSettings crash = new();
        public ParrySettings parry = new();
        public WeaponSettings weapon = new();
        public PlateSettings plates = new();
        [Tooltip("The Cymbals class colours. Every Cymbals effect takes its colours from here, not from its own section.")]
        public PaletteSettings palette = new();

        [Header("Debug")]
        [Tooltip("Draw the hit areas as gizmos in play mode, following the aim. Turn on Gizmos in the Game view toolbar to see them there.")]
        public bool showHitboxes = true;
        [Tooltip("How long the area a hit actually used stays drawn in red after it resolves.")]
        [Min(0f)] public float hitboxFlashTime = 0.5f;

        // a pose relative to the hit's locked aim: x = degrees around the player (+ = aim-right), y = distance.
        [Serializable]
        public struct HandMotion
        {
            [Tooltip("Whether this hand swings through the hitting point. A hand that does not swing holds its guard pose.")]
            public bool swings;
            [Tooltip("Where the cymbal starts the approach. X: degrees around the player (+ = aim-right). Y: distance from the player.")]
            public Vector2 startPose;
            [Tooltip("Where the follow-through ends. X: degrees around the player (+ = aim-right). Y: distance from the player.")]
            public Vector2 endPose;
        }

        [Serializable]
        public struct Hit
        {
            public string label;
            [Tooltip("Rest pose to start pose. A dash may cancel this phase; the combo step is kept.")]
            [Min(0.01f)] public float windup;
            [Tooltip("Start pose to the hitting point. Damage resolves when this phase ends.")]
            [Min(0.01f)] public float approach;
            [Tooltip("Hitting point to end pose. Cannot be cancelled.")]
            [Min(0.01f)] public float followThrough;
            [Tooltip("End pose back to rest. A dash may cancel this phase; the combo continues afterwards.")]
            [Min(0.01f)] public float recovery;
            [Min(0f)] public float damage;
            [Tooltip("Forward advance during the approach, so the player arrives as the hit lands.")]
            [Min(0f)] public float lungeDistance;
            [Tooltip("Uses the hit effect's big-hit style (bigger impact, damage number and sound).")]
            public HitEffectRequest.Type bigHit;
            [Tooltip("Seconds the attacker freezes when this hit lands on something; nothing on a miss.")]
            [Min(0f)] public float hitstop;
            [Tooltip("Multiplies the slash trail's length and width for this hit; above 1 makes a heavier streak.")]
            [Min(0f)] public float trailScale;
            [Tooltip("Held-plate styles only: how a swinging plate is turned. Circle faces the camera like a slashing disc; "
                + "Clash turns the plates upright and face to face; Shield turns the face toward the aim.")]
            public PlateFacing plateFacing;
            public HandMotion left;
            public HandMotion right;
        }

        [Serializable]
        public sealed class ComboSettings
        {
            public Hit[] hits =
            {
                new Hit
                {
                    label = "Right forward bash",
                    windup = 0.12f, approach = 0.08f, followThrough = 0.08f, recovery = 0.16f, hitstop = 0.06f, trailScale = 1f,
                    damage = 1f, lungeDistance = 0.25f,
                    right = new HandMotion { swings = true, startPose = new Vector2(25f, 0.2f), endPose = new Vector2(5f, 0.9f) },
                },
                new Hit
                {
                    label = "Left slash to right",
                    windup = 0.1f, approach = 0.07f, followThrough = 0.09f, recovery = 0.14f, hitstop = 0.06f, trailScale = 1f,
                    damage = 1f, lungeDistance = 0.2f,
                    left = new HandMotion { swings = true, startPose = new Vector2(-80f, 0.7f), endPose = new Vector2(80f, 0.65f) },
                },
                new Hit
                {
                    label = "Right slash to left",
                    windup = 0.1f, approach = 0.07f, followThrough = 0.09f, recovery = 0.14f, hitstop = 0.06f, trailScale = 1f,
                    damage = 1f, lungeDistance = 0.2f,
                    right = new HandMotion { swings = true, startPose = new Vector2(80f, 0.7f), endPose = new Vector2(-80f, 0.65f) },
                },
                new Hit
                {
                    label = "Left slash to right",
                    windup = 0.1f, approach = 0.07f, followThrough = 0.09f, recovery = 0.14f, hitstop = 0.06f, trailScale = 1f,
                    damage = 1f, lungeDistance = 0.2f,
                    left = new HandMotion { swings = true, startPose = new Vector2(-80f, 0.7f), endPose = new Vector2(80f, 0.65f) },
                },
                new Hit
                {
                    label = "Both cymbals clash",
                    windup = 0.18f, approach = 0.08f, followThrough = 0.12f, recovery = 0.3f, hitstop = 0.1f, trailScale = 1.5f,
                    damage = 2.5f, lungeDistance = 0.35f, bigHit = HitEffectRequest.Type.Big,
                    left = new HandMotion { swings = true, startPose = new Vector2(-75f, 0.55f), endPose = new Vector2(0f, 0.85f) },
                    right = new HandMotion { swings = true, startPose = new Vector2(75f, 0.55f), endPose = new Vector2(0f, 0.85f) },
                },
            };

            [Header("Hitting point")]
            [Tooltip("Distance from the player to the hitting point, along the hit's aim.")]
            [Min(0f)] public float hitDistance = 0.75f;
            [Tooltip("Radius of the damage circle around the hitting point.")]
            [Min(0.01f)] public float hitRadius = 0.45f;
            [Tooltip("Visual height of the hitting point above the player's origin; the cymbals meet here.")]
            public float hitHeight = 0.25f;
            [Tooltip("Height of the damage column, measured up from the player's feet. Damage only checks distance on the ground plane within it.")]
            [Min(0.01f)] public float hitColumnHeight = 2f;
            public LayerMask hitMask = ~0;
            [Tooltip("Played at the contact point of every target hit. Presentation only.")]
            public HitEffect hitEffect;

            [Header("Chaining")]
            [Tooltip("Time after a hit's recovery in which the next press continues the combo.")]
            [Min(0f)] public float comboResetDelay = 0.8f;
            [Tooltip("Cooldown after the fifth hit before the combo can start again.")]
            [Min(0f)] public float comboCooldown = 0.45f;
            public AnimationCurve lungeEasing = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

            // the single definition of the hitting point, shared by damage and the weapon visual.
            public Vector3 GetHitPoint(Vector3 playerPosition, Vector3 aim) =>
                playerPosition + Vector3.up * hitHeight + aim * hitDistance;
        }

        [Serializable]
        public sealed class ThrowSettings
        {
            [Header("Throw")]
            [Tooltip("Throw motion before the cymbal leaves the hand. A dash during it cancels the throw.")]
            [Min(0.01f)] public float windup = 0.12f;
            [Tooltip("Distance to the apex, along the aim at release.")]
            [Min(0.1f)] public float range = 3.5f;
            [Tooltip("Seconds from release to the apex.")]
            [Min(0.05f)] public float outboundTime = 0.45f;
            [Tooltip("Seconds from the apex back to the player.")]
            [Min(0.05f)] public float returnTime = 0.45f;
            [Tooltip("Progress to the apex over normalised time. The default slope falls from 2 to 0: fast out, stopping exactly at the apex.")]
            public AnimationCurve outboundEasing = new(new Keyframe(0f, 0f, 2f, 2f), new Keyframe(1f, 1f, 0f, 0f));
            [Tooltip("Progress from the apex to the player over normalised time. The default slope rises from 0: it speeds up on the way back.")]
            public AnimationCurve returnEasing = new(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2f, 2f));
            [Tooltip("Cooldown after the cymbal is caught.")]
            [Min(0f)] public float cooldown = 0.6f;

            [Header("Flight damage")]
            [Tooltip("Damage once per target on the way out, and again on the way back.")]
            [Min(0f)] public float damage = 1.5f;
            [Tooltip("Radius of the flying cymbal's damage column on the ground plane.")]
            [Min(0.01f)] public float hitRadius = 0.35f;

            [Header("Recast")]
            [Tooltip("Keep holding the throw's press until the apex to dash there automatically. Releasing first cancels it; a fresh press still dashes at once.")]
            public bool holdToDashAtApex = true;
            [Tooltip("Spawned where the recast dash lands. The recast (a dash to the cymbal) is only possible on the way out.")]
            public Reverberation burstReverberation;
            [Min(0.01f)] public float burstStrength = 1f;
            [Tooltip("Radius of the landing Burst's circle on the ground, in metres. Sets its gameplay area and its look; the prefab's own sphere is 0.5.")]
            [Min(0.05f)] public float burstRadius = 1f;

            [Header("Recast dash")]
            [Min(0.1f)] public float dashSpeed = 14f;
            [Tooltip("The dash stops this far short of the cymbal, where it is caught.")]
            [Min(0f)] public float catchOffset = 0.3f;
            [Tooltip("Damage once per target, checked at the combo's hitting point every frame of the dash.")]
            [Min(0f)] public float dashDamage = 2f;
            public AnimationCurve dashEasing = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

            [Header("Visual")]
            [Tooltip("Spin in degrees per second at full flight speed. Spin follows travel speed, slowing near the apex.")]
            public float spinSpeed = 1440f;
            [Tooltip("Share of the spin kept at zero speed, so the cymbal never looks frozen.")]
            [Range(0f, 1f)] public float minimumSpin = 0.2f;
            [Tooltip("Flash on the cymbal while the recast dash is available (the whole way out).")]
            [FormerlySerializedAs("apexFlashColor")] public Color recastFlashColor = new(1f, 0.95f, 0.6f, 1f);
            [FormerlySerializedAs("apexFlashAmount")] [Range(0f, 1f)] public float recastFlashAmount = 0.6f;
            [Tooltip("Flash pulses per second while the recast dash is available.")]
            [FormerlySerializedAs("apexFlashRate")] [Min(0f)] public float recastFlashRate = 10f;
        }

        [Serializable]
        public sealed class CrashSettings
        {
            [Header("Charges")]
            [Min(1)] public int maxCharges = 2;
            [Tooltip("Seconds to refill one charge; charges refill one at a time.")]
            [Min(0.1f)] public float rechargeTime = 6f;

            [Header("Timing")]
            [Tooltip("Cymbals rise overhead, pulled back and apart. A dash cancels it and no charge is spent.")]
            [Min(0.01f)] public float windup = 0.25f;
            [Tooltip("Committed time after the slam; a dash cannot interrupt it.")]
            [Min(0.01f)] public float impactHold = 0.1f;
            [Tooltip("Back to guard. A dash may cancel it.")]
            [Min(0.01f)] public float recovery = 0.35f;
            [Tooltip("Seconds the attacker freezes when the slam lands on something; nothing on a miss.")]
            [Min(0f)] public float hitstop = 0.12f;

            [Header("Area")]
            [Tooltip("Damage once per target in the cone or in the combo hit circle at its tip.")]
            [Min(0f)] public float damage = 4f;
            [Tooltip("Forward distance to the two flank endpoints. The centre of the arc reaches farther.")]
            [Min(0.1f)] public float length = 3f;
            [Tooltip("Width between the two flank endpoints. Together with length, this sets the cone angle.")]
            [Min(0.1f)] public float width = 3f;

            [Header("Windup pose (presentation only)")]
            [Tooltip("How far above the resting height the cymbals rise.")]
            public float windupRaise = 0.65f;
            [Tooltip("How far behind the player, against the aim, the cymbals are pulled.")]
            public float windupPullBack = 0.25f;
            [Tooltip("Sideways distance of each cymbal from the centre: wider reads as a jaw opening.")]
            [Min(0f)] public float windupSpread = 0.38f;

            [Header("Impact effect (presentation only)")]
            public CrashEffectSettings effect = new();

            internal const int ArcSegments = 24;
            internal float HalfAngle => Mathf.Atan2(width * 0.5f, length);
            internal float Reach => new Vector2(width * 0.5f, length).magnitude;

            internal Vector3 ArcPoint(int index)
            {
                var angle = Mathf.Lerp(-HalfAngle, HalfAngle, (float)index / ArcSegments);
                return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Reach;
            }

            // Vertex zero is the tip. The remaining vertices trace the arc from left to right.
            internal Vector3[] LocalFootprint()
            {
                var points = new Vector3[ArcSegments + 2];
                for (var i = 0; i <= ArcSegments; i++)
                    points[i + 1] = ArcPoint(i);
                return points;
            }

            internal void GetFlanks(Vector3 tip, Vector3 aim, out Vector3 left, out Vector3 right)
            {
                var side = Vector3.Cross(Vector3.up, aim) * (width * 0.5f);
                var far = tip + aim * length;
                left = far - side;
                right = far + side;
            }
        }

        // the Cymbals class colours (jade green, matching Character_Cymbals' tint and the Cymbals ability
        // palette). Guitar owns yellow, so Cymbals effects use these instead of authoring their own colours.
        [Serializable]
        public sealed class PaletteSettings
        {
            [Tooltip("Brightest: flashes, leading edges, hot points.")]
            public Color hot = new(0.9f, 0.96f, 0.93f, 1f);
            [Tooltip("Lit surfaces and bright rims.")]
            public Color light = new(0.7f, 0.9f, 0.8f, 1f);
            [Tooltip("The class colour itself: fills and the main body of effects.")]
            public Color body = new(0.4392157f, 0.7882353f, 0.6117647f, 1f);
            [Tooltip("Shadowed sides and dark accents.")]
            public Color deep = new(0.24f, 0.43f, 0.34f, 1f);
            [Tooltip("Lingering dust and smoke; its alpha is the dust's opacity.")]
            public Color dust = new(0.78f, 0.86f, 0.82f, 0.75f);
        }

        // the look of the Crash impact. Damage resolves once at the clash; nothing here can hit.
        [Serializable]
        public sealed class CrashEffectSettings
        {
            [Header("Materials")]
            [Tooltip("Game50033/Cymbals Crash Bands: the pressure wave and damage preview.")]
            public Material bandMaterial;
            [Tooltip("Game50033/Cymbals Crash Particle: copied per particle shape at runtime.")]
            public Material particleMaterial;

            [Header("Pressure bands")]
            [Tooltip("Seconds for a band to sweep from the clash to the outer arc.")]
            [Min(0.01f)] public float travelTime = 0.08f;
            [Tooltip("Seconds the bands and wash take to fade after they arrive.")]
            [Min(0.01f)] public float decayTime = 0.5f;
            [Range(1, 4)] public int bandCount = 3;
            [Tooltip("Delay between successive bands.")]
            [Min(0f)] public float bandStagger = 0.035f;
            [Tooltip("Band thickness as a fraction of the wave's reach.")]
            [Range(0.02f, 0.5f)] public float bandThickness = 0.16f;
            [Tooltip("Opacity of the faint fill behind the lead band.")]
            [Range(0f, 1f)] public float washOpacity = 0.12f;
            [Tooltip("Fraction of each half-width over which the bands fade into the flanks.")]
            [Range(0f, 1f)] public float bandEdgeTaper = 0.28f;
            [Tooltip("How much each band's tail breaks into pieces.")]
            [Range(0f, 1f)] public float breakup = 0.45f;
            [Tooltip("Size of a breakup cell in metres.")]
            [Min(0.005f)] public float breakupCell = 0.06f;
            [Tooltip("Height of the band mesh above the ground.")]
            public float groundOffset = 0.02f;

            [Header("Clash burst")]
            [Tooltip("Height of the burst above the cone's tip.")]
            public float burstHeight = 0.3f;
            [Min(0.01f)] public float burstSize = 1.1f;
            [Min(0.01f)] public float burstTime = 0.22f;
            [Min(3)] public int burstShards = 11;

            [Header("Windup preview")]
            [Tooltip("Opacity of the hit-area fill that grows from the tip to the far edge over the windup.")]
            [Range(0f, 1f)] public float previewFill = 0.2f;
            [Tooltip("Opacity of the hit-area outline during the windup.")]
            [Range(0f, 1f)] public float previewOutline = 0.6f;
            [Tooltip("Width of the hit-area outline, in metres.")]
            [Min(0.005f)] public float previewOutlineWidth = 0.04f;

            [Header("Ground spikes")]
            [Tooltip("Places where spikes burst up as the lead band passes them.")]
            [Min(0)] public int spikeSites = 7;
            [Min(1)] public int spikesPerSite = 2;
            [Tooltip("Spike height range in metres.")]
            public Vector2 spikeHeight = new(0.22f, 0.42f);
            [Tooltip("Base radius as a fraction of the height.")]
            [Range(0.05f, 1f)] public float spikeWidth = 0.32f;
            [Tooltip("Degrees each spike leans from vertical toward the cone's outer arc.")]
            [Range(0f, 80f)] public float spikeLean = 35f;
            [Tooltip("Random turn of each spike's lean around the aim, in degrees.")]
            [Range(0f, 90f)] public float spikeYawJitter = 25f;
            [Min(0.01f)] public float spikeLife = 0.45f;
            [Tooltip("Keeps spikes away from the tip, as a fraction of the reach.")]
            [Range(0f, 0.9f)] public float spikeStart = 0.25f;

            [Header("Dust")]
            [Tooltip("Puffs released at each spike site; they linger after the wave.")]
            [Min(0)] public int dustPerSite = 2;
            public Vector2 dustSize = new(0.12f, 0.22f);
            public Vector2 dustLife = new(0.5f, 0.8f);
            [Min(0f)] public float dustSpeed = 0.5f;

            [Header("Lingering ground dust")]
            [Range(0, 52)] public int aftermathPuffs = 48;
            public Vector2 aftermathSize = new(0.26f, 0.58f);
            public Vector2 aftermathLife = new(1.2f, 2f);
            [Min(0f)] public float aftermathSpeed = 1.65f;
            [Min(0f)] public float aftermathDrag = 6f;
            [Tooltip("Additional backward kick as a fraction of outward speed.")]
            [Range(0f, 1f)] public float aftermathKick = 0.18f;
            [Range(0f, 1f)] public float aftermathOpacity = 0.30f;
            public Color aftermathDark = new(0.38f, 0.40f, 0.36f);
            public Color aftermathLight = new(0.56f, 0.58f, 0.52f);

            [Header("Sidewash")]
            [Tooltip("Streaks thrown outward off each side of the triangle as the wave passes.")]
            [Min(0)] public int sidewashPerSide = 5;
            [Min(0f)] public float sidewashSpeed = 2.2f;
            [Tooltip("Backward kick toward the clash, as a fraction of the outward speed.")]
            [Range(0f, 1f)] public float sidewashKick = 0.3f;
            [Min(0.01f)] public float sidewashLife = 0.26f;
            [Min(0.01f)] public float sidewashSize = 0.07f;
        }

        [Serializable]
        public sealed class ParrySettings
        {
            internal ReverberationFieldShape RevFootprint(Vector3 direction) => new()
            {
                kind = ReverberationFieldShapeKind.AnnularSector,
                direction = new Vector2(direction.x, direction.z),
                innerRadius = range,
                outerRadius = range + ampDepth,
                sweepAngle = coneAngle,
                stretchFactor = 1f
            };

            [Header("Timing")]
            [Tooltip("How long the parry can block frontal damage. A dash ends it early.")]
            [Min(0.05f)] public float duration = 0.2f;
            [Tooltip("Cooldown, counted from when the parry ends (time out or dash cancel).")]
            [Min(0f)] public float cooldown = 10f;
            [Tooltip("Time for both cymbals to come together in front.")]
            [Min(0.01f)] public float raiseTime = 0.08f;

            [Header("Cone")]
            [Tooltip("Full angle of the cone, centred on the aim locked when parry starts.")]
            [Range(1f, 180f)] public float coneAngle = 60f;
            [Tooltip("Radius of the parry shield: attack objects that cross it are parried there. The Amp field starts at this curve.")]
            [Min(0.1f)] public float range = 2.5f;
            [Tooltip("How far past the shield attack objects are watched, so a fast one is seen before it crosses.")]
            [Min(0f)] public float detectionMargin = 2f;
            [Header("Reward")]
            [Tooltip("Crash charges granted by the first parry of a press; later parries in the same press give nothing more.")]
            [Min(0)] public int crashChargeReward = 1;
            public Reverberation ampReverberation;
            [Tooltip("How far the Amp field reaches past the parry curve: an arc band from the curve outwards, at the cone's angle.")]
            [Min(0.1f)] public float ampDepth = 2f;
            [Tooltip("Played where each projectile is parried. Optional; use one without damage numbers.")]
            public HitEffect parryEffect;
            [Tooltip("Shortest time between block effects for hits with no object to meet the shield (beams, blasts, melee); "
                + "those retry every frame while touching.")]
            [Min(0f)] public float blockEffectInterval = 0.15f;
            [Tooltip("Scale pop on both cymbals when something is parried (at most once per blockEffectInterval).")]
            [Min(1f)] public float parryPopScale = 1.4f;
            [Min(0.01f)] public float parryPopTime = 0.15f;

            [Header("Stance")]
            [Tooltip("Sideways gap between the two cymbals while parrying; wider reads as covering more area.")]
            [Min(0f)] public float cymbalSpread = 0.45f;
            [Tooltip("How far each cymbal shakes from its stance position.")]
            [Min(0f)] public float shakeAmplitude = 0.025f;
            [Tooltip("Shakes per second.")]
            [Min(0f)] public float shakeFrequency = 28f;

            [Header("Shield look")]
            public ParryShieldLook shield = new();
        }

        // the look of the parry shield: a curved wall of hex cells on the shield arc, coloured from the palette.
        // Presentation only; what the shield blocks is decided by CymbalsAbilities.
        [Serializable]
        public sealed class ParryShieldLook
        {
            [Tooltip("Game50033/Cymbals Parry Shield.")]
            public Material material;
            [Tooltip("Height of the wall (m), from the ground up.")]
            [Min(0.05f)] public float height = 0.6f;
            [Tooltip("Tilt of the wall in over the player (degrees). Leaning in reads as a dome under the angled camera; "
                + "the base stays on the shield arc.")]
            [Range(-45f, 60f)] public float lean = 30f;
            [Tooltip("Hex cell size, centre to corner (m). Keep it several world pixels wide or the cells turn to noise.")]
            [Min(0.02f)] public float cellSize = 0.17f;
            [Tooltip("Gap between cells, as a fraction of the cell size.")]
            [Range(0f, 0.6f)] public float cellGap = 0.12f;
            [Range(0f, 1f)] public float fillOpacity = 0.3f;
            [Range(0f, 1f)] public float rimOpacity = 0.9f;
            [Tooltip("How much of each cell, from its edge inwards, is drawn as the bright rim.")]
            [Range(0.01f, 1f)] public float rimWidth = 0.35f;
            [Tooltip("Per-cell brightness flicker while the shield is up: cycles per second.")]
            [Min(0f)] public float shimmerRate = 1.5f;
            [Range(0f, 1f)] public float shimmerAmount = 0.25f;

            [Header("Appear")]
            [Tooltip("Time for the cells to grow from the middle of the arc out to its ends.")]
            [Min(0.01f)] public float appearTime = 0.12f;
            [Tooltip("How many metres of arc are growing at once; larger is a softer sweep.")]
            [Min(0.01f)] public float appearSoftness = 0.3f;

            [Header("Block ripple")]
            [Min(0.1f)] public float rippleSpeed = 3.5f;
            [Min(0.01f)] public float rippleWidth = 0.22f;
            [Min(0.05f)] public float rippleLife = 0.45f;
            [Tooltip("How far the ripple pushes cells outwards (m).")]
            [Min(0f)] public float rippleBulge = 0.08f;

            [Header("Shatter")]
            [Tooltip("Time for every cell to break away after the parry drops.")]
            [Min(0.05f)] public float shatterTime = 0.4f;
            [Tooltip("How far breaking cells fly out from the shield (m).")]
            [Min(0f)] public float shatterDistance = 0.3f;
            [Tooltip("How far breaking cells drop (m).")]
            [Min(0f)] public float shatterFall = 0.25f;
        }

        [Serializable]
        public sealed class WeaponSettings
        {
            [Header("Guard pose")]
            [Tooltip("Rest position of each cymbal: degrees to the side of the facing direction, mirrored per hand.")]
            [Range(0f, 180f)] public float restAngle = 75f;
            [Min(0f)] public float restDistance = 0.32f;
            public float restHeight = 0.3f;
            [Tooltip("Sideways gap kept between the two cymbals when both meet at the hitting point.")]
            [Min(0f)] public float clashSpacing = 0.12f;

            [Header("Motion")]
            public AnimationCurve windupEasing = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            [Tooltip("Start pose to hitting point. An ease-in reads as accelerating into the hit.")]
            public AnimationCurve approachEasing = new(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2f, 2f));
            [Tooltip("Hitting point to end pose. An ease-out reads as the swing losing speed after contact.")]
            public AnimationCurve followThroughEasing = new(new Keyframe(0f, 0f, 2f, 2f), new Keyframe(1f, 1f, 0f, 0f));
            public AnimationCurve recoveryEasing = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
            [Tooltip("How quickly idle cymbals follow the guard pose when not attacking.")]
            [Min(0.01f)] public float followSharpness = 18f;

            [Header("Sprite")]
            [Min(0.01f)] public float spriteScale = 1f;
            [Tooltip("Scale multiplier on a swinging cymbal at the hitting point, easing back over the follow-through.")]
            [Min(0.01f)] public float impactScale = 1.25f;

            [Header("Slash trail")]
            [Tooltip("Unlit, vertex-coloured material for the trail behind each swinging cymbal.")]
            public Material trailMaterial;
            [Tooltip("Seconds a trail point lasts; longer gives a longer streak.")]
            [Min(0.01f)] public float trailTime = 0.09f;
            [Min(0f)] public float trailStartWidth = 0.2f;
            [Min(0f)] public float trailEndWidth = 0f;
            [Tooltip("Opacity at the cymbal; the streak fades out to nothing at its tail.")]
            [Range(0f, 1f)] public float trailOpacity = 0.9f;
            [Tooltip("How far along the streak (0 at the cymbal, 1 at the tail) the palette's hot colour has turned into its body green.")]
            [Range(0.01f, 1f)] public float trailGreenAt = 0.35f;
        }

        public enum PlateFacing
        {
            Circle,
            Clash,
            Shield
        }

        public enum PlateStyle
        {
            [InspectorName("Floating Sprite (original)")] FloatingSprite,
            [InspectorName("Held Plates")] RotatedSprite
        }

        // held cymbals: double-sided plates at the hands, turned in 3D to suit each pose (see CymbalPlates).
        [Serializable]
        public sealed class PlateSettings
        {
            [Tooltip("How the cymbals are drawn. Held Plates holds them in the hands and turns them in 3D with each pose.")]
            public PlateStyle style = PlateStyle.FloatingSprite;

            [Header("Held guard pose")]
            [Tooltip("Distance from the body centre to each hand, sideways.")]
            [Min(0f)] public float holdSide = 0.3f;
            public float holdHeight = 0.2f;
            public float holdForward = 0.03f;
            [Tooltip("Resting aim of each plate's face: 0 points it at the head, 90 points it straight forward (shield-like).")]
            [Range(0f, 90f)] public float holdHeadAngle = 45f;
            [Tooltip("Height of the head point the resting plates aim at, above the body origin.")]
            public float headHeight = 0.3f;
            [Tooltip("Idle bob of the resting plates, up and down in world units. 0 holds them still.")]
            [Min(0f)] public float bobHeight = 0.02f;
            [Tooltip("Idle bobs per second.")]
            [Min(0f)] public float bobSpeed = 0.8f;
            [Tooltip("Smallest share of a plate's face that must point at (or away from) the camera, so plates never go edge-on. 0 is fully physical.")]
            [Range(0f, 1f)] public float minimumCameraFacing = 0.45f;
            [Min(0.01f)] public float diameter = 0.55f;
            [Tooltip("How quickly a plate turns to a new pose.")]
            [Min(0.01f)] public float rotationSharpness = 22f;

            [Header("Plate rendering")]
            [Tooltip("Lit, alpha-clipped material holding the face-on cymbal art, drawn on a double-sided quad. Keep its queue "
                + "below 2500 (behind the body); a copy at 2500 is used while a plate is in front of the body.")]
            public Material spriteMaterial;
            [Tooltip("Weapon layer: the floor never hides the plate, like the guitar.")]
            public string spriteLayer = "WeaponVisual";
        }
    }
}
