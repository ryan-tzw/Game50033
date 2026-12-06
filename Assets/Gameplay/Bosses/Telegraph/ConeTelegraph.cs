using UnityEngine;

namespace Game50033
{
    // A fan from 'from' pointing at 'to', covering a whole spread wave. Fills from the boss outward.
    public class ConeTelegraph : PixelTelegraph
    {
        [Header("Cone")]
        [SerializeField, Range(1f, 360f)] private float angle = 15f;   // used when the attack gives no angle (1 projectile)
        [SerializeField] private float anglePadding = 10f;             // extra degrees so the outer shots sit inside
        [SerializeField] private float radius = 3f;                    // > 0 = fixed short cone, 0 = use the attack's range

        private float _angle, _radius;

        public override bool CoversWholeWave => true;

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

        protected override bool Sample(Vector2 local, out float edgeDistance, out float fillOrder)
        {
            float r = local.magnitude;
            float halfAngle = _angle * 0.5f;
            float angleFromAim = Mathf.Abs(Mathf.Atan2(local.x, local.y) * Mathf.Rad2Deg);

            edgeDistance = _radius - r;
            fillOrder = r / _radius;   // fills from the boss outward
            if (r > _radius || angleFromAim > halfAngle) return false;

            // the two straight sides (unless it's a full circle)
            if (_angle < 359f)
            {
                float toSide = (halfAngle - angleFromAim) * Mathf.Deg2Rad;
                float sideDistance = toSide < Mathf.PI * 0.5f ? r * Mathf.Sin(toSide) : r;
                edgeDistance = Mathf.Min(edgeDistance, sideDistance);
            }
            return true;
        }
    }
}