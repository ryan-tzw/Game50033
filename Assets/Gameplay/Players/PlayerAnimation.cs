namespace Game50033
{
    using UnityEngine;

    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)]
    public sealed class PlayerAnimation : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private CharacterController controller;
        [SerializeField] private PlayerHitstop hitstop;
        [SerializeField] private PlayerAnimationTuning tuning;

        private static readonly int MovingId = Animator.StringToHash("Moving");
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int HitStunnedId = Animator.StringToHash("HitStunned");
        private static readonly int AttackPhaseId = Animator.StringToHash("AttackPhase");

        private static readonly int DyingId = Animator.StringToHash("Base Layer.Dying");
        private static readonly int DeadId = Animator.StringToHash("Base Layer.Dead");
        private static readonly int IdleId = Animator.StringToHash("Base Layer.Idle");

        private Player _player;
        private PlayerHealth _health;
        private bool _showingDownedPose;
        private PlayerAbilities _abilities;
        private SpriteRenderer _sprite;

        private void Awake()
        {
            _player = GetComponent<Player>();
            _health = GetComponent<PlayerHealth>();
            _abilities = GetComponent<PlayerAbilities>();
            _sprite = animator.GetComponent<SpriteRenderer>();
        }

        private void OnEnable()
        {
            _health.Downed += ShowDownedPose;
            _health.Revived += ShowIdle;
            if (_health.IsDowned)
            {
                var state = _health.LifeState == PlayerLifeState.Dead ? DeadId : DyingId;
                if (animator.GetCurrentAnimatorStateInfo(0).fullPathHash != state) ShowDownedPose();
            }
            else if (_showingDownedPose) ShowIdle();
        }

        private void ShowDownedPose()
        {
            _showingDownedPose = true;
            animator.speed = 1f;
            // clear any-state conditions before playing the death pose.
            animator.SetBool(HitStunnedId, false);
            animator.SetInteger(AttackPhaseId, (int)PlayerAttackPhase.None);
            animator.SetBool(MovingId, false);
            animator.SetFloat(SpeedId, 0f);
            var state = _health.LifeState == PlayerLifeState.Dead ? DeadId : DyingId;
            animator.Play(state, 0, 0f);
            animator.Update(0f);
        }

        private void ShowIdle()
        {
            _showingDownedPose = false;
            animator.Play(IdleId, 0, 0f);
        }

        private void Update()
        {
            if (_health.IsDowned)
            {
                if (_health.LifeState == PlayerLifeState.Dying)
                {
                    var state = animator.GetCurrentAnimatorStateInfo(0);
                    if (state.fullPathHash == DyingId && state.normalizedTime >= 1f)
                    {
                        _health.CompleteDeathAnimation();
                        animator.Play(DeadId, 0, 0f);
                    }
                }
                return;
            }

            animator.SetBool(HitStunnedId, _player.IsHitStunned);
            animator.SetInteger(AttackPhaseId, (int)(_abilities != null && _abilities.isActiveAndEnabled
                ? _abilities.AnimationPhase : PlayerAttackPhase.None));

            // sample after movement and abilities; hold the current state and pose during hitstop.
            animator.speed = hitstop.IsStopped ? 0f : 1f;
            if (hitstop.IsStopped) return;

            var velocity = _player.ControlsLocked ? _player.Movement.EntranceVelocity
                : controller.enabled ? controller.velocity : Vector3.zero;
            UpdateLocomotion(velocity);
        }

        private void LateUpdate()
        {
            // Read cinematic steps after the walk coroutine runs
            if (_player.ControlsLocked && !_health.IsDowned && !hitstop.IsStopped)
                UpdateLocomotion(_player.Movement.EntranceVelocity);
        }

        private void UpdateLocomotion(Vector3 velocity)
        {
            var camera = Camera.main;
            var facing = _player.ControlsLocked && velocity.sqrMagnitude > 0.0001f
                ? velocity.normalized : _player.AimDirection;
            var horizontalAim = camera != null ? Vector3.Dot(facing, camera.transform.right) : facing.x;
            if (Mathf.Abs(horizontalAim) > 0.01f) _sprite.flipX = horizontalAim < 0f;

            velocity.y = 0f;
            var speed = velocity.magnitude;
            if (_player.ControlsLocked) animator.speed = 1f;
            if (_player.ControlsLocked && speed > tuning.idleSpeed)
            {
                var reference = speed > tuning.runSpeed ? tuning.cinematicRunReferenceSpeed : tuning.cinematicWalkReferenceSpeed;
                animator.speed = Mathf.Clamp(speed / Mathf.Max(0.01f, reference),
                    tuning.cinematicMinimumPlaybackSpeed, Mathf.Max(tuning.cinematicMinimumPlaybackSpeed, tuning.cinematicMaximumPlaybackSpeed));
            }
            animator.SetBool(MovingId, speed > tuning.idleSpeed);
            animator.SetFloat(SpeedId, speed / Mathf.Max(0.01f, tuning.runSpeed));
        }

        private void OnDisable()
        {
            _health.Downed -= ShowDownedPose;
            _health.Revived -= ShowIdle;
            if (animator == null) return;
            animator.SetBool(HitStunnedId, false);
            animator.speed = 1f;
        }

        // Previous animation update
        /*
        private void Update()
        {
            if (_health.IsDowned)
            {
                if (_health.LifeState == PlayerLifeState.Dying)
                {
                    var state = animator.GetCurrentAnimatorStateInfo(0);
                    if (state.fullPathHash == DyingId && state.normalizedTime >= 1f)
                    {
                        _health.CompleteDeathAnimation();
                        animator.Play(DeadId, 0, 0f);
                    }
                }
                return;
            }

            animator.SetBool(HitStunnedId, _player.IsHitStunned);
            animator.SetInteger(AttackPhaseId, (int)(_abilities != null && _abilities.isActiveAndEnabled
                ? _abilities.AnimationPhase : PlayerAttackPhase.None));

            // sample after movement and abilities; hold the current state and pose during hitstop.
            animator.speed = hitstop.IsStopped ? 0f : 1f;
            if (hitstop.IsStopped) return;

            var camera = Camera.main;
            var horizontalAim = camera != null ? Vector3.Dot(_player.AimDirection, camera.transform.right) : _player.AimDirection.x;
            if (Mathf.Abs(horizontalAim) > 0.01f) _sprite.flipX = horizontalAim < 0f;

            var velocity = controller.enabled ? controller.velocity : Vector3.zero;
            velocity.y = 0f;
            var speed = velocity.magnitude;
            animator.SetBool(MovingId, speed > tuning.idleSpeed);
            animator.SetFloat(SpeedId, speed / Mathf.Max(0.01f, tuning.runSpeed));
        }
        */

    }
}
