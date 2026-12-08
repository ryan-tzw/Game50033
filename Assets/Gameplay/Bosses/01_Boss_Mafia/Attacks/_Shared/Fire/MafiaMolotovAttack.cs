using System.Collections;
using UnityEngine;

namespace Game50033
{
    internal sealed class MafiaMolotovAttack : TargetedBossAttack
    {
        private static readonly int ThrowState = Animator.StringToHash("Base Layer.Mafia_Throw");
        private bool _thrown;

        public override void Attack()
        {
            base.Attack();
            if (boss is MafiaBoss mafia)
                StartCoroutine(PlayThrowPose(Mathf.Max(0f, windUpTime - mafia.FireTuning.throwPoseLead)));
        }

        private IEnumerator PlayThrowPose(float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (boss.GetComponentInChildren<Animator>() is { } animator && animator.HasState(0, ThrowState))
                animator.Play(ThrowState, 0, 0f);
            else if (bossAttackAnimationId != 0)
                boss.PlayAnimationTrigger(bossAttackAnimationId);
        }

        protected override void FireAttack(Player player)
        {
            if (boss is not MafiaBoss mafia || !player) return;
            var landing = player.transform.position;
            landing.y = mafia.FireGroundY;
            mafia.Fire.QueueMolotov(this, landing, windUpTime);
        }

        internal void PresentThrow()
        {
            if (_thrown) return;
            _thrown = true;
            PlayReleaseSound();
        }

        public override void Cancel()
        {
            if (boss is MafiaBoss mafia) mafia.ExistingFire?.CancelPendingThrows(this);
            base.Cancel();
        }
    }
}
