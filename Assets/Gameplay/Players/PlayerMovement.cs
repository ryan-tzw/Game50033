namespace Game50033
{
    using System;
    using UnityEngine;

    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMovement : MonoBehaviour
    {
        [SerializeField] private PlayerMovementTuning movementTuning;
        [SerializeField] private PlayerDodgeTuning dodgeTuning;

        private Player _player;
        private CharacterController _controller;
        private PlayerHitstop _hitstop;
        private bool _initialized;
        private Vector2 _moveInput;
        private Vector3 _dodgeDirection;
        private float _dodgeElapsed;
        private float _nextChargeAt;
        private float _verticalSpeed;
        private Vector3 _displacementDirection;
        private float _displacementDistance;
        private float _displacementDuration;
        private float _displacementElapsed;
        private float _displacementStartsAt;
        private AnimationCurve _displacementCurve;
        private float _curveStart;
        private float _curveSpan;

        private bool InfiniteDodge => _player != null && _player.Session != null && _player.Session.Debug.ForPlayer(_player).InfiniteDodge;
        public float DodgeRechargeTime => Mathf.Max(0.01f, dodgeTuning.rechargeTime);

        public event Action<Vector3> DodgeStarted;
        private bool _dodgeAvoidanceReported;
        public event Action<float> GroundDistanceWalked;
        internal event Action<Vector3> DodgeGroundTravelled;
        public event Action<bool> DodgeEnded;

        public Vector3 MoveDirection { get; private set; }
        internal float BaseWalkSpeed => movementTuning.moveSpeed;
        internal float AverageDodgeSpeed => dodgeTuning.dodgeDistance / Mathf.Max(0.01f, dodgeTuning.dodgeDuration);
        public Vector3 FacingDirection { get; private set; } = Vector3.forward;
        internal Vector3 EntranceVelocity { get; private set; }
        public bool IsDodging { get; private set; }
        public float DodgeProgress => Mathf.Clamp01(_dodgeElapsed / Mathf.Max(0.01f, dodgeTuning.dodgeDuration));
        public bool IsDisplacing { get; private set; }
        public bool IsInvulnerable => IsDodging && isActiveAndEnabled && _controller != null && _controller.enabled;
        public bool CanDodge => CanDodgeIgnoringDisplacement && !IsDisplacing;
        internal bool CanDodgeIgnoringDisplacement => isActiveAndEnabled && _controller != null && _controller.enabled
            && !IsDodging && (DodgeCharges > 0 || InfiniteDodge) && (_hitstop == null || !_hitstop.IsStopped);
        internal event System.Action<int> DodgeChargeRestored;
        public int DodgeCharges { get; private set; }
        public int MaxDodgeCharges => dodgeTuning.maxDodgeCharges;
        public float DodgeRechargeRemaining => DodgeCharges < MaxDodgeCharges
            ? Mathf.Max(0f, _nextChargeAt - Time.time) : 0f;

        private void Awake()
        {
            Initialize();
        }

        internal void Initialize()
        {
            if (_initialized) return;
            if (movementTuning == null || dodgeTuning == null)
                throw new InvalidOperationException($"{name} requires both player movement and dodge tuning assets.");

            _player = GetComponent<Player>();
            _controller = GetComponent<CharacterController>();
            _hitstop = GetComponent<PlayerHitstop>();
            DodgeCharges = MaxDodgeCharges;
            _initialized = true;
        }

        private void OnDisable()
        {
            StopEntrance();
            CancelDodge();
            CancelDisplacement();
            ReadInput(Vector2.zero);
        }

        internal void ReadInput(Vector2 input)
        {
            _moveInput = Vector2.ClampMagnitude(input, 1f);
            MoveDirection = new Vector3(_moveInput.x, 0f, _moveInput.y);
            if (MoveDirection.sqrMagnitude > 0.0001f) FacingDirection = MoveDirection.normalized;
        }

        internal bool TryDodge(bool allowed)
        {
            if (!allowed || !CanDodge) return false;

            if (!InfiniteDodge)
            {
                if (DodgeCharges == MaxDodgeCharges) _nextChargeAt = Time.time + DodgeRechargeTime;
                DodgeCharges--;
            }
            _dodgeDirection = FacingDirection;
            _dodgeElapsed = 0f;
            IsDodging = true;
            _dodgeAvoidanceReported = false;
            DodgeStarted?.Invoke(_dodgeDirection);
            return true;
        }

        internal bool ReportDodgeAvoidance()
        {
            if (!IsInvulnerable || _dodgeAvoidanceReported) return false;
            _dodgeAvoidanceReported = true;
            return true;
        }

        internal void CancelDodge()
        {
            if (!IsDodging) return;
            IsDodging = false;
            DodgeEnded?.Invoke(false);
        }

        // encounter boundary: stop any dodge or push and refill every dodge charge.
        public void ResetForEncounter()
        {
            Initialize();
            StopEntrance();
            CancelDodge();
            CancelDisplacement();
            ReadInput(Vector2.zero);
            DodgeCharges = MaxDodgeCharges;
        }

        public bool TryStartDisplacement(Vector3 direction, float distance, float duration, AnimationCurve easing, float delay = 0f)
        {
            direction.y = 0f;
            if (!isActiveAndEnabled || _controller == null || !_controller.enabled
                || _hitstop != null && _hitstop.IsStopped
                || IsDodging || IsDisplacing || direction.sqrMagnitude < 0.0001f || duration <= 0f) return false;

            _displacementDirection = direction.normalized;
            _displacementDistance = distance;
            _displacementDuration = duration;
            _displacementElapsed = 0f;
            _displacementStartsAt = (_hitstop != null ? _hitstop.ActionTime : Time.time) + Mathf.Max(0f, delay);
            _displacementCurve = easing;
            _curveStart = easing != null ? easing.Evaluate(0f) : 0f;
            _curveSpan = easing != null ? easing.Evaluate(1f) - _curveStart : 0f;
            IsDisplacing = true;
            return true;
        }

        public void CancelDisplacement()
        {
            IsDisplacing = false;
        }

        // Move through the controller without reading gameplay input
        internal void MoveForEntrance(Vector3 step)
        {
            EntranceVelocity = Vector3.zero;
            if (_player == null || !_player.ControlsLocked || !isActiveAndEnabled
                || _controller == null || !_controller.enabled || Time.deltaTime <= 0f) return;
            step.y = 0f;
            var before = transform.position;
            _controller.Move(step);
            EntranceVelocity = (transform.position - before) / Time.deltaTime;
            EntranceVelocity = new Vector3(EntranceVelocity.x, 0f, EntranceVelocity.z);
            if (EntranceVelocity.sqrMagnitude > 0.0001f) FacingDirection = EntranceVelocity.normalized;
        }

        internal void StopEntrance() => EntranceVelocity = Vector3.zero;

        internal void Tick(float deltaTime, bool canMove, float movementSpeedMultiplier = 1f)
        {
            if (!isActiveAndEnabled) return;

            // spending the second charge does not restart the first charge's recovery.
            while (DodgeCharges < MaxDodgeCharges && Time.time >= _nextChargeAt)
            {
                DodgeCharges++;
                _nextChargeAt += DodgeRechargeTime;
                DodgeChargeRestored?.Invoke(DodgeCharges - 1);
            }

            if (!_controller.enabled)
            {
                CancelDodge();
                CancelDisplacement();
                return;
            }
            // recharge uses world time above, but a frozen player must not move or depenetrate.
            if (_hitstop != null && _hitstop.IsStopped) return;


            var walkingVelocity = canMove && !IsDodging
                ? MoveDirection * (movementTuning.moveSpeed * Mathf.Max(0f, movementSpeedMultiplier)) : Vector3.zero;
            var abilities = _player != null ? _player.Abilities : null;
            if (abilities != null && abilities.isActiveAndEnabled)
            {
                walkingVelocity = abilities.GetMovementVelocity(walkingVelocity, deltaTime);
            }

            var displacement = Vector3.zero;
            var dodging = IsDodging;
            var wasDisplacing = IsDisplacing;
            if (dodging)
            {
                var previousProgress = Mathf.Clamp01(_dodgeElapsed / dodgeTuning.dodgeDuration);
                _dodgeElapsed += deltaTime;
                var progress = Mathf.Clamp01(_dodgeElapsed / dodgeTuning.dodgeDuration);
                var distance = dodgeTuning.dodgeDistance * (Mathf.SmoothStep(0f, 1f, progress)
                    - Mathf.SmoothStep(0f, 1f, previousProgress));
                displacement = _dodgeDirection * distance;
                if (progress >= 1f) IsDodging = false;
            }
            else if (IsDisplacing)
            {
                var previousProgress = Mathf.Clamp01(_displacementElapsed / _displacementDuration);
                _displacementElapsed = (_hitstop != null ? _hitstop.ActionTime : Time.time) - _displacementStartsAt;
                var progress = Mathf.Clamp01(_displacementElapsed / _displacementDuration);

                // normalize the endpoints to preserve total distance while allowing curve overshoot.
                var previousDistance = Mathf.SmoothStep(0f, 1f, previousProgress);
                var currentDistance = Mathf.SmoothStep(0f, 1f, progress);
                if (_displacementCurve != null && Mathf.Abs(_curveSpan) > 0.0001f)
                {
                    previousDistance = (_displacementCurve.Evaluate(previousProgress) - _curveStart) / _curveSpan;
                    currentDistance = (_displacementCurve.Evaluate(progress) - _curveStart) / _curveSpan;
                }

                displacement = _displacementDirection * (_displacementDistance * (currentDistance - previousDistance));
                if (progress >= 1f) IsDisplacing = false;
            }
            // walking can be slowed independently of a skill's fixed displacement, even during its delay.
            // use the dodge state from this tick's start so its final frame cannot also add walking.
            if (canMove && !dodging)
            {
                displacement += walkingVelocity * deltaTime;
            }

            // retain grounding while horizontal actions are blocked, including while downed.
            _verticalSpeed = _controller.isGrounded ? -2f : Mathf.Max(-30f, _verticalSpeed + Physics.gravity.y * deltaTime);
            displacement.y = _verticalSpeed * deltaTime;
            var from = transform.position;
            bool walking = canMove && !dodging && !wasDisplacing && MoveDirection.sqrMagnitude > 0.001f;
            _controller.Move(displacement);
            if ((walking || dodging) && _controller.isGrounded)
            {
                Vector3 travel = transform.position - from;
                travel.y = 0f;
                if (walking) GroundDistanceWalked?.Invoke(travel.magnitude);
                else DodgeGroundTravelled?.Invoke(travel);
            }
            if (dodging && !IsDodging) DodgeEnded?.Invoke(true);
        }
    }
}
