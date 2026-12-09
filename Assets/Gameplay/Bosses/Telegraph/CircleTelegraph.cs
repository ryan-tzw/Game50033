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

        private const string FloorTag = "Floor";
        private static RaycastHit[] _groundHits = new RaycastHit[8];

        private float _radius;
        private int _groundMask;
        private Vector3 _followTarget;

        protected override Rect LocalBounds => new Rect(-_radius, -_radius, _radius * 2f, _radius * 2f);
        protected override bool UsesDefinedBoundary => true;

        protected override void Place(TelegraphInfo info)
        {
            _radius = info.Radius > 0f ? info.Radius : radius;

            if (snapToGround) _groundMask = LayerMask.GetMask("Default", "ToonShading", "Floor");
            var centre = info.To;
            if (snapToGround) centre.y = FindGroundHeight(centre);
            _followTarget = centre;

            transform.position = centre;
            transform.rotation = Quaternion.identity;
        }

        public override void SetTarget(Vector3 from, Vector3 to)
        {
            if (followTarget) _followTarget = to;
        }

        protected override void Update()
        {
            base.Update();
            if (!followTarget) return;

            // Follow horizontally first, then sample beneath the displayed circle.
            var current = transform.position;
            var next = Vector3.Lerp(current, _followTarget, 1f - Mathf.Exp(-followSmoothing * Time.deltaTime));
            next.y = current.y;
            if (snapToGround && next != current) next.y = FindGroundHeight(next);
            transform.position = next;
        }

        protected override Vector4 WarningShape => new(2f, _radius, 0f, 0f);

        private float FindGroundHeight(Vector3 point)
        {
            var origin = point + Vector3.up * 5f;
            int count;
            while ((count = Physics.RaycastNonAlloc(origin, Vector3.down, _groundHits, 20f,
                _groundMask, QueryTriggerInteraction.Ignore)) == _groundHits.Length)
            {
                // Saturated results can omit the floor and are not guaranteed to be sorted.
                System.Array.Resize(ref _groundHits, _groundHits.Length * 2);
            }

            var nearestDistance = float.PositiveInfinity;
            var groundY = point.y;
            for (var i = 0; i < count; i++)
            {
                var hit = _groundHits[i];
                if (hit.distance >= nearestDistance || !hit.collider.CompareTag(FloorTag)) continue;
                nearestDistance = hit.distance;
                groundY = hit.point.y;
            }
            return groundY;
        }
    }
}
