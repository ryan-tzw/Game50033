namespace Game50033
{
    using System;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    public sealed class Boss3Movement : BossMovement
    {
        private static readonly int IdleId = Animator.StringToHash("Base Layer.Idle");
        private static readonly int IsRunningId = Animator.StringToHash("IsRunning");
        private static readonly int DashGlowId = Shader.PropertyToID("_DashGlow");

        private enum MovementMode { Walking, Running }
        private enum DashPhase { None, Anticipation, Concealment }

        private MovementMode _mode;
        private Boss3Tuning _tuning;
        private Boss3Controller _boss;
        private Animator _animator;
        private Rigidbody _body;
        private CapsuleCollider _capsule;
        private SpriteRenderer _sprite;
        private SpriteRenderer _overlay;
        private bool _spriteWasEnabled;
        private bool _overlayWasEnabled;
        private DashPhase _dashPhase;
        private Vector3 _dashDestination;
        private float _anticipationStartedAt;
        private float _animatorSpeed;
        private float _dashEndsAt;
        private MaterialPropertyBlock _dashProperties;
        private Boss3DashVFX _anticipation;
        private Boss3DashVFX _dust;
        private float _knifeApproachStoppedAt = float.NegativeInfinity;

        internal bool IsDashing => _dashPhase != DashPhase.None;
        internal bool JustFinishedKnifeApproach => Time.time - _knifeApproachStoppedAt <= Time.fixedDeltaTime * 2f;
        internal event Action<bool> DashEnded;

        private bool CanDashWithoutState => isActiveAndEnabled && _boss && _boss.isActiveAndEnabled
            && _boss.HasArena && _capsule && _sprite && !_boss.Attacks.IsAttacking && !IsDashing && !_boss.HasKnifeTethers;
        internal bool CanDash => CanDashWithoutState && (_boss.State is BossState.Positioning or BossState.Waiting)
            && !_boss.Attacks.IsPostAttackIdle;

        private void Awake()
        {
            _boss = GetComponent<Boss3Controller>();
            _tuning = _boss.Tuning;
            _body = GetComponent<Rigidbody>();
            _capsule = GetComponent<CapsuleCollider>();
            _animator = GetComponentInChildren<Animator>();
            _sprite = _animator.GetComponent<SpriteRenderer>();
            _overlay = _boss.KunaiOverlay;
        }

        internal bool TryDash(Vector3 destination) => CanDash && BeginDash(destination);

        internal bool TryPhaseDash(Vector3 destination) =>
            CanDashWithoutState && _boss.State == BossState.PhaseTransition && BeginDash(destination);

        private bool BeginDash(Vector3 destination)
        {
            if (!float.IsFinite(destination.x) || !float.IsFinite(destination.z)) return false;

            var start = _body.position;
            destination.y = start.y;
            var scale = transform.lossyScale;
            var radius = _capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            destination = _boss.ClampToArena(destination, radius + Physics.defaultContactOffset);
            if (!LandingIsClear(destination)) return false;

            StopMovement();
            _dashDestination = destination;
            _dashPhase = DashPhase.Anticipation;
            _anticipationStartedAt = Time.time;
            _dashEndsAt = Time.time + _tuning.dashAnticipationDuration;
            _animatorSpeed = _animator.speed;
            _animator.speed = 0f;

            if (_tuning.dashAnticipationDuration <= 0f)
            {
                Depart();
                return true;
            }

            BeginDashAnticipation(start);
            return true;
        }

        internal void BeginDashAnticipation(Vector3 start)
        {
            var layer = LayerMask.NameToLayer("PixelWorldVFX");
            if (_tuning.dashDustMaterial && layer >= 0)
            {
                var effect = new GameObject("Boss 3 Dash Anticipation") { layer = layer };
                SceneManager.MoveGameObjectToScene(effect, gameObject.scene);
                _anticipation = effect.AddComponent<Boss3DashVFX>();
                _anticipation.BeginAnticipation(start, _boss.ArenaGroundY + 0.035f, _sprite.bounds.center.y, _tuning);
            }
        }

        internal void PresentDashAnticipation(float progress)
        {
            if (_anticipation) _anticipation.UpdateAnticipation(progress);
            SetDashGlow(_tuning.dashGlowIntensity * progress * progress);
        }

        internal void ClearDashAnticipation()
        {
            SetDashGlow(0f);
            if (_anticipation)
            {
                _anticipation.gameObject.SetActive(false);
                Destroy(_anticipation.gameObject);
            }
            _anticipation = null;
        }

        private bool LandingIsClear(Vector3 destination)
        {
            if (!_boss.HasArena || (destination - _body.position).sqrMagnitude < 0.04f) return false;

            var scale = transform.lossyScale;
            var radius = _capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            // the second validation can reject a landing, but must keep the committed point.
            var clamped = _boss.ClampToArena(destination, radius + Physics.defaultContactOffset);
            if ((destination - clamped).sqrMagnitude > 0.000001f) return false;
            var halfLine = Mathf.Max(0f, _capsule.height * Mathf.Abs(scale.y) * 0.5f - radius);
            var center = destination + transform.TransformVector(_capsule.center);
            var axis = transform.up * halfLine;
            foreach (var obstacle in Physics.OverlapCapsule(center - axis, center + axis, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                if (BlocksBody(obstacle)) return false;
            }
            return true;
        }

        private void Depart()
        {
            _boss.AttackAudio?.Reposition();
            var start = _body.position;
            var destination = _dashDestination;
            StopMovement();
            _animator.speed = _animatorSpeed;
            SetDashGlow(0f);
            _spriteWasEnabled = _sprite.enabled;
            _overlayWasEnabled = _overlay && _overlay.enabled;
            _sprite.enabled = false;
            if (_overlay) _overlay.enabled = false;
            var directionX = destination.x - start.x;
            if (Mathf.Abs(directionX) > 0.01f) _sprite.flipX = directionX < 0f;
            if (_overlay) _overlay.flipX = _sprite.flipX;
            _animator.Play(IdleId, 0, 0f);

            _boss.SetPosition(destination);
            Physics.SyncTransforms();
            var concealment = Mathf.Max(0.01f, _tuning.dashConcealmentDuration);
            _dashPhase = DashPhase.Concealment;
            _dashEndsAt = Time.time + concealment;

            if (_dust) Destroy(_dust.gameObject);
            _dust = _anticipation;
            _anticipation = null;
            var layer = LayerMask.NameToLayer("PixelWorldVFX");
            if (!_dust && _tuning.dashDustMaterial && layer >= 0)
            {
                var dust = new GameObject("Boss 3 Dash Dust") { layer = layer };
                SceneManager.MoveGameObjectToScene(dust, gameObject.scene);
                _dust = dust.AddComponent<Boss3DashVFX>();
            }
            if (_dust)
            {
                _dust.gameObject.name = "Boss 3 Dash Dust";
                _dust.Play(start, destination, _boss.ArenaGroundY + 0.035f, _tuning, concealment);
            }
        }

        internal Vector3 GetReachableGroundPoint(Vector3 target)
        {
            var start = _body.position;
            var scale = transform.lossyScale;
            var radius = _capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            target.y = start.y;
            var destination = _boss.ClampToArena(target, radius + Physics.defaultContactOffset);
            var delta = destination - start;
            var span = delta.magnitude;
            if (span <= 0.001f) return start;

            // Treat physical obstructions like the arena boundary when committing an attack path.
            var direction = delta / span;
            var distance = span;
            foreach (var hit in _body.SweepTestAll(direction, span, QueryTriggerInteraction.Ignore))
            {
                if (BlocksBody(hit.collider))
                    distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - Physics.defaultContactOffset));
            }
            return start + direction * distance;
        }

        internal void SetLightningDashVelocity(Vector3 velocity)
        {
            velocity.y = _body.linearVelocity.y;
            _body.linearVelocity = velocity;
        }

        private bool BlocksBody(Collider obstacle) => obstacle && obstacle != _boss.ArenaFloor
            && obstacle.attachedRigidbody != _body && !obstacle.transform.IsChildOf(transform)
            && !Physics.GetIgnoreLayerCollision(_capsule.gameObject.layer, obstacle.gameObject.layer);

        internal void TickDash()
        {
            if (_dashPhase == DashPhase.Anticipation)
            {
                if (_boss.HasKnifeTethers)
                {
                    FinishDash(completed: false);
                    return;
                }

                if (Time.time < _dashEndsAt)
                {
                    var progress = Mathf.InverseLerp(_anticipationStartedAt, _dashEndsAt, Time.time);
                    PresentDashAnticipation(progress);
                    return;
                }

                Physics.SyncTransforms();
                if (LandingIsClear(_dashDestination))
                    Depart();
                else
                    FinishDash(completed: false);
            }
            else if (_dashPhase == DashPhase.Concealment && Time.time >= _dashEndsAt)
                FinishDash(completed: true);
        }

        private void SetDashGlow(float amount)
        {
            if (!_sprite || (_dashProperties == null && amount <= 0f)) return;
            _dashProperties ??= new MaterialPropertyBlock();
            _sprite.GetPropertyBlock(_dashProperties);
            _dashProperties.SetFloat(DashGlowId, amount);
            _sprite.SetPropertyBlock(_dashProperties);
        }

        internal void CancelDash()
        {
            if (_boss) _boss.AttackAudio?.StopReposition();
            if (_dust) Destroy(_dust.gameObject);
            _dust = null;
            if (IsDashing) FinishDash(completed: false);
        }

        private void FinishDash(bool completed)
        {
            if (_dashPhase == DashPhase.Anticipation)
            {
                if (_animator) _animator.speed = _animatorSpeed;
                ClearDashAnticipation();
            }
            else
            {
                if (_sprite) _sprite.enabled = _spriteWasEnabled;
                if (_overlay) _overlay.enabled = _overlayWasEnabled;
            }
            _dashPhase = DashPhase.None;
            DashEnded?.Invoke(completed);
        }

        private void OnDisable()
        {
            if (_body) StopMovement();
            CancelDash();
            if (_anticipation) ClearDashAnticipation();
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (_boss.State is not (BossState.Positioning or BossState.PhaseTransition) || IsDashing || !_sprite) return;

            var horizontalSpeed = _body.linearVelocity.x;
            if (Mathf.Abs(horizontalSpeed) > 0.01f) _sprite.flipX = horizontalSpeed < 0f;
        }

        protected override float GetPositioningSpeed(float distance)
        {
            var nextMode = _boss.IsPositioningForSpiral ? MovementMode.Running : _mode switch
            {
                MovementMode.Walking when distance > _tuning.runStartDistance => MovementMode.Running,
                MovementMode.Running when distance <= _tuning.runStopDistance => MovementMode.Walking,
                _ => _mode
            };

            if (nextMode != _mode)
            {
                _mode = nextMode;
                if (_animator) _animator.SetBool(IsRunningId, _mode == MovementMode.Running);
            }

            return _mode == MovementMode.Running ? _tuning.runSpeed : _tuning.walkSpeed;
        }

        public override void StopMovement()
        {
            if (_boss && _boss.State == BossState.Positioning && IsMoving)
            {
                var attack = _boss.Attacks.ReservedAttack.attack;
                _knifeApproachStoppedAt = attack && attack.TryGetComponent<ElectricKnivesAttack>(out _)
                    ? Time.time : float.NegativeInfinity;
            }
            base.StopMovement();
            _mode = MovementMode.Walking;
            if (_animator) _animator.SetBool(IsRunningId, false);
        }
    }
}
