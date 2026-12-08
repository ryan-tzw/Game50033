using UnityEngine;

namespace Game50033
{
    // a fan from 'from' pointing at 'to', covering a whole spread wave
    public class ConeTelegraph : PixelTelegraph
    {
        [Header("Cone")]
        [SerializeField, Range(1f, 360f)] private float angle = 15f;   // used when the attack gives no angle (1 projectile)
        [SerializeField] private float anglePadding = 10f;             // extra degrees so the outer shots sit inside
        [SerializeField] private float radius = 3f;                    // > 0 = fixed short cone, 0 = use the attack's range
        [SerializeField, Tooltip("Fill radially over the wind-up, with the full outline visible from the start.")]
        private bool radialFill;

        private float _angle, _radius;

        internal readonly struct Footprint
        {
            internal readonly Vector3 Origin, Forward;
            internal readonly float Radius, HalfAngle;
            private readonly float _cosHalfAngle;

            internal Footprint(Vector3 origin, Vector3 forward, float radius, float halfAngle)
            {
                Origin = origin;
                Forward = forward;
                Radius = radius;
                HalfAngle = halfAngle;
                _cosHalfAngle = Mathf.Cos(halfAngle);
            }

            internal bool Contains(Vector3 point)
            {
                var offset = point - Origin;
                offset.y = 0f;
                var distanceSquared = offset.sqrMagnitude;
                return distanceSquared <= Radius * Radius + .00001f
                    && Vector3.Dot(offset, Forward) >= Mathf.Sqrt(distanceSquared) * _cosHalfAngle - .00001f;
            }
        }

        internal Footprint Area => new(transform.position, transform.forward, _radius, _angle * .5f * Mathf.Deg2Rad);

        public override bool CoversWholeWave => true;
        protected override bool UsesRadialFill => radialFill;

        protected override Rect LocalBounds => new Rect(-_radius, -_radius, _radius * 2f, _radius * 2f);

        protected override void Place(TelegraphInfo info)
        {
            Vector3 flat = info.To - info.From;
            flat.y = 0f;

            _angle = info.Angle > 0f ? Mathf.Clamp(info.Angle + anglePadding, 1f, 360f) : angle;

            // the prefab's own radius wins, so the cone can be a short hint instead of the full range
            _radius = radius > 0f ? radius
                    : info.Radius > 0f ? info.Radius
                    : Mathf.Max(flat.magnitude, 0.1f);

            transform.position = info.From;
            if (flat.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
        }

        protected override Vector4 WarningShape => new(3f, _radius, _angle * .5f * Mathf.Deg2Rad,
            _angle < 359f ? 1f : 0f);

    }
}
