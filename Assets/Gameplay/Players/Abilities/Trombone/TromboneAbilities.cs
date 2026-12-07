namespace Game50033
{
    using Game50033.Examples;
    using static PlayerAbilityStats;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class TromboneAbilities : PlayerAbilities
    {
        [SerializeField] private TromboneTuning tuning;
        [SerializeField] private Transform projectileOrigin;
        [SerializeField] private TromboneProjectile primaryProjectilePrefab;
        [SerializeField] private Reverberation specialReverberationPrefab;
        [SerializeField] private TromboneCommandZone commandZonePrefab;

        [Header("Audio")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private TromboneAudioTuning audioTuning;

        internal void PlayReplayEcho(TromboneProjectile.ProjectileKind kind)
        {
            var cue = kind == TromboneProjectile.ProjectileKind.Special ? audioTuning?.blastWindup : audioTuning?.pressureShot;
            cue?.PlayEcho(sfxSource);
        }

        internal void PlayLaserRelease(bool replay)
        {
            var cue = audioTuning?.blastRelease;
            if (replay) cue?.PlayEcho(sfxSource);
            else Play(cue);
        }

        private TromboneCommandZone _commandZone;
        private TromboneWeaponVisual _weaponVisual;

        private float _primaryReadyAt;
        private float _primaryCooldownDuration;
        private float _secondaryReadyAt;
        private float _defensiveReadyAt;
        private float _specialReadyAt;

        private float _activeUntil;
        private float _actionMovementMultiplier = 1f;
        private float _guardUntil;
        private float _guardBracesAt = float.PositiveInfinity;
        private float _pressure;
        private bool _primaryResonates;

        private bool _specialPending;
        private float _specialReleaseAt;
        private float _specialWindupDuration;
        private float _specialRecoveryDuration;
        private float _specialDamage;
        private float _specialPressure;
        private Vector3 _specialDirection;

        private Vector3 _previousPosition;
        private bool _skipMovementSample;

        private float ActionTime => Player.Hitstop.ActionTime;

        private Vector3 ProjectilePosition => projectileOrigin != null
            ? projectileOrigin.position : transform.position + Vector3.up * 0.25f;

        private bool HasControl => Player.isActiveAndEnabled && Player.HasActiveInput && !Player.Health.IsDowned;

        private bool CanActivate => isActiveAndEnabled && HasControl && !Player.Movement.IsDodging
            && !Player.IsHitStunned && !Player.Hitstop.IsStopped && !BlocksAbilities;

        public float Pressure => _pressure;
        public float PressureNormalized => _pressure / tuning.pressure.maximum;

        public bool IsInCommandZone => _commandZone != null && _commandZone.IsOwnerInside;
        internal bool IsPreparingGuard => !float.IsPositiveInfinity(_guardBracesAt);
        internal float GuardWindupProgress => IsPreparingGuard
            ? 1f - Mathf.Clamp01((_guardBracesAt - ActionTime) / Mathf.Max(.001f, tuning.defensive.windup)) : 1f;
        public bool IsGuarding => _guardUntil > ActionTime;
        internal override (float Elapsed, float Remaining) DefensiveWindow => IsGuarding
            ? (tuning.defensive.guardLifespan - (_guardUntil - ActionTime), _guardUntil - ActionTime) : default;
        public bool PrimaryResonates => _primaryResonates;

        public bool IsPrimaryReady => CanActivate && CooldownReady(_primaryReadyAt);

        public bool IsPreparingSpecial => _specialPending;
        public float SpecialWindupProgress => _specialPending
            ? 1f - Mathf.Clamp01((_specialReleaseAt - ActionTime) / _specialWindupDuration) : 0f;

        public override float MovementSpeedMultiplier
        {
            get
            {
                var speed = Mathf.Min(tuning.normalMovementSpeedMultiplier, _actionMovementMultiplier);
                if (IsPreparingGuard) return Mathf.Min(speed, tuning.defensive.windupMovementSpeedMultiplier);
                return IsGuarding ? Mathf.Min(speed, tuning.defensive.movementSpeedMultiplier) : speed;
            }
        }
        public override bool BlocksDefensive => IsGuarding || IsPreparingGuard;
        internal override bool CanInterruptAttack => _activeUntil > 0f && !IsGuarding && !IsPreparingGuard;

        internal override void InterruptAttack()
        {
            _specialPending = false;
            EndAction();
            if (_weaponVisual != null) _weaponVisual.Cancel();
        }

        private void OnEnable()
        {
            Player.Initialize();
            _weaponVisual = GetComponent<TromboneWeaponVisual>();

            Player.Health.AbilityHitAvoided += HandleGuardedHit;
            SceneManager.activeSceneChanged += HandleSceneChanged;

            _primaryCooldownDuration = tuning.primary.cooldown;
            ResetMovementTracking();
        }

        protected override void OnDisable()
        {
            Player.Health.AbilityHitAvoided -= HandleGuardedHit;
            SceneManager.activeSceneChanged -= HandleSceneChanged;
            ClearCommandZone();
            _pressure = 0f;
            base.OnDisable();
        }

        private void Update()
        {
            if (!HasControl)
            {
                Cancel();
                ClearCommandZone();
                return;
            }

            if (IsPreparingGuard && ActionTime >= _guardBracesAt) ActivateGuard();
            if (_specialPending && ActionTime >= _specialReleaseAt) ReleaseSpecial();
            if (_activeUntil > 0f && ActionTime >= _activeUntil) EndAction();
            if (_guardUntil > 0f && !IsGuarding)
            {
                _weaponVisual?.PlayGuardExpiry();
                EndGuard();
            }
        }

        private void LateUpdate()
        {
            if (!HasControl)
            {
                ResetMovementTracking();
                return;
            }

            // Sample actual XZ displacement after movement, using the same approach as Flute Flow.
            var movement = transform.position - _previousPosition;
            movement.y = 0f;
            _previousPosition = transform.position;

            if (_skipMovementSample)
            {
                _skipMovementSample = false;
                return;
            }

            var settings = tuning.pressure;
            var deltaTime = Player.Hitstop.ActionDeltaTime;

            if (Player.Hitstop.IsStopped || deltaTime <= 0f
                || movement.sqrMagnitude > settings.teleportDistance * settings.teleportDistance) return;

            // input still counts while an attack slows the player or terrain blocks travel.
            var moving = Player.Movement.IsDodging || Player.Movement.MoveDirection.sqrMagnitude > .001f
                || movement.magnitude / deltaTime >= settings.minimumMovementSpeed;
            var inZone = IsInCommandZone;
            var decayScale = inZone ? tuning.commandZone.pressureDecayMultiplier : 1f;

            float rate;
            if (moving)
            {
                rate = -settings.decayPerSecond * decayScale;
            }
            else
            {
                var gainScale = inZone ? tuning.commandZone.pressureAccumulationMultiplier : 1f;
                rate = settings.stationaryGainPerSecond * gainScale - settings.idleDecayPerSecond * decayScale;
            }

            _pressure = Mathf.Clamp(_pressure + rate * deltaTime, 0f, settings.maximum);
        }

        private void ResetMovementTracking()
        {
            _previousPosition = transform.position;
            _skipMovementSample = true;
        }

        private void Play(SoundCue cue) => cue?.Play(sfxSource);

        // This gives each accepted shot a fixed power/interval pair even as Pressure changes afterward.
        public override bool TryUsePrimary()
        {
            if (!IsPrimaryReady) return false;

            var pressure = PressureNormalized;
            var direction = GetDirection(primaryProjectilePrefab);
            var resonates = _primaryResonates;
            var projectile = Instantiate(primaryProjectilePrefab, ProjectilePosition, Quaternion.LookRotation(direction));
            var damage = Mathf.Lerp(tuning.primary.minimumDamage, tuning.primary.maximumDamage, pressure);

            projectile.InitializePrimary(Player, direction, damage, resonates, primaryProjectilePrefab, pressure);
            Play(audioTuning?.pressureShot);

            _primaryResonates = false;
            var cooldown = Mathf.Lerp(tuning.primary.cooldown,
                Mathf.Min(tuning.primary.cooldown, tuning.primary.maximumPressureCooldown), pressure);
            _primaryCooldownDuration = Mathf.Max(0.01f, cooldown);
            BeginAction(ref _primaryReadyAt, _primaryCooldownDuration, tuning.primary.movementSpeedMultiplier);
            AccumulatePressure();

            if (_weaponVisual != null) _weaponVisual.PlayShot(direction, ProjectilePosition, special: false,
                resonates: resonates, interval: _primaryCooldownDuration, pressure: pressure);

            return true;
        }

        public override bool TryUseSecondary()
        {
            if (!CanActivate || !CooldownReady(_secondaryReadyAt)
                || _commandZone != null
                || commandZonePrefab == null || !commandZonePrefab.IsConfigured) return false;

            _commandZone = Instantiate(commandZonePrefab, transform.position, Quaternion.identity);
            _commandZone.Ended += HandleCommandZoneEnded;
            _commandZone.Initialize(Player);
            Play(audioTuning?.zonePlace);
            if (audioTuning != null) _commandZone.StartHum(audioTuning.zoneHum, sfxSource);
            BeginAction(tuning.commandZone.movementSpeedMultiplier);
            if (_weaponVisual != null) _weaponVisual.PlayZone(Player.AimDirection);

            return true;
        }

        public override bool TryUseDefensive()
        {
            if (!Player.CanUseDefensive || !CooldownReady(_defensiveReadyAt)) return false;

            if (_specialPending) InterruptAttack();
            _guardBracesAt = ActionTime + tuning.defensive.windup;
            BeginAction(ref _defensiveReadyAt, tuning.defensive.cooldown, blockDodge: true);
            _activeUntil = Mathf.Max(_activeUntil, _guardBracesAt);
            _weaponVisual?.PlayGuard(Player.AimDirection);
            if (tuning.defensive.windup <= 0f) ActivateGuard();
            return true;
        }

        private void ActivateGuard()
        {
            _guardBracesAt = float.PositiveInfinity;
            _guardUntil = ActionTime + tuning.defensive.guardLifespan;
            Player.Health.GrantAbilityInvulnerability(tuning.defensive.guardLifespan);
            _weaponVisual?.PlayGuardBrace();
            Play(audioTuning?.guardRaise);
        }

        // Lock in Special's aim and damage, start its cooldown, then wind up before firing.
        // An interruption during windup cancels the shot and keeps the spent cooldown.
        public override bool TryUseSpecial()
        {
            if (!CanActivate || !CooldownReady(_specialReadyAt)) return false;

            EndGuard();

            var aim = Player.GetAttackDirection(ProjectilePosition, tuning.special.projectile.maximumDistance);
            _specialDirection = Vector3.ProjectOnPlane(aim, Vector3.up).normalized;
            if (_specialDirection.sqrMagnitude < .001f) _specialDirection = Player.Movement.FacingDirection;
            _specialPressure = PressureNormalized;
            _specialDamage = Mathf.Lerp(tuning.special.minimumDamage, tuning.special.maximumDamage, _specialPressure);
            _specialWindupDuration = tuning.special.windup;
            _specialRecoveryDuration = tuning.special.recovery;
            _specialReleaseAt = ActionTime + _specialWindupDuration;
            _specialPending = true;

            BeginAction(ref _specialReadyAt, tuning.special.cooldown, tuning.special.windupMovementSpeedMultiplier, blockDodge: true);
            _activeUntil = _specialReleaseAt + _specialRecoveryDuration;
            Play(audioTuning?.blastWindup);

            if (_weaponVisual != null) _weaponVisual.PlaySpecialWindup(_specialDirection);

            return true;
        }

        private void ReleaseSpecial()
        {
            _specialPending = false;
            _actionMovementMultiplier = tuning.special.recoveryMovementSpeedMultiplier;

            var origin = ProjectilePosition;
            var beam = tuning.special;
            var width = Mathf.Max(.01f, beam.beamWidth);
            var length = TromboneLaser.ResolvePath(origin, _specialDirection, beam.projectile.maximumDistance,
                width * .5f, beam.projectile.collisionMask, out var sweep, out var initial, out var hitTerrain);

            var zone = IsInCommandZone ? _commandZone : null;
            var consumedZone = zone != null && zone.BeginConsumption();

            PlayLaserRelease(replay: false);
            if (specialReverberationPrefab != null)
            {
                var centre = origin + _specialDirection * (length * .5f);
                centre.y = 0f;
                var footprint = new ReverberationFieldShape
                {
                    kind = ReverberationFieldShapeKind.Capsule,
                    direction = new Vector2(_specialDirection.x, _specialDirection.z),
                    outerRadius = width * .5f,
                    halfLength = length * .5f,
                    stretchFactor = 1f
                };
                var replay = new TromboneLaser.LaserReplay(Player, tuning, origin, _specialDirection, length,
                    width, _specialDamage, _specialPressure, hitTerrain);
                var field = Instantiate(specialReverberationPrefab, centre, Quaternion.identity);
                field.Initialize(Player, Mathf.Max(.01f, _specialDamage * tuning.specialReverberationStrengthMultiplier),
                    footprint, replay, preserveFieldHue: true);
            }
            var firstHit = TromboneLaser.Fire(Player, tuning, origin, _specialDirection, length, width, _specialDamage,
                _specialPressure, false, hitTerrain, sweep, initial);
            if (consumedZone && zone != null)
                zone.SpawnSustain(firstHit ?? origin + _specialDirection * length, empowered: true);

            if (_weaponVisual != null) _weaponVisual.PlayShot(_specialDirection, origin, special: true,
                resonates: false, interval: _specialRecoveryDuration,
                pressure: _specialPressure,
                consumedZone: consumedZone);
        }

        private Vector3 GetDirection(TromboneProjectile prefab) => Player.GetAttackDirection(
            ProjectilePosition, prefab.MaximumTravelDistance, prefab.CollisionMask, prefab.HitVolume, prefab.ResonatingAttack);

        private bool CooldownReady(float readyAt) => IgnoreCooldowns || Time.time >= readyAt;

        private void BeginAction(ref float readyAt, float cooldown, float movementMultiplier = 1f, bool blockDodge = false)
        {
            readyAt = IgnoreCooldowns ? 0f : Time.time + cooldown;
            BeginAction(movementMultiplier, blockDodge);
        }

        private void BeginAction(float movementMultiplier, bool blockDodge = false)
        {
            _activeUntil = ActionTime + Mathf.Max(0.01f, tuning.actionDuration);
            _actionMovementMultiplier = movementMultiplier;
            BlocksDodge = blockDodge || IsGuarding;
            BlocksAbilities = true;
        }

        private void AccumulatePressure()
        {
            var multiplier = IsInCommandZone ? tuning.commandZone.pressureAccumulationMultiplier : 1f;
            _pressure = Mathf.Clamp(_pressure + tuning.pressure.gainPerAttack * multiplier, 0f, tuning.pressure.maximum);
        }

        private void HandleGuardedHit()
        {
            if (!IsGuarding) return;

            ReportDefensiveContact();
            Play(audioTuning?.guardSuccess);
            if (IsInCommandZone) _primaryResonates = true;

            if (_weaponVisual != null) _weaponVisual.PlayGuardImpact(IsInCommandZone);

            EndGuard();
        }

        private void EndGuard()
        {
            _guardBracesAt = float.PositiveInfinity;
            _guardUntil = 0f;
            BlocksDodge = false;
            Player.Health.ClearAbilityInvulnerability();
        }

        private void EndAction()
        {
            _activeUntil = 0f;
            _actionMovementMultiplier = 1f;
            BlocksDodge = IsGuarding;
            BlocksAbilities = false;
        }

        private void ClearCommandZone()
        {
            if (_commandZone != null) _commandZone.CancelZone();
        }

        private void HandleCommandZoneEnded(TromboneCommandZone zone)
        {
            zone.Ended -= HandleCommandZoneEnded;
            _commandZone = null;
            // ending because the ability itself is being disabled (scene change, removal) stays silent.
            if (isActiveAndEnabled) Play(audioTuning?.zoneExpire);
            _secondaryReadyAt = IgnoreCooldowns ? 0f : Time.time + tuning.commandZone.cooldown;
        }

        public override void Cancel()
        {
            // Interruption releases the active action while preserving combat momentum and spent cooldowns.
            // Downing also clears encounter resources, to make sure revival starts with new Pressure and zone state.
            if (_weaponVisual != null) _weaponVisual.Cancel();
            _specialPending = false;
            EndAction();
            EndGuard();
            _primaryResonates = false;

            if (Player.Health.IsDowned)
            {
                _pressure = 0f;
                ClearCommandZone();
            }
        }

        public override ResonatingAttack GetResonanceAttack(PlayerAbility ability) =>
            ability == PlayerAbility.Primary && primaryProjectilePrefab != null ? primaryProjectilePrefab.ResonatingAttack : null;

        public override AbilityInteraction GetReadyInteractions(PlayerAbility ability) =>
            ability == PlayerAbility.Primary && PrimaryResonates ? AbilityInteraction.Resonance : AbilityInteraction.None;

        public override PlayerAbilityStats GetAbilityStats(PlayerAbility ability)
        {
            if (tuning == null || !GetAbilityState(ability).Supported) return default;
            if (ability == PlayerAbility.Primary)
            {
                var slowest = Mathf.Max(0.01f, tuning.primary.cooldown);
                var fastest = Mathf.Clamp(tuning.primary.maximumPressureCooldown, 0.01f, slowest);
                return new PlayerAbilityStats(
                    ("DMG", Range(tuning.primary.minimumDamage, tuning.primary.maximumDamage)),
                    ("Fire rate", Range(1f / slowest, 1f / fastest) + "/s"));
            }

            return ability switch
            {
                PlayerAbility.Secondary => new(Cooldown(tuning.commandZone.cooldown)),
                PlayerAbility.Special => new(("DMG", Range(tuning.special.minimumDamage, tuning.special.maximumDamage)),
                    ("Windup", Seconds(tuning.special.windup)), Cooldown(tuning.special.cooldown)),
                PlayerAbility.Defensive => new(("Windup", Seconds(tuning.defensive.windup)), ("Guard duration", Seconds(tuning.defensive.guardLifespan)),
                    Cooldown(tuning.defensive.cooldown)),
                _ => default
            };
        }

        public override PlayerAbilityState GetAbilityState(PlayerAbility ability) => ability switch
        {
            PlayerAbility.Primary
                => new PlayerAbilityState(_primaryReadyAt - Time.time, _primaryCooldownDuration, cooldownDeadline: _primaryReadyAt),
            PlayerAbility.Secondary
                => new PlayerAbilityState(_secondaryReadyAt - Time.time, tuning.commandZone.cooldown, cooldownDeadline: _secondaryReadyAt, deployed: _commandZone != null),
            PlayerAbility.Defensive
                => new PlayerAbilityState(_defensiveReadyAt - Time.time, tuning.defensive.cooldown, cooldownDeadline: _defensiveReadyAt),
            PlayerAbility.Special
                => new PlayerAbilityState(_specialReadyAt - Time.time, tuning.special.cooldown, cooldownDeadline: _specialReadyAt),
            _ => default
        };

        public override void ClearCooldowns()
        {
            _primaryReadyAt = _secondaryReadyAt = _defensiveReadyAt = _specialReadyAt = 0f;
        }

        public override void ResetForEncounter()
        {
            ClearCommandZone();
            base.ResetForEncounter();
            _pressure = 0f;
            ResetMovementTracking();
        }

        private void HandleSceneChanged(Scene previous, Scene current)
        {
            Cancel();
            ClearCommandZone();
            ClearCooldowns();
            _pressure = 0f;
            ResetMovementTracking();
        }
    }
}
