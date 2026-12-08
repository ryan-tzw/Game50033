using System;
using System.Collections;
using UnityEngine;

namespace Game50033
{
    public sealed class DogBoss : BaseBoss
    {
        [SerializeField] private FinalStrikeTuning finalStrikeTuning;

        private static readonly int IdleId = Animator.StringToHash("Base Layer.Idle");
        private static readonly int WalkId = Animator.StringToHash("Base Layer.Walk");
        private static readonly int WalkingId = Animator.StringToHash("IsWalking");
        private FinalStrikePresentation _finalStrike;
        private Vector3 _killingDirection;
        private bool _detectCollisions;

        internal event Action FinalStrikeStarted;

        protected override void InitializeHealth()
        {
            base.InitializeHealth();
            Health.Damaged += RememberKillingDirection;
        }

        private void RememberKillingDirection(HitInfo hit, float applied)
        {
            if (Health.CurrentHealth > 0f) return;
            var attacker = hit.Attacker ? hit.Attacker.GetComponentInParent<Player>() : null;
            _killingDirection = attacker ? transform.position - attacker.transform.position : hit.Direction;
        }

        protected override IEnumerator CreateDeathPresentation() =>
            finalStrikeTuning && _attackAnimator && _attackAnimator.runtimeAnimatorController
                ? PresentDefeat() : null;

        protected override void OnDeathStarted()
        {
            if (State != BossState.Dying) return;
            EncounterManager.ClearHostileEffects(gameObject.scene);
            // Charge hides the animator until the attack releases control of the dog.
            SetVisibility(true);
            _finalStrike = new FinalStrikePresentation(transform.position, _sr, _attackAnimator, finalStrikeTuning);
            _detectCollisions = _rb.detectCollisions;
            // Scripted recoil and retreat cross the arena walls without a physics response.
            _rb.detectCollisions = false;
            FinalStrikeStarted?.Invoke();
        }

        private IEnumerator PresentDefeat()
        {
            if (!_attackAnimator.HasState(0, IdleId) || !_attackAnimator.HasState(0, WalkId))
            {
                RestoreFinalStrike();
                yield break;
            }

            var shot = _finalStrike;
            _attackAnimator.SetBool(WalkingId, false);
            _attackAnimator.Play(IdleId, 0, 0f);
            _attackAnimator.Update(0f);
            var origin = transform.position;
            _killingDirection.y = 0f;
            var away = _killingDirection.sqrMagnitude > 0.0001f
                ? _killingDirection.normalized : _sr.flipX ? Vector3.left : Vector3.right;
            var recoil = Mathf.Max(0.01f, finalStrikeTuning.recoilDuration);
            var stagger = Mathf.Max(recoil, finalStrikeTuning.poseHoldDuration);
            var retreatStart = origin;
            var retreatAt = float.PositiveInfinity;

            while (!shot.Interrupted)
            {
                if (!shot.IsPaused)
                {
                    if (shot.GameplayAge >= stagger && float.IsPositiveInfinity(retreatAt))
                    {
                        retreatAt = shot.GameplayAge;
                        retreatStart = origin + away * finalStrikeTuning.recoilDistance;
                        shot.ReturnCamera();
                        _sr.flipX = true;
                        _attackAnimator.SetBool(WalkingId, true);
                        _attackAnimator.speed = finalStrikeTuning.animationSpeed;
                        _attackAnimator.Play(WalkId, 0, 0f);
                    }

                    if (float.IsPositiveInfinity(retreatAt))
                    {
                        var progress = Mathf.Clamp01(shot.GameplayAge / recoil);
                        SetPosition(origin + away * (finalStrikeTuning.recoilDistance * (1f - Mathf.Pow(1f - progress, 3f))));
                        shot.UpdateShot(transform.position);
                    }
                    else
                    {
                        var retreatDistance = (shot.GameplayAge - retreatAt) * Mathf.Max(0.1f, finalStrikeTuning.retreatSpeed);
                        SetPosition(retreatStart + Vector3.right * retreatDistance);
                        shot.UpdateShot(transform.position);
                        if (shot.CameraReturned && shot.TimeRecovered && shot.IsBeyondRightEdge(retreatDistance)) break;
                    }
                }

                do { yield return null; }
                while (shot.IsPaused && !shot.Interrupted);
                if (!shot.Interrupted) shot.Advance();
            }

            RestoreFinalStrike();
        }

        protected override void OnDisable()
        {
            RestoreFinalStrike();
            base.OnDisable();
        }

        private void RestoreFinalStrike()
        {
            if (_finalStrike == null) return;
            _finalStrike.Restore();
            _finalStrike = null;
            if (_rb) _rb.detectCollisions = _detectCollisions;
        }
    }
}
