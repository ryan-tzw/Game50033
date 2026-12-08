using UnityEngine;
using UnityEngine.Rendering;

namespace Game50033
{
    // Fire shapes use local XZ coordinates. The outline shader evaluates the same footprint as Contains.
    internal sealed class MafiaFireBoundary
    {
        private static readonly int FootprintId = Shader.PropertyToID("_Footprint");
        private static readonly int BoundaryId = Shader.PropertyToID("_Boundary");
        private static readonly int ArenaId = Shader.PropertyToID("_Arena");
        private static readonly int WaveId = Shader.PropertyToID("_Wave");
        private readonly Mesh _mesh;
        private readonly MeshRenderer _renderer;
        private readonly MaterialPropertyBlock _properties = new();
        private readonly Vector4 _shape;
        private readonly Vector2 _wave;
        private readonly MafiaFireTuning _tuning;
        private readonly Vector4 _arena;
        internal Transform Transform => _renderer.transform;

        // Kind 0 is a disk, 1 an annulus, 2 a tapered lane with an optional bend.
        internal MafiaFireBoundary(MafiaFireTuning tuning, Transform parent, Vector3 position, Quaternion rotation,
            Vector4 arena, int kind, float extent, float innerOrStartWidth = 0f, float endWidth = 0f, Vector2 wave = default)
        {
            _arena = arena;
            _shape = new Vector4(kind, extent, innerOrStartWidth, endWidth);
            _wave = wave;
            _tuning = tuning;
            var go = new GameObject("Fire damage boundary") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(position + Vector3.up * .025f, rotation);

            var halfWidth = kind == 2 ? Mathf.Max(innerOrStartWidth, endWidth) + Mathf.Abs(wave.x) : extent;
            var front = kind == 2 ? 0f : -extent;
            _mesh = new Mesh
            {
                name = "Fire boundary",
                vertices = new[] { new Vector3(-halfWidth,0,front), new Vector3(halfWidth,0,front),
                    new Vector3(-halfWidth,0,extent), new Vector3(halfWidth,0,extent) },
                triangles = new[] { 0, 2, 1, 1, 2, 3 }
            };
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = tuning.boundaryMaterial;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
        }

        internal void Present(float progress, float inner = -1f, bool outlineOnly = false)
        {
            var shape = _shape;
            if (inner >= 0f) shape.z = inner;
            _properties.SetVector(FootprintId, shape);
            _properties.SetVector(WaveId, _wave);
            _properties.SetVector(ArenaId, _arena);
            _properties.SetVector(BoundaryId, new Vector4(_tuning.outlineWidth,
                progress >= 0f ? .28f : _tuning.activeFill, progress, outlineOnly ? 1f : 0f));
            _renderer.SetPropertyBlock(_properties);
        }

        internal static float LaneCenter(float progress, Vector2 wave) => Mathf.Sin(progress * wave.y * Mathf.PI) * wave.x;

        internal bool ContainsLane(Vector3 point)
        {
            var local = Transform.InverseTransformPoint(point);
            if (local.z < 0f || local.z > _shape.y) return false;
            var progress = local.z / _shape.y;
            return Mathf.Abs(local.x - LaneCenter(progress, _wave)) <= Mathf.Lerp(_shape.z, _shape.w, progress);
        }

        internal void Remove()
        {
            if (_renderer)
            {
                _renderer.enabled = false;
                Object.Destroy(_renderer.gameObject);
            }
            Object.Destroy(_mesh);
        }
    }
}
