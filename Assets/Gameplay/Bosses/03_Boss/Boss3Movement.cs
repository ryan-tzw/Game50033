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
        private float _dashReadyAt;
        private Boss3DashVFX _dust;

        internal bool IsDashing { get; private set; }
        internal event Action<bool> DashEnded;

        internal bool CanDash => isActiveAndEnabled && _boss && _boss.isActiveAndEnabled && _boss.ArenaFloor && _capsule && _sprite
            && (_boss.State is BossState.Positioning or BossState.Waiting) && !_boss.Attacks.IsAttacking
            && !IsDashing && Time.time >= _dashReadyAt;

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
            var inset = radius + Physics.defaultContactOffset;
            if (arena.extents.x <= inset || arena.extents.z <= inset) return false;

            // target first, then cap travel. the capsule check prevents landing in occupied space.
            var maxDistance = Mathf.Max(0.01f, _tuning.dashMaxDistance);
            destination.x = Mathf.Clamp(destination.x, arena.min.x + inset, arena.max.x - inset);
            destination.z = Mathf.Clamp(destination.z, arena.min.z + inset, arena.max.z - inset);
            destination.y = start.y;
            destination = start + Vector3.ClampMagnitude(destination - start, maxDistance);
            destination.x = Mathf.Clamp(destination.x, arena.min.x + inset, arena.max.x - inset);
            destination.z = Mathf.Clamp(destination.z, arena.min.z + inset, arena.max.z - inset);
            var travel = (destination - start).magnitude;
            if (travel < 0.2f || travel > maxDistance + 0.001f) return false;

            var center = destination + transform.TransformVector(_capsule.center);
            var axis = transform.up * halfLine;
            foreach (var obstacle in Physics.OverlapCapsule(center - axis, center + axis, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                if (obstacle == floor || obstacle.attachedRigidbody == _body || obstacle.transform.IsChildOf(transform)) continue;
                if (obstacle.GetComponentInParent<Player>() || !Physics.GetIgnoreLayerCollision(gameObject.layer, obstacle.gameObject.layer))
                    return false;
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
            _dashReadyAt = Time.time + Mathf.Max(0f, _tuning.dashCooldown);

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
            var nextMode = _mode switch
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
