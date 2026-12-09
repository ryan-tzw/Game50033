using UnityEngine;

namespace Game50033
{
    internal sealed class MafiaFlamethrowerAttack : TargetedBossAttack
    {
        private MafiaFireHazards _fire;
        private MafiaFireHazards.Sweep _sweep;
        private bool _released;

        internal override float CastDuration => windUpTime + activeTime;

        protected override void FireAttack(Player player)
        {
            if (boss is not MafiaBoss mafia) return;
            _fire = mafia.Fire;
            var centre = boss.transform.position;
            centre.y = mafia.FireGroundY;
            _sweep = _fire.StartSweep(centre, Random.Range(0f, 2f * Mathf.PI), windUpTime, activeTime);
            if (bossWindUpAnimationId != 0) boss.PlayAnimationTrigger(bossWindUpAnimationId);
            SetAnimationFinished(false);
        }

        private new void Update()
        {
            if (_sweep == null) return;
            var age = Time.time - _sweep.Geometry.StartsAt;
            if (age < 0f) return;
            if (age >= activeTime)
            {
                _sweep = null;
                SetAnimationFinished(true);
                return;
            }
            if (!_released)
            {
                _released = true;
                if (bossAttackAnimationId != 0) boss.PlayAnimationTrigger(bossAttackAnimationId);
            }
            PlayReleaseSound();
        }

        private void SetAnimationFinished(bool finished)
        {
            if (boss && boss.GetComponentInChildren<Animator>() is { } animator)
                animator.SetBool("FinishedAttack", finished);
        }

        public override void Cancel()
        {
            // Mandatory recovery can end while emitted fire is still travelling.
            if (_fire && _sweep != null) _fire.EndEmission(_sweep);
            _sweep = null;
            SetAnimationFinished(true);
            base.Cancel();
        }
    }
}
