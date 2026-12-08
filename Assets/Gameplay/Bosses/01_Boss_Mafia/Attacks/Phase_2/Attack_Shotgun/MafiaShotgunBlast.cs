using UnityEngine;
using UnityEngine.Rendering;

namespace Game50033
{
    internal sealed class MafiaShotgunBlast : MonoBehaviour
    {
        private struct Pellet
        {
            public Vector3 Direction;
            public float Speed, Delay, Length, Width;
        }

        private struct Puff
        {
            public Vector3 Direction;
            public float Reach, Life, Size, Seed;
        }

        private ConeTelegraph.Footprint _cone;
        private MafiaShotgunTuning _tuning;
        private Pellet[] _pellets;
        private Puff[] _puffs;
        private float _releasedAt, _duration;
        private Camera _camera;
        private Transform _bossVisual;
        private Vector3 _recoilOffset, _lastVisualPosition;
        private Mesh _mesh;
        private Vector3[] _vertices;
        private Vector2[] _uv, _shapes;
        private Color[] _colors;
        private int[] _indices;
        private int _quadCount;

        internal void Begin(ConeTelegraph.Footprint cone, MafiaShotgunTuning tuning, SpriteRenderer bossSprite)
        {
            _cone = cone;
            _tuning = tuning;
            _camera = Camera.main;
            _bossVisual = bossSprite ? bossSprite.transform : null;
            _releasedAt = Time.time;
            _duration = Mathf.Max(tuning.blastTravel + .12f, Mathf.Max(tuning.flashDuration, tuning.recoilDuration));
            transform.SetPositionAndRotation(cone.Origin, Quaternion.identity);

            var random = new System.Random(GetInstanceID());
            float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
            _pellets = new Pellet[Mathf.Clamp(tuning.pelletCount, 1, 64)];
            for (var i = 0; i < _pellets.Length; i++)
            {
                var spread = (i + Range(.18f, .82f)) / _pellets.Length * 2f - 1f;
                _pellets[i] = new Pellet
                {
                    Direction = Quaternion.AngleAxis(spread * cone.HalfAngle * Mathf.Rad2Deg, Vector3.up) * cone.Forward,
                    Speed = Range(1f - tuning.speedVariation, 1f + tuning.speedVariation),
                    Delay = Range(0f, Mathf.Min(.021f, tuning.blastTravel * .2f)),
                    Length = tuning.tracerLength * Range(.64f, 1.18f),
                    Width = tuning.tracerWidth * Range(.72f, 1.15f)
                };
            }

            _puffs = new Puff[Mathf.Clamp(tuning.smokePuffs, 0, 24)];
            var minLife = Mathf.Max(.05f, Mathf.Min(tuning.smokeLifetime.x, tuning.smokeLifetime.y));
            var maxLife = Mathf.Max(minLife, Mathf.Max(tuning.smokeLifetime.x, tuning.smokeLifetime.y));
            for (var i = 0; i < _puffs.Length; i++)
            {
                var life = Range(minLife, maxLife);
                _duration = Mathf.Max(_duration, life);
                _puffs[i] = new Puff
                {
                    Direction = Quaternion.AngleAxis(Range(-1f, 1f) * cone.HalfAngle * Mathf.Rad2Deg, Vector3.up) * cone.Forward,
                    Reach = Range(.12f, .46f) * cone.Radius,
                    Life = life,
                    Size = Range(.12f, .30f),
                    Seed = Range(0f, 100f)
                };
            }

            var capacity = _pellets.Length + _puffs.Length + 2;
            _vertices = new Vector3[capacity * 4];
            _uv = new Vector2[_vertices.Length];
            _shapes = new Vector2[_vertices.Length];
            _colors = new Color[_vertices.Length];
            _indices = new int[capacity * 6];
            for (var i = 0; i < capacity; i++)
            {
                var v = i * 4;
                var t = i * 6;
                _uv[v] = Vector2.zero;
                _uv[v + 1] = Vector2.up;
                _uv[v + 2] = Vector2.right;
                _uv[v + 3] = Vector2.one;
                _indices[t] = v;
                _indices[t + 1] = v + 1;
                _indices[t + 2] = v + 2;
                _indices[t + 3] = v + 2;
                _indices[t + 4] = v + 1;
                _indices[t + 5] = v + 3;
            }

            _mesh = new Mesh { name = "Batched shotgun discharge" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = tuning.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var texture = tuning.pellet.texture;
            var rect = tuning.pellet.rect;
            // use the visible centre of the existing pellet instead of its transparent atlas padding.
            var inset = rect.size * .20f;
            var properties = new MaterialPropertyBlock();
            properties.SetTexture("_PelletMap", texture);
            properties.SetVector("_PelletUv", new Vector4((rect.xMin + inset.x) / texture.width,
                (rect.yMin + inset.y) / texture.height, (rect.xMax - inset.x) / texture.width,
                (rect.yMax - inset.y) / texture.height));
            renderer.SetPropertyBlock(properties);
            Present(0f);
        }

        private void LateUpdate()
        {
            var age = Time.time - _releasedAt;
            if (age >= _duration)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            Present(age);
        }

        private void Present(float age)
        {
            RestoreRecoil();
            if (_bossVisual && age < _tuning.recoilDuration)
            {
                var kick = 1f - Mathf.Clamp01(age / _tuning.recoilDuration);
                var world = -_cone.Forward * (_tuning.recoilDistance * kick * kick);
                _recoilOffset = _bossVisual.parent ? _bossVisual.parent.InverseTransformVector(world) : world;
                _lastVisualPosition = _bossVisual.localPosition + _recoilOffset;
                _bossVisual.localPosition = _lastVisualPosition;
            }

            _quadCount = 0;
            var forward = _cone.Forward;
            var side = Vector3.Cross(Vector3.up, forward);
            var rise = Vector3.up * _tuning.muzzleHeight;
            var muzzleDistance = Mathf.Min(_cone.Radius, _tuning.muzzleDistance);
            var muzzle = forward * muzzleDistance + rise;
            var view = _camera ? _camera.transform.forward : Vector3.down;
            var cameraRight = _camera ? _camera.transform.right : Vector3.right;
            var cameraUp = _camera ? _camera.transform.up : Vector3.forward;

            var waveLength = _tuning.blastTravel + .09f;
            if (age < waveLength)
            {
                var radius = _cone.Radius * Mathf.Lerp(.13f, 1f, Mathf.Clamp01(age / _tuning.blastTravel));
                var fade = 1f - Mathf.Clamp01(age / waveLength);
                Quad(Vector3.up * .04f, side * radius, forward * radius, 0f, _cone.HalfAngle,
                    _tuning.blastOpacity * fade);
            }

            foreach (var puff in _puffs)
            {
                if (age >= puff.Life) continue;
                var t = age / puff.Life;
                var extent = puff.Size * Mathf.Lerp(.65f, 1.8f, t);
                var centre = puff.Direction * (muzzleDistance + puff.Reach * Mathf.SmoothStep(.12f, 1f, t))
                    + Vector3.up * (_tuning.muzzleHeight + .20f * t);
                Quad(centre, cameraRight * extent, cameraUp * extent, 2f, puff.Seed,
                    _tuning.smokeOpacity * Mathf.Sin(t * Mathf.PI));
            }

            foreach (var pellet in _pellets)
            {
                var elapsed = age - pellet.Delay;
                if (elapsed < 0f) continue;
                var progress = elapsed * pellet.Speed / _tuning.blastTravel;
                if (progress >= 1f) continue;
                var head = Mathf.Lerp(muzzleDistance, _cone.Radius, progress);
                var tail = Mathf.Max(muzzleDistance, head - pellet.Length);
                if (head - tail < .004f) continue;
                var length = pellet.Direction * (head - tail) * .5f;
                var cross = Vector3.Cross(view, pellet.Direction).normalized * pellet.Width;
                var endFade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.66f, 1f, progress));
                Quad(pellet.Direction * ((head + tail) * .5f) + rise, length, cross, 1f, 0f, endFade);
            }

            if (age < _tuning.flashDuration)
            {
                var fade = 1f - age / _tuning.flashDuration;
                var projected = Vector3.ProjectOnPlane(forward, view).normalized;
                var up = Vector3.Cross(view, projected);
                var size = _tuning.flashSize * Mathf.Lerp(.54f, 1f, fade);
                Quad(muzzle + forward * size * .24f, projected * size, up * size * .55f,
                    3f, 0f, fade);
            }

            var vertices = _quadCount * 4;
            const MeshUpdateFlags flags = MeshUpdateFlags.DontRecalculateBounds;
            _mesh.SetVertices(_vertices, 0, vertices, flags);
            _mesh.SetUVs(0, _uv, 0, vertices, flags);
            _mesh.SetUVs(1, _shapes, 0, vertices, flags);
            _mesh.SetColors(_colors, 0, vertices, flags);
            _mesh.SetIndices(_indices, 0, _quadCount * 6, MeshTopology.Triangles, 0, false);
            var horizontal = (_cone.Radius + _tuning.flashSize + 1f) * 2f;
            _mesh.bounds = new Bounds(Vector3.up * _tuning.muzzleHeight, new Vector3(horizontal, 4f, horizontal));
        }

        private void Quad(Vector3 centre, Vector3 a, Vector3 b, float style, float parameter, float opacity)
        {
            var v = _quadCount++ * 4;
            _vertices[v] = centre - a - b;
            _vertices[v + 1] = centre - a + b;
            _vertices[v + 2] = centre + a - b;
            _vertices[v + 3] = centre + a + b;
            for (var i = v; i < v + 4; i++)
            {
                _shapes[i] = new Vector2(style, parameter);
                _colors[i] = new Color(1f, 1f, 1f, opacity);
            }
        }

        private void RestoreRecoil()
        {
            if (_bossVisual && (_bossVisual.localPosition - _lastVisualPosition).sqrMagnitude < .000001f)
                _bossVisual.localPosition -= _recoilOffset;
            _recoilOffset = Vector3.zero;
        }

        private void OnDisable() => RestoreRecoil();

        private void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
        }
    }
}
