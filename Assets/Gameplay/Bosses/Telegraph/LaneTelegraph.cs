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

        private float _width, _length;

        protected override Rect LocalBounds => new Rect(-_width * 0.5f, 0f, _width, _length);

        protected override void Place(TelegraphInfo info)
        {
            Vector3 flat = info.To - info.From;
            flat.y = 0f;

            // the prefab's distance wins; otherwise reach the attack's end point
            _length = distance > 0f ? distance : Mathf.Max(flat.magnitude, 0.01f);
            _width = info.Width > 0f ? info.Width : width;

            transform.position = info.From;
            if (flat.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
        }

        protected override bool Sample(Vector2 local, out float edgeDistance, out float fillOrder)
        {
            float halfWidth = _width * 0.5f;
            float toSide = halfWidth - Mathf.Abs(local.x);
            float toEnd = Mathf.Min(local.y, _length - local.y);

            edgeDistance = bordersOnSidesOnly ? toSide : Mathf.Min(toSide, toEnd);
            fillOrder = local.y / _length;   // fills from the boss to the end

            // still inside the rectangle on all four sides, even when the ends have no border
            return toSide >= 0f && toEnd >= 0f;
        }
    }
}