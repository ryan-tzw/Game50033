namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using Identity = ResonanceUnifiedTuning.RevIdentitySettings;

    // One camera-facing mesh per effect. Analytic trajectories make playback seekable
    // and keep visual randomness independent of combat RNG.
    internal sealed class RevActivationParticles
    {
        internal enum Pattern { Amp, Burst, Encore, Reprise, Conversion, Cinders, Reconstruction, Recall }

        private struct Mote
        {
            internal Vector3 offset;
            internal float seed, side, birth, life;
            internal bool second;
        }

        private readonly List<Mote> _motes = new(144);
        private readonly List<Vector3> _vertices = new(1152);
        private readonly List<Vector2> _uv = new(1152);
        private readonly List<Color> _colors = new(1152);
        private readonly List<int> _indices = new(1728);
        private float _rate;

        internal void Configure(Pattern pattern, Vector3[] edges, Vector3 offset, float reach,
            Identity tuning, int seed)
        {
            _motes.Clear();
            _rate = tuning.sustainMotesPerSecond;
            int count = pattern switch
            {
                Pattern.Amp => Mathf.RoundToInt(108f * tuning.ampMoteDensity / .76f),
                Pattern.Burst => 56,
                Pattern.Encore => 66,
                Pattern.Reprise => 92,
                Pattern.Conversion => tuning.sustainConversionMotes,
                Pattern.Cinders => Mathf.CeilToInt(_rate * .8f) + 1,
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
                var mote = new Mote { offset = source, seed = f, side = h, second = second };
                (mote.birth, mote.life) = pattern switch
                {
                    Pattern.Amp => (.008f + g * .08f, .23f + h * .30f),
                    Pattern.Burst => (.008f + g * .045f, .22f + h * .37f),
                    Pattern.Encore => (.15f + (second ? tuning.encoreDelay : 0f) + g * .08f, .24f + h * .18f),
                    Pattern.Reprise => ((second ? .15f : .015f) + g * .05f, .44f + h * .28f),
                    Pattern.Conversion => (.012f + g * .048f, .56f + h * .08f),
                    Pattern.Cinders => (i / Mathf.Max(.001f, _rate), .36f + h * .40f),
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

            if (pattern == Pattern.Burst && time < tuning.burstRelease)
            {
                // Eleven tapered ribbons release into the same batch as their expelled fragments.
                var towardCamera = Vector3.Cross(right, up);
                for (int i = 0; i < 11; i++)
                    DrawBurstRibbon(i, time, reach, tint, towardCamera, tuning.burstRelease);
            }

            float start = pattern == Pattern.Cinders ? Mathf.Min(.08f, tuning.sustainConversion) : 0f;
            float period = _rate > 0f ? _motes.Count / _rate : 0f;
            foreach (var mote in _motes)
            {
                float birth = start + mote.birth;
                if (pattern == Pattern.Cinders && period > 0f)
                    birth += period * Mathf.Floor((Mathf.Min(time, end) - birth) / period);
                if (birth < start || birth >= end || (pattern == Pattern.Cinders && _rate <= 0f)) continue;
                float age = time - birth;
                if (age < 0f || age >= mote.life) continue;
                var position = Position(pattern, time, birth, age, mote, forward, reach, tuning);
                float u = age / mote.life;
                float opacity = Identity.Ease(age, 0f, .018f) * (1f - Identity.Ease(u, .51f, 1f));
                float size = tuning.moteSize * Mathf.Clamp(Mathf.Sqrt(reach), .65f, 1.6f)
                    * Mathf.Lerp(.65f, 1.2f, mote.seed) * Mathf.Lerp(1f, .43f, u);
                var color = pattern == Pattern.Conversion
                    ? Color.Lerp(tint, gold, Identity.Ease(time, .10f, tuning.sustainConversion))
                    : tint;
                color.a = opacity;
                AddMote(position, right, up, size, color);
                if (pattern == Pattern.Conversion && age > .027f)
                {
                    color.a *= .34f;
                    AddMote(Position(pattern, time - .027f, birth, age - .027f, mote, forward, reach, tuning),
                        right, up, size * .69f, color);
                }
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
            _uv.Add(Vector2.zero);
            _uv.Add(Vector2.right);
            _uv.Add(Vector2.one);
            _uv.Add(Vector2.up);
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
                var edge = across * width * reach;
                _vertices.Add(point - edge);
                _vertices.Add(point + edge);
                _uv.Add(new Vector2(0f, .5f));
                _uv.Add(new Vector2(1f, .5f));
                tint.a = retreat * Mathf.Sin(Mathf.PI * z) * (.6f + .4f * seed);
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

        private static Vector3 Position(Pattern pattern, float time, float birth, float age, Mote mote,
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
                    return offset * (.35f + .72f * ease) + radial * reach * (.45f + .68f * mote.seed) * ease
                        + Vector3.up * (reach * (u * (.42f + .42f * mote.side) - .35f * u * u));
                case Pattern.Encore:
                    float height = mote.second ? tuning.encoreHeight.y : tuning.encoreHeight.x;
                    float sheet = Identity.Ease(birth - (mote.second ? tuning.encoreDelay : 0f), 0f, tuning.encoreRiseTime);
                    return offset + Rotate(radial, .6f) * reach * (.11f + .24f * mote.seed) * u
                        + Vector3.up * reach * (height * sheet + (.12f + .30f * mote.side) * ease);
                case Pattern.Reprise:
                    float release = Mathf.Max(birth + .012f, (mote.second ? .17f : .06f) + .05f * mote.side);
                    float held = Mathf.Min(time, release);
                    // Integrate the inherited angular velocity with exponential drag after release.
                    float spin = tuning.RewindAngle(held);
                    float after = Mathf.Max(0f, time - release);
                    float omega = (tuning.RewindAngle(release + .001f) - tuning.RewindAngle(release - .001f)) * 500f;
                    spin += Mathf.Max(0f, omega) * (1f - Mathf.Exp(-after * 9f)) / 9f;
                    return Rotate(offset, spin) * (Identity.RewindScale(held) + .47f * after)
                        + Vector3.up * reach * u * (.08f + mote.seed * .20f);
                case Pattern.Conversion:
                    float hold = .12f + .07f * mote.seed;
                    float end = .49f + .10f * mote.side;
                    float capture = Identity.Ease(time, birth + hold, end);
                    float impulse = Mathf.Sin(Mathf.PI * Mathf.Clamp01(age / hold));
                    float turn = -3.8f * (Identity.Ease(time, 0f, tuning.sustainConversion)
                        - Identity.Ease(birth, 0f, tuning.sustainConversion)) * (.96f + .28f * mote.seed);
                    float radius = Mathf.Lerp(offset.magnitude, reach * (.022f + .10f * mote.side), capture)
                        + reach * (.24f + .18f * mote.side) * impulse;
                    float lift = Mathf.Sin(Mathf.PI * .5f * Mathf.Clamp01(age / hold)) * (1f - capture);
                    return Rotate(radial, turn) * radius + Vector3.up * reach * (.22f + .16f * mote.seed) * lift;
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

        private static Vector3 Rotate(Vector3 p, float radians)
        {
            float s = Mathf.Sin(radians), c = Mathf.Cos(radians);
            return new Vector3(c * p.x + s * p.z, p.y, -s * p.x + c * p.z);
        }

        private static float Hash(float n) => Mathf.Repeat(Mathf.Sin(n * 127.1f + 311.7f) * 43758.5453f, 1f);
    }
}
