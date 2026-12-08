using UnityEngine;

namespace Game50033
{
    // A strip from 'from' towards 'to' that fills along its length.
    public class LaneTelegraph : PixelTelegraph
    {
        [Header("Lane")]
        [SerializeField] private float width = 1.5f;
        [SerializeField] private float distance = 0f;           // > 0 = always this long, 0 = all the way to 'to'
        [SerializeField] private bool bordersOnSidesOnly = true; // rim and glow on the long sides, open at both ends
        [SerializeField] private bool useDefinedBoundary;

        private float _width, _length, _start;
        private Vector4 _sweepBounds;

        protected override Vector4? SweepBounds => _sweepBounds.z > _sweepBounds.x ? _sweepBounds : null;
        protected override bool UsesDefinedBoundary => useDefinedBoundary || ShowFill;

        protected override Rect LocalBounds => new Rect(-_width * 0.5f, _start, _width, _length);

        protected override void Place(TelegraphInfo info)
        {
            Vector3 flat = info.To - info.From;
            flat.y = 0f;

            _start = 0f;
            _sweepBounds = Vector4.zero;
            if (info.SweepHalfSize.x > 0f && info.SweepHalfSize.y > 0f)
            {
                var forward = flat.sqrMagnitude > .00000001f ? flat.normalized : Vector3.forward;
                var extent = info.SweepHalfSize;
                var front = Mathf.Abs(forward.x) * extent.x + Mathf.Abs(forward.z) * extent.y;
                var side = Mathf.Abs(forward.z) * extent.x + Mathf.Abs(forward.x) * extent.y;
                _start = -front;
                _length = flat.magnitude + 2f * front;
                _width = 2f * side;
                _sweepBounds = new Vector4(Mathf.Min(info.From.x, info.To.x) - extent.x,
                    Mathf.Min(info.From.z, info.To.z) - extent.y,
                    Mathf.Max(info.From.x, info.To.x) + extent.x,
                    Mathf.Max(info.From.z, info.To.z) + extent.y);
                transform.SetPositionAndRotation(info.From, Quaternion.LookRotation(forward, Vector3.up));
                return;
            }

            // the prefab's distance wins; otherwise reach the attack's end point
            _length = distance > 0f ? distance : Mathf.Max(flat.magnitude, 0.01f);
            _width = info.Width > 0f ? info.Width : width;

            transform.position = info.From;
            if (flat.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
        }

        protected override Vector4 WarningShape => new(1f, _width, _length, bordersOnSidesOnly ? 1f : 0f);

    }
}
