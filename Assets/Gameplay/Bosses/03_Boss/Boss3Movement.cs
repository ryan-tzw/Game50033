namespace Game50033
{
    using UnityEngine;

    public sealed class Boss3Movement : BossMovement
    {
        private static readonly int IsRunningId = Animator.StringToHash("IsRunning");

        private enum MovementMode { Walking, Running }

        private MovementMode _mode;
        private Boss3Tuning _tuning;
        private Animator _animator;

        private void Awake()
        {
            _tuning = GetComponent<Boss3Controller>().Tuning;
            _animator = GetComponentInChildren<Animator>();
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
