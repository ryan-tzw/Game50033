using System;
using System.Collections;
using UnityEngine;

namespace Game50033
{
    public sealed class DogBoss : BaseBoss
    {
        [SerializeField] private FinalStrikeTuning finalStrikeTuning;

        private static readonly int IdleId = Animator.StringToHash("Base Layer.Idle");
        private static readonly int WalkingId = Animator.StringToHash("IsWalking");
        private FinalStrikePresentation _finalStrike;

        internal event Action FinalStrikeStarted;

        protected override IEnumerator CreateDeathPresentation() =>
            finalStrikeTuning && _attackAnimator && _attackAnimator.runtimeAnimatorController
                ? PresentDefeat() : null;

        protected override void OnDeathStarted()
        {
            if (State != BossState.Dying) return;
            EncounterManager.ClearHostileEffects(gameObject.scene);
            // Charge hides the animator until the attack releases control of the dog.
            SetVisibility(true);
            _finalStrike = new FinalStrikePresentation(this, _sr, _attackAnimator, finalStrikeTuning);
            FinalStrikeStarted?.Invoke();
        }

        private IEnumerator PresentDefeat()
        {
            if (!_attackAnimator.HasState(0, IdleId))
            {
                RestoreFinalStrike();
                yield break;
            }

            var shot = _finalStrike;
            _attackAnimator.SetBool(WalkingId, false);
            _attackAnimator.Play(IdleId, 0, 0f);
            _attackAnimator.Update(0f);
            while (!shot.Interrupted)
            {
                // Keep the sprite eroded until BaseBoss deactivates it.
                if (!shot.IsPaused && shot.UpdateDefeat(finalStrikeTuning.poseHoldDuration)) yield break;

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
        }
    }
}
