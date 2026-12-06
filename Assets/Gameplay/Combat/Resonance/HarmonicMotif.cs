namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Rendering;

    // four point energy mould shared by every RES and REV
    // decorative effects for polsih
    public sealed class HarmonicMotif : MonoBehaviour
    {
        private Mesh _mesh;
        private MeshRenderer _fill;
        private LineRenderer _rim;
        private readonly Vector3[] _points = new Vector3[8];
        private readonly Color[] _colors = new Color[9];
        private ResonanceVisualTuning _tuning;
        private float _size;
        internal static HarmonicMotif Create(Transform parent, ResonanceVisualTuning tuning, float size)
        {
            var go = new GameObject("Harmonic energy") { layer = tuning.Layer };
            go.transform.SetParent(parent, false);
            var motif = go.AddComponent<HarmonicMotif>();
            motif._tuning = tuning;
            motif._size = size;
            motif.Build();
            return motif;
        }
        private void Build()
        {
            var vertices = new Vector3[9];
            var triangles = new int[24];
            for (var i = 0; i < 8; i++)
            {
                var angle = i * Mathf.PI / 4f;
                var radius = i % 2 == 0 ? 0.5f : 0.14f;
                _points[i] = new Vector3(Mathf.Sin(angle) * radius * 0.8f, Mathf.Cos(angle) * radius, 0f);
                vertices[i + 1] = _points[i];
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = (i + 1) % 8 + 1;
            }
            _mesh = new Mesh { name = "Harmonic star fill" };
            _mesh.vertices = vertices;
            _mesh.triangles = triangles;
            _mesh.uv = new Vector2[9];
            _mesh.colors = _colors;
            _mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _fill = gameObject.AddComponent<MeshRenderer>();
            _fill.sharedMaterial = _tuning.rendering.material;
            _fill.shadowCastingMode = ShadowCastingMode.Off;
            _fill.receiveShadows = false;
            _fill.sortingOrder = _tuning.rendering.sortingOrder + 5;
            var block = new MaterialPropertyBlock();
            block.SetTexture("_MainTex", Texture2D.whiteTexture);
            block.SetColor("_RendererColor", Color.white);
            _fill.SetPropertyBlock(block);
            _rim = gameObject.AddComponent<LineRenderer>();
            _rim.sharedMaterial = _tuning.rendering.material;
            _rim.useWorldSpace = false;
            _rim.loop = true;
            _rim.positionCount = 8;
            _rim.SetPositions(_points);
            _rim.widthMultiplier = _tuning.motif.lineWidth;
            _rim.shadowCastingMode = ShadowCastingMode.Off;
            _rim.receiveShadows = false;
            _rim.sortingOrder = _fill.sortingOrder + 1;
            Set(0f, _tuning.colors.rev, 1f);
        }
        internal void Set(float fill, Color color, float opacity, float scale = 1f)
        {
            var worldSize = _size * scale;
            var inherited = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(worldSize / Mathf.Max(0.0001f, Mathf.Abs(inherited.x)),
                worldSize / Mathf.Max(0.0001f, Mathf.Abs(inherited.y)), worldSize / Mathf.Max(0.0001f, Mathf.Abs(inherited.z)));
            if (Camera.main != null) transform.rotation = Camera.main.transform.rotation;
            color.a = opacity;
            _rim.startColor = _rim.endColor = color;
            _fill.enabled = fill > 0f;
            // fills bottom to top instead of thickening the edge
            for (var i = 0; i < _colors.Length; i++)
            {
                var height = i == 0 ? 0.5f : _points[i - 1].y + 0.5f;
                var c = color;
                c.a *= Mathf.Clamp01((fill - height) * 6f + 1f);
                _colors[i] = c;
            }
            _mesh.colors = _colors;
        }
        private void OnDestroy() { if (_mesh != null) Destroy(_mesh); }
    }
}
