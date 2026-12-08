namespace Game50033
{
    using Game50033.Examples;
    using UnityEngine;

    internal static class ReverberationOverlap
    {
        internal static Vector3[] BuildEdges(ReverberationFieldShape shape, out float reach, out Vector3 aimOffset)
        {
            var outer = Mathf.Max(0.01f, shape.outerRadius);
            var sector = shape.kind == ReverberationFieldShapeKind.AnnularSector;
            var inner = sector ? Mathf.Clamp(shape.innerRadius, 0f, outer) : 0f;
            var angle = sector ? Mathf.Clamp(shape.sweepAngle, 0f, 360f) : 360f;
            var direction = shape.direction.sqrMagnitude > 0.0001f ? shape.direction.normalized : Vector2.up;
            var axis = shape.stretchAxis.sqrMagnitude > 0.0001f ? shape.stretchAxis.normalized : Vector2.up;
            var stretch = Mathf.Max(1f, shape.stretchFactor);
            reach = outer * stretch;
            aimOffset = Vector3.zero;
            if (shape.kind == ReverberationFieldShapeKind.Capsule && shape.halfLength > 0f)
            {
                const int capSegments = 45;
                const int boundaryPoints = 2 * (capSegments + 1);
                var capsule = new Vector3[(boundaryPoints + 1) * 2];
                var side = new Vector2(direction.y, -direction.x);
                reach = shape.halfLength + outer;
                for (int i = 0; i < boundaryPoints; i++)
                {
                    int cap = i / (capSegments + 1);
                    float r = ((float)(i % (capSegments + 1)) / capSegments + cap - .5f) * Mathf.PI;
                    var point = direction * (Mathf.Cos(r) * outer + (cap == 0 ? shape.halfLength : -shape.halfLength))
                        + side * (Mathf.Sin(r) * outer);
                    capsule[i * 2 + 1] = new Vector3(point.x, 0f, point.y);
                }
                capsule[^1] = capsule[1];
                return capsule;
            }

            if (angle <= 0f || inner >= outer) return System.Array.Empty<Vector3>();

            // tessellate once at spawn; pairing inner and outer edges keeps the hole and reflex arcs intact.
            var segments = Mathf.Clamp(Mathf.CeilToInt(angle / 4f), 1, 90);
            var edges = new Vector3[2 * (segments + 1)];
            for (var i = 0; i <= segments; i++)
            {
                var radians = Mathf.Lerp(-angle * 0.5f, angle * 0.5f, (float)i / segments) * Mathf.Deg2Rad;
                var radial = direction * Mathf.Cos(radians) + new Vector2(direction.y, -direction.x) * Mathf.Sin(radians);
                radial += axis * (Vector2.Dot(radial, axis) * (stretch - 1f));
                var offset = new Vector3(radial.x, 0f, radial.y);
                edges[2 * i] = offset * inner;
                edges[2 * i + 1] = offset * outer;
            }
            if (sector && (inner > 0f || angle < 360f))
            {
                var middle = direction + axis * (Vector2.Dot(direction, axis) * (stretch - 1f));
                aimOffset = new Vector3(middle.x, 0f, middle.y) * ((inner + outer) * 0.5f);
            }
            return edges;
        }

        internal static ReverberationFieldShape CaptureShape(Reverberation field)
        {
            var shape = field.FootprintShape;
            var scale = field.FootprintScale;
            shape.origin = Vector2.zero; // GroundOrigin already includes this offset.
            shape.innerRadius *= scale;
            shape.outerRadius *= scale;
            shape.halfLength *= scale;
            if (shape.kind == ReverberationFieldShapeKind.AnnularSector && field.FootprintReveal < 1f)
            {
                var direction = shape.direction.sqrMagnitude > 0.0001f ? shape.direction.normalized : Vector2.up;
                var revealed = shape.sweepAngle * field.FootprintReveal;
                var offset = (shape.sweepAngle - revealed) * (field.ReverseFootprintReveal ? .5f : -.5f);
                var axis = Quaternion.AngleAxis(offset, Vector3.up) * new Vector3(direction.x, 0f, direction.y);
                shape.direction = new Vector2(axis.x, axis.z);
                shape.sweepAngle = revealed;
            }
            return shape;
        }

        internal static Vector3[] CaptureEdges(Reverberation field)
        {
            var strip = new FootprintStrip(field);
            if (strip.SegmentCount == 0) return System.Array.Empty<Vector3>();
            var edges = new Vector3[(strip.SegmentCount + 1) * 2];
            var scale = field.FootprintScale;
            for (int i = 0; i <= strip.SegmentCount; ++i)
            {
                strip.GetEdge(i, out var inner, out var outer);
                edges[2 * i] = inner * scale;
                edges[2 * i + 1] = outer * scale;
            }
            return edges;
        }

        internal static Vector3 ContactPoint(Reverberation field, Vector3 attack, Camera camera,
            Vector3? triangleLeft = null, Vector3? triangleRight = null)
        {
            GetViewAxes(camera, out var right, out var up);
            var origin = field.GroundOrigin;
            var point = Project(attack - origin, right, up);
            var closest = origin;
            var distanceSquared = float.MaxValue;
            var strip = new FootprintStrip(field);
            if (strip.SegmentCount == 0) return closest;
            var scale = field.FootprintScale;
            strip.GetEdge(0, out var inner, out var outer);
            var left = Project(triangleLeft.GetValueOrDefault() - origin, right, up);
            var rear = Project(triangleRight.GetValueOrDefault() - origin, right, up);
            for (int i = 1; i <= strip.SegmentCount; i++)
            {
                strip.GetEdge(i, out var nextInner, out var nextOuter);
                Sample(inner, outer, nextOuter);
                if (inner != nextInner) Sample(inner, nextOuter, nextInner);
                inner = nextInner;
                outer = nextOuter;
            }

            if (distanceSquared < float.MaxValue || !triangleLeft.HasValue) return closest;
            return ContactPoint(field, attack, camera);

            void Sample(Vector3 wa, Vector3 wb, Vector3 wc)
            {
                wa *= scale; wb *= scale; wc *= scale;
                var a = Project(wa, right, up);
                var b = Project(wb, right, up);
                var c = Project(wc, right, up);
                if (InsideTriangle(point, a, b, c))
                {
                    var forward = Vector3.Cross(right, up);
                    var offset = right * point.x + up * point.y;
                    Consider(point, offset - forward * (offset.y / forward.y));
                    return;
                }
                Edge(a, b, wa, wb);
                Edge(b, c, wb, wc);
                Edge(c, a, wc, wa);

                void Edge(Vector2 from, Vector2 to, Vector3 start, Vector3 end)
                {
                    var edge = to - from;
                    float fraction = edge.sqrMagnitude > 0f
                        ? Mathf.Clamp01(Vector2.Dot(point - from, edge) / edge.sqrMagnitude)
                        : 0f;
                    TryFraction(fraction);
                    if (!triangleLeft.HasValue) return;
                    TryFraction(0f);
                    TryFraction(1f);
                    Intersect(point, left);
                    Intersect(left, rear);
                    Intersect(rear, point);

                    void Intersect(Vector2 x, Vector2 y)
                    {
                        var line = y - x;
                        var determinant = Cross(edge, line);
                        if (Mathf.Abs(determinant) < 1e-7f) return;
                        var t = Cross(x - from, line) / determinant;
                        var u = Cross(x - from, edge) / determinant;
                        if (t >= 0f && t <= 1f && u >= 0f && u <= 1f)
                            Consider(Vector2.Lerp(from, to, t), Vector3.Lerp(start, end, t));
                    }

                    void TryFraction(float t)
                    {
                        var candidate = Vector2.Lerp(from, to, t);
                        if (!triangleLeft.HasValue || InsideTriangle(candidate, point, left, rear))
                            Consider(candidate, Vector3.Lerp(start, end, t));
                    }
                }
                // A rear corner may be entirely inside the field.
                RearCorner(left);
                RearCorner(rear);

                void RearCorner(Vector2 corner)
                {
                    if (!triangleLeft.HasValue || !InsideTriangle(corner, a, b, c)) return;
                    var forward = Vector3.Cross(right, up);
                    var offset = right * corner.x + up * corner.y;
                    Consider(corner, offset - forward * (offset.y / forward.y));
                }
            }

            void Consider(Vector2 screen, Vector3 offset)
            {
                var ds = (screen - point).sqrMagnitude;
                if (ds >= distanceSquared) return;
                closest = origin + offset;
                distanceSquared = ds;
            }
        }

        internal static bool OverlapsGroundCollider(Vector3[] edges, Vector3 origin, Collider collider)
        {
            var scale = collider.transform.lossyScale;
            scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            if (collider is SphereCollider sphere)
            {
                var point = sphere.transform.TransformPoint(sphere.center) - origin;
                var radius = sphere.radius * Mathf.Max(scale.x, scale.y, scale.z);
                return OverlapsGroundCapsule(edges, point, point, radius);
            }
            if (collider is CapsuleCollider capsule)
            {
                int axis = capsule.direction;
                var localAxis = Vector3.zero;
                localAxis[axis] = 1f;
                var direction = capsule.transform.TransformDirection(localAxis);
                var radius = capsule.radius * Mathf.Max(scale[(axis + 1) % 3], scale[(axis + 2) % 3]);
                var half = Mathf.Max(0f, capsule.height * scale[axis] * .5f - radius);
                var centre = capsule.transform.TransformPoint(capsule.center) - origin;
                var axisOffset = direction * half;
                return OverlapsGroundCapsule(edges, centre - axisOffset, centre + axisOffset, radius);
            }
            return OverlapsGroundBounds(edges, origin, collider.bounds);
        }

        private static bool OverlapsGroundCapsule(Vector3[] edges, Vector3 start, Vector3 end, float radius)
        {
            var a = new Vector2(start.x, start.z);
            var b = new Vector2(end.x, end.z);
            float radiusSquared = radius * radius;
            for (int i = 2; i < edges.Length; i += 2)
            {
                var inner = Project(edges[i - 2], Vector3.right, Vector3.forward);
                var outer = Project(edges[i - 1], Vector3.right, Vector3.forward);
                var nextInner = Project(edges[i], Vector3.right, Vector3.forward);
                var nextOuter = Project(edges[i + 1], Vector3.right, Vector3.forward);
                if (CapsuleOverlapsTriangle(a, b, radiusSquared, inner, outer, nextOuter)
                    || (inner != nextInner && CapsuleOverlapsTriangle(a, b, radiusSquared, inner, nextOuter, nextInner)))
                    return true;
            }
            return false;
        }

        internal static bool OverlapsGroundBounds(Vector3[] edges, Vector3 origin, Bounds bounds)
        {
            var center = new Vector2(bounds.center.x - origin.x, bounds.center.z - origin.z);
            var extents = new Vector2(bounds.extents.x, bounds.extents.z);
            for (int i = 2; i < edges.Length; i += 2)
            {
                var inner = Project(edges[i - 2], Vector3.right, Vector3.forward) - center;
                var outer = Project(edges[i - 1], Vector3.right, Vector3.forward) - center;
                var nextInner = Project(edges[i], Vector3.right, Vector3.forward) - center;
                var nextOuter = Project(edges[i + 1], Vector3.right, Vector3.forward) - center;
                if (TriangleOverlapsBox(inner, outer, nextOuter, extents)
                    || (inner != nextInner && TriangleOverlapsBox(inner, nextOuter, nextInner, extents)))
                    return true;
            }
            return false;
        }

        private static bool TriangleOverlapsBox(Vector2 a, Vector2 b, Vector2 c, Vector2 extents)
        {
            var min = Vector2.Min(a, Vector2.Min(b, c));
            var max = Vector2.Max(a, Vector2.Max(b, c));
            return min.x <= extents.x && max.x >= -extents.x && min.y <= extents.y && max.y >= -extents.y
                && AxisOverlaps(a, b, c, a - b, extents)
                && AxisOverlaps(a, b, c, b - c, extents)
                && AxisOverlaps(a, b, c, c - a, extents);
        }

        private static bool AxisOverlaps(Vector2 a, Vector2 b, Vector2 c, Vector2 edge, Vector2 extents)
        {
            var axis = new Vector2(-edge.y, edge.x);
            var pa = Vector2.Dot(a, axis);
            var pb = Vector2.Dot(b, axis);
            var pc = Vector2.Dot(c, axis);
            var reach = Mathf.Abs(axis.x) * extents.x + Mathf.Abs(axis.y) * extents.y;
            return Mathf.Min(pa, Mathf.Min(pb, pc)) <= reach && Mathf.Max(pa, Mathf.Max(pb, pc)) >= -reach;
        }

        internal static bool OverlapsGroundCircle(Reverberation field, Vector3 centre, float radius)
        {
            // both footprints are on the ground, so their overlap is unchanged by the camera projection.
            return OverlapsSweep(field, centre, centre, radius, null);
        }

        internal static Vector3 RevealAimOffset(Reverberation field)
        {
            var strip = new FootprintStrip(field);
            if (strip.SegmentCount == 0) return Vector3.zero;
            strip.GetEdge(strip.RevealedSegments * 0.5f, out var inner, out var outer);
            return (inner + outer) * 0.5f;
        }

        internal static bool OverlapsSweep(Reverberation field, Vector3 start, Vector3 end, float radius, Camera camera)
        {
            GetViewAxes(camera, out var right, out var up);
            // test in the full-size footprint's coordinates so spawning never rebuilds the cached edges.
            var inverseScale = 1f / field.FootprintScale;
            var a = Project(start - field.GroundOrigin, right, up) * inverseScale;
            var b = Project(end - field.GroundOrigin, right, up) * inverseScale;
            radius *= inverseScale;
            var reach = field.FootprintRadius + radius;
            if (PointSegmentDistanceSquared(Vector2.zero, a, b) > reach * reach) return false;

            var strip = new FootprintStrip(field);
            var count = strip.SegmentCount;
            if (count == 0) return false;
            strip.GetEdge(0, out var firstInner, out var firstOuter);
            var inner = Project(firstInner, right, up);
            var outer = Project(firstOuter, right, up);
            var radiusSquared = radius * radius;
            for (var i = 1; i <= count; i++)
            {
                strip.GetEdge(i, out var edgeInner, out var edgeOuter);
                var nextInner = Project(edgeInner, right, up);
                var nextOuter = Project(edgeOuter, right, up);
                if (CapsuleOverlapsTriangle(a, b, radiusSquared, inner, outer, nextOuter)
                    || (inner != nextInner && CapsuleOverlapsTriangle(a, b, radiusSquared, inner, nextOuter, nextInner)))
                    return true;
                inner = nextInner;
                outer = nextOuter;
            }
            return false;
        }

        internal static bool OverlapsTriangle(Reverberation field, Vector3 tip, Vector3 left, Vector3 right, Camera camera)
        {
            GetViewAxes(camera, out var viewRight, out var up);
            var inverseScale = 1f / field.FootprintScale;
            var a = Project(tip - field.GroundOrigin, viewRight, up) * inverseScale;
            var b = Project(left - field.GroundOrigin, viewRight, up) * inverseScale;
            var c = Project(right - field.GroundOrigin, viewRight, up) * inverseScale;
            if (!CapsuleOverlapsTriangle(Vector2.zero, Vector2.zero, field.FootprintRadius * field.FootprintRadius, a, b, c))
                return false;

            var strip = new FootprintStrip(field);
            var count = strip.SegmentCount;
            if (count == 0) return false;
            strip.GetEdge(0, out var firstInner, out var firstOuter);
            var inner = Project(firstInner, viewRight, up);
            var outer = Project(firstOuter, viewRight, up);
            for (var i = 1; i <= count; i++)
            {
                strip.GetEdge(i, out var edgeInner, out var edgeOuter);
                var nextInner = Project(edgeInner, viewRight, up);
                var nextOuter = Project(edgeOuter, viewRight, up);
                // check whether the tip is inside the strip or an edge touches the attack triangle.
                if (InsideTriangle(a, inner, outer, nextOuter)
                    || (inner != nextInner && InsideTriangle(a, inner, nextOuter, nextInner))
                    || CapsuleOverlapsTriangle(inner, outer, 0f, a, b, c)
                    || CapsuleOverlapsTriangle(outer, nextOuter, 0f, a, b, c)
                    || CapsuleOverlapsTriangle(inner, nextInner, 0f, a, b, c)
                    || (i == count && CapsuleOverlapsTriangle(nextInner, nextOuter, 0f, a, b, c)))
                    return true;
                inner = nextInner;
                outer = nextOuter;
            }
            return false;
        }

        internal readonly struct FootprintStrip
        {
            private readonly Vector3[] _edges;
            private readonly int _first;
            private readonly int _step;
            public readonly float RevealedSegments;
            public int SegmentCount => Mathf.CeilToInt(RevealedSegments);

            public FootprintStrip(Reverberation field)
            {
                _edges = field.FootprintEdges;
                var reverse = field.ReverseFootprintReveal;
                _first = reverse ? _edges.Length - 2 : 0;
                _step = reverse ? -2 : 2;
                RevealedSegments = Mathf.Max(0, _edges.Length / 2 - 1) * field.FootprintReveal;
            }

            public void GetEdge(float index, out Vector3 inner, out Vector3 outer)
            {
                // clip the leading segment against the reveal without rebuilding the cached footprint.
                index = Mathf.Min(index, RevealedSegments);
                var segment = Mathf.FloorToInt(index);
                var offset = _first + _step * segment;
                inner = _edges[offset];
                outer = _edges[offset + 1];
                var fraction = index - segment;
                if (fraction <= 0f) return;
                inner = Vector3.LerpUnclamped(inner, _edges[offset + _step], fraction);
                outer = Vector3.LerpUnclamped(outer, _edges[offset + _step + 1], fraction);
            }
        }

        private static void GetViewAxes(Camera camera, out Vector3 right, out Vector3 up)
        {
            var useCamera = camera != null && camera.orthographic && Mathf.Abs(camera.transform.forward.y) > 0.0001f;
            right = useCamera ? camera.transform.right : Vector3.right;
            up = useCamera ? camera.transform.up : Vector3.forward;
        }

        private static Vector2 Project(Vector3 point, Vector3 right, Vector3 up)
        {
            return new Vector2(Vector3.Dot(point, right), Vector3.Dot(point, up));
        }

        private static bool CapsuleOverlapsTriangle(Vector2 start, Vector2 end, float radiusSquared,
            Vector2 a, Vector2 b, Vector2 c)
        {
            return InsideTriangle(start, a, b, c) || InsideTriangle(end, a, b, c)
                || TouchesSegment(start, end, a, b, radiusSquared)
                || TouchesSegment(start, end, b, c, radiusSquared)
                || TouchesSegment(start, end, c, a, radiusSquared);
        }

        private static bool InsideTriangle(Vector2 point, Vector2 a, Vector2 b, Vector2 c)
        {
            if (Cross(b - a, c - a) == 0f) return false;
            var ab = Cross(b - a, point - a);
            var bc = Cross(c - b, point - b);
            var ca = Cross(a - c, point - c);
            return (ab >= 0f && bc >= 0f && ca >= 0f) || (ab <= 0f && bc <= 0f && ca <= 0f);
        }

        private static bool TouchesSegment(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float radiusSquared)
        {
            var first = b - a;
            var second = d - c;
            var determinant = Cross(first, second);
            if (determinant != 0f)
            {
                var offset = c - a;
                var t = Cross(offset, second) / determinant;
                var u = Cross(offset, first) / determinant;
                if (t >= 0f && t <= 1f && u >= 0f && u <= 1f) return true;
            }

            return PointSegmentDistanceSquared(a, c, d) <= radiusSquared
                || PointSegmentDistanceSquared(b, c, d) <= radiusSquared
                || PointSegmentDistanceSquared(c, a, b) <= radiusSquared
                || PointSegmentDistanceSquared(d, a, b) <= radiusSquared;
        }

        private static float PointSegmentDistanceSquared(Vector2 point, Vector2 a, Vector2 b)
        {
            var edge = b - a;
            var lengthSquared = edge.sqrMagnitude;
            var t = lengthSquared > 0f ? Mathf.Clamp01(Vector2.Dot(point - a, edge) / lengthSquared) : 0f;
            return (point - (a + t * edge)).sqrMagnitude;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }
}
