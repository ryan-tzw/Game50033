namespace Game50033
{
    using static PlayerAbilityStats;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class FluteAbilities : PlayerAbilities
    {
        public enum Action { None, Primary, Secondary, Charge, Release, Evasive }

        [SerializeField] private FluteTuning tuning;
        [SerializeField] private FluteFlow flow;
        [SerializeField] private Transform projectileOrigin;
        [SerializeField] private FluteProjectile primaryProjectilePrefab;
        [SerializeField] private FluteProjectile secondaryProjectilePrefab;
        [SerializeField] private FluteProjectile chargedProjectilePrefab;
        [SerializeField] private Reverberation specialReverberationPrefab;

        [Header("Audio")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private FluteAudioTuning audioTuning;

        internal void PlayReplayEcho(FluteProjectile.Kind kind)
        {
            var cue = kind == FluteProjectile.Kind.Charged ? audioTuning?.chargeRelease : kind == FluteProjectile.Kind.Secondary ? audioTuning?.rapidShot : audioTuning?.homingNote;
            cue?.PlayEcho(sfxSource);
        }
        [Tooltip("Template for the charge sound's voice (mixer group), the charge sound stops when the charge is released or cancelled")]
        [SerializeField] private AudioSource chargeSource;

        // the recorded charge tone is a sustained note, so it is faded out when the charge ends 
        private const float ChargeSoundFadeSeconds = 0.08f;

        // each sound has its own voice per player, softened by the tuning's shaping; a repeat replaces the previous note
        // on its voice instead of stacking on it. Repeated attacks are rate-limited in sound only.
        private FluteVoice _primaryVoice;
        private FluteVoice _secondaryVoice;
        private FluteVoice _chargeStartVoice;
        private FluteVoice _chargeReadyVoice;
        private FluteVoice _chargeReleaseVoice;
        private FluteVoice _evasiveStepVoice;
        private FluteVoice _evasionSuccessVoice;
        private FluteVoice _homingHitVoice;
        private FluteVoice _rapidHitVoice;
        private float _homingHitSoundAt = float.NegativeInfinity;
        private float _rapidHitSoundAt = float.NegativeInfinity;
        private float _primarySoundAt = float.NegativeInfinity;
        private float _secondarySoundAt = float.NegativeInfinity;

        private FluteWeaponVisual _visual;
        private float _secondaryReadyAt;
        private float _specialReadyAt;
        private float _defensiveReadyAt;
        private float _actionStartedAt;
        private float _activeDuration;
        private float _recoveryDuration;
        private float _chargeElapsed;
        private int _chargeStartedFrame;
        private bool _chargeResonating;
        private float _speedRewardUntil;
        private bool _gameplayReady;
        private bool _evasionRewarded;
        private int _shotIndex;
        private bool _specialRequiresRelease = true;
        private bool _paused;
        private Vector3 _movementVelocity;
        private string _reportedInputBlock;

        internal bool SpecialRequiresRelease => _specialRequiresRelease;

        public Action CurrentAction { get; private set; }
        public Vector3 ActionDirection { get; private set; } = Vector3.forward;
        public bool IsCharging => CurrentAction == Action.Charge;
        public bool IsEvasive => CurrentAction == Action.Evasive;
        internal override (float Elapsed, float Remaining) DefensiveWindow => IsEvasive
            ? (tuning.defensive.invulnerabilityDuration - Player.Health.AbilityInvulnerabilityRemaining,
                Player.Health.AbilityInvulnerabilityRemaining) : default;
        public bool EvasionSucceeded => IsEvasive && _evasionRewarded;
        internal Vector3 ChargePosition { get; private set; }
        internal bool ChargeResonating => IsCharging && _chargeResonating;
        public float SpecialFlowCost => tuning.special.flowCost;
        public float ChargeNormalized => IsCharging
            ? Mathf.Clamp01(_chargeElapsed / Mathf.Max(0.01f, tuning.special.chargeDuration)) : 0f;
        public float ActionProgress => Mathf.Clamp01(
            (Player.Hitstop.ActionTime - _actionStartedAt) / Mathf.Max(0.01f, _activeDuration + _recoveryDuration));
        public float SecondaryCooldownRemaining => Mathf.Max(0f, _secondaryReadyAt - Time.time);
        public float SpecialCooldownRemaining => Mathf.Max(0f, _specialReadyAt - Time.time);
        public float DefensiveCooldownRemaining => Mathf.Max(0f, _defensiveReadyAt - Time.time);

        public override bool BlocksDefensive => IsEvasive || (CurrentAction != Action.None && !CanInterruptAttack);
        internal override bool CanInterruptAttack => AttackPhase is PlayerAttackPhase.Windup or PlayerAttackPhase.Recovery;
        public override float MovementSpeedMultiplier => Player.Hitstop.ActionTime < _speedRewardUntil
            ? tuning.defensive.successSpeedMultiplier : 1f;
        public override PlayerAttackPhase AnimationPhase => CurrentAction == Action.Primary && flow.IsMoving
            ? PlayerAttackPhase.None : AttackPhase;

        private PlayerAttackPhase AttackPhase
        {
            get
            {
                if (IsCharging)
                {
                    return PlayerAttackPhase.Windup;
                }
                if (CurrentAction == Action.None)
                {
                    return PlayerAttackPhase.None;
                }
                return Player.Hitstop.ActionTime - _actionStartedAt < _activeDuration
                    ? PlayerAttackPhase.Active : PlayerAttackPhase.Recovery;
            }
        }

        private Vector3 ProjectilePosition => projectileOrigin != null
            ? projectileOrigin.position : transform.position + Vector3.up * 0.25f;

        private string InputBlockReason => _paused ? "application paused"
            : !Application.isFocused ? "application unfocused"
            : !Player.isActiveAndEnabled ? "player disabled"
            : !Player.HasActiveInput ? "gameplay input inactive"
            : flow == null || !flow.isActiveAndEnabled ? "Flow inactive"
            : null;

        private bool HasInputControl => InputBlockReason == null;

        private bool HasControl => HasInputControl && !Player.Health.IsDowned && !Player.Movement.IsDodging;

        private bool CanStartAbility => _gameplayReady && HasControl
            && !Player.Hitstop.IsStopped && !BlocksAbilities;

        public override Vector3 GetMovementVelocity(Vector3 desiredVelocity, float deltaTime)
        {
            if (!Player.CanMove || !Player.HasActiveInput || Player.Movement.IsDodging)
            {
                _movementVelocity = Vector3.zero;
                return _movementVelocity;
            }
            var settings = tuning.movement;
            var desiredSpeed = desiredVelocity.magnitude;
            var speed = _movementVelocity.magnitude;
            if (desiredSpeed < 0.0001f
                || Vector3.Dot(_movementVelocity, desiredVelocity) < -0.0001f * speed * desiredSpeed)
            {
                // Opposing input brakes to a real stop before starting the new direction.
                _movementVelocity = Vector3.MoveTowards(_movementVelocity, Vector3.zero,
                    settings.deceleration * deltaTime);
                return _movementVelocity;
            }

            var direction = speed > 0.0001f
                ? Vector3.RotateTowards(_movementVelocity / speed, desiredVelocity / desiredSpeed,
                    settings.turnRate * Mathf.Deg2Rad * deltaTime, 0f)
                : desiredVelocity / desiredSpeed;
            speed = Mathf.MoveTowards(speed, desiredSpeed,
                (speed < desiredSpeed ? settings.acceleration : settings.deceleration) * deltaTime);
            _movementVelocity = direction * speed;
            return _movementVelocity;
        }

        private void OnEnable()
        {
            if (tuning == null || flow == null)
            {
                Debug.LogError("FluteAbilities requires Flute tuning and Flow.", this);
                enabled = false;
                return;
            }

            Player.Initialize();
            _visual = GetComponent<FluteWeaponVisual>();
            _gameplayReady = false;
            _specialRequiresRelease = true;
            ResonanceResolver.Activated += HandleResonance;
            Player.Health.AbilityHitAvoided += HandleAvoidedHit;
            SceneManager.activeSceneChanged += HandleSceneChanged;
        }

        protected override void OnDisable()
        {
            ResonanceResolver.Activated -= HandleResonance;
            if (Player.Health != null)
            {
                Player.Health.AbilityHitAvoided -= HandleAvoidedHit;
            }
            SceneManager.activeSceneChanged -= HandleSceneChanged;
            _gameplayReady = false;
            _movementVelocity = Vector3.zero;
            _reportedInputBlock = null;
            SuspendVoices();
            base.OnDisable();
        }

        private void LateUpdate()
        {
            // The movement tick can be skipped during a freeze or while the player is disabled.
            if (!Player.isActiveAndEnabled || !Player.HasActiveInput || !Player.Movement.isActiveAndEnabled
                || Player.Health.IsDowned || Player.IsHitStunned || Player.Movement.IsDodging)
            {
                _movementVelocity = Vector3.zero;
            }

            var inputBlock = InputBlockReason;
            if (inputBlock == null && IsCharging && !Player.SpecialInputEnabled)
                inputBlock = "Special input inactive during charge";

            // Record ability-only control losses while investigating the original playtest trigger.
            if (inputBlock != null && inputBlock != _reportedInputBlock && Player.CanMove)
            {
                Debug.Log($"Flute abilities cancelled while movement is available: {inputBlock}.", this);
                _reportedInputBlock = inputBlock;
            }
            else if (inputBlock == null)
            {
                _reportedInputBlock = null;
            }

            // Preserve the join/confirm guard and cancel without firing when control disappears.
            if (inputBlock != null || Player.Health.IsDowned)
            {
                _gameplayReady = false;
                Cancel();
                return;
            }
            if (Player.Movement.IsDodging)
            {
                _gameplayReady = false;
                _specialRequiresRelease = true;
                if (CurrentAction != Action.None) InterruptAttack();
                return;
            }
            _gameplayReady = true;
            if (Player.SpecialInputEnabled && !Player.SpecialHeld)
            {
                _specialRequiresRelease = false;
            }
            else if (!IsCharging && Player.SpecialPressedThisFrame)
            {
                // Require another press when an attack or cooldown rejected this press edge.
                _specialRequiresRelease = true;
            }

            if (Player.Hitstop.IsStopped)
            {
                return;
            }
            if (IsCharging)
            {
                if (Time.frameCount == _chargeStartedFrame) return;

                if (flow.IsMoving)
                {
                    var rate = flow.IsGainingFromMovement ? 1f : tuning.special.roughMovementChargeRate;
                    _chargeElapsed = Mathf.Min(tuning.special.chargeDuration,
                        _chargeElapsed + Player.Hitstop.ActionDeltaTime * rate);
                }
                if (!_chargeResonating && ChargeNormalized >= 1f && flow.CanConsume(tuning.special.flowCost))
                {
                    _chargeResonating = true;
                    flow.TryConsume(tuning.special.flowCost);
                    if (IsCharging)
                    {
                        _visual?.PlayChargeUpgrade();
                        PlayVoice(ref _chargeReadyVoice, "Flute charge ready voice", audioTuning?.chargeReady,
                            audioTuning?.specialShaping, sfxSource);
                    }
                }

                if (!IsCharging) return;
                if (Player.SpecialPressedThisFrame)
                {
                    ReleaseChargedAttack();
                }
                else
                {
                    var blend = 1f - Mathf.Exp(-tuning.visuals.orbFollowSharpness * Player.Hitstop.ActionDeltaTime);
                    ChargePosition = Vector3.Lerp(ChargePosition, ChargeFollowTarget(), blend);
                }
            }
            else if (CurrentAction != Action.None && ActionProgress >= 1f)
            {
                EndAction();
            }
        }

        private void PlayVoice(ref FluteVoice voice, string voiceName, SoundCue cue, FluteVoiceShaping shaping, AudioSource template)
        {
            if (cue == null || cue.IsEmpty) return;
            if (voice == null) voice = FluteVoice.Create(transform, voiceName, template);
            voice.Play(cue, shaping, sfxSource != null ? sfxSource.volume : 1f);
        }

        private static bool SoundIntervalElapsed(ref float lastAt, float minInterval)
        {
            var now = Time.unscaledTime;
            if (now < lastAt) lastAt = float.NegativeInfinity; // left over from an earlier play session
            if (now - lastAt < minInterval) return false;
            lastAt = now;
            return true;
        }

        // Homing Note plays on one voice owned by this player
        private void PlayPrimarySound()
        {
            if (audioTuning == null || !SoundIntervalElapsed(ref _primarySoundAt, audioTuning.primaryMinInterval)) return;
            PlayVoice(ref _primaryVoice, "Flute primary voice", audioTuning.homingNote, audioTuning.primaryShaping, sfxSource);
        }

        // the sound a Homing or Rapid Shot projectile makes where it lands
        internal void PlayHitSound(FluteProjectile.Kind kind)
        {
            if (audioTuning == null) return;
            if (kind == FluteProjectile.Kind.Primary)
            {
                if (SoundIntervalElapsed(ref _homingHitSoundAt, audioTuning.homingHitMinInterval))
                    PlayVoice(ref _homingHitVoice, "Flute homing hit voice", audioTuning.homingHit, audioTuning.homingHitShaping, sfxSource);
            }
            else if (kind == FluteProjectile.Kind.Secondary)
            {
                if (SoundIntervalElapsed(ref _rapidHitSoundAt, audioTuning.rapidHitMinInterval))
                    PlayVoice(ref _rapidHitVoice, "Flute rapid hit voice", audioTuning.rapidHit, audioTuning.rapidHitShaping, sfxSource);
            }
        }

        // one Rapid Shot sound per activation
        private void PlaySecondarySound()
        {
            if (audioTuning == null || !SoundIntervalElapsed(ref _secondarySoundAt, audioTuning.secondaryMinInterval)) return;
            PlayVoice(ref _secondaryVoice, "Flute secondary voice", audioTuning.rapidShot, audioTuning.secondaryShaping, sfxSource);
        }

        public override bool TryUsePrimary()
        {
            if (!CanStartAbility
                || primaryProjectilePrefab == null || !primaryProjectilePrefab.IsConfigured)
            {
                return false;
            }

            var position = ProjectilePosition;
            var target = FluteTargeting.FindTarget(Player, position, tuning.primary.range,
                primaryProjectilePrefab.CollisionMask, primaryProjectilePrefab.HitVolume);
            var direction = Player.GetAttackDirection(position, tuning.primary.range,
                primaryProjectilePrefab.CollisionMask, primaryProjectilePrefab.HitVolume);

            if (target != null)
            {
                // Alternate the opening 
                var side = _shotIndex++ % 2 == 0 ? 1f : -1f;
                direction = Quaternion.AngleAxis(tuning.primary.launchAngle * side, Vector3.up) * direction;
            }

            var projectile = Spawn(primaryProjectilePrefab, position, direction);
            var damage = Mathf.Lerp(tuning.primary.minimumDamage, tuning.primary.maximumDamage, flow.Normalized);
            projectile.InitializePrimary(Player, direction, target, damage);
            BeginAction(Action.Primary, direction, tuning.primary.activeTime, tuning.primary.recovery);
            PlayPrimarySound();
            return true;
        }

        public override bool TryUseSecondary()
        {
            if (!CanStartAbility || (!IgnoreCooldowns && Time.time < _secondaryReadyAt)
                || secondaryProjectilePrefab == null || !secondaryProjectilePrefab.IsConfigured)
            {
                return false;
            }

            var position = ProjectilePosition;
            var direction = Player.GetAttackDirection(position, secondaryProjectilePrefab.MaximumTravelDistance,
                secondaryProjectilePrefab.CollisionMask, secondaryProjectilePrefab.HitVolume,
                secondaryProjectilePrefab.ResonatingAttack);
            Spawn(secondaryProjectilePrefab, position, direction).InitializeSecondary(Player, direction, tuning.secondary.damage,
                secondaryProjectilePrefab);
            _secondaryReadyAt = IgnoreCooldowns ? 0f : Time.time + tuning.secondary.cooldown;
            BeginAction(Action.Secondary, direction, tuning.secondary.activeTime, tuning.secondary.recovery);
            PlaySecondarySound();
            return true;
        }

        public override bool TryUseSpecial()
        {
            if (!CanStartAbility || _specialRequiresRelease || !Player.SpecialPressedThisFrame
                || (!IgnoreCooldowns && Time.time < _specialReadyAt) || !IsSpecialConfigured)
            {
                return false;
            }

            _chargeElapsed = 0f;
            _chargeStartedFrame = Time.frameCount;
            _specialRequiresRelease = true;
            BeginAction(Action.Charge, Player.AimDirection, tuning.special.chargeDuration, 0f);
            _chargeResonating = false;
            ChargePosition = ChargeFollowTarget();
            // the charge source is stopped by release
            if (audioTuning != null)
            {
                PlayVoice(ref _chargeStartVoice, "Flute charge voice", audioTuning.chargeStart, audioTuning.specialShaping,
                    chargeSource != null ? chargeSource : sfxSource);
            }
            return true;
        }

        private Vector3 ChargeFollowTarget()
        {
            var facing = _movementVelocity.sqrMagnitude > 0.01f
                ? _movementVelocity.normalized : Player.Movement.FacingDirection;
            var position = transform.position - facing * tuning.visuals.orbFollowDistance;
            position.y = ProjectilePosition.y + tuning.visuals.orbHeightOffset;
            return position;
        }

        private void StopChargeSound()
        {
            if (_chargeStartVoice != null) _chargeStartVoice.Stop(ChargeSoundFadeSeconds);
        }

        internal bool IsSpecialConfigured => chargedProjectilePrefab != null && chargedProjectilePrefab.IsConfigured
            && specialReverberationPrefab != null && specialReverberationPrefab.gameObject.activeSelf
            && specialReverberationPrefab.Effect is BurstEffect;

        private void ReleaseChargedAttack(bool playGesture = true)
        {
            if (!IsCharging) return;
            if (!IsSpecialConfigured)
            {
                Cancel();
                return;
            }

            var charge = ChargeNormalized;
            var settings = tuning.special;
            var position = ChargePosition;
            var canResonate = ChargeResonating;
            var upgradeMultiplier = canResonate ? settings.flowUpgradeMultiplier : 1f;
            var baseRevStrength = Mathf.Lerp(settings.minimumRevStrength, settings.maximumRevStrength, charge);
            var direction = Player.GetAttackDirection(position, chargedProjectilePrefab.MaximumTravelDistance,
                chargedProjectilePrefab.CollisionMask, chargedProjectilePrefab.HitVolume);

            // Clear the prepared shot before spawning so a second interruption cannot release it again.
            _specialReadyAt = IgnoreCooldowns ? 0f : Time.time + settings.cooldown;
            _specialRequiresRelease = true;
            if (playGesture) BeginAction(Action.Release, direction, settings.activeTime, settings.recovery);
            else EndAction();
            _chargeElapsed = 0f;
            _chargeResonating = false;
            StopChargeSound();

            var projectile = Spawn(chargedProjectilePrefab, position, direction);
            projectile.InitializeCharged(Player, direction,
                Mathf.Lerp(settings.minimumDamage, settings.maximumDamage, charge) * upgradeMultiplier, canResonate,
                specialReverberationPrefab, baseRevStrength * upgradeMultiplier, baseRevStrength,
                chargedProjectilePrefab);
            projectile.SetChargePresentation(charge, canResonate);
            PlayVoice(ref _chargeReleaseVoice, "Flute release voice", audioTuning?.chargeRelease, audioTuning?.specialShaping, sfxSource);
            _visual?.PlayRelease(charge, position, direction);
        }

        public override bool TryUseDefensive()
        {
            if (!_gameplayReady || !HasControl || !Player.CanUseDefensive
                || Player.Movement.IsDisplacing || (!IgnoreCooldowns && Time.time < _defensiveReadyAt))
            {
                return false;
            }

            var direction = Player.Movement.MoveDirection;
            if (direction.sqrMagnitude < 0.0001f)
            {
                direction = -Player.AimDirection;
            }
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.back;

            ReleaseInterruptedCharge();
            _evasionRewarded = false;
            _defensiveReadyAt = IgnoreCooldowns ? 0f : Time.time + tuning.defensive.cooldown;
            BeginAction(Action.Evasive, direction, tuning.defensive.invulnerabilityDuration, tuning.defensive.recovery);
            StopChargeSound();
            PlayVoice(ref _evasiveStepVoice, "Flute evasive step voice", audioTuning?.evasiveStep, audioTuning?.defensiveShaping, sfxSource);
            Player.Health.GrantAbilityInvulnerability(tuning.defensive.invulnerabilityDuration);
            return true;
        }

        private void HandleAvoidedHit()
        {
            if (!IsEvasive || !HasControl || Player.Health.AbilityInvulnerabilityRemaining <= 0f)
            {
                return;
            }

            ReportDefensiveContact();
            if (_evasionRewarded) return;

            // Reward a real damage attempt rejected during this Evasive State.
            _evasionRewarded = true;
            PlayVoice(ref _evasionSuccessVoice, "Flute evasion success voice", audioTuning?.evasionSuccess, audioTuning?.defensiveShaping, sfxSource);
            flow.Gain(tuning.defensive.successFlowGain);
            _speedRewardUntil = Player.Hitstop.ActionTime + tuning.defensive.successSpeedDuration;
            if (_visual != null)
            {
                _visual.PlayEvasionSuccess();
            }
        }

        private void HandleResonance(ResonanceActivation activation)
        {
            if (activation.Resonator != Player || activation.Attack == null || !flow.isActiveAndEnabled)
            {
                return;
            }
            if (activation.Attack.TryGetComponent(out FluteProjectile projectile) && projectile.TryClaimSecondaryFlowReward())
            {
                flow.Gain(tuning.secondary.resonanceFlowGain);
            }
        }

        private FluteProjectile Spawn(FluteProjectile prefab, Vector3 position, Vector3 direction)
        {
            return Instantiate(prefab, position, Quaternion.LookRotation(direction, Vector3.up));
        }

        private void BeginAction(Action action, Vector3 direction, float activeDuration, float recoveryDuration)
        {
            CurrentAction = action;
            ActionDirection = direction;
            _actionStartedAt = Player.Hitstop.ActionTime;
            _activeDuration = activeDuration;
            _recoveryDuration = recoveryDuration;
            BlocksAbilities = true;
            BlocksDodge = action != Action.Primary;
        }

        private void EndAction()
        {
            StopChargeSound();
            if (IsEvasive)
            {
                Player.Health.ClearAbilityInvulnerability();
            }
            CurrentAction = Action.None;
            _chargeElapsed = 0f;
            _chargeResonating = false;
            BlocksMovement = false;
            BlocksDodge = false;
            BlocksAbilities = false;
        }

        internal override void InterruptAttack()
        {
            ReleaseInterruptedCharge();
            CancelAction(preserveSpeedReward: CurrentAction == Action.Primary);
        }

        internal override void InterruptForDamage()
        {
            ReleaseInterruptedCharge();
            _movementVelocity = Vector3.zero;
            Cancel();
        }

        private void ReleaseInterruptedCharge()
        {
            if (IsCharging && isActiveAndEnabled && HasInputControl && Player.SpecialInputEnabled)
                ReleaseChargedAttack(playGesture: false);
        }

        public override void Cancel() => CancelAction(preserveSpeedReward: false);

        private void CancelAction(bool preserveSpeedReward)
        {
            EndAction();
            if (!Player.isActiveAndEnabled || !Player.HasActiveInput || SoundCue.IsChangingScene)
                SuspendVoices();
            _specialRequiresRelease = true;
            if (!preserveSpeedReward) _speedRewardUntil = 0f;
            _evasionRewarded = false;
            if (_visual != null)
            {
                _visual.Cancel();
            }
        }

        private void SuspendVoices()
        {
            _primaryVoice?.Suspend();
            _secondaryVoice?.Suspend();
            _chargeStartVoice?.Suspend();
            _chargeReadyVoice?.Suspend();
            _chargeReleaseVoice?.Suspend();
            _evasiveStepVoice?.Suspend();
            _evasionSuccessVoice?.Suspend();
            _homingHitVoice?.Suspend();
            _rapidHitVoice?.Suspend();
        }

        protected override bool ResonanceInputAvailable(PlayerAbility ability) =>
            ability == PlayerAbility.Special && IsCharging
                ? Player.HasActiveInput && !Player.Health.IsDowned && !Player.IsHitStunned && !Player.Hitstop.IsStopped
                : base.ResonanceInputAvailable(ability);

        public override ResonatingAttack GetResonanceAttack(PlayerAbility ability) => ability switch
        {
            PlayerAbility.Secondary => secondaryProjectilePrefab != null ? secondaryProjectilePrefab.ResonatingAttack : null,
            PlayerAbility.Special => chargedProjectilePrefab != null ? chargedProjectilePrefab.ResonatingAttack : null,
            _ => null
        };

        public override AbilityInteraction GetReadyInteractions(PlayerAbility ability) =>
            ability == PlayerAbility.Secondary && secondaryProjectilePrefab != null && secondaryProjectilePrefab.IsConfigured
                ? AbilityInteraction.Resonance : ability == PlayerAbility.Special && IsSpecialConfigured
                && ChargeResonating
                // charged release is RES and also leaves a burst REV
                ? AbilityInteraction.Resonance | AbilityInteraction.Reverberation : AbilityInteraction.None;

        public override PlayerAbilityStats GetAbilityStats(PlayerAbility ability)
        {
            if (tuning == null || !GetAbilityState(ability).Supported) return default;
            return ability switch
            {
                PlayerAbility.Primary => new(("DMG", Range(tuning.primary.minimumDamage, tuning.primary.maximumDamage))),
                PlayerAbility.Secondary => new(("DMG", Number(tuning.secondary.damage)), Cooldown(tuning.secondary.cooldown)),
                PlayerAbility.Special => new(("DMG", Range(tuning.special.minimumDamage, tuning.special.maximumDamage)),
                    ("Flow DMG", Number(tuning.special.maximumDamage * tuning.special.flowUpgradeMultiplier)),
                    Cooldown(tuning.special.cooldown)),
                PlayerAbility.Defensive => new(Cooldown(tuning.defensive.cooldown)),
                _ => default
            };
        }

        public override PlayerAbilityState GetAbilityState(PlayerAbility ability) => ability switch
        {
            PlayerAbility.Primary when tuning != null && primaryProjectilePrefab != null && primaryProjectilePrefab.IsConfigured
                => new PlayerAbilityState(0f, 0f),
            PlayerAbility.Secondary when tuning != null && secondaryProjectilePrefab != null && secondaryProjectilePrefab.IsConfigured
                => new PlayerAbilityState(SecondaryCooldownRemaining, tuning.secondary.cooldown, cooldownDeadline: _secondaryReadyAt),
            PlayerAbility.Defensive when tuning != null
                => new PlayerAbilityState(DefensiveCooldownRemaining, tuning.defensive.cooldown, cooldownDeadline: _defensiveReadyAt),
            PlayerAbility.Special when tuning != null && IsSpecialConfigured
                => new PlayerAbilityState(SpecialCooldownRemaining, tuning.special.cooldown, cooldownDeadline: _specialReadyAt),
            _ => default
        };

        public override void ClearCooldowns()
        {
            _secondaryReadyAt = 0f;
            _specialReadyAt = 0f;
            _defensiveReadyAt = 0f;
        }

        public override void ResetForEncounter()
        {
            _movementVelocity = Vector3.zero;
            base.ResetForEncounter();
            flow.ResetForEncounter();
        }

        private void HandleSceneChanged(Scene previous, Scene current)
        {
            _gameplayReady = false;
            _movementVelocity = Vector3.zero;
            Cancel();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                _gameplayReady = false;
                Cancel();
            }
        }

        private void OnApplicationPause(bool paused)
        {
            _paused = paused;
            if (paused)
            {
                _gameplayReady = false;
                Cancel();
            }
        }
    }
}
