using UnityEngine;

namespace Game50033
{
    // Owns the camera, clock and ash effect for one boss's final strike.
    internal sealed class FinalStrikePresentation
    {
        private readonly FinalStrikeTuning _tuning;
        private readonly BaseBoss _boss;
        private readonly Vector3 _origin;
        private readonly Vector3 _destination;
        private readonly GameManager _game;
        private readonly Camera _camera;
        private readonly CameraMovement _follow;
        private readonly bool _followWasEnabled;
        private readonly Vector3 _cameraPosition;
        private readonly float _cameraSize;
        private readonly float _cameraDepth;
        private readonly float _originalTimeScale;
        private readonly Animator _animator;
        private readonly float _animatorSpeed;
        private readonly AnimatorUpdateMode _animatorUpdateMode;
        private readonly SpriteRenderer _sprite;
        private BossAshDissolve _ash;
        private float _ashStartedAt;
        private readonly float _focusHeight;
        private Vector3 _focus;
        private float _returnAt = float.PositiveInfinity;
        private bool _restored;

        internal float GameplayAge { get; private set; }
        internal float RealAge { get; private set; }
        internal bool IsPaused => _game && _game.IsGamePaused;
        internal bool Interrupted => _game && _game.State != GameState.Encounter;
        internal bool CameraReturned => !_camera || RealAge - _returnAt >= _tuning.cameraReturnDuration;
        internal bool TimeRecovered => RealAge >= _tuning.slowHoldDuration + _tuning.slowRecoveryDuration;

        internal FinalStrikePresentation(BaseBoss boss, SpriteRenderer sprite, Animator animator, FinalStrikeTuning tuning)
        {
            _boss = boss;
            _tuning = tuning;
            _sprite = sprite;
            _origin = boss.Movement.Position;
            var hit = boss.Health.FinalHit;
            var attacker = hit.Attacker ? hit.Attacker.GetComponentInParent<Player>() : null;
            var away = attacker ? _origin - attacker.transform.position : hit.Direction;
            away.y = 0f;
            away = away.sqrMagnitude > 0.0001f ? away.normalized : sprite && sprite.flipX ? Vector3.left : Vector3.right;

            var distance = tuning.knockbackDistance;
            if (distance > 0f && boss.TryGetComponent<Rigidbody>(out var body))
            {
                var boundaryLayer = LayerMask.NameToLayer("PlayerMovementWall");
                foreach (var contact in body.SweepTestAll(away, distance, QueryTriggerInteraction.Ignore))
                {
                    var obstacle = contact.collider;
                    if (!obstacle || (!obstacle.CompareTag("Wall") && obstacle.gameObject.layer != boundaryLayer)) continue;
                    distance = Mathf.Min(distance, Mathf.Max(0f, contact.distance - Physics.defaultContactOffset));
                }
            }
            _destination = _origin + away * distance;
            boss.Health.BeginFatalFeedback(tuning, away);
            _focusHeight = _sprite ? _sprite.bounds.extents.y : 0.5f;
            _animator = animator;
            _animatorSpeed = animator.speed;
            _animatorUpdateMode = animator.updateMode;
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.speed = 0f;
            // A queued attack transition can otherwise take over the defeat pose.
            foreach (var parameter in animator.parameters)
                if (parameter.type == AnimatorControllerParameterType.Trigger) animator.ResetTrigger(parameter.nameHash);

            _game = Object.FindFirstObjectByType<GameManager>();
            _originalTimeScale = _game ? _game.CinematicTimeScale : Time.timeScale;
            _camera = Camera.main;
            _focus = FocusPoint(_origin);
            if (_camera)
            {
                _cameraPosition = _camera.transform.position;
                _cameraSize = _camera.orthographicSize;
                _cameraDepth = Vector3.Dot(_cameraPosition - _focus, _camera.transform.forward);
                _follow = _camera.GetComponent<CameraMovement>();
                _followWasEnabled = _follow && _follow.enabled;
                if (_followWasEnabled) _follow.enabled = false;
            }

            if (!TimeRecovered) ApplyTimeScale(_originalTimeScale * _tuning.slowTimeScale);
        }

        internal void Advance()
        {
            GameplayAge += Time.deltaTime;
            RealAge += Time.unscaledDeltaTime;
        }

        internal bool UpdateDefeat(float poseDuration)
        {
            var knockbackEnd = Mathf.Max(0.01f, _tuning.knockbackDuration);
            if (_ash == null)
            {
                var travel = Mathf.Clamp01(GameplayAge / knockbackEnd);
                _boss.SetPosition(Vector3.Lerp(_origin, _destination, 1f - Mathf.Pow(1f - travel, 3f)));

                var impactEnd = Mathf.Max(knockbackEnd, _tuning.fatalFlashDuration, _tuning.spriteShakeDuration);
                if (GameplayAge >= Mathf.Max(poseDuration, impactEnd))
                {
                    _boss.Health.EndFatalFeedback();
                    _ash = new BossAshDissolve(_sprite, _tuning, _camera);
                    _ashStartedAt = GameplayAge;
                }
            }

            var ashAge = GameplayAge - _ashStartedAt;
            if (_ash != null)
            {
                _ash.Draw(ashAge);
                if (ashAge >= _ash.Duration && float.IsPositiveInfinity(_returnAt)) _returnAt = RealAge;
            }

            UpdateShot(_boss.transform.position);
            return _ash != null && ashAge >= _ash.EndTime && CameraReturned && TimeRecovered;
        }

        private void UpdateShot(Vector3 bossPosition)
        {
            var slowHold = _tuning.slowHoldDuration;
            var slowRecovery = _tuning.slowRecoveryDuration;
            var recovery = RealAge < slowHold ? 0f
                : slowRecovery > 0f ? Mathf.Clamp01((RealAge - slowHold) / slowRecovery) : 1f;
            ApplyTimeScale(_originalTimeScale * Mathf.Lerp(_tuning.slowTimeScale, 1f, recovery));

            if (!_camera) return;
            if (float.IsPositiveInfinity(_returnAt)) _focus = FocusPoint(bossPosition);
            var panDuration = _tuning.cameraPanDuration;
            var returnDuration = _tuning.cameraReturnDuration;
            var intoShot = panDuration > 0f ? Mathf.SmoothStep(0f, 1f, RealAge / panDuration) : 1f;
            var returningFor = RealAge - _returnAt;
            var outOfShot = returnDuration > 0f ? Mathf.SmoothStep(0f, 1f, returningFor / returnDuration)
                : returningFor >= 0f ? 1f : 0f;
            var blend = intoShot * (1f - outOfShot);
            var position = Vector3.Lerp(_cameraPosition, _focus + _camera.transform.forward * _cameraDepth, blend);

            if (RealAge < _tuning.cameraShakeDuration)
            {
                var amplitude = _tuning.cameraShakeAmplitude * (1f - RealAge / _tuning.cameraShakeDuration);
                position += _camera.transform.right * (Mathf.Cos(RealAge * 120f) * amplitude);
                position += _camera.transform.up * (Mathf.Cos(RealAge * 87f) * amplitude * 0.65f);
            }

            _camera.transform.position = position;
            _camera.orthographicSize = _cameraSize * Mathf.Lerp(1f, _tuning.cameraSizeScale, blend);
        }

        internal void Restore()
        {
            if (_restored) return;
            _restored = true;
            _ash?.Dispose();
            _ash = null;
            if (_boss && _boss.Health) _boss.Health.EndFatalFeedback();
            if (_animator)
            {
                _animator.speed = _animatorSpeed;
                _animator.updateMode = _animatorUpdateMode;
            }
            if (_camera)
            {
                _camera.transform.position = _cameraPosition;
                _camera.orthographicSize = _cameraSize;
            }
            if (_followWasEnabled && _follow) _follow.enabled = true;
            ApplyTimeScale(_originalTimeScale);
        }

        private Vector3 FocusPoint(Vector3 bossPosition) =>
            bossPosition + Vector3.up * _focusHeight;

        private void ApplyTimeScale(float scale)
        {
            if (_game) _game.SetCinematicTimeScale(scale);
            else Time.timeScale = scale;
        }
    }
}
