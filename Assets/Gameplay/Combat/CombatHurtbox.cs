namespace Game50033
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    [DisallowMultipleComponent]
    public sealed class CombatHurtbox : MonoBehaviour
    {
        [SerializeField] private CombatHurtboxTuning tuning;
        [SerializeField] private Transform anchor;

        private static readonly List<CombatHurtbox> _active = new();
        public static IReadOnlyList<CombatHurtbox> Active => _active;
        public IHittable Target { get; private set; }
        public Vector3 WorldCenter => (anchor != null ? anchor : transform).TransformPoint(tuning.center);

        private void OnEnable()
        {
            Target = GetComponent<IHittable>();
            if (tuning == null || Target == null)
            {
                Debug.LogError("CombatHurtbox requires tuning and an IHittable on the same object.", this);
                enabled = false;
                return;
            }
            // a world-space broadphase could discard exactly the projected overlaps we want to accept.
            if (!_active.Contains(this)) _active.Add(this);
        }

        private void OnDisable()
        {
            _active.Remove(this);
        }

        public void GetWorldCapsule(out Vector3 bottom, out Vector3 top, out float radius)
        {
            var basis = anchor != null ? anchor : transform;
            var scale = basis.lossyScale;
            // like a capsule collider, the wider perpendicular scale sets the round cross-section.
            radius = Mathf.Max(0.001f, tuning.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));
            var halfLine = Mathf.Max(0f, tuning.height * Mathf.Abs(scale.y) * 0.5f - radius);
            var centre = WorldCenter;
            bottom = centre - basis.up * halfLine;
            top = centre + basis.up * halfLine;
        }

        // queries geometry only; the caller owns hit masks, damage, timing and per-attack deduplication.
        public bool TryOverlapSector(Camera camera, Vector3 origin, Vector3 direction,
            float innerRadius, float outerRadius, float angle, Vector3 stretchAxis, float stretch,
            out Vector3 contact)
            => QuerySector(camera, origin, direction, innerRadius, outerRadius, angle, stretchAxis, stretch,
                measureArea: false, out contact, out _);

        internal bool TryMeasureSectorOverlap(Camera camera, Vector3 origin, Vector3 direction,
            float innerRadius, float outerRadius, float angle, Vector3 stretchAxis, float stretch,
            out Vector3 contact, out double area)
            => QuerySector(camera, origin, direction, innerRadius, outerRadius, angle, stretchAxis, stretch,
                measureArea: true, out contact, out area);

        private bool QuerySector(Camera camera, Vector3 origin, Vector3 direction,
            float innerRadius, float outerRadius, float angle, Vector3 stretchAxis, float stretch,
            bool measureArea, out Vector3 contact, out double area)
        {
            contact = default;
            area = 0d;
            if (!isActiveAndEnabled || tuning == null || camera == null || !camera.orthographic
                || outerRadius <= innerRadius || Mathf.Abs(camera.transform.forward.y) < 0.0001f) return false;

            // under orthographic projection a 3d capsule becomes its projected axis swept by a circle.
            // the round ends keep their radius; only the axis foreshortens with the viewing angle.
            GetWorldCapsule(out var worldBottom, out var worldTop, out var radius);
            var right = camera.transform.right;
            var up = camera.transform.up;
            var relativeBottom = worldBottom - origin;
            var relativeTop = worldTop - origin;
            var bottom = new Vector2(Vector3.Dot(relativeBottom, right), Vector3.Dot(relativeBottom, up));
            var top = new Vector2(Vector3.Dot(relativeTop, right), Vector3.Dot(relativeTop, up));
            var centre = (bottom + top) * 0.5f;
            if (centre.magnitude > outerRadius * Mathf.Max(1f, stretch) + Vector2.Distance(bottom, top) * 0.5f + radius) return false;

            // only area queries need the polygon. The analytic capsule still decides contact.
            const int capSegments = 16;
            const int vertices = (capSegments + 1) * 2;
            Span<Vector2> capsule = measureArea ? stackalloc Vector2[vertices] : Span<Vector2>.Empty;
            Span<Vector2> clipA = measureArea ? stackalloc Vector2[vertices + 6] : Span<Vector2>.Empty;
            Span<Vector2> clipB = measureArea ? stackalloc Vector2[vertices + 6] : Span<Vector2>.Empty;
            if (measureArea) BuildCapsulePolygon(bottom, top, radius, capSegments, capsule);

            // use the initial crescent's four-degree tessellation, including its hole and stretched edges.
            var segments = Mathf.Max(2, Mathf.CeilToInt(angle / 4f));
            var previousInner = Vector2.zero;
            var previousOuter = Vector2.zero;
            var hit = false;
            for (var i = 0; i <= segments; i++)
            {
                var radial = Quaternion.AngleAxis(Mathf.Lerp(-angle * 0.5f, angle * 0.5f, (float)i / segments), Vector3.up) * direction;
                radial += stretchAxis * (Vector3.Dot(radial, stretchAxis) * (stretch - 1f));
                var projected = new Vector2(Vector3.Dot(radial, right), Vector3.Dot(radial, up));
                var inside = projected * innerRadius;
                var outside = projected * outerRadius;
                if (i > 0)
                {
                    var first = OverlapsTriangle(bottom, top, radius, previousInner, inside, previousOuter, out var point);
                    var secondPoint = Vector2.zero;
                    var second = (!first || measureArea)
                        && OverlapsTriangle(bottom, top, radius, previousOuter, inside, outside, out secondPoint);
                    if (!hit && (first || second))
                    {
                        // map the first accepted point back to the attack plane, as in the binary query.
                        if (!first) point = secondPoint;
                        contact = origin + right * point.x + up * point.y;
                        contact -= camera.transform.forward * ((contact.y - origin.y) / camera.transform.forward.y);
                        if (!measureArea) return true;
                        hit = true;
                    }

                    if (measureArea && first)
                        area += ClippedTriangleArea(capsule, previousInner, inside, previousOuter, clipA, clipB);
                    if (measureArea && second)
                        area += ClippedTriangleArea(capsule, previousOuter, inside, outside, clipA, clipB);
                }
                previousInner = inside;
                previousOuter = outside;
            }
            return hit;
        }

        private static void BuildCapsulePolygon(Vector2 bottom, Vector2 top, float radius, int capSegments,
            Span<Vector2> polygon)
        {
            var axis = (top - bottom).normalized;
            if (axis == Vector2.zero) axis = Vector2.up;
            var side = new Vector2(-axis.y, axis.x);
            for (var i = 0; i <= capSegments; i++)
            {
                var angle = i * (Mathf.PI / capSegments);
                var offset = (side * Mathf.Cos(angle) - axis * Mathf.Sin(angle)) * radius;
                polygon[i] = bottom + offset;
                polygon[capSegments + 1 + i] = top - offset;
            }
        }

        private static double ClippedTriangleArea(ReadOnlySpan<Vector2> capsule, Vector2 a, Vector2 b, Vector2 c,
            Span<Vector2> clipA, Span<Vector2> clipB)
        {
            var winding = Mathf.Sign(Cross(b - a, c - a));
            int count = ClipAgainstEdge(capsule, clipA, a, b, winding);
            if (count < 3) return 0d;
            count = ClipAgainstEdge(clipA[..count], clipB, b, c, winding);
            if (count < 3) return 0d;
            count = ClipAgainstEdge(clipB[..count], clipA, c, a, winding);
            if (count < 3) return 0d;

            double twiceArea = 0d;
            var origin = clipA[0];
            for (var i = 1; i < count - 1; i++)
            {
                var u = clipA[i] - origin;
                var v = clipA[i + 1] - origin;
                twiceArea += (double)u.x * v.y - (double)u.y * v.x;
            }
            return Math.Abs(twiceArea) * 0.5d;
        }

        private static int ClipAgainstEdge(ReadOnlySpan<Vector2> input, Span<Vector2> output,
            Vector2 a, Vector2 b, float winding)
        {
            int count = 0;
            var edge = b - a;
            var previous = input[^1];
            float previousDistance = winding * Cross(edge, previous - a);
            foreach (var current in input)
            {
                float distance = winding * Cross(edge, current - a);
                if ((previousDistance < 0f) != (distance < 0f))
                    output[count++] = previous + (current - previous) * (previousDistance / (previousDistance - distance));
                if (distance >= 0f) output[count++] = current;
                previous = current;
                previousDistance = distance;
            }
            return count;
        }


        private static bool OverlapsTriangle(Vector2 bottom, Vector2 top, float radius,
            Vector2 a, Vector2 b, Vector2 c, out Vector2 contact)
        {
            contact = default;
            if (Mathf.Abs(Cross(b - a, c - a)) < 0.00000001f) return false;
            if (InsideTriangle(bottom, a, b, c)) { contact = bottom; return true; }
            if (InsideTriangle(top, a, b, c)) { contact = top; return true; }
            if (SegmentDistanceSquared(a, b, bottom, top, out contact) <= radius * radius) return true;
            if (SegmentDistanceSquared(b, c, bottom, top, out contact) <= radius * radius) return true;
            return SegmentDistanceSquared(c, a, bottom, top, out contact) <= radius * radius;
        }

        private static bool InsideTriangle(Vector2 point, Vector2 a, Vector2 b, Vector2 c)
        {
            var ab = Cross(b - a, point - a);
            var bc = Cross(c - b, point - b);
            var ca = Cross(a - c, point - c);
            return ab >= 0f && bc >= 0f && ca >= 0f || ab <= 0f && bc <= 0f && ca <= 0f;
        }

        private static float SegmentDistanceSquared(Vector2 a, Vector2 b, Vector2 bottom, Vector2 top, out Vector2 contact)
        {
            var edge = b - a;
            var axis = top - bottom;
            var denominator = Cross(edge, axis);
            if (Mathf.Abs(denominator) > 0.00000001f)
            {
                var t = Cross(bottom - a, axis) / denominator;
                var u = Cross(bottom - a, edge) / denominator;
                if (t >= 0f && t <= 1f && u >= 0f && u <= 1f)
                {
                    contact = a + edge * t;
                    return 0f;
                }
            }

            // disjoint segments are closest at an endpoint of at least one segment.
            contact = a;
            var distance = (a - ClosestPoint(bottom, top, a)).sqrMagnitude;
            var candidate = (b - ClosestPoint(bottom, top, b)).sqrMagnitude;
            if (candidate < distance) { distance = candidate; contact = b; }
            var point = ClosestPoint(a, b, bottom);
            candidate = (point - bottom).sqrMagnitude;
            if (candidate < distance) { distance = candidate; contact = point; }
            point = ClosestPoint(a, b, top);
            candidate = (point - top).sqrMagnitude;
            if (candidate < distance) { distance = candidate; contact = point; }
            return distance;
        }

        private static Vector2 ClosestPoint(Vector2 a, Vector2 b, Vector2 point)
        {
            var edge = b - a;
            return a + edge * (edge.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(point - a, edge) / edge.sqrMagnitude) : 0f);
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private void OnDrawGizmos()
        {
            if (tuning == null || !isActiveAndEnabled) return;
            GetWorldCapsule(out var bottom, out var top, out var radius);
            var previousColor = Gizmos.color;
            if (Camera.current != null && Camera.current.cameraType == CameraType.Game)
            {
                if (!tuning.showGameViewPreview) return;
                var camera = Camera.main;
                if (camera == null || !camera.orthographic) return;
                var forward = camera.transform.forward;
                // move the projection close to the camera so artwork cannot obscure its debug outline.
                // movement along view rays preserves screen positions in our orthographic camera.
                var plane = camera.transform.position + forward * (camera.nearClipPlane + 0.01f);
                bottom -= forward * Vector3.Dot(bottom - plane, forward);
                top -= forward * Vector3.Dot(top - plane, forward);
                var up = (top - bottom).sqrMagnitude > 0.00000001f ? (top - bottom).normalized : camera.transform.up;
                var right = Vector3.Cross(up, forward).normalized;
                Gizmos.color = Color.cyan;
                DrawCapsuleOutline(bottom, top, radius, right, up);
            }
            else
            {
                var basis = anchor != null ? anchor : transform;
                Gizmos.color = Color.yellow;
                DrawCapsuleOutline(bottom, top, radius, basis.right, basis.up);
                DrawCapsuleOutline(bottom, top, radius, basis.forward, basis.up);
                for (var i = 0; i < 32; i++)
                {
                    var a = i * Mathf.PI * 2f / 32;
                    var b = (i + 1) * Mathf.PI * 2f / 32;
                    var from = (basis.right * Mathf.Cos(a) + basis.forward * Mathf.Sin(a)) * radius;
                    var to = (basis.right * Mathf.Cos(b) + basis.forward * Mathf.Sin(b)) * radius;
                    Gizmos.DrawLine(bottom + from, bottom + to);
                    Gizmos.DrawLine(top + from, top + to);
                }
            }
            Gizmos.color = previousColor;
        }

        private static void DrawCapsuleOutline(Vector3 bottom, Vector3 top, float radius, Vector3 right, Vector3 up)
        {
            var previous = bottom + right * radius;
            for (var cap = 0; cap < 2; cap++)
            for (var i = 0; i <= 16; i++)
            {
                var angle = (cap * 16 + i) * Mathf.PI / 16;
                var point = (cap == 0 ? top : bottom) + (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * radius;
                Gizmos.DrawLine(previous, point);
                previous = point;
            }
        }
    }
}
