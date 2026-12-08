using UnityEngine;

namespace Game50033
{
    internal sealed class MafiaMolotovAttack : TargetedBossAttack
    {
        private static readonly int ThrowState = Animator.StringToHash("Base Layer.Mafia_Throw");
        private bool _thrown;
        internal override float CastDuration => boss is MafiaBoss mafia
            ? mafia.FireTuning.MolotovFlightSeconds : base.CastDuration;

        public override void Attack()
        {
            _thrown = false;
            base.Attack();
        }

        protected override void FireAttack(Player player)
        {
            if (boss is not MafiaBoss mafia || !player) return;
            var landing = player.transform.position;
            landing.y = mafia.FireGroundY;
            if (mafia.Fire.LaunchMolotov(this, landing)) PresentThrow();
        }

        private void PresentThrow()
        {
            if (_thrown) return;
            _thrown = true;
            if (boss.GetComponentInChildren<Animator>() is { } animator && animator.HasState(0, ThrowState))
                animator.Play(ThrowState, 0, 0f);
            else if (bossAttackAnimationId != 0)
                boss.PlayAnimationTrigger(bossAttackAnimationId);
            PlayReleaseSound();
        }

        public override void Cancel()
        {
            if (boss is MafiaBoss mafia) mafia.ExistingFire?.CancelThrows(this);
            base.Cancel();
        }
    }
}
