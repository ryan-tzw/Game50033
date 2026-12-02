namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Rendering;

    internal sealed class Boss3ChannelVFX : MonoBehaviour
    {
        private static readonly int ArmourGlowId = Shader.PropertyToID("_DashGlow");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int GlowIntensityId = Shader.PropertyToID("_GlowIntensity");
        private static readonly int JaggednessId = Shader.PropertyToID("_Jaggedness");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int DistortionId = Shader.PropertyToID("_Distortion");

        private enum Discharge { Body, Ground, Spark }

        private struct Particle
        {
            public LineRenderer Line;
            public Discharge Kind;
            public float StartedAt;
            public float Duration;
            public float Width;
            public Vector3 Origin;
            public Vector3 Direction;
            public Vector3 Bend;
        }

        private const int MoteCount = 24;
        private const int DustFrontCount = 48;
        private const int DustTrailCount = 28;
        private const int MoteSides = 8;
        private const int MoteVertexCount = MoteSides + 1;

        private struct Mote
        {
            public Vector3 Origin;
            public float StartedAt;
            public float Lifetime;
            public float Radius;
            public float RiseSpeed;
            public Vector3 Drift;
            public bool Dust;
            public float DustReach;
            public float DustStretch;
            public float DustSpeed;
            public float DustRotation;
        }

        private readonly Particle[] _particles = new Particle[36];
        private Mote[] _motes;
        private readonly Vector3[] _moteOutline = new Vector3[MoteSides];
        private Vector3[] _moteVertices;
        private Color32[] _moteColors;
        private Mesh _moteMesh;
        private MeshRenderer _moteRenderer;
        private MaterialPropertyBlock _spriteProperties;
        private MaterialPropertyBlock _lineProperties;
        private MaterialPropertyBlock _glowProperties;
        private MeshRenderer _column;
        private Mesh _columnMesh;
        private Transform _pivot;
        private SpriteRenderer _sprite;
        private Boss3Tuning _tuning;
        private Vector3 _rest;
        private Vector3 _origin;
        private Vector3 _viewRight;
        private Vector3 _viewUp;
        private System.Random _random;
        private float _seed;
        private float _nextArc;
        private float _nextSpark;
        private float _nextMote;
        private bool _surged;
        private float _lastSurge = float.NegativeInfinity;
        private float _surgeStrength = 1f;

        internal void Begin(Transform pivot, SpriteRenderer sprite, Vector3 origin, Vector3 feet, Material material,
            Boss3Tuning tuning, bool phaseTransition = false)
        {
            _spriteProperties = new MaterialPropertyBlock();
            _lineProperties = new MaterialPropertyBlock();
            _pivot = pivot;
            _sprite = sprite;
            _rest = pivot.localPosition;
            _origin = origin;
            _tuning = tuning;
            _random = new System.Random(GetInstanceID());
            _seed = Range(1f, 100f);
            _nextArc = Range(0.15f, 0.30f);
            _nextSpark = Range(0.08f, 0.18f);
            _nextMote = Range(0.15f, 0.28f);
            var camera = Camera.main;
            _viewRight = camera ? camera.transform.right : Vector3.right;
            _viewUp = camera ? camera.transform.up : Vector3.up;
            var layer = LayerMask.NameToLayer("PixelWorldVFX");
            if (layer < 0 || !material) return;

            for (var i = 0; i < _particles.Length; i++)
            {
                var child = new GameObject("Channel Discharge") { layer = layer };
                child.transform.SetParent(transform, false);
                var line = child.AddComponent<LineRenderer>();
                line.sharedMaterial = material;
                line.useWorldSpace = true;
                line.positionCount = 4;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.enabled = false;
                _particles[i].Line = line;
            }

            if (!tuning.channelMoteMaterial) return;
            var moteCount = phaseTransition ? MoteCount + DustFrontCount + DustTrailCount : MoteCount;
            _motes = new Mote[moteCount];
            _moteVertices = new Vector3[moteCount * MoteVertexCount];
            _moteColors = new Color32[moteCount * MoteVertexCount];
            // a flat colour with vertex alpha gives the column its own falloff.
            var column = new GameObject("Channel Glow") { layer = layer };
            column.transform.SetPositionAndRotation(feet + Vector3.up * 0.02f, Quaternion.identity);
            column.transform.SetParent(transform, true);
            _columnMesh = new Mesh { name = "Channel Glow" };
            column.AddComponent<MeshFilter>().sharedMesh = _columnMesh;
            _column = column.AddComponent<MeshRenderer>();
            _column.sharedMaterial = tuning.channelMoteMaterial;
            _column.shadowCastingMode = ShadowCastingMode.Off;
            _column.receiveShadows = false;
            _column.sortingOrder = -1;
            _column.enabled = false;
            _glowProperties = new MaterialPropertyBlock();

            const int columns = 9;
            const int rows = 17;
            var vertices = new Vector3[columns * rows];
            var colors = new Color32[vertices.Length];
            var ribbonTriangles = new int[(columns - 1) * (rows - 1) * 6];
            var triangle = 0;
            for (var row = 0; row < rows; row++)
            {
                var height = row / (rows - 1f);
                var radius = Mathf.Lerp(tuning.channelGlowBottomRadius, tuning.channelGlowTopRadius, height);
                var opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 1f, height));
                for (var col = 0; col < columns; col++)
                {
                    var side = col / (columns - 1f) * 2f - 1f;
                    var vertex = row * columns + col;
                    vertices[vertex] = Vector3.up * (height * tuning.channelGlowHeight) + _viewRight * (side * radius);
                    var edge = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.69f, 1f, Mathf.Abs(side)));
                    colors[vertex] = new Color(1f, 1f, 1f, opacity * edge);
                    if (row == rows - 1 || col == columns - 1) continue;
                    ribbonTriangles[triangle++] = vertex;
                    ribbonTriangles[triangle++] = vertex + columns;
                    ribbonTriangles[triangle++] = vertex + 1;
                    ribbonTriangles[triangle++] = vertex + 1;
                    ribbonTriangles[triangle++] = vertex + columns;
                    ribbonTriangles[triangle++] = vertex + columns + 1;
                }
            }
            _columnMesh.vertices = vertices;
            _columnMesh.uv = new Vector2[vertices.Length];
            _columnMesh.colors32 = colors;
            _columnMesh.triangles = ribbonTriangles;

            var motes = new GameObject("Soft Rising Motes") { layer = layer };
            motes.transform.SetPositionAndRotation(_origin, Quaternion.identity);
            motes.transform.SetParent(transform, true);
            _moteMesh = new Mesh { name = "Storm Wheel Rising Motes" };
            _moteMesh.MarkDynamic();
            motes.AddComponent<MeshFilter>().sharedMesh = _moteMesh;
            _moteRenderer = motes.AddComponent<MeshRenderer>();
            _moteRenderer.sharedMaterial = tuning.channelMoteMaterial;
            _moteRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _moteRenderer.receiveShadows = false;
            _moteRenderer.enabled = false;

            // a bright centre and transparent perimeter soften each round mote at low resolution.
            for (var side = 0; side < MoteSides; side++)
            {
                var angle = (2f * Mathf.PI / MoteSides) * side;
                _moteOutline[side] = _viewRight * Mathf.Cos(angle) + _viewUp * Mathf.Sin(angle);
            }
            var triangles = new int[(MoteCount * MoteSides + (moteCount - MoteCount) * Boss3DustPuff.CornerCount) * 3];
            var index = 0;
            for (var mote = 0; mote < moteCount; mote++)
            {
                var centre = mote * MoteVertexCount;
                var sides = mote < MoteCount ? MoteSides : Boss3DustPuff.CornerCount;
                for (var side = 0; side < sides; side++)
                {
                    triangles[index++] = centre;
                    triangles[index++] = centre + 1 + side;
                    triangles[index++] = centre + 1 + (side + 1) % sides;
                }
            }
            _moteMesh.vertices = _moteVertices;
            _moteMesh.uv = new Vector2[_moteVertices.Length];
            _moteMesh.triangles = triangles;
        }

        internal void Present(float elapsed, float windup, float active, float recovery)
        {
            if (!_pivot || !_sprite) return;

            var sinceActivation = elapsed - windup;
            var recovering = sinceActivation >= active;
            var charge = recovering
                ? 1f - Mathf.Clamp01((sinceActivation - active) / Mathf.Max(0.001f, recovery))
                : Mathf.SmoothStep(0f, 1f, elapsed / Mathf.Max(0.001f, windup));
            if (sinceActivation >= 0f && !recovering && !_surged)
            {
                _surged = true;
                if (float.IsNegativeInfinity(_lastSurge)) Surge(elapsed);
            }
            var surge = _surgeStrength * (1f - Mathf.Clamp01((elapsed - _lastSurge) / 0.16f));
            var fluctuation = Mathf.PerlinNoise(_seed, elapsed * 4.7f);
            var pulse = 0.70f + 0.18f * Mathf.Sin(elapsed * _tuning.channelPulseFrequency * (2f * Mathf.PI))
                + 0.16f * fluctuation + 0.34f * Mathf.SmoothStep(0.7f, 1f, fluctuation);
            var shakeTime = elapsed * _tuning.channelShakeFrequency;
            var horizontal = Mathf.PerlinNoise(_seed, shakeTime) * 2f - 1f;
            var vertical = Mathf.PerlinNoise(shakeTime, _seed + 10f) * 2f - 1f;
            var offset = (_viewRight * horizontal + _viewUp * (vertical * 0.68f))
                * (_tuning.channelShakeAmplitude * charge * (pulse + surge * 0.8f));
            _pivot.localPosition = _rest + _pivot.parent.InverseTransformVector(offset);

            _sprite.GetPropertyBlock(_spriteProperties);
            _spriteProperties.SetFloat(ArmourGlowId, _tuning.channelEmissionIntensity * charge * (pulse + surge));
            _sprite.SetPropertyBlock(_spriteProperties);

            if (_column)
            {
                var glow = _tuning.channelGlowIntensity * charge * (pulse + surge * 0.85f);
                // retain the old glow's blue in linear space, with opacity separate from HDR colour.
                _glowProperties.SetVector(ColorId, new Vector4(0.32f, 1.35f, 2.5f, Mathf.Clamp01(glow) * 0.42f));
                _column.SetPropertyBlock(_glowProperties);
                _column.enabled = glow > 0f;
            }

            var activity = charge * (0.7f + fluctuation * 0.55f);
            if (activity > 0.05f && _tuning.channelArcDensity > 0f && elapsed >= _nextArc)
            {
                Emit(Range(0f, 1f) < 0.24f ? Discharge.Ground : Discharge.Body, elapsed);
                _nextArc = elapsed + Range(0.55f, 1.45f) / (_tuning.channelArcDensity * activity);
            }
            if (activity > 0.05f && _tuning.channelSparkRate > 0f && elapsed >= _nextSpark)
            {
                Emit(Discharge.Spark, elapsed);
                _nextSpark = elapsed + Range(0.45f, 1.55f) / (_tuning.channelSparkRate * activity);
            }
            for (var i = 0; i < _particles.Length; i++)
            {
                ref var particle = ref _particles[i];
                if (!particle.Line || particle.Duration <= 0f) continue;
                var progress = Mathf.Clamp01((elapsed - particle.StartedAt) / particle.Duration);
                var fade = 1f - progress;
                if (fade <= 0f)
                {
                    particle.Line.enabled = false;
                    particle.Duration = 0f;
                    continue;
                }

                var spark = particle.Kind == Discharge.Spark;
                var direction = particle.Direction;
                var start = particle.Origin + (spark ? direction * (progress * 2.6f) : Vector3.zero);
                var span = direction * (spark ? Mathf.Lerp(0.44f, 1f, fade) : 1f);
                var bend = particle.Bend;
                particle.Line.widthMultiplier = particle.Width * Mathf.Lerp(0.54f, 1f, fade);
                particle.Line.SetPosition(0, start);
                particle.Line.SetPosition(1, start + span * 0.32f + bend);
                particle.Line.SetPosition(2, start + span * 0.65f - bend * 0.73f);
                particle.Line.SetPosition(3, start + span);
                _lineProperties.SetFloat(FadeId, fade * (particle.Kind == Discharge.Ground ? 0.45f : 1f));
                _lineProperties.SetFloat(GlowIntensityId, 0.62f);
                _lineProperties.SetFloat(JaggednessId, spark ? 0.02f : 0.07f);
                _lineProperties.SetFloat(DistortionId, 0.035f);
                particle.Line.SetPropertyBlock(_lineProperties);
                particle.Line.enabled = true;
            }

            if (!_moteRenderer) return;
            var emitMote = activity > 0.05f && _tuning.channelMoteRate > 0f && elapsed >= _nextMote;
            var visible = false;
            for (var i = 0; i < _motes.Length; i++)
            {
                ref var mote = ref _motes[i];
                var age = elapsed - mote.StartedAt;
                if (i < MoteCount && emitMote && age >= mote.Lifetime)
                {
                    mote.Origin = new Vector3(Range(-0.84f, 0.84f), Range(0.13f, 1.2f), Range(-0.54f, 0.54f));
                    mote.StartedAt = elapsed;
                    mote.Lifetime = Range(0.58f, 1.05f);
                    mote.Radius = Range(0.078f, 0.15f);
                    mote.RiseSpeed = Range(0.56f, 0.99f);
                    _nextMote = elapsed + Range(0.5f, 1.5f) / (_tuning.channelMoteRate * activity);
                    age = 0f;
                    emitMote = false;
                }

                var live = age < mote.Lifetime;
                visible |= live;
                var progress = live ? age / mote.Lifetime : 1f;
                var centre = live ? mote.Origin + Vector3.up * (age * mote.RiseSpeed) : Vector3.zero;
                var radius = live ? mote.Radius * Mathf.Lerp(0.8f, 1.14f, progress) : 0f;
                var opacity = Mathf.SmoothStep(0f, 1f, progress * 6f) * (1f - progress) * 0.76f;
                var start = i * MoteVertexCount;
                var color = new Color(0.67f, 0.91f, 1f, opacity);
                var elongation = Vector3.zero;
                if (mote.Dust && live)
                {
                    var travelTime = mote.DustReach / mote.DustSpeed;
                    var movement = Mathf.Clamp01(age / Mathf.Max(0.0001f, travelTime));
                    const float brakeStart = 0.72f;
                    var brake = Mathf.InverseLerp(brakeStart, 1f, movement);
                    var travel = (movement + (1f - brakeStart) * brake * brake * (1f - brake)) * mote.DustReach;
                    var dispersal = Mathf.InverseLerp(travelTime, mote.Lifetime, age);
                    centre = mote.Origin + mote.Drift * travel
                        + Vector3.up * (age * mote.RiseSpeed * (1f - progress * 0.75f));
                    radius = mote.Radius * Mathf.Lerp(1f, 0.65f, dispersal);
                    color = _tuning.dashDustColor;
                    color.a *= Mathf.Clamp01(_tuning.phasePoundDustIntensity * (1f - dispersal) * (1f - dispersal));
                    elongation = (_viewRight * Vector3.Dot(_viewRight, mote.Drift)
                        + _viewUp * Vector3.Dot(_viewUp, mote.Drift)).normalized * mote.DustStretch;
                }
                _moteVertices[start] = centre;
                _moteColors[start] = color;
                if (mote.Dust)
                {
                    var angle = mote.DustRotation + progress * 0.65f;
                    var cosine = Mathf.Cos(angle);
                    var sine = Mathf.Sin(angle);
                    for (var side = 0; side < Boss3DustPuff.CornerCount; side++)
                    {
                        var corner = Boss3DustPuff.GetCorner(Boss3DustPuff.CornerCount - 1 - side);
                        var outline = _viewRight * (corner.x * cosine - corner.y * sine)
                            + _viewUp * (corner.x * sine + corner.y * cosine);
                        _moteVertices[start + side + 1] = centre + radius * (outline
                            + elongation * Vector3.Dot(outline, elongation));
                        _moteColors[start + side + 1] = color;
                    }
                }
                else
                    for (var side = 0; side < MoteSides; side++)
                        _moteVertices[start + side + 1] = centre + _moteOutline[side] * radius;
            }
            _moteRenderer.enabled = visible;
            if (visible)
            {
                _moteMesh.vertices = _moteVertices;
                _moteMesh.colors32 = _moteColors;
                _moteMesh.RecalculateBounds();
            }

        }

        internal void LandingDust(float radius, System.Func<Vector3, float> wallDistance)
        {
            var intensity = _tuning.phasePoundDustIntensity;
            if (_motes == null || radius <= 0f || intensity <= 0f) return;

            for (var i = MoteCount; i < _motes.Length; i++)
            {
                var index = i - MoteCount;
                var front = index < DustFrontCount;
                var bearing = front ? (index + Range(-0.42f, 0.42f)) * (2f * Mathf.PI / DustFrontCount)
                    : Range(0f, 2f * Mathf.PI);
                var outward = new Vector3(Mathf.Cos(bearing), 0f, Mathf.Sin(bearing));
                var reach = Mathf.Min(wallDistance(outward), radius * (front ? Range(0.88f, 1f) : Range(0.36f, 0.82f)));
                var speed = _tuning.phasePoundDustExpansionSpeed * (front ? Range(0.88f, 1.08f) : Range(0.48f, 0.83f));
                _motes[i] = new Mote
                {
                    Origin = Vector3.up * Range(0.07f, 0.14f),
                    Drift = outward,
                    RiseSpeed = front ? Range(0.44f, 1.55f) : Range(0.2f, 0.65f),
                    Lifetime = reach / speed + (front ? Range(0.13f, 0.21f) : Range(0.09f, 0.17f)),
                    Radius = Mathf.Sqrt(intensity) * (front ? Range(0.3f, 0.54f) : Range(0.10f, 0.18f)),
                    DustReach = reach,
                    DustSpeed = speed,
                    DustStretch = front ? Range(0.1f, 0.45f) : Range(0.85f, 1.55f),
                    DustRotation = Range(0f, 2f * Mathf.PI),
                    Dust = true
                };
            }
        }

        internal void Surge(float elapsed, bool overload = false)
        {
            _surgeStrength = overload ? 2.6f : 1f;
            _lastSurge = elapsed;
            if (_tuning.channelArcDensity > 0f)
                for (var i = 0; i < (overload ? 7 : 3); i++) Emit(Discharge.Body, elapsed, true);
            if (_tuning.channelSparkRate > 0f)
                for (var i = 0; i < (overload ? 17 : 6); i++) Emit(Discharge.Spark, elapsed, true, overload);
        }

        private void Emit(Discharge kind, float elapsed, bool surge = false, bool outwardBurst = false)
        {
            for (var i = 0; i < _particles.Length; i++)
            {
                ref var particle = ref _particles[i];
                if (!particle.Line || particle.Duration > 0f && elapsed < particle.StartedAt + particle.Duration) continue;
                var bearing = Range(0f, 2f * Mathf.PI);
                var outward = new Vector3(Mathf.Cos(bearing), 0f, Mathf.Sin(bearing));
                var ground = kind == Discharge.Ground;
                var spark = kind == Discharge.Spark;
                particle.Kind = kind;
                particle.StartedAt = elapsed;
                particle.Duration = spark ? Range(0.15f, 0.36f) : Range(0.044f, 0.13f);
                particle.Origin = _origin + outward * Range(0.18f, ground ? 0.82f : 0.64f)
                    + Vector3.up * (ground ? -0.045f : Range(0.12f, 1.23f));
                var direction = outwardBurst ? outward * 1.35f + Vector3.up * Range(0.05f, 0.9f)
                    : ground ? outward : spark
                    ? outward * Range(0.15f, 0.58f) + Vector3.up * Range(0.65f, 1f)
                    : outward + Vector3.up * Range(-0.48f, 0.78f);
                particle.Direction = direction.normalized * (spark ? Range(0.28f, 0.50f) : Range(0.15f, 0.62f))
                    * (outwardBurst ? 2f : surge ? 1.18f : 1f);
                particle.Bend = Vector3.Cross(direction, Vector3.up) * Range(-0.12f, 0.12f) * (spark ? 0.22f : 1f);
                particle.Width = spark ? Range(0.105f, 0.16f) : Range(0.07f, 0.13f);
                return;
            }
        }

        private float Range(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());

        internal void Clear()
        {
            if (_pivot) _pivot.localPosition = _rest;
            if (_sprite)
            {
                _sprite.GetPropertyBlock(_spriteProperties);
                _spriteProperties.SetFloat(ArmourGlowId, 0f);
                _sprite.SetPropertyBlock(_spriteProperties);
            }
            _pivot = null;
            _sprite = null;
            if (_column) _column.enabled = false;
            if (_moteRenderer) _moteRenderer.enabled = false;
            foreach (var particle in _particles)
                if (particle.Line) particle.Line.enabled = false;
        }

        private void OnDisable() => Clear();

        private void OnDestroy()
        {
            if (_moteMesh) Destroy(_moteMesh);
            if (_columnMesh) Destroy(_columnMesh);
        }
    }
}
