using UnityEngine;
using UnityEngine.Rendering;

namespace Game50033
{
    internal sealed class MafiaMolotovVisual : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int SpriteRotationId = Shader.PropertyToID("_SpriteRotation");

        private struct Shard
        {
            internal Vector3 Direction;
            internal float Speed, AirTime, Lift, Size, Angle, Spin, Skew, Shade;
        }

        private MafiaFireTuning _tuning;
        private Camera _camera;
        private Vector3 _start, _landing;
        private float _apex, _riseRoot, _arcSpan;
        private float _spinDirection;
        private SpriteRenderer _bottle;
        private TrailRenderer _trail;
        private Transform _groundArt;
        private MeshRenderer _renderer;
        private MaterialPropertyBlock _properties;
        private MaterialPropertyBlock _bottleProperties;
        private Mesh _mesh;
        private Shard[] _shards;
        private Vector3[] _vertices;
        private Color[] _colors;
        private float _impactAt;

        internal void Initialize(MafiaFireTuning tuning, Vector3 start, Vector3 landing)
        {
            _tuning = tuning;
            _camera = Camera.main;
            _start = start;
            _landing = landing;
            var screenRight = _camera ? _camera.transform.right : Vector3.right;
            _spinDirection = Vector3.Dot(landing - start, screenRight) > 0f ? -1f : 1f;
            _apex = Mathf.Max(tuning.flightApex, start.y - landing.y);
            _riseRoot = Mathf.Sqrt(_apex - (start.y - landing.y));
            _arcSpan = _riseRoot + Mathf.Sqrt(_apex);

            var bottle = new GameObject("Bottle") { layer = LayerMask.NameToLayer("SpriteVisual") };
            bottle.transform.SetParent(transform, false);
            _bottle = bottle.AddComponent<SpriteRenderer>();
            _bottle.sprite = tuning.bottle;
            _bottle.sharedMaterial = tuning.bottleMaterial;
            _bottle.shadowCastingMode = ShadowCastingMode.Off;
            _bottleProperties = new MaterialPropertyBlock();

            if (tuning.molotovVisualMaterial && tuning.molotovTrailSeconds > 0f)
            {
                var trail = new GameObject("Flame trail") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
                trail.transform.SetParent(bottle.transform, false);
                trail.transform.localPosition = Vector3.up * (tuning.bottle ? tuning.bottle.bounds.extents.y : .15f);
                _trail = trail.AddComponent<TrailRenderer>();
                _trail.sharedMaterial = tuning.molotovVisualMaterial;
                _trail.time = tuning.molotovTrailSeconds;
                _trail.startWidth = tuning.molotovTrailWidth;
                _trail.endWidth = 0f;
                _trail.startColor = new Color(1f, .55f, .2f, .8f);
                _trail.endColor = new Color(1f, .12f, .035f, 0f);
                _trail.minVertexDistance = .035f;
                _trail.shadowCastingMode = ShadowCastingMode.Off;
                _trail.receiveShadows = false;
            }

            if (tuning.molotovVisualMaterial)
            {
                var art = new GameObject("Shadow and shards") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
                _groundArt = art.transform;
                _groundArt.SetParent(transform, false);
                _renderer = art.AddComponent<MeshRenderer>();
                _renderer.sharedMaterial = tuning.molotovVisualMaterial;
                _renderer.shadowCastingMode = ShadowCastingMode.Off;
                _renderer.receiveShadows = false;
                _mesh = new Mesh { name = "Molotov shadow and shards" };
                _mesh.MarkDynamic();
                art.AddComponent<MeshFilter>().sharedMesh = _mesh;
                _properties = new MaterialPropertyBlock();
                BuildShadow();
            }

            PresentFlight(0f);
            if (_trail) _trail.Clear();
        }

        internal void PresentFlight(float timeFraction)
        {
            var u = FlightProgress(timeFraction, _tuning.apexDriftFraction, _tuning.apexSpeedFraction);
            var ground = Vector3.Lerp(_start, _landing, u);
            ground.y = _landing.y;
            var parabola = _arcSpan * u - _riseRoot;
            var height = Mathf.Max(0f, _apex - parabola * parabola);
            var facing = _camera ? _camera.transform.rotation : Quaternion.identity;
            var spin = timeFraction * 360f * _tuning.flightRevolutions * _spinDirection;
            _bottle.transform.SetPositionAndRotation(ground + Vector3.up * height,
                facing * Quaternion.AngleAxis(spin, Vector3.forward));
            // the sprite shader builds the visible billboard independently of the depth mesh.
            _bottleProperties.SetFloat(SpriteRotationId, spin);
            _bottle.SetPropertyBlock(_bottleProperties);

            if (!_groundArt) return;
            var high = _apex > 0f ? height / _apex : 0f;
            _groundArt.position = ground + Vector3.up * .035f;
            _groundArt.localScale = Vector3.one * (_tuning.molotovShadowRadius * Mathf.Lerp(1f, 1.35f, high));
            _properties.SetColor(ColorId, new Color(0f, 0f, 0f, _tuning.molotovShadowOpacity * Mathf.Lerp(1f, .55f, high)));
            _renderer.SetPropertyBlock(_properties);
        }

        internal static float FlightProgress(float timeFraction, float drift, float slow)
        {
            // integrate the smoothstep speed ramps so both joins keep continuous velocity and acceleration
            var t = Mathf.Clamp01(timeFraction);
            drift = Mathf.Clamp(drift, 0f, .95f);
            slow = Mathf.Clamp(slow, .01f, 1f);
            var ramp = (1f - drift) * .5f;
            var rampDistance = ramp * (1f + slow) * .5f;
            var totalDistance = 2f * rampDistance + drift * slow;
            if (t >= 1f - ramp)
                return 1f - LaunchDistance((1f - t) / ramp, ramp, slow) / totalDistance;
            if (t <= ramp)
                return LaunchDistance(t / ramp, ramp, slow) / totalDistance;
            return (rampDistance + (t - ramp) * slow) / totalDistance;
        }

        private static float LaunchDistance(float q, float ramp, float slow) =>
            ramp * (q - (1f - slow) * q * q * q * (1f - .5f * q));

        private void BuildShadow()
        {
            const int sides = 16;
            var vertices = new Vector3[sides + 1];
            var colors = new Color[sides + 1];
            var indices = new int[sides * 3];
            colors[0] = Color.white;
            for (var i = 0; i < sides; i++)
            {
                var angle = i * 2f * Mathf.PI / sides;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                colors[i + 1] = new Color(1f, 1f, 1f, 0f);
                indices[i * 3 + 1] = (i + 1) % sides + 1;
                indices[i * 3 + 2] = i + 1;
            }
            _mesh.vertices = vertices;
            _mesh.colors = colors;
            _mesh.triangles = indices;
        }

        internal void Shatter()
        {
            PresentFlight(1f);
            _bottle.enabled = false;
            if (_trail) _trail.emitting = false;
            var count = Mathf.Clamp(_tuning.molotovShardCount, 0, 64);
            if (!_groundArt || count == 0)
            {
                if (_renderer) _renderer.enabled = false;
                Destroy(gameObject, _trail ? _trail.time : 0f);
                return;
            }

            _groundArt.SetPositionAndRotation(_landing, Quaternion.identity);
            _groundArt.localScale = Vector3.one;
            _renderer.SetPropertyBlock(null);
            _shards = new Shard[count];
            _vertices = new Vector3[count * 4];
            _colors = new Color[_vertices.Length];
            var triangles = new int[count * 6];
            var random = new System.Random(GetInstanceID());
            for (var i = 0; i < count; i++)
            {
                var angle = (i + (float)random.NextDouble()) * 2f * Mathf.PI / count;
                _shards[i] = new Shard
                {
                    Direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)),
                    Speed = Mathf.Lerp(3.3f, 6.4f, (float)random.NextDouble()) * _tuning.molotovShardTravel,
                    AirTime = Mathf.Lerp(.23f, .37f, (float)random.NextDouble()),
                    Lift = Mathf.Lerp(.55f, 1.05f, (float)random.NextDouble()),
                    Size = _tuning.molotovShardSize * Mathf.Lerp(.55f, 1.35f, (float)random.NextDouble()),
                    Angle = angle * Mathf.Rad2Deg,
                    Spin = Mathf.Lerp(-750f, 750f, (float)random.NextDouble()),
                    Skew = Mathf.Lerp(.15f, .65f, (float)random.NextDouble()),
                    Shade = Mathf.Lerp(.65f, 1.35f, (float)random.NextDouble())
                };

                var v = i * 4;
                var j = i * 6;
                triangles[j] = triangles[j + 3] = v;
                triangles[j + 1] = triangles[j + 5] = v + 2;
                triangles[j + 2] = v + 1;
                triangles[j + 4] = v + 3;
            }

            _mesh.Clear();
            _impactAt = Time.time;
            Update();
            _mesh.SetTriangles(triangles, 0);
            Destroy(gameObject, Mathf.Max(_tuning.molotovShardSeconds, _trail ? _trail.time : 0f));
        }

        private void Update()
        {
            if (_shards == null) return;
            var age = Time.time - _impactAt;
            var fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(
                _tuning.molotovShardSeconds * .35f, _tuning.molotovShardSeconds, age));
            var face = _camera ? _camera.transform.rotation : Quaternion.identity;
            var travel = (1f - Mathf.Exp(-3f * age)) / 3f;
            var tint = QualitySettings.activeColorSpace == ColorSpace.Linear
                ? _tuning.molotovShardColor.linear : _tuning.molotovShardColor;
            for (var i = 0; i < _shards.Length; i++)
            {
                var shard = _shards[i];
                var firstArc = age < shard.AirTime;
                var lift = shard.Lift * (firstArc ? 1f : .2f);
                var arcTime = firstArc ? age / shard.AirTime
                    : Mathf.Clamp01((age - shard.AirTime) / (.55f * shard.AirTime));
                var height = lift * 4f * arcTime * (1f - arcTime);
                var centre = shard.Direction * (shard.Speed * travel) + Vector3.up * (.06f + height);
                var rotation = face * Quaternion.AngleAxis(shard.Angle + shard.Spin * age, Vector3.forward);
                var x = rotation * Vector3.right * shard.Size;
                var y = rotation * Vector3.up * shard.Size;
                var v = i * 4;
                _vertices[v] = centre - x * .47f - y * .30f;
                _vertices[v + 1] = centre + x * .4f - y * .25f;
                _vertices[v + 2] = centre + x * .17f + y * .7f;
                _vertices[v + 3] = centre - x * shard.Skew + y * .12f;
                var color = tint * shard.Shade;
                color.a = tint.a * fade;
                _colors[v] = _colors[v + 1] = _colors[v + 2] = color;
                _colors[v + 3] = new Color(color.r * .65f, color.g * .65f, color.b * .65f, color.a);
            }

            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.RecalculateBounds();
        }

        private void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
        }
    }
}
