using UnityEngine;

namespace Game50033
{
    // A circle centred on 'to' that fills from the middle outward.
    // Falling = tick Snap To Ground, Follow Target and (in Timing) Ease In.
    public class CircleTelegraph : PixelTelegraph
    {
        [Header("Circle")]
        [SerializeField] private float radius = 2f;
        [SerializeField] private bool snapToGround;
        [SerializeField] private bool followTarget;
        [SerializeField] private float followSmoothing = 15f;

        private float _radius, _groundY;
        private Vector3 _followTarget;

        protected override Rect LocalBounds => new Rect(-_radius, -_radius, _radius * 2f, _radius * 2f);

        protected override void Place(TelegraphInfo info)
        {
            _radius = info.Radius > 0f ? info.Radius : radius;

            Vector3 centre = snapToGround ? SnapToGround(info.To) : info.To;
            _groundY = centre.y;
            _followTarget = centre;

            transform.position = centre;
            transform.rotation = Quaternion.identity;
        }

        public override void SetTarget(Vector3 from, Vector3 to)
        {
            // only follow on the ground plane; keep the floor height found in Place
            if (followTarget) _followTarget = new Vector3(to.x, _groundY, to.z);
        }

        protected override void Update()
        {
            base.Update();

            // glide toward the target instead of snapping, so small jitters are smoothed out
            if (followTarget)
                transform.position = Vector3.Lerp(transform.position, _followTarget, 1f - Mathf.Exp(-followSmoothing * Time.deltaTime));
        }

        protected override bool Sample(Vector2 local, out float edgeDistance, out float fillOrder)
        {
            float r = local.magnitude;
            edgeDistance = _radius - r;
            fillOrder = r / _radius;   // fills from the centre outward
            return edgeDistance >= 0f;
        }

        // Finds the floor directly below a point, so the warning lies on the ground.
        private static Vector3 SnapToGround(Vector3 point)
        {
            Vector3 rayStart = point + Vector3.up * 5f;
            if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 20f,
                InvisibleWall.ExcludeFrom(Physics.AllLayers), QueryTriggerInteraction.Ignore))
                return hit.point;
            return point;
        }
    }
}