namespace Game50033
{
    using UnityEngine;

    public enum BossPositioningMode
    {
        None,
        TargetDistance,
        ArenaCenter,
        ArenaPerimeter
    }

    [System.Serializable]
    public struct BossAttackPositioning
    {
        public BossPositioningMode mode;
        [Min(0f)] public float preferredDistance;
        [Min(0f)] public float minimumCastDistance;
        [Tooltip("Zero means no maximum cast distance.")]
        [Min(0f)] public float maximumCastDistance;
        [Min(0f)] public float resumeBuffer;
        [Tooltip("Zero means use the standard four-second positioning limit.")]
        [Min(0f)] public float timeout;
        public bool requireArrival;
        [Tooltip("Allow a ready attack to cast before arriving if its hard requirements are met.")]
        public bool castBeforeArrival;

        internal bool AllowsTarget(Vector3 origin, Vector3 target)
        {
            if (mode != BossPositioningMode.TargetDistance) return true;

            var offset = target - origin;
            offset.y = 0f;
            var distanceSquared = offset.sqrMagnitude;
            return distanceSquared >= minimumCastDistance * minimumCastDistance &&
                (maximumCastDistance <= 0f || distanceSquared <= maximumCastDistance * maximumCastDistance);
        }

        internal BossPositioning Evaluate(Vector3 position, Player target, Vector3 destination, bool holding)
        {
            if (mode == BossPositioningMode.None) return new BossPositioning(position, true, true);

            if (mode == BossPositioningMode.TargetDistance)
            {
                var offset = target.transform.position - position;
                offset.y = 0f;
                var distance = offset.magnitude;
                var bearing = distance > 0.001f ? offset / distance : Vector3.forward;
                var preferred = Mathf.Max(preferredDistance, minimumCastDistance);
                if (maximumCastDistance > 0f) preferred = Mathf.Min(preferred, maximumCastDistance);
                var inner = Mathf.Max(0f, preferred - resumeBuffer);
                var outer = preferred + resumeBuffer;
                var withinLimits = AllowsTarget(position, target.transform.position);
                var arrived = distance >= (holding ? inner : preferred) && distance <= (holding ? outer : preferred + 0.08f);

                // keep the inner edge open for close-range attacks with no minimum distance.
                if (minimumCastDistance <= 0f) arrived = distance <= (holding ? outer : preferred + 0.08f);
                var approachPoint = position + bearing * (distance - preferred);
                return new BossPositioning(approachPoint, withinLimits, arrived);
            }

            var toDestination = destination - position;
            toDestination.y = 0f;
            var tolerance = Mathf.Max(0.05f, preferredDistance) + (holding && !requireArrival ? resumeBuffer : 0f);
            var atDestination = toDestination.sqrMagnitude <= tolerance * tolerance;
            return new BossPositioning(destination, !requireArrival || atDestination, atDestination);
        }
    }

    public readonly struct BossPositioning
    {
        public readonly Vector3 Destination;
        public readonly bool CanCast;
        public readonly bool Arrived;

        public BossPositioning(Vector3 destination, bool canCast, bool arrived)
        {
            Destination = destination;
            CanCast = canCast;
            Arrived = arrived;
        }
    }
}
