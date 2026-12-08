using UnityEngine;

namespace Game50033
{
    internal sealed class MafiaFlamethrowerAttack : TargetedBossAttack
    {
        private MafiaFireBoundary[] _lanes;
        private VolumetricFireVolume[] _jets;
        private MafiaBoss _mafia;
        private MafiaFireTuning _tuning;
        private float _startedAt, _nextDeposit;
        private Quaternion _startRotation;
        private Vector2 _wave;
        private bool _active;

        internal override float CastDuration => windUpTime + activeTime;

        protected override void FireAttack(Player player)
        {
            if (boss is not MafiaBoss mafia) return;
            _mafia = mafia;
            _tuning = mafia.FireTuning;
            _wave = new Vector2(_tuning.armBend, _tuning.armWaves);
            transform.position = new Vector3(boss.transform.position.x, mafia.FireGroundY, boss.transform.position.z);
            _startRotation = Quaternion.Euler(0f, 60f * Random.Range(0, 6), 0f);
            transform.rotation = _startRotation;
            _startedAt = Time.time;
            _lanes = new MafiaFireBoundary[_tuning.arms];
            _jets = new VolumetricFireVolume[_lanes.Length];
            if (bossWindUpAnimationId != 0) boss.PlayAnimationTrigger(bossWindUpAnimationId);
            SetAnimationFinished(false);
            for (var i = 0; i < _lanes.Length; i++)
            {
                var rotation = _startRotation * Quaternion.Euler(0f, i * 360f / _lanes.Length, 0f);
                _lanes[i] = new MafiaFireBoundary(_tuning, transform, transform.position, rotation,
                    _mafia.Fire.Arena, 2, _tuning.armLength, _tuning.startWidth * .5f, _tuning.endWidth * .5f, _wave);
                _lanes[i].Present(0f);
            }
        }

        private new void Update()
        {
            if (_lanes == null) return;
            var age = Time.time - _startedAt - windUpTime;
            if (age < 0f)
            {
                foreach (var lane in _lanes) lane.Present(Mathf.InverseLerp(-windUpTime, 0f, age));
                return;
            }
            if (age >= activeTime)
            {
                EndFire();
                return;
            }
            if (!_active)
            {
                _active = true;
                if (bossAttackAnimationId != 0) boss.PlayAnimationTrigger(bossAttackAnimationId);
                for (var i = 0; i < _lanes.Length; i++)
                {
                    _lanes[i].Present(-1f);
                    var lane = _lanes[i].Transform;
                    var jet = _jets[i] = _mafia.Fire.MakeVolume(VolumetricFireVolume.Shape.Jet,
                        transform.position, lane.rotation, _tuning.endWidth * .5f, _tuning.armLength);
                    jet.SetJetProfile(_tuning.startWidth * .5f, _wave);
                }
            }

            PlayReleaseSound();
            transform.rotation = _startRotation * Quaternion.Euler(0f, age * _tuning.rotationSpeed, 0f);
            var deposit = Time.time >= _nextDeposit;
            if (deposit) _nextDeposit = Time.time + _tuning.depositInterval;
            for (var i = 0; i < _lanes.Length; i++)
            {
                var lane = _lanes[i].Transform;
                _jets[i].transform.rotation = lane.rotation;
                if (!deposit) continue;
                for (var j = 1; j <= 3; j++)
                {
                    var progress = .14f + j * .23f;
                    var position = lane.TransformPoint(new Vector3(MafiaFireBoundary.LaneCenter(progress, _wave),
                        -.025f, progress * _tuning.armLength));
                    _mafia.Fire.AddPatch(position, _tuning.depositRadius, _tuning.depositSeconds, trail: true);
                }
            }

            foreach (var player in boss.Targets)
            {
                if (!player || !player.Hurtbox || !player.Hurtbox.IsAvailable
                    || !_mafia.Fire.ContainsArena(player.transform.position)) continue;
                foreach (var lane in _lanes)
                {
                    if (!lane.ContainsLane(player.transform.position)) continue;
                    _mafia.Fire.TryDamage(player, transform.position);
                    break;
                }
            }
        }

        private void EndFire()
        {
            if (_lanes == null) return;
            foreach (var lane in _lanes) lane?.Remove();
            foreach (var jet in _jets)
                if (jet && _mafia && _mafia.ExistingFire) _mafia.ExistingFire.Fade(jet);
            _lanes = null;
            SetAnimationFinished(true);
        }

        private void SetAnimationFinished(bool finished)
        {
            if (boss && boss.GetComponentInChildren<Animator>() is { } animator)
                animator.SetBool("FinishedAttack", finished);
        }

        public override void Cancel()
        {
            EndFire();
            base.Cancel();
        }
    }
}
