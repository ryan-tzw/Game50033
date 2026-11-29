namespace Game50033
{
    using System;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    public sealed class Boss3Movement : BossMovement
    {
        private static readonly int IdleId = Animator.StringToHash("Base Layer.Idle");
        private static readonly int IsRunningId = Animator.StringToHash("IsRunning");

        private enum MovementMode { Walking, Running }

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
        private float _dashEndsAt;
        private Boss3DashVFX _dust;

        internal bool IsDashing { get; private set; }
        internal event Action<bool> DashEnded;

        internal bool CanDash => isActiveAndEnabled && _boss && _boss.isActiveAndEnabled && _boss.ArenaFloor && _capsule && _sprite
            && (_boss.State is BossState.Positioning or BossState.Waiting) && !_boss.Attacks.IsAttacking
            && !IsDashing;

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

        internal bool TryDash(Vector3 destination)
        {
            if (!CanDash || !float.IsFinite(destination.x) || !float.IsFinite(destination.z)) return false;

            var start = _body.position;
            var floor = _boss.ArenaFloor;
            var arena = floor.bounds;
            var scale = transform.lossyScale;
            var radius = _capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            var halfLine = Mathf.Max(0f, _capsule.height * Mathf.Abs(scale.y) * 0.5f - radius);
            destination = ClampBodyToArena(start, destination, arena, radius);
            if ((destination - start).sqrMagnitude < 0.04f) return false;

            var center = destination + transform.TransformVector(_capsule.center);
            var axis = transform.up * halfLine;
            foreach (var obstacle in Physics.OverlapCapsule(center - axis, center + axis, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                if (BlocksBody(obstacle)) return false;
            }

            StopMovement();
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
            IsDashing = true;
            _dashEndsAt = Time.time + concealment;

            if (_dust) Destroy(_dust.gameObject);
            var layer = LayerMask.NameToLayer("PixelWorldVFX");
            if (_tuning.dashDustMaterial && layer >= 0)
            {
                var dust = new GameObject("Boss 3 Dash Dust") { layer = layer };
                SceneManager.MoveGameObjectToScene(dust, gameObject.scene);
                _dust = dust.AddComponent<Boss3DashVFX>();
                _dust.Play(start, destination, arena.max.y + 0.035f, _tuning, concealment);
            }
            return true;
        }

        internal Vector3 GetSpiralLandingPoint(Vector3 target)
        {
            var start = _body.position;
            var scale = transform.lossyScale;
            var radius = _capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            var destination = ClampBodyToArena(start, target, _boss.ArenaFloor.bounds, radius);
            var delta = destination - start;
            var span = delta.magnitude;
            if (span <= 0.001f) return start;

            // lock the same reachable point for movement, the warning disc and the volley.
            var direction = delta / span;
            var distance = span;
            foreach (var hit in _body.SweepTestAll(direction, span, QueryTriggerInteraction.Ignore))
            {
                if (BlocksBody(hit.collider))
                    distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - Physics.defaultContactOffset));
            }
            return start + direction * distance;
        }

        private static Vector3 ClampBodyToArena(Vector3 start, Vector3 target, Bounds arena, float radius)
        {
            var inset = radius + Physics.defaultContactOffset;
            if (arena.extents.x <= inset || arena.extents.z <= inset) return start;
            return new Vector3(Mathf.Clamp(target.x, arena.min.x + inset, arena.max.x - inset), start.y,
                Mathf.Clamp(target.z, arena.min.z + inset, arena.max.z - inset));
        }

        private bool BlocksBody(Collider obstacle) => obstacle && obstacle != _boss.ArenaFloor
            && obstacle.attachedRigidbody != _body && !obstacle.transform.IsChildOf(transform)
            && !Physics.GetIgnoreLayerCollision(_capsule.gameObject.layer, obstacle.gameObject.layer);

        internal void TickDash()
        {
            if (IsDashing && Time.time >= _dashEndsAt) FinishDash(completed: true);
        }

        internal void CancelDash()
        {
            if (_dust) Destroy(_dust.gameObject);
            _dust = null;
            if (IsDashing) FinishDash(completed: false);
        }

        private void FinishDash(bool completed)
        {
            IsDashing = false;
            if (_sprite) _sprite.enabled = _spriteWasEnabled;
            if (_overlay) _overlay.enabled = _overlayWasEnabled;
            DashEnded?.Invoke(completed);
        }

        private void OnDisable()
        {
            if (_body) StopMovement();
            CancelDash();
        }

        protected override float GetPositioningSpeed(float distance)
        {
            var runStart = Mathf.Max(0.01f, _tuning.runStartDistance);
            var runStop = Mathf.Clamp(_tuning.runStopDistance, 0f, runStart - 0.01f);
            var nextMode = _boss.IsPositioningForSpiral ? MovementMode.Running : _mode switch
            {
                MovementMode.Walking when distance > runStart => MovementMode.Running,
                MovementMode.Running when distance <= runStop => MovementMode.Walking,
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
            base.StopMovement();
            _mode = MovementMode.Walking;
            if (_animator) _animator.SetBool(IsRunningId, false);
        }
    }
}
