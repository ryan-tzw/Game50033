using UnityEngine;

namespace Game50033
{
    public sealed class DogChargeAttack : TargetedBossAttack
    {
        [SerializeField] private DogChargeTuning tuning;

        public override bool CanStart => tuning != null && base.CanStart;

        public override BossPositioning EvaluatePositioning(BaseBoss owner, Player target,
            BossAttackPositioning settings, Vector3 destination, bool holding)
        {
            var position = base.EvaluatePositioning(owner, target, settings, destination, holding);
            if (!position.CanCast || !owner.Attacks.CanCast) return position;
            if (!tuning || !_projectile) return new BossPositioning(position.Destination, false, false);

            var origin = owner.Movement.Position;
            foreach (var candidate in owner.Targets)
            {
                if (!candidate || !settings.AllowsTarget(origin, candidate.transform.position)) continue;
                var direction = candidate.transform.position - origin;
                direction.y = 0f;
                if (direction.sqrMagnitude < 0.0001f)
                    direction = owner.Movement.FlipX ? Vector3.right : Vector3.left;
                if (_projectile.CanLaunch(origin, direction.normalized)) return position;
            }

            // step back from obstructions and retry without replacing the reserved charge.
            var away = origin - target.transform.position;
            away.y = 0f;
            return new BossPositioning(origin + away.normalized * 1.5f, false, false);
        }

        protected override void Awake()
        {
            base.Awake();
            if (tuning == null)
            {
                //Debug.LogError($"{name} requires a dog charge tuning asset.", this);
                enabled = false;
                return;
            }

            windUpTime = Mathf.Max(0f, tuning.windUpDuration);
        }

        protected override TelegraphInfo ConfigureWarning(TelegraphInfo info)
        {
            if (_projectile is ChargeProjectile charge && charge.TryGetComponent<BoxCollider>(out var collider))
            {
                charge.GetBox(collider, transform.position, out var center, out var halfSize);
                var offset = center - transform.position;
                var groundY = info.From.y;
                info.From = new Vector3(center.x, groundY, center.z);
                info.To = new Vector3(info.To.x + offset.x, groundY, info.To.z + offset.z);
                info.SweepHalfSize = new Vector2(halfSize.x, halfSize.z);
            }

            return info;
        }

        protected override Vector3 GetTelegraphEnd(Vector3 from, Vector3 target)
        {
            if (tuning == null) return from;

            Vector3 wallEnd = base.GetTelegraphEnd(from, target);
            Vector3 offset = target - from;
            offset.y = 0f;
            Vector3 direction = offset.sqrMagnitude > 0f
                ? offset.normalized
                : boss.Movement.FlipX ? Vector3.right : Vector3.left;
            float distance = Mathf.Min(offset.magnitude + Mathf.Max(0f, tuning.distancePastTarget),
                Vector3.Distance(from, wallEnd));
            return from + direction * distance;
        }
    }
}
