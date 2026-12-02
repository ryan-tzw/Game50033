namespace Game50033
{
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Pool;

    public sealed class Boss3Controller : BaseBoss
    {
        private static readonly int BatonWindupState = Animator.StringToHash("Base Layer.BatonWindup");
        private static readonly int BatonChargeState = Animator.StringToHash("Base Layer.BatonCharge");
        private static readonly int BatonWindupSpeed = Animator.StringToHash("BatonWindupSpeed");
        private static readonly int SpiralWindupState = Animator.StringToHash("Base Layer.SpiralWindup");
        private static readonly int SpiralChargeState = Animator.StringToHash("Base Layer.SpiralCharge");
        private static readonly int SpiralRecoveryState = Animator.StringToHash("Base Layer.SpiralRecovery");
        private static readonly int SpiralPoseSpeed = Animator.StringToHash("SpiralPoseSpeed");
        private static readonly int StormWheelState = Animator.StringToHash("Base Layer.StormWheelChannel");
        private static readonly int StormWheelPoseSpeed = Animator.StringToHash("StormWheelPoseSpeed");
        private static readonly int LightningDashSlashState = Animator.StringToHash("Base Layer.LightningDashSlash");
        private static readonly int KnifeRecallState = Animator.StringToHash("Base Layer.KnifeRecall");
        private static readonly int ShootState = Animator.StringToHash("Base Layer.Shoot");
        private static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");
        private const float BatonWindupClipDuration = 3f / 12f;
        private const int SpiralWindupFrameCount = 5;
        private const int PhasePoundContactFrame = 6;
        private const int PhasePoundFinishFrames = 7;
        private static readonly AnimationCurve PhasePoundPushEase = new(
            new Keyframe(0f, 0f, 2f, 2f), new Keyframe(1f, 1f, 0f, 0f));

        [SerializeField] private Boss3Tuning tuning;
        [SerializeField] private BoxCollider arenaFloor;
        [SerializeField] private Boss3ArenaWallBuilder arenaWalls;
        [SerializeField] private SpriteRenderer kunaiOverlay;
        [SerializeField] private Transform channelShakePivot;

        internal Transform ChannelShakePivot => channelShakePivot;
        internal SpriteRenderer ChannelSprite => _sr;

        private Animator _batonAnimator;
        private Boss3ChannelVFX _phaseChannel;
        private Boss3OverchargeVFX _overcharge;
        private bool _phaseOverloadReleased;
        private Transform _phaseCamera;
        private Vector3 _phaseCameraOffset;
        private bool _presentingPhaseChange;
        private bool _chargingBaton;
        private float _spriteRestY;
        private float _spiralRiseAt, _spiralApexAt, _spiralDropAt, _spiralLandAt, _spiralChargeAt;
        private float _spiralJumpHeight, _spiralSpriteHeight;
        private float _spiralApexDriftHeight, _spiralApexPeakFraction;
        private int _spiralWindupFrame = -1;
        private bool _spiralWindupActive;
        private Vector3 _sparkDashDestination;
        private readonly List<HomingSparkProjectile> _activeSparks = new(8);
        private ObjectPool<HomingSparkProjectile> _sparkPool;
        private readonly List<SpiralSurgeProjectile> _activeSpiralBolts = new(24);
        private ObjectPool<SpiralSurgeProjectile> _spiralPool;
        private readonly List<ElectricKnifeProjectile> _activeKnives = new(8);
        private ObjectPool<ElectricKnifeProjectile> _knifePool;
        private float _knifeBatchExpiresAt = float.PositiveInfinity;
        private Boss3TetherNetwork _knifeTethers;
        private bool _resolvingKnifeBatch;

        private readonly List<ElectricalImpactVFX> _activeImpacts = new(16);
        private ObjectPool<ElectricalImpactVFX> _impactPool;

        internal Boss3Tuning Tuning => tuning;
        internal BoxCollider ArenaFloor => arenaFloor;
        internal Boss3ArenaWallBuilder ArenaWalls => arenaWalls && arenaWalls.WallCollider ? arenaWalls : null;
        internal bool HasArena => ArenaWalls || arenaFloor;
        internal float ArenaGroundY => ArenaWalls ? arenaWalls.transform.position.y : arenaFloor.bounds.max.y;
        internal Vector3 ArenaCenter => ArenaWalls ? arenaWalls.transform.position : arenaFloor.bounds.center;
        internal Bounds ArenaBounds => ArenaWalls ? arenaWalls.WallCollider.bounds : arenaFloor.bounds;
        internal SpriteRenderer KunaiOverlay => kunaiOverlay;
        internal Player AttackTarget => PositioningTarget;
        internal bool IsPositioningForSpiral => PlannedAttack is SpiralSurgeAttack;
        internal BouncingArcAttack ActiveArc { get; set; }
        internal HomingSparkAttack ActiveSparkAttack { get; set; }
        internal SpiralSurgeAttack ActiveSpiralSurge { get; set; }
        internal ElectricKnivesAttack ActiveElectricKnives { get; set; }
        internal bool HasKnifeBatch => ActiveElectricKnives || _activeKnives.Count > 0 || _resolvingKnifeBatch;
        internal bool HasKnifeTethers => _knifeTethers && _knifeTethers.HasGroundedLinks;
        internal bool HasActiveKnifeTethers => _knifeTethers && _knifeTethers.HasActiveLinks;
        internal IReadOnlyList<ElectricKnifeProjectile> Knives => _activeKnives;
        internal bool CanResolveKnifeBatch => Phase == 2 && !_resolvingKnifeBatch
            && !float.IsPositiveInfinity(_knifeBatchExpiresAt) && _activeKnives.Count > 0;
        internal bool KnifeBatchExpired => Time.time >= _knifeBatchExpiresAt;
        internal bool IsCastInterrupted => IsPositioningInterrupted;
        protected override bool PlayAttackAnimationOnStart => false;

        internal void CopyActiveKnifeAnchorsTo(List<ElectricKnifeProjectile> anchors)
        {
            if (_knifeTethers) _knifeTethers.CopyActiveAnchorsTo(anchors);
        }

        internal bool IsActiveKnifeAnchor(ElectricKnifeProjectile knife) =>
            _knifeTethers && _knifeTethers.IsActiveAnchor(knife);

        internal void SurgeKnifeAnchor(ElectricKnifeProjectile knife)
        {
            if (_knifeTethers) _knifeTethers.SurgeAnchor(knife);
        }

        internal override float GetPostAttackIdleDuration(BaseBossAttack attack) => attack switch
        {
            BouncingArcAttack => tuning.beamPostAttackIdle,
            HomingSparkAttack => tuning.sparkPostAttackIdle,
            SpiralSurgeAttack => tuning.spiralPostAttackIdle,
            ElectricKnivesAttack => tuning.knifePostAttackIdle,
            StormWheelAttack => tuning.stormWheelPostAttackIdle,
            LightningDashAttack => tuning.lightningDashPostAttackIdle,
            KunaiRecallAttack recall when !recall.IsExpiry => tuning.knifeRecallPostAttackIdle,
            _ => 0f
        };

        internal Vector3 ClampToArena(Vector3 point, float inset)
        {
            if (ArenaWalls) return arenaWalls.ConstrainToWallRing(point, inset);

            var bounds = arenaFloor.bounds;
            point.x = Mathf.Clamp(point.x, bounds.min.x + inset, bounds.max.x - inset);
            point.z = Mathf.Clamp(point.z, bounds.min.z + inset, bounds.max.z - inset);
            return point;
        }

        internal float DistanceToArenaWall(Vector3 point, Vector3 direction, float inset, out Vector3 inward)
        {
            if (ArenaWalls) return arenaWalls.DistanceToWall(point, direction, inset, out inward);

            var bounds = arenaFloor.bounds;
            var x = Mathf.Abs(direction.x) < 0.00001f ? float.PositiveInfinity
                : ((direction.x > 0f ? bounds.max.x - inset : bounds.min.x + inset) - point.x) / direction.x;
            var z = Mathf.Abs(direction.z) < 0.00001f ? float.PositiveInfinity
                : ((direction.z > 0f ? bounds.max.z - inset : bounds.min.z + inset) - point.z) / direction.z;
            inward = Vector3.zero;
            if (x <= z + 0.0001f) inward.x = -Mathf.Sign(direction.x);
            if (z <= x + 0.0001f) inward.z = -Mathf.Sign(direction.z);
            return Mathf.Max(0f, Mathf.Min(x, z));
        }

        protected override void InitializeHealth()
        {
            Movement.UpdatesFacing = false;
            _batonAnimator = GetComponentInChildren<Animator>();
            if (_batonAnimator) _spriteRestY = _batonAnimator.transform.localPosition.y;
            if (Movement is Boss3Movement dash)
                dash.DashEnded += completed => { if (!completed) ClearPreCastReposition(); };
            Health.Initialize(BossTotalPhases, tuning.maxHealth, tuning.phaseTwoHealth);
            Defeated += HandleDefeat;
        }

        protected override void Update()
        {
            if (Phase == 1 && KnifeBatchExpired) ClearKnives();

            if (Movement is Boss3Movement { IsDashing: true } dash)
            {
                if (State == BossState.PhaseTransition)
                {
                    base.Update();
                    if (State == BossState.PhaseTransition) dash.TickDash();
                    else
                    {
                        dash.CancelDash();
                        ClearPhasePresentation();
                    }
                    return;
                }

                if (IsPositioningInterrupted) dash.CancelDash();
                else dash.TickDash();
                if (dash.IsDashing)
                {
                    // keep the attack clock running while the dash owns positioning.
                    Attacks.Tick();
                    return;
                }
            }

            if (_spiralWindupActive)
            {
                var now = Time.time;
                if (now >= _spiralChargeAt)
                {
                    ResetSpiralHop();
                    _batonAnimator.Play(SpiralChargeState, 0, 0f);
                }
                else
                {
                    int frame;
                    if (now < _spiralApexAt)
                    {
                        frame = 0;
                        _spiralSpriteHeight = _spiralJumpHeight * Mathf.InverseLerp(_spiralRiseAt, _spiralApexAt, now);
                    }
                    else if (now < _spiralDropAt)
                    {
                        var progress = Mathf.InverseLerp(_spiralApexAt, _spiralDropAt, now);
                        frame = progress < 0.5f ? 1 : 2;
                        var distanceFromPeak = progress < _spiralApexPeakFraction
                            ? 1f - progress / _spiralApexPeakFraction
                            : (progress - _spiralApexPeakFraction) / (1f - _spiralApexPeakFraction);
                        // slow to a stop at the peak, then accelerate back to the height where the slam starts.
                        _spiralSpriteHeight = _spiralJumpHeight + _spiralApexDriftHeight * (1f - distanceFromPeak * distanceFromPeak);
                    }
                    else if (now < _spiralLandAt)
                    {
                        frame = 2;
                        _spiralSpriteHeight = _spiralJumpHeight * (1f - Mathf.InverseLerp(_spiralDropAt, _spiralLandAt, now));
                    }
                    else
                    {
                        frame = now < (_spiralLandAt + _spiralChargeAt) * 0.5f ? 3 : 4;
                        _spiralSpriteHeight = 0f;
                    }

                    if (frame != _spiralWindupFrame)
                    {
                        _spiralWindupFrame = frame;
                        // sample inside the sprite key so floating-point rounding cannot select the previous pose.
                        _batonAnimator.Play(SpiralWindupState, 0, (frame + 0.25f) / SpiralWindupFrameCount);
                        _batonAnimator.Update(0f);
                    }
                }
            }

            var wasIdleAfterAttack = Attacks.IsPostAttackIdle;
            base.Update();
            if (_presentingPhaseChange && State != BossState.PhaseTransition) ClearPhasePresentation();
            if (!wasIdleAfterAttack && Attacks.IsPostAttackIdle && State == BossState.Waiting
                && _batonAnimator && _batonAnimator.isActiveAndEnabled)
                _batonAnimator.Play(IdleState, 0, 0f);
            if (State == BossState.Inactive && HasKnifeBatch) ClearKnives();
        }

        protected override bool TryCastPriorityAttack()
        {
            if (!CanResolveKnifeBatch || !KnifeBatchExpired) return false;
            if (tuning.knifeRecallPrefab && Attacks.TryCastPriority(tuning.knifeRecallPrefab.gameObject)) return true;
            ClearKnives();
            return false;
        }

        protected override void FacePositioningTarget(Player player)
        {
            if (State == BossState.Positioning) return;
            var x = player.transform.position.x - transform.position.x;
            if (Mathf.Abs(x) > 0.01f) _sr.flipX = x < 0f;
        }

        internal BossPositioning EvaluateArenaDashPositioning(BossAttackPositioning settings, Vector3 destination,
            bool holding, float dashStartDistance)
        {
            var position = settings.Evaluate(Movement.Position, PositioningTarget, destination, holding);
            if (position.Arrived || State == BossState.Positioning || !ShouldDashTo(destination, dashStartDistance))
                return position;

            // keep the long approach open until the attack can start with a dash.
            var waitingForCast = !Attacks.CanCast;
            return new BossPositioning(destination, canCast: waitingForCast, arrived: waitingForCast);
        }

        internal BossPositioning EvaluateSparkPositioning(Vector3 destination, bool arrived)
        {
            if (arrived || State != BossState.Waiting || !ShouldDashTo(destination, tuning.runStartDistance))
                return new BossPositioning(destination, canCast: true, arrived: arrived);

            _sparkDashDestination = destination;
            var waitingForCast = !Attacks.CanCast;
            return new BossPositioning(destination, canCast: waitingForCast, arrived: waitingForCast);
        }

        private bool ShouldDashTo(Vector3 destination, float dashStartDistance)
        {
            var offset = destination - Movement.Position;
            offset.y = 0f;
            return !HasKnifeTethers && dashStartDistance > 0f && offset.sqrMagnitude >= dashStartDistance * dashStartDistance;
        }

        protected override bool TryRepositionBeforeCast(BaseBossAttack attack, Player target)
        {
            if (HasKnifeTethers || Movement is not Boss3Movement dash) return false;
            if (attack is HomingSparkAttack) return dash.TryDash(_sparkDashDestination);

            var settings = Attacks.ReservedAttack.positioning;
            var dashStartDistance = attack switch
            {
                StormWheelAttack when settings.mode == BossPositioningMode.ArenaCenter => tuning.stormWheelDashStartDistance,
                BouncingArcAttack when settings.mode == BossPositioningMode.ArenaPerimeter => tuning.beamDashStartDistance,
                _ => 0f
            };
            if (dashStartDistance > 0f)
            {
                var destination = attack.GetPositioningDestination(this, settings);
                return ShouldDashTo(destination, dashStartDistance) && dash.TryDash(destination);
            }

            if (attack is not SpiralSurgeAttack) return false;
            var start = Movement.Position;
            var toTarget = target.transform.position - start;
            toTarget.y = 0f;
            var distance = toTarget.magnitude;
            if (distance < tuning.spiralDashStartDistance) return false;

            return dash.TryDash(start + toTarget.normalized * (distance - tuning.spiralApproachGap));
        }

        private void LateUpdate()
        {
            if (kunaiOverlay && kunaiOverlay.sprite) kunaiOverlay.flipX = _sr.flipX;
            if (_spiralWindupActive)
            {
                // apply the lift after the Animator writes its pose. the boss root and collider stay on the ground.
                SetSpriteLift(_spiralSpriteHeight);
            }

            if ((Phase == 2 || (_phaseOverloadReleased && State == BossState.PhaseTransition))
                && State is not (BossState.Inactive or BossState.Dead) && _sr)
            {
                if (!_overcharge)
                {
                    var effect = new GameObject("Phase 2 Overcharge");
                    effect.transform.SetParent(transform, false);
                    _overcharge = effect.AddComponent<Boss3OverchargeVFX>();
                    _overcharge.Begin(_sr, tuning);
                    if (_phaseOverloadReleased && State == BossState.PhaseTransition)
                        _overcharge.Release();
                }
                _overcharge.Present();
            }
            else
            {
                _phaseOverloadReleased = false;
                ClearOvercharge();
            }
        }

        internal void BeginBatonWindup(float duration)
        {
            _chargingBaton = true;
            if (!_batonAnimator) return;

            if (duration <= 0f)
            {
                _batonAnimator.Play(BatonChargeState, 0, 0f);
                return;
            }

            _batonAnimator.SetFloat(BatonWindupSpeed, BatonWindupClipDuration / duration);
            _batonAnimator.Play(BatonWindupState, 0, 0f);
        }

        internal void SlashBaton()
        {
            _chargingBaton = false;
            if (_batonAnimator) _batonAnimator.Play(ShootState, 0, 0f);
        }

        internal void EndBatonCharge()
        {
            if (!_chargingBaton) return;
            _chargingBaton = false;
            if (_batonAnimator && _batonAnimator.isActiveAndEnabled)
                _batonAnimator.Play(IdleState, 0, 0f);
        }

        internal void SetStormWheelPose(int frame)
        {
            if (!_batonAnimator || !_batonAnimator.isActiveAndEnabled) return;
            _batonAnimator.SetFloat(StormWheelPoseSpeed, 0f);
            _batonAnimator.Play(StormWheelState, 0, (frame + 0.25f) / 6f);
            _batonAnimator.Update(0f);
        }

        internal void EndStormWheelPose()
        {
            if (_batonAnimator && _batonAnimator.isActiveAndEnabled)
                _batonAnimator.Play(IdleState, 0, 0f);
        }

        internal void SetLightningDashSlashPose(int frame)
        {
            if (!_batonAnimator || !_batonAnimator.isActiveAndEnabled) return;
            _batonAnimator.Play(frame < 0 ? IdleState : LightningDashSlashState, 0, frame < 0 ? 0f : (frame + 0.25f) / 7f);
            _batonAnimator.Update(0f);
        }

        internal void SetKnifeRecallPose(int frame)
        {
            if (!_batonAnimator || !_batonAnimator.isActiveAndEnabled) return;
            _batonAnimator.Play(frame < 0 ? IdleState : KnifeRecallState, 0, frame < 0 ? 0f : (frame + 0.25f) / 14f);
            _batonAnimator.Update(0f);
        }

        internal float BeginSpiralCharge(float? landingDelay = null)
        {
            var rise = tuning.spiralRiseDuration;
            var drop = tuning.spiralDropDuration;
            var hold = landingDelay.HasValue
                ? Mathf.Max(0f, landingDelay.Value - rise - drop)
                : tuning.spiralApexHoldDuration;
            var landing = rise + hold + drop;
            if (_batonAnimator)
            {
                var now = Time.time;
                _spiralRiseAt = now;
                _spiralApexAt = now + rise;
                _spiralDropAt = now + rise + hold;
                _spiralLandAt = now + landing;
                _spiralChargeAt = _spiralLandAt + Boss3Tuning.SpiralLandingPoseDuration;
                _spiralJumpHeight = Mathf.Max(0f, tuning.spiralJumpHeight);
                _spiralApexDriftHeight = Mathf.Max(0f, tuning.spiralApexDriftHeight);
                _spiralApexPeakFraction = Mathf.Clamp(tuning.spiralApexPeakFraction, 0.05f, 0.95f);
                _spiralSpriteHeight = 0f;
                _spiralWindupFrame = 0;
                _spiralWindupActive = true;
                _batonAnimator.SetFloat(SpiralPoseSpeed, 0f);
                _batonAnimator.Play(SpiralWindupState, 0, 0.25f / SpiralWindupFrameCount);
                _batonAnimator.Update(0f);
            }
            return landing;
        }

        internal void FinishSpiralCharge(float recoveryDuration)
        {
            ResetSpiralHop();
            if (!_batonAnimator || !_batonAnimator.isActiveAndEnabled) return;
            if (recoveryDuration <= 0f)
            {
                _batonAnimator.Play(IdleState, 0, 0f);
                return;
            }

            _batonAnimator.SetFloat(SpiralPoseSpeed, (6f / 12f) / recoveryDuration);
            _batonAnimator.Play(SpiralRecoveryState, 0, 0f);
        }

        private void ResetSpiralHop()
        {
            if (!_spiralWindupActive) return;
            _spiralWindupActive = false;
            SetSpriteLift(0f);
        }

        private void SetSpriteLift(float lift)
        {
            if (!_batonAnimator) return;
            var sprite = _batonAnimator.transform;
            var position = sprite.localPosition;
            position.y = _spriteRestY + lift;
            sprite.localPosition = position;
        }

        protected override IEnumerator PreparePhaseTransition()
        {
            if (!HasArena || Movement is not Boss3Movement movement) yield break;

            _presentingPhaseChange = true;
            var destination = movement.GetReachableGroundPoint(ArenaCenter);
            var distance = Vector3.Distance(Movement.Position, destination);
            if (tuning.phaseDashDistance > 0f && distance >= tuning.phaseDashDistance && movement.TryPhaseDash(destination))
                while (movement.IsDashing) yield return null;

            var approachDeadline = Time.time + tuning.phaseApproachTimeout;
            while (Time.time < approachDeadline)
            {
                var offset = destination - Movement.Position;
                offset.y = 0f;
                if (offset.sqrMagnitude <= 0.12f * 0.12f) break;
                Movement.MoveTowards(destination);
                yield return null;
            }
            Movement.StopMovement();

            var started = Time.time;
            var frame = -1;
            var riseDuration = tuning.phasePoundRiseDuration;
            var apexDuration = tuning.phasePoundApexDuration;
            var dropDuration = tuning.phasePoundDropDuration;
            var dropStartsAt = riseDuration + apexDuration;
            var airTime = dropStartsAt + dropDuration;
            var hopHeight = tuning.phasePoundHopHeight;
            for (var elapsed = 0f; elapsed < airTime; elapsed = Time.time - started)
            {
                int pose;
                float lift;
                if (elapsed < riseDuration)
                {
                    var progress = elapsed / riseDuration;
                    pose = progress < 0.5f ? 0 : 1;
                    lift = hopHeight * progress * (2f - progress);
                }
                else if (elapsed < dropStartsAt)
                {
                    var progress = (elapsed - riseDuration) / apexDuration;
                    pose = progress < 0.5f ? 2 : 3;
                    lift = hopHeight + tuning.phasePoundApexDriftHeight * (4f * progress * (1f - progress));
                }
                else
                {
                    var progress = (elapsed - dropStartsAt) / dropDuration;
                    pose = progress < 0.5f ? 4 : 5;
                    lift = hopHeight * (1f - progress * progress);
                }
                if (pose != frame) SetKnifeRecallPose(frame = pose);
                SetSpriteLift(lift);
                yield return null;
            }
            SetSpriteLift(0f);
            SetKnifeRecallPose(PhasePoundContactFrame);

            var feet = Movement.Position;
            feet.y = ArenaGroundY;
            if (channelShakePivot && _sr && tuning.phaseLightningMaterial)
            {
                var effect = new GameObject("Phase Transition Effects");
                effect.transform.SetParent(transform, false);
                _phaseChannel = effect.AddComponent<Boss3ChannelVFX>();
                _phaseChannel.Begin(channelShakePivot, _sr, feet, feet, tuning.phaseLightningMaterial, tuning, phaseTransition: true);
                _phaseChannel.LandingDust(tuning.phasePoundPushRadius,
                    direction => DistanceToArenaWall(feet, direction, 0.04f, out _));
            }
            PushPlayersFromPound(feet);
            _phaseCamera = Camera.main ? Camera.main.transform : null;
            started = Time.time;
            for (var elapsed = 0f; elapsed < tuning.phaseChargeDuration; elapsed = Time.time - started)
            {
                if (_phaseChannel)
                    _phaseChannel.Present(elapsed, tuning.phaseChargeDuration, 0f, tuning.phasePoundRecovery);
                ShakePhaseCamera(elapsed, tuning.phasePoundShake);
                yield return null;
            }

            _phaseOverloadReleased = true;
            if (_phaseChannel) _phaseChannel.ReleaseCharge();
            started = Time.time;
            frame = PhasePoundContactFrame;
            for (var elapsed = 0f; elapsed < tuning.phasePoundRecovery; elapsed = Time.time - started)
            {
                var pose = PhasePoundContactFrame + 1
                    + Mathf.Min(PhasePoundFinishFrames - 2,
                        Mathf.FloorToInt(elapsed / tuning.phasePoundRecovery * (PhasePoundFinishFrames - 1)));
                if (elapsed > 0f && pose != frame) SetKnifeRecallPose(frame = pose);
                if (_phaseChannel)
                    _phaseChannel.Present(tuning.phaseChargeDuration + elapsed, tuning.phaseChargeDuration, 0f, tuning.phasePoundRecovery);
                ShakePhaseCamera(elapsed, tuning.phaseSurgeShake, startAtPeak: true);
                yield return null;
            }
            ClearPhasePresentation();
        }

        private void PushPlayersFromPound(Vector3 origin)
        {
            var radius = tuning.phasePoundPushRadius;
            if (radius <= 0f) return;

            foreach (var player in Targets)
            {
                if (!player || !player.isActiveAndEnabled || player.Health.IsDowned) continue;
                var offset = player.transform.position - origin;
                offset.y = 0f;
                if (offset.sqrMagnitude > radius * radius) continue;
                if (!player.TryGetComponent<CharacterController>(out var controller) || !controller.enabled) continue;

                var distanceFromPound = offset.magnitude;
                var direction = distanceFromPound > 0.001f ? offset / distanceFromPound : Vector3.forward;
                var scale = controller.transform.lossyScale;
                var clearance = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) + 0.02f;
                var colliderCentre = controller.transform.TransformPoint(controller.center);
                var wallDistance = DistanceToArenaWall(colliderCentre, direction, clearance, out _);
                var distance = Mathf.Min(radius + 0.18f - distanceFromPound, wallDistance);
                if (distance <= 0.001f) continue;

                player.Movement.CancelDodge();
                player.Movement.CancelDisplacement();
                player.Hitstop.Clear();
                player.Movement.TryStartDisplacement(direction, distance, tuning.phasePoundPushDuration, PhasePoundPushEase);
            }
        }

        private void ShakePhaseCamera(float elapsed, float amplitude, bool startAtPeak = false)
        {
            if (!_phaseCamera || tuning.phaseShakeDuration <= 0f) return;
            var strength = amplitude * (1f - Mathf.Clamp01(elapsed / tuning.phaseShakeDuration));
            var angle = elapsed * 128f + (startAtPeak ? Mathf.PI * 0.5f : 0f);
            var offset = (_phaseCamera.right * Mathf.Sin(angle)
                + _phaseCamera.up * (0.65f * Mathf.Sin(angle * 0.73f))) * strength;
            _phaseCamera.position += offset - _phaseCameraOffset;
            _phaseCameraOffset = offset;
        }

        private void ClearPhasePresentation()
        {
            _presentingPhaseChange = false;
            if (_phaseCamera) _phaseCamera.position -= _phaseCameraOffset;
            _phaseCamera = null;
            _phaseCameraOffset = Vector3.zero;
            if (_phaseChannel)
            {
                _phaseChannel.gameObject.SetActive(false);
                Destroy(_phaseChannel.gameObject);
                _phaseChannel = null;
            }
            SetSpriteLift(0f);
            SetKnifeRecallPose(-1);
        }

        protected override void HandlePhaseChange(int phaseNumber)
        {
            ClearSparks();
            ClearSpiralBolts();
            ClearKnives();
            ClearElectricalImpacts();
            Attacks.SetPhase(phaseNumber);
            if (phaseNumber == 2) Attacks.StartPostAttackIdle(tuning.phasePostTransitionIdle);
        }

        internal void LaunchSpark(HomingSparkProjectile prefab, Player target, Vector3 position, float speed, float launchYaw)
        {
            _sparkPool ??= new ObjectPool<HomingSparkProjectile>(
                () => Instantiate(prefab, transform),
                actionOnRelease: spark =>
                {
                    spark.gameObject.SetActive(false);
                    spark.transform.SetParent(transform, false);
                },
                actionOnDestroy: spark => { if (spark != null) Destroy(spark.gameObject); },
                defaultCapacity: 4,
                maxSize: 12);

            var projectile = _sparkPool.Get();
            _activeSparks.Add(projectile);
            projectile.transform.SetParent(null, true);
            projectile.Launch(this, target, position, speed, launchYaw);
        }

        internal void ReturnSpark(HomingSparkProjectile projectile)
        {
            if (_activeSparks.Remove(projectile))
                _sparkPool.Release(projectile);
        }

        private void ClearSparks()
        {
            for (var i = _activeSparks.Count - 1; i >= 0; i--)
                ReturnSpark(_activeSparks[i]);
        }

        internal void LaunchSpiralBolt(SpiralSurgeProjectile prefab, Vector3 center, Vector3 direction, float speed, float widthScale)
        {
            _spiralPool ??= new ObjectPool<SpiralSurgeProjectile>(
                () => Instantiate(prefab, transform),
                actionOnRelease: bolt =>
                {
                    bolt.gameObject.SetActive(false);
                    bolt.transform.SetParent(transform, false);
                },
                actionOnDestroy: bolt => { if (bolt != null) Destroy(bolt.gameObject); },
                defaultCapacity: 24,
                maxSize: 48);

            var launched = _spiralPool.Get();
            _activeSpiralBolts.Add(launched);
            launched.transform.SetParent(null, true);
            launched.Launch(this, center, direction, speed, widthScale);
        }

        internal void ReturnSpiralBolt(SpiralSurgeProjectile bolt)
        {
            if (_activeSpiralBolts.Remove(bolt))
                _spiralPool.Release(bolt);
        }

        private void ClearSpiralBolts()
        {
            for (var i = _activeSpiralBolts.Count - 1; i >= 0; i--)
                ReturnSpiralBolt(_activeSpiralBolts[i]);
        }

        private void HandleDefeat(IEncounterBoss boss)
        {
            if (Movement is Boss3Movement movement) movement.CancelDash();
            ClearSparks();
            ClearSpiralBolts();
            ClearKnives();
            ClearElectricalImpacts();
        }

        internal void BeginKnifeTetherWarning(IReadOnlyList<MeshRenderer> markers, Transform throwVisual)
        {
            if (Phase != 2 || !tuning.tetherNetworkPrefab) return;
            _knifeTethers = Instantiate(tuning.tetherNetworkPrefab, transform);
            _knifeTethers.Begin(this, markers, throwVisual);
        }

        internal void LaunchKnife(ElectricKnifeProjectile prefab, Vector3 origin, Vector3 landing, float speed, float releaseHeight,
            float impactRadius, MeshFilter warning)
        {
            _knifePool ??= new ObjectPool<ElectricKnifeProjectile>(
                () => Instantiate(prefab, transform),
                actionOnRelease: knife =>
                {
                    knife.gameObject.SetActive(false);
                    knife.transform.SetParent(transform, false);
                },
                actionOnDestroy: knife => { if (knife != null) Destroy(knife.gameObject); },
                defaultCapacity: 8,
                maxSize: 24);

            var projectile = _knifePool.Get();
            _activeKnives.Add(projectile);
            projectile.transform.SetParent(null, true);
            projectile.Launch(this, origin, landing, speed, releaseHeight, impactRadius, warning);
            if (_knifeTethers) _knifeTethers.AttachKnife(warning.transform, projectile);
        }

        internal void KnifeEmbedded()
        {
            foreach (var knife in _activeKnives)
                if (knife && !knife.IsEmbedded) return;
            _knifeBatchExpiresAt = Time.time + tuning.knifeAnchorLifetime;
            if (_knifeTethers) _knifeTethers.BeginGroundWarning();
        }

        internal bool BeginKnifeResolution()
        {
            if (!CanResolveKnifeBatch) return false;
            _resolvingKnifeBatch = true;
            ClearKnifeTethers();
            return true;
        }

        internal void ReturnKnife(ElectricKnifeProjectile knife)
        {
            if (_activeKnives.Remove(knife) && knife) _knifePool.Release(knife);
        }

        internal void ClearKnifeTethers()
        {
            if (_knifeTethers)
            {
                _knifeTethers.gameObject.SetActive(false);
                Destroy(_knifeTethers.gameObject);
                _knifeTethers = null;
            }
        }

        internal void ClearKnives()
        {
            ClearKnifeTethers();
            foreach (var knife in _activeKnives)
                if (knife) _knifePool.Release(knife);
            _activeKnives.Clear();
            _knifeBatchExpiresAt = float.PositiveInfinity;
            _resolvingKnifeBatch = false;
        }

        protected override void OnDisable()
        {
            _phaseOverloadReleased = false;
            ClearOvercharge();
            if (_presentingPhaseChange) ClearPhasePresentation();
            base.OnDisable();
            ClearKnives();
        }

        private void ClearOvercharge()
        {
            if (!_overcharge) return;
            _overcharge.gameObject.SetActive(false);
            Destroy(_overcharge.gameObject);
            _overcharge = null;
        }

        internal void PlayElectricalImpact(Vector3 contact, Material material, Boss3Tuning.ElectricalImpact impact,
            float? shockwaveRadius = null, Vector3 inward = default)
        {
            if (!isActiveAndEnabled || IsDefeated || !material) return;

            _impactPool ??= new ObjectPool<ElectricalImpactVFX>(
                () =>
                {
                    var effect = new GameObject("Electrical Impact") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
                    effect.SetActive(false);
                    effect.transform.SetParent(transform, false);
                    return effect.AddComponent<ElectricalImpactVFX>();
                },
                actionOnRelease: effect =>
                {
                    effect.gameObject.SetActive(false);
                    effect.transform.SetParent(transform, false);
                },
                actionOnDestroy: effect => Destroy(effect.gameObject),
                defaultCapacity: 16,
                maxSize: 40);
            var burst = _impactPool.Get();
            _activeImpacts.Add(burst);
            // leave the burst at the contact point while the boss moves on.
            burst.transform.SetParent(null, false);
            burst.Play(this, contact, material, impact, shockwaveRadius, inward);
        }

        internal void ReturnElectricalImpact(ElectricalImpactVFX effect)
        {
            if (_activeImpacts.Remove(effect)) _impactPool.Release(effect);
        }

        private void ClearElectricalImpacts()
        {
            for (var i = _activeImpacts.Count - 1; i >= 0; i--)
                ReturnElectricalImpact(_activeImpacts[i]);
        }

        private void OnDestroy()
        {
            foreach (var impact in _activeImpacts)
                if (impact) Destroy(impact.gameObject);
            _impactPool?.Clear();
            foreach (var spark in _activeSparks)
                if (spark != null) Destroy(spark.gameObject);
            _sparkPool?.Clear();
            foreach (var bolt in _activeSpiralBolts)
                if (bolt != null) Destroy(bolt.gameObject);
            _spiralPool?.Clear();
            foreach (var knife in _activeKnives)
                if (knife != null) Destroy(knife.gameObject);
            _knifePool?.Clear();
        }
    }
}
