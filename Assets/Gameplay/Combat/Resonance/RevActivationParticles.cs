namespace Game50033
{
    using System.Collections.Generic;
    using Examples;
    using UnityEngine;
    using Identity = ResonanceUnifiedTuning.RevIdentitySettings;

    // One camera-facing mesh per effect. Analytic trajectories make playback seekable
    // and keep visual randomness independent of combat RNG.
    internal sealed class RevActivationParticles
    {
        internal enum Pattern { Amp, Burst, Encore, Reprise, RepriseFunnel, Conversion, Cinders, Reconstruction, Recall }

        private struct Mote
        {
            internal Vector3 offset;
            internal float seed, side, extra, birth, life, index;
            internal bool second;
        }

        private readonly List<Mote> _motes = new(144);
        private readonly List<Vector3> _vertices = new(1152);
        private readonly List<Vector4> _uv = new(1152);
        private readonly List<Color> _colors = new(1152);
        private readonly List<int> _indices = new(1728);
        private float _rate;
        private ReverberationFieldShape _footprint;
        private Vector3 _footprintOrigin;

        internal void Configure(Pattern pattern, Vector3[] edges, Vector3 offset, float reach,
            Identity tuning, int seed, ReverberationFieldShape footprint)
        {
            _motes.Clear();
            _rate = tuning.sustainMotesPerSecond;
            _footprint = footprint;
            _footprintOrigin = offset;
            int count = pattern switch
            {
                Pattern.Amp => Mathf.RoundToInt(108f * tuning.ampMoteDensity / .76f),
                Pattern.Burst => 28,
                Pattern.Encore => 66,
                Pattern.Reprise or Pattern.RepriseFunnel => 92,
                Pattern.Conversion => tuning.sustainConversionMotes,
                Pattern.Cinders => Mathf.CeilToInt(_rate * 1.18f) + 1,
                _ => 30
            };

            // Sample the same strip used by activation. Degenerate inner rails are valid for disks.
            int segmentCount = edges == null ? 0 : edges.Length / 2 - 1;
            var areas = segmentCount > 0 ? new float[segmentCount] : null;
            float area = 0f;
            for (int i = 0; i < segmentCount; i++)
            {
                int j = i * 2;
                area += .5f * (Vector3.Cross(edges[j + 1] - edges[j], edges[j + 2] - edges[j]).magnitude
                    + Vector3.Cross(edges[j + 2] - edges[j + 3], edges[j + 1] - edges[j + 3]).magnitude);
                areas[i] = area;
            }

            for (int i = 0; i < count; i++)
            {
                float key = i + (seed & 4095) * 1.17f;
                float f = Hash(key + 17f), g = Hash(key + 41f), h = Hash(key + 83f);
                float a = i * 2.399963f + f;
                var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var source = radial * (Mathf.Sqrt(f) * reach);
                if (area > .00001f)
                {
                    int segment = System.Array.BinarySearch(areas, area * Hash(key + 91f));
                    if (segment < 0) segment = ~segment;
                    int j = Mathf.Min(segment, segmentCount - 1) * 2;
                    var inside = Vector3.Lerp(edges[j], edges[j + 2], h);
                    var outside = Vector3.Lerp(edges[j + 1], edges[j + 3], h);
                    float across = pattern == Pattern.Conversion ? Mathf.Lerp(.58f, .96f, Mathf.Sqrt(f)) : Mathf.Sqrt(f);
                    source = Vector3.Lerp(inside, outside, across) + offset;
                }
                bool second = (i & 1) == 1;
                if (pattern == Pattern.RepriseFunnel)
                {
                    var axis = footprint.direction.normalized;
                    var along = new Vector3(axis.x, 0f, axis.y);
                    var across = new Vector3(-axis.y, 0f, axis.x);
                    float angle = i * 2.399963f;
                    f = Hash(i + 6f);
                    g = Hash(i + 33f);
                    h = Hash(i + 9f);
                    source = (along * (Mathf.Cos(angle) * reach) + across * (Mathf.Sin(angle) * footprint.outerRadius))
                        * (Mathf.Sqrt(f) * .98f);
                    second = i >= 46;
                }
                else if (pattern == Pattern.Conversion)
                {
                    float angle = Hash(i + 63f) * Mathf.PI * 2f;
                    f = Hash(i + 307f);
                    g = Hash(i + 29f);
                    h = Hash(i + 421f);
                    source = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Mathf.Lerp(.58f, .96f, Mathf.Sqrt(f));
                }
                else if (pattern == Pattern.Burst)
                {
                    float angle = i * 2.399963f;
                    source = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    f = Hash(i + 51f);
                    g = Hash(i + 61f);
                    h = Hash(i + 84f);
                }
                var mote = new Mote { offset = source, seed = f, side = h, extra = Hash((pattern == Pattern.Conversion ? i : key) + 19f), second = second, index = i };
                (mote.birth, mote.life) = pattern switch
                {
                    Pattern.Amp => (.008f + g * .08f, .23f + h * .30f),
                    Pattern.Burst => (.04f + g * .12f, Mathf.Max(.18f, tuning.burstRelease * .90f + .32f * f)),
                    Pattern.Encore => (.15f + (second ? tuning.encoreDelay : 0f) + g * .08f, .24f + h * .18f),
                    Pattern.Reprise => ((second ? .15f : .015f) + g * .05f, .44f + h * .28f),
                    Pattern.RepriseFunnel => (.015f + g * .025f, .44f + .28f * Hash(i + 89f)),
                    Pattern.Conversion => (.012f + g * .048f, .56f + h * .08f),
                    Pattern.Cinders => (i / Mathf.Max(.001f, _rate), .56f + h * .58f),
                    Pattern.Recall => (g * .045f, .17f + h * .14f),
                    _ => (g * .035f, .12f + h * .08f)
                };
                _motes.Add(mote);
            }
        }

        internal void Draw(Mesh mesh, Pattern pattern, float time, float end, Vector3 forward, float reach,
            Color tint, Color gold, Identity tuning, Vector3 right, Vector3 up)
        {
            _vertices.Clear();
            _uv.Clear();
            _colors.Clear();
            _indices.Clear();

            if (QualitySettings.activeColorSpace == ColorSpace.Linear)
            {
                tint = tint.linear;
                gold = gold.linear;
            }

            var normal = Vector3.Cross(right, up);
            if (pattern == Pattern.Burst && time < tuning.burstRelease)
            {
                // Eleven tapered ribbons release into the same batch as their expelled fragments.
                for (int i = 0; i < 11; i++)
                    DrawBurstRibbon(i, time, reach, tint, normal, tuning.burstRelease);
            }

            float start = pattern == Pattern.Cinders ? tuning.sustainConversion : 0f;
            float period = _rate > 0f ? _motes.Count / _rate : 0f;
            foreach (var mote in _motes)
            {
                float birth = start + mote.birth;
                if (pattern == Pattern.Cinders && period > 0f)
                    birth += period * Mathf.Floor((Mathf.Min(time, end) - birth) / period);
                if (birth < start || birth >= end || (pattern == Pattern.Cinders && _rate <= 0f)) continue;
                float age = time - birth;
                float fadeAge = pattern == Pattern.RepriseFunnel && mote.second ? Mathf.Max(0f, age - .135f) : age;
                if (age < 0f || fadeAge >= mote.life) continue;
                var position = Position(pattern, time, birth, age, mote, forward, reach, tuning);
                float u = fadeAge / mote.life;
                float opacity = Identity.Ease(age, 0f, .018f) * (1f - Identity.Ease(u, .51f, 1f));
                float size = tuning.moteSize * .65f * Mathf.Lerp(.78f, 1.24f, mote.seed);
                var color = tint;
                if (pattern == Pattern.Burst)
                {
                    float remaining = 1f - Identity.Ease(age, .16f, mote.life);
                    color.a = remaining * 1.4f;
                    var tail = position - (mote.offset * .12f + Vector3.up * .08f) * (reach * remaining);
                    float radius = reach * (.013f + .010f * mote.seed) * Mathf.Lerp(.58f, 1f, remaining);
                    AddBurstFragment(position, tail, normal, radius, color);
                    continue;
                }
                if (pattern == Pattern.Conversion)
                {
                    float hold = .12f + .07f * mote.extra;
                    float finish = .49f + .10f * Hash(mote.index + 117f);
                    float recapture = Mathf.InverseLerp(birth + hold, finish, time);
                    float front = Mathf.Lerp(1.08f, -.08f, Identity.Ease(time, 0f, tuning.sustainConversion));
                    float phase = 1f - Mathf.Clamp01(-SignedDistance(position - _footprintOrigin) / Mathf.Max(.05f, _footprint.outerRadius));
                    float converted = Mathf.Max(Identity.Ease(phase - front, -.08f, .12f), Identity.Ease(recapture, .74f, 1f));
                    color = Color.Lerp(tint, gold, converted);
                    color.a = Identity.Ease(age, 0f, .019f) * (1f - Identity.Ease(recapture, .72f, 1f))
                        * (1f - Identity.Ease(time, finish, finish + .065f)) * Mathf.Lerp(.68f, 1f, mote.seed);
                    size = .027f + .014f * mote.extra;
                    float prev = Mathf.Max(birth, time - .027f);
                    var trailTint = color;
                    trailTint.a *= .62f;
                    AddStroke(position, Position(pattern, prev, birth, prev - birth, mote, forward, reach, tuning),
                        normal, size * .48f, trailTint, 2f);
                }
                else
                {
                    color.a = pattern switch
                    {
                        Pattern.Reprise or Pattern.RepriseFunnel => Identity.Ease(age, 0f, .025f) * (1f - Identity.Ease(u, .30f, 1f)),
                        Pattern.Cinders => Identity.Ease(age, 0f, .035f) * (1f - Identity.Ease(u, .70f, 1f)),
                        _ => opacity
                    };
                    if (pattern == Pattern.Reprise) size = .031f + .023f * mote.extra;
                    if (pattern == Pattern.RepriseFunnel) size = .031f + .023f * Hash(mote.index + 7f);
                }
                AddMote(position, right, up, size * 2.65f, color);
            }

            mesh.Clear();
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uv);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_indices, 0);
        }

        private void AddMote(Vector3 point, Vector3 right, Vector3 up, float size, Color tint)
        {
            int i = _vertices.Count;
            right *= size;
            up *= size;
            _vertices.Add(point - right - up);
            _vertices.Add(point + right - up);
            _vertices.Add(point + right + up);
            _vertices.Add(point - right + up);
            AddQuad(0f, tint, i);
        }

        private void AddStroke(Vector3 point, Vector3 tail, Vector3 normal, float width, Color tint, float mode)
        {
            var delta = point - tail;
            if (delta.sqrMagnitude < .0000001f) return;
            var across = Vector3.Cross(normal, delta).normalized * (width * 2.65f);
            int i = _vertices.Count;
            _vertices.Add(tail - across);
            _vertices.Add(tail + across);
            _vertices.Add(point + across);
            _vertices.Add(point - across);
            AddQuad(mode, tint, i);
        }

        private void AddBurstFragment(Vector3 tip, Vector3 tail, Vector3 normal, float radius, Color tint)
        {
            var direction = Vector3.ProjectOnPlane(tip - tail, normal);
            float length = direction.magnitude;
            if (length < .0005f) return;
            direction /= length;

            // The front cap is anchored to the advancing tip, so the rear cap retracts into it.
            radius = Mathf.Min(radius, length * .5f);
            float segment = length - radius * 2f;
            float support = radius * 2.2f;
            var front = tip - direction * radius;
            var back = front - direction * segment;
            var across = Vector3.Cross(normal, direction) * support;
            var lead = front + direction * support;
            var rear = back - direction * support;
            int i = _vertices.Count;
            _vertices.Add(rear - across);
            _vertices.Add(rear + across);
            _vertices.Add(lead + across);
            _vertices.Add(lead - across);
            AddQuad(3f, tint, i, segment / support);
        }

        private void AddQuad(float mode, Color tint, int i, float aspect = 0f)
        {
            _uv.Add(new Vector4(0f, 0f, mode, aspect));
            _uv.Add(new Vector4(1f, 0f, mode, aspect));
            _uv.Add(new Vector4(1f, 1f, mode, aspect));
            _uv.Add(new Vector4(0f, 1f, mode, aspect));
            for (int j = 0; j < 4; j++) _colors.Add(tint);
            _indices.Add(i);
            _indices.Add(i + 1);
            _indices.Add(i + 2);
            _indices.Add(i);
            _indices.Add(i + 2);
            _indices.Add(i + 3);
        }

        private void DrawBurstRibbon(int ribbon, float age, float reach, Color tint, Vector3 normal, float duration)
        {
            float seed = Hash(ribbon + 8f);
            float local = age - (.008f + .045f * Hash(ribbon + 22f));
            if (local <= 0f) return;
            float retreat = 1f - Identity.Ease(local, .22f, Mathf.Max(.24f, duration * .89f));
            if (retreat < .001f) return;
            float q = 1f - Mathf.Pow(1f - Mathf.Clamp01(local / .23f), 3f);
            float angle = ribbon * 2.399963f + seed * .65f;
            var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            float source = .40f + .37f * seed;
            float length = (.50f + .45f * seed) * 1.25f * q;
            float height = (.80f + .8f * Hash(ribbon + 4f)) * .58f * q;
            const int segments = 12;
            var previous = Point(0f);
            int first = _vertices.Count;
            for (int j = 0; j <= segments; j++)
            {
                float z = j / (float)segments;
                var point = Point(z);
                var next = Point(z + 1f / segments);
                var across = Vector3.Cross(normal, next - previous).normalized;
                float width = (.075f + .055f * seed) * Mathf.Sin(z * 2.5f + .30f) * (1f - .58f * z) * retreat;
                width *= .75f + .25f * Mathf.Sin(z * 11f + ribbon + age * 15f);
                var edge = across * width * reach * 2.1f;
                _vertices.Add(point - edge);
                _vertices.Add(point + edge);
                _uv.Add(new Vector4(0f, .5f, 1f, 0f));
                _uv.Add(new Vector4(1f, .5f, 1f, 0f));
                tint.a = retreat * Mathf.Lerp(.45f, 1f, Mathf.Sin(Mathf.PI * z));
                _colors.Add(tint);
                _colors.Add(tint);
                if (j > 0)
                {
                    int k = first + (j - 1) * 2;
                    _indices.Add(k);
                    _indices.Add(k + 1);
                    _indices.Add(k + 2);
                    _indices.Add(k + 2);
                    _indices.Add(k + 1);
                    _indices.Add(k + 3);
                }
                previous = point;
            }

            Vector3 Point(float z)
            {
                float twist = ((-.24f + .48f * seed) * z + Mathf.Sin(z * 5f + ribbon) * .12f) * q;
                float rise = height * Mathf.Sin(z * 1.70f) * (.85f + .15f * Mathf.Sin(ribbon + local * 9f));
                rise -= Mathf.Pow(Mathf.Max(0f, local - .13f), 2f) * 2.6f * z;
                return (radial * (source * (1f - z * .42f)) + Rotate(radial, twist) * (length * z)
                    + Vector3.up * Mathf.Max(0f, rise)) * reach;
            }
        }

        private Vector3 Position(Pattern pattern, float time, float birth, float age, Mote mote,
            Vector3 forward, float reach, Identity tuning)
        {
            float u = age / mote.life;
            float ease = 1f - Mathf.Pow(1f - u, 3f);
            var offset = mote.offset;
            var radial = offset.sqrMagnitude > .000001f ? offset.normalized : forward;
            var tangent = Vector3.Cross(Vector3.up, radial);
            switch (pattern)
            {
                case Pattern.Amp:
                    float pull = Identity.Ease(u, 0f, .88f);
                    float theta = -u * (5.4f + 2.8f * mote.side) * tuning.ampOrbit / .74f;
                    return Rotate(radial, theta) * Mathf.Lerp(offset.magnitude, reach * (.12f + .15f * mote.seed), pull)
                        + Vector3.up * (reach * (.035f + (1.35f + .65f * mote.side) * Mathf.Pow(u, .72f)));
                case Pattern.Burst:
                    float travel = (.45f + 1.25f * mote.seed) * (1f - Mathf.Exp(-age * 3.7f));
                    float airborne = .5f * Mathf.Max(0f, (.72f + 1.6f * mote.side) * age * 2.4f - age * age * 2.8f);
                    return (radial * (.25f + travel) + Vector3.up * airborne) * reach;
                case Pattern.Encore:
                    float height = mote.second ? tuning.encoreHeight.y : tuning.encoreHeight.x;
                    float sheet = Identity.Ease(birth - (mote.second ? tuning.encoreDelay : 0f), 0f, tuning.encoreRiseTime);
                    return offset + Rotate(radial, .6f) * reach * (.11f + .24f * mote.seed) * u
                        + Vector3.up * reach * (height * sheet + (.12f + .30f * mote.side) * ease);
                case Pattern.RepriseFunnel:
                    return RepriseFunnelPosition(age, mote, radial, Mathf.Min(reach, tuning.repriseFunnelRadius));
                case Pattern.Reprise:
                    float release = (mote.second ? .17f : .06f) + .05f * mote.extra;
                    float held = Mathf.Min(age, release);
                    float progress = Identity.Ease(held, 0f, .235f);
                    float twist = 2.2f + tuning.repriseTwist;
                    float spin = twist * progress;
                    float after = Mathf.Max(0f, age - release);
                    float normalized = Mathf.Clamp01(release / .235f);
                    float rate = 6f * normalized * (1f - normalized) / .235f;
                    float radius = offset.magnitude * (1f - .82f * progress);
                    if (after > 0f)
                    {
                        spin += twist * rate * .18f * (1f - Mathf.Exp(-after / .18f));
                        float inward = -.82f * offset.magnitude * rate;
                        float outward = reach * (.62f + .72f * mote.seed);
                        float settle = Mathf.Clamp(radius / (Mathf.Max(-inward, .0001f) * 2.5f), .001f, .028f);
                        radius += outward * after + (inward - outward) * settle * (1f - Mathf.Exp(-after / settle));
                    }
                    return Rotate(radial, spin) * radius + Vector3.up * reach
                        * ((.05f + .18f * mote.side) * progress + after * .28f);
                case Pattern.Conversion:
                    float hold = .12f + .07f * mote.extra;
                    float finish = .49f + .10f * Hash(mote.index + 117f);
                    float t = Mathf.Min(time, finish);
                    float capture = Mathf.InverseLerp(birth + hold, finish, t);
                    float pullIn = Mathf.SmoothStep(0f, 1f, capture);
                    float elapsed = t - birth;
                    float impulse = Mathf.Sin(Mathf.PI * Mathf.Clamp01(elapsed / hold));
                    float turn = -3.8f * (Identity.Ease(t, 0f, tuning.sustainConversion)
                        - Identity.Ease(birth, 0f, tuning.sustainConversion)) * (.96f + .28f * mote.side)
                        - .10f * mote.extra * Mathf.Sin(Mathf.PI * capture);
                    float radialTravel = Mathf.Lerp(offset.magnitude, .022f + .10f * Hash(mote.index + 87f), pullIn)
                        + (.24f + .18f * mote.side) * impulse;
                    float lift = (.22f + .16f * mote.extra) * Identity.Ease(elapsed, 0f, hold)
                        * (1f - Identity.Ease(capture, .12f, 1f));
                    return MapConversionDisk(Rotate(radial, turn) * radialTravel, forward)
                        + Vector3.up * _footprint.outerRadius * (.025f + lift + .035f * capture);
                case Pattern.Cinders:
                    return offset + (radial * (.11f + .17f * mote.seed) + tangent * (.08f * Mathf.Sin(u * 4f))
                        + Vector3.up * (.21f + .28f * mote.side)) * (reach * u);
                case Pattern.Recall:
                    return Rotate(offset, .80f * ease) * (1f - Identity.Ease(u, 0f, .88f))
                        + Vector3.up * (reach * .32f * (1f - ease));
                default:
                    return offset * (.68f * (1f - ease)) + forward * (reach * .14f * u)
                        + Vector3.up * (reach * .20f * (1f - ease));
            }
        }

        // V18 rotates a normalized disk before mapping it onto the actual footprint.
        private Vector3 MapConversionDisk(Vector3 disk, Vector3 forward)
        {
            var axis = new Vector3(_footprint.direction.x, 0f, _footprint.direction.y).normalized;
            if (axis == Vector3.zero) axis = forward;
            float radius = _footprint.outerRadius;
            if (_footprint.kind == ReverberationFieldShapeKind.Capsule)
                return _footprintOrigin + axis * (disk.x * (radius + _footprint.halfLength))
                    - Vector3.Cross(Vector3.up, axis) * (disk.z * radius);
            if (_footprint.kind != ReverberationFieldShapeKind.AnnularSector)
                return _footprintOrigin + disk * radius;

            float angle = disk.z * _footprint.sweepAngle * .47f * Mathf.Deg2Rad;
            var point = Rotate(axis, -angle) * Mathf.LerpUnclamped(_footprint.innerRadius, radius, .5f + .48f * disk.x);
            var stretch = new Vector3(_footprint.stretchAxis.x, 0f, _footprint.stretchAxis.y).normalized;
            return _footprintOrigin + point + stretch * Vector3.Dot(point, stretch) * (Mathf.Max(1f, _footprint.stretchFactor) - 1f);
        }

        private float SignedDistance(Vector3 position)
        {
            var p = new Vector2(position.x, position.z);
            var stretch = _footprint.stretchAxis.normalized;
            p -= stretch * Vector2.Dot(stretch, p) * (1f - 1f / Mathf.Max(1f, _footprint.stretchFactor));
            float radius = _footprint.outerRadius;
            var direction = _footprint.direction.sqrMagnitude > .0001f ? _footprint.direction.normalized : Vector2.up;
            if (_footprint.kind == ReverberationFieldShapeKind.Capsule)
            {
                float half = _footprint.halfLength;
                return (p - direction * Mathf.Clamp(Vector2.Dot(p, direction), -half, half)).magnitude - radius;
            }
            float r = p.magnitude;
            if (_footprint.kind != ReverberationFieldShapeKind.AnnularSector) return r - radius;
            float inner = _footprint.innerRadius;
            if (_footprint.sweepAngle >= 359.999f) return Mathf.Max(r - radius, inner > 0f ? inner - r : float.NegativeInfinity);
            float angle = _footprint.sweepAngle * .5f * Mathf.Deg2Rad;
            var side = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            var q = new Vector2(Mathf.Abs(Vector2.Dot(p, new Vector2(direction.y, -direction.x))), Vector2.Dot(p, direction));
            bool within = q.y >= r * side.y;
            float distance = within ? Mathf.Abs(r - radius) : (q - side * radius).magnitude;
            if (inner > 0f) distance = Mathf.Min(distance, within ? Mathf.Abs(r - inner) : (q - side * inner).magnitude);
            distance = Mathf.Min(distance, (q - side * Mathf.Clamp(Vector2.Dot(q, side), inner, radius)).magnitude);
            return within && r >= inner && r <= radius ? -distance : distance;
        }

        private static Vector3 RepriseFunnelPosition(float age, Mote mote, Vector3 radial, float limit)
        {
            float release = (mote.second ? .285f : .135f) + .045f * Hash(mote.index + 19f);
            float rate = (mote.second ? 25f : 34f) + 4f * mote.seed;
            float held = Mathf.Min(age, release);
            float drift = Mathf.Max(0f, age - release);
            float gather = Identity.Ease(held, 0f, Mathf.Min(.095f, release * .72f));
            float contraction = Identity.Ease(held / release, .18f, 1f);
            float spin = rate * (.75f * held + .25f * held * held / release);
            spin += 1.25f * rate * .18f * (1f - Mathf.Exp(-drift / .18f));
            float radius = Mathf.Min(mote.offset.magnitude, limit)
                * Mathf.Lerp(1f, mote.second ? .14f : .60f, contraction);
            float outward = limit * (.62f + .72f * Hash(mote.index + 15f));
            float travel = outward * (drift - .028f * (1f - Mathf.Exp(-drift / .028f)));
            float room = Mathf.Max(limit - radius, .0001f);
            radius += room * (1f - Mathf.Exp(-travel / room));

            // Distant motes curve toward a rotating target inside the cap, without orbiting at their source radius.
            var orbit = Rotate(radial, spin) * radius;
            return Vector3.Lerp(mote.offset, orbit, gather)
                + Vector3.up * (limit * ((.05f + .18f * mote.side) * contraction + .28f * drift));
        }

        private static Vector3 Rotate(Vector3 p, float radians)
        {
            float s = Mathf.Sin(radians), c = Mathf.Cos(radians);
            return new Vector3(c * p.x + s * p.z, p.y, -s * p.x + c * p.z);
        }

        private static float Hash(float n)
        {
            var h = new Vector3(Mathf.Repeat(n * .1031f, 1f), Mathf.Repeat(31.7f * .1031f, 1f), Mathf.Repeat(n * .1031f, 1f));
            h += Vector3.one * Vector3.Dot(h, new Vector3(h.y, h.z, h.x) + Vector3.one * 33.33f);
            return Mathf.Repeat((h.x + h.y) * h.z, 1f);
        }
    }
}
