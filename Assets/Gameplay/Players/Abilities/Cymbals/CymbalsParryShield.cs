namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;

    // presentation only: the parry shield, a curved wall of hex cells standing on the shield arc.
    // It grows from the middle outwards when the parry starts, ripples where something is blocked and
    // shatters when the parry drops. What the shield blocks is decided by CymbalsAbilities; this cannot block anything.
    [DisallowMultipleComponent]
    public sealed class CymbalsParryShield : MonoBehaviour
    {
        private const int MaxRipples = 8;

        private static readonly int HotColorId = Shader.PropertyToID("_HotColor");
        private static readonly int LightColorId = Shader.PropertyToID("_LightColor");
        private static readonly int BodyColorId = Shader.PropertyToID("_BodyColor");
        private static readonly int FillAlphaId = Shader.PropertyToID("_FillAlpha");
        private static readonly int RimAlphaId = Shader.PropertyToID("_RimAlpha");
        private static readonly int RimWidthId = Shader.PropertyToID("_RimWidth");
        private static readonly int AppearId = Shader.PropertyToID("_Appear");
        private static readonly int AppearSoftnessId = Shader.PropertyToID("_AppearSoftness");
        private static readonly int ShatterId = Shader.PropertyToID("_Shatter");
        private static readonly int ShatterDistanceId = Shader.PropertyToID("_ShatterDistance");
        private static readonly int ShatterFallId = Shader.PropertyToID("_ShatterFall");
        private static readonly int ShimmerRateId = Shader.PropertyToID("_ShimmerRate");
        private static readonly int ShimmerAmountId = Shader.PropertyToID("_ShimmerAmount");
        private static readonly int RippleSpeedId = Shader.PropertyToID("_RippleSpeed");
        private static readonly int RippleWidthId = Shader.PropertyToID("_RippleWidth");
        private static readonly int RippleLifeId = Shader.PropertyToID("_RippleLife");
        private static readonly int RippleBulgeId = Shader.PropertyToID("_RippleBulge");
        private static readonly int HeightId = Shader.PropertyToID("_Height");
        private static readonly int RipplesId = Shader.PropertyToID("_Ripples");

        [SerializeField] private CymbalsTuning tuning;

        private GameObject _wall;
        private MeshRenderer _renderer;
        private Mesh _mesh;
        private Material _material;
        private (float range, float angle, float height, float lean, float size, float gap) _built;
        private Vector3 _direction = Vector3.forward;
        private float _startedAt = float.NegativeInfinity;
        private float _endedAt = float.PositiveInfinity;
        private bool _active;
        private readonly Vector4[] _ripples = new Vector4[MaxRipples];
        private readonly float[] _rippleAt = new float[MaxRipples];
        private int _nextRipple;

        private void OnEnable()
        {
            if (tuning == null)
            {
                Debug.LogError("CymbalsParryShield requires a CymbalsTuning asset.", this);
                enabled = false;
            }
        }

        public void Begin()
        {
            if (!enabled) return;
            EnsureWall();
            _startedAt = Time.time;
            _endedAt = float.PositiveInfinity;
            _active = true;
            for (var i = 0; i < MaxRipples; i++) _rippleAt[i] = float.NegativeInfinity;
            Follow();
        }

        public void SetDirection(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f) _direction = direction.normalized;
        }

        // the shield stays where it was when the parry drops, so the cells fall from there.
        public void End()
        {
            if (_active) _endedAt = Time.time;
            _active = false;
        }

        public void Ripple(Vector3 point)
        {
            if (!_active || _wall == null) return;
            var parry = tuning.parry;
            var local = Quaternion.Inverse(_wall.transform.rotation) * (point - _wall.transform.position);
            var along = Mathf.Atan2(local.x, local.z) * parry.range;
            var height = Mathf.Clamp(local.y, 0f, parry.shield.height);
            var i = _nextRipple;
            _nextRipple = (_nextRipple + 1) % MaxRipples;
            _ripples[i] = new Vector4(along, height, 0f, 1f);
            _rippleAt[i] = Time.time;
        }

        private void EnsureWall()
        {
            if (_wall != null) return;
            var layer = LayerMask.NameToLayer("PixelWorldVFX");
            _wall = new GameObject("Parry shield") { layer = layer < 0 ? 0 : layer };
            _wall.transform.SetParent(transform, false);
            _mesh = new Mesh { name = "Parry shield cells" };
            _wall.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = _wall.AddComponent<MeshRenderer>();
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.enabled = false;
            var look = tuning.parry.shield;
            if (look.material != null)
            {
                _material = new Material(look.material) { name = look.material.name + " (player)" };
                _renderer.sharedMaterial = _material;
            }
        }

        private void Follow()
        {
            _wall.transform.SetPositionAndRotation(transform.position, Quaternion.LookRotation(_direction, Vector3.up));
        }

        private void LateUpdate()
        {
            if (_wall == null || float.IsNegativeInfinity(_startedAt)) return;
            var parry = tuning.parry;
            var look = parry.shield;
            var now = Time.time;
            var shatter = _active ? 0f : (now - _endedAt) / look.shatterTime;
            if (shatter >= 1f || _material == null)
            {
                _renderer.enabled = false;
                return;
            }

            RebuildIfChanged(parry.range, parry.coneAngle, look.height, look.lean, look.cellSize, look.cellGap);
            if (_active) Follow();
            _renderer.enabled = true;

            var halfArc = parry.range * parry.coneAngle * 0.5f * Mathf.Deg2Rad;
            var grow = Mathf.Clamp01((now - _startedAt) / look.appearTime);
            for (var i = 0; i < MaxRipples; i++)
            {
                var age = now - _rippleAt[i];
                _ripples[i].z = age;
                _ripples[i].w = age < look.rippleLife ? 1f : 0f;
            }

            var palette = tuning.palette;
            _material.SetColor(HotColorId, palette.hot);
            _material.SetColor(LightColorId, palette.light);
            _material.SetColor(BodyColorId, palette.body);
            _material.SetFloat(FillAlphaId, look.fillOpacity);
            _material.SetFloat(RimAlphaId, look.rimOpacity);
            _material.SetFloat(RimWidthId, look.rimWidth);
            _material.SetFloat(AppearId, grow * (halfArc + look.appearSoftness));
            _material.SetFloat(AppearSoftnessId, look.appearSoftness);
            _material.SetFloat(ShatterId, Mathf.Clamp01(shatter));
            _material.SetFloat(ShatterDistanceId, look.shatterDistance);
            _material.SetFloat(ShatterFallId, look.shatterFall);
            _material.SetFloat(ShimmerRateId, look.shimmerRate);
            _material.SetFloat(ShimmerAmountId, look.shimmerAmount);
            _material.SetFloat(RippleSpeedId, look.rippleSpeed);
            _material.SetFloat(RippleWidthId, look.rippleWidth);
            _material.SetFloat(RippleLifeId, look.rippleLife);
            _material.SetFloat(RippleBulgeId, look.rippleBulge);
            _material.SetFloat(HeightId, look.height);
            _material.SetVectorArray(RipplesId, _ripples);
        }

        // one small hexagon per cell (a centre and six corners), bent onto the arc. Cells are separate so each can
        // grow, bulge and fly off on its own; the shader moves them using the cell centre stored with every vertex.
        private void RebuildIfChanged(float range, float angle, float height, float lean, float size, float gap)
        {
            var key = (range, angle, height, lean, size, gap);
            var inward = Mathf.Tan(lean * Mathf.Deg2Rad);
            if (_built == key && _mesh.vertexCount > 0) return;
            _built = key;

            var halfArc = range * angle * 0.5f * Mathf.Deg2Rad;
            var columnStep = Mathf.Sqrt(3f) * size;
            var rowStep = 1.5f * size;
            var corner = size * (1f - gap);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var cells = new List<Vector4>();
            var centres = new List<Vector4>();
            var triangles = new List<int>();
            var random = new System.Random(7);

            var rows = Mathf.Max(1, Mathf.FloorToInt((height - size * 0.5f) / rowStep) + 1);
            var columns = Mathf.CeilToInt(halfArc / columnStep) + 1;
            for (var row = 0; row < rows; row++)
            {
                var v = size * 0.5f + row * rowStep;
                var shift = (row & 1) == 0 ? 0f : columnStep * 0.5f;
                for (var column = -columns; column <= columns; column++)
                {
                    var u = column * columnStep + shift;
                    if (Mathf.Abs(u) > halfArc - size * 0.4f) continue;

                    var centre = OnArc(u, v, range, inward);
                    var normal = Outward(u, range);
                    var seed = (float)random.NextDouble();
                    var cell = new Vector4(u, v, seed, 0f);
                    var first = vertices.Count;
                    AddVertex(centre, 0f);
                    for (var k = 0; k < 6; k++)
                    {
                        var a = (60f * k + 30f) * Mathf.Deg2Rad;
                        AddVertex(OnArc(u + Mathf.Cos(a) * corner, v + Mathf.Sin(a) * corner, range, inward), 1f);
                    }
                    for (var k = 0; k < 6; k++)
                    {
                        triangles.Add(first);
                        triangles.Add(first + 1 + k);
                        triangles.Add(first + 1 + (k + 1) % 6);
                    }

                    void AddVertex(Vector3 position, float rim)
                    {
                        vertices.Add(position);
                        normals.Add(normal);
                        colors.Add(new Color(rim, 0f, 0f, 1f));
                        cells.Add(cell);
                        centres.Add(centre);
                    }
                }
            }

            _mesh.Clear();
            _mesh.indexFormat = vertices.Count > 65000
                ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            _mesh.SetVertices(vertices);
            _mesh.SetNormals(normals);
            _mesh.SetColors(colors);
            _mesh.SetUVs(0, cells);
            _mesh.SetUVs(1, centres);
            _mesh.SetTriangles(triangles, 0);
            // cells move in the shader (bulge, shatter), so pad the bounds to keep them from being culled.
            var bounds = _mesh.bounds;
            bounds.Expand(2f);
            _mesh.bounds = bounds;
        }

        // a point on the wall: along the base arc, then up the wall, which leans in by `inward` metres per metre.
        private static Vector3 OnArc(float along, float height, float range, float inward)
        {
            var a = along / range;
            var radius = Mathf.Max(0.05f, range - height * inward);
            return new Vector3(Mathf.Sin(a) * radius, height, Mathf.Cos(a) * radius);
        }

        private static Vector3 Outward(float along, float range)
        {
            var a = along / range;
            return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
        }

        private void OnDisable()
        {
            _active = false;
            _startedAt = float.NegativeInfinity;
            _endedAt = float.PositiveInfinity;
            if (_renderer != null) _renderer.enabled = false;
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
