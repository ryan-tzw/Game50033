namespace Game50033
{
    using UnityEngine;

    public static class AttackTargeting
    {
        public static Behaviour FindNearestTarget(Vector3 origin)
        {
            Behaviour nearest = null;
            var nearestDistanceSquared = float.PositiveInfinity;
            // selection happens only on request, so no registry or per-frame physics scan is needed.
            foreach (var boss in Object.FindObjectsByType<BaseBoss>(FindObjectsSortMode.None))
            {
                if (!IsValidTarget(boss)) continue;
                var distanceSquared = (boss.transform.position - origin).sqrMagnitude;
                if (distanceSquared >= nearestDistanceSquared) continue;
                nearest = boss;
                nearestDistanceSquared = distanceSquared;
            }
            // training dummies already expose this shared combat contract; no instrument-specific lookup is needed.
            var hurtboxes = CombatHurtbox.Active;
            for (var i = 0; i < hurtboxes.Count; i++)
            {
                var hurtbox = hurtboxes[i];
                if (hurtbox == null || !hurtbox.isActiveAndEnabled
                    || hurtbox.Target is not Behaviour target || !IsValidTarget(target)) continue;
                var distanceSquared = (target.transform.position - origin).sqrMagnitude;
                if (distanceSquared >= nearestDistanceSquared) continue;
                nearest = target;
                nearestDistanceSquared = distanceSquared;
            }
            return nearest;
        }

        public static bool IsValidTarget(Behaviour target)
        {
            if (target == null || !target.isActiveAndEnabled
                || target.GetComponentInParent<Player>() != null
                || target.GetComponentInParent<Reverberation>() != null) return false;
            var boss = target.GetComponentInParent<BaseBoss>();
            // a boss decides whether it can be aimed at: not while dormant before or after its fight, or dead.
            if (boss != null && !boss.CanBeTargeted) return false;
            if (target is BaseBoss) return true;
            var hurtbox = target.GetComponent<CombatHurtbox>();
            return hurtbox != null && hurtbox.isActiveAndEnabled && ReferenceEquals(hurtbox.Target, target);
        }

        public static Vector3 GetAimPoint(Behaviour target, Vector3 origin)
        {
            // Sprite bounds can miss the physical hitbox
            Collider nearestCollider = null;
            var nearestDistance = float.PositiveInfinity;
            foreach (var candidate in target.GetComponentsInChildren<Collider>())
            {
                if (!candidate.enabled || !candidate.gameObject.activeInHierarchy || candidate.isTrigger
                    || !ReferenceEquals(candidate.GetComponentInParent<IHittable>(), target)) continue;
                var distance = (candidate.ClosestPoint(origin) - origin).sqrMagnitude;
                if (distance >= nearestDistance) continue;
                nearestCollider = candidate;
                nearestDistance = distance;
            }
            if (nearestCollider != null)
            {
                var centre = nearestCollider.bounds.center;
                var colliderInset = Mathf.Min(0.05f, nearestCollider.bounds.extents.y * 0.5f);
                centre.y = Mathf.Clamp(origin.y, nearestCollider.bounds.min.y + colliderInset,
                    nearestCollider.bounds.max.y - colliderInset);
                return nearestCollider.ClosestPoint(centre);
            }

            var visual = target.GetComponentInChildren<Renderer>();
            var collider = target.GetComponentInChildren<Collider>();
            if (visual == null && collider == null) return target.transform.position;
            var bounds = visual != null ? visual.bounds : collider.bounds;
            var point = bounds.center;
            var inset = Mathf.Min(0.05f, bounds.extents.y * 0.5f);
            // preserve launch-height aiming for projectiles rather than aiming over or under the target.
            point.y = Mathf.Clamp(origin.y, bounds.min.y + inset, bounds.max.y - inset);
            return point;
        }
    }
}
