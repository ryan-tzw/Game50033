namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Rendering;

    internal sealed class Boss3DashVFX : MonoBehaviour
    {
        private const int FragmentCount = 18;

        private struct Fragment
        {
            public Vector3 Origin;
            public Vector3 Drift;
            public float Size;
            public float End;
        }

        private readonly Fragment[] _fragments = new Fragment[FragmentCount];
        private readonly Vector3[] _vertices = new Vector3[FragmentCount * 4];
        private readonly Color32[] _colors = new Color32[FragmentCount * 4];
        private Mesh _mesh;
        private Color _dustColor;
        private Vector3 _forward;
        private Vector3 _side;
        private float _breakupAt;
        private float _dustDuration;

        internal void Play(Vector3 start, Vector3 end, float groundY, Boss3Tuning tuning, float concealment)
        {
            start.y = end.y = groundY;
            transform.position = start;
            _forward = (end - start).normalized;
            _side = Vector3.Cross(Vector3.up, _forward);
            _dustColor = tuning.dashDustColor;
            _breakupAt = Time.time + concealment;
            _dustDuration = Mathf.Max(0.01f, tuning.dashDustDuration);
            var width = Mathf.Max(0.01f, tuning.dashDustWidth);
            var distance = Vector3.Distance(start, end);

            _mesh = new Mesh { name = "Boss 3 Dash Dust" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = tuning.dashDustMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            // a narrow ground streak opens into a jagged dust crest at the destination.
            var outline = new[]
            {
                new Vector3(0f, 0f, -0.03f), new Vector3(0.32f, 0f, -0.10f),
                new Vector3(0.57f, 0f, -0.22f), new Vector3(0.78f, 0f, -0.47f),
                new Vector3(0.91f, 0f, -0.84f), new Vector3(1f, 0f, -0.44f),
                new Vector3(1f, 0f, 0.38f), new Vector3(0.94f, 0f, 0.70f),
                new Vector3(0.77f, 0f, 0.41f), new Vector3(0.53f, 0f, 0.24f),
                new Vector3(0.26f, 0f, 0.10f), new Vector3(0f, 0f, 0.04f)
            };
            var smear = new Vector3[outline.Length + 3];
            var colors = new Color32[smear.Length];
            var triangles = new int[(outline.Length - 2) * 3 + 9];
            for (var i = 0; i < outline.Length; i++)
            {
                var vertex = outline[i];
                smear[i] = _forward * (vertex.x * distance) + _side * (vertex.z * width);
                colors[i] = _dustColor;
            }
            for (var i = 0; i < outline.Length - 2; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = i + 2;
            }
            // the crest lifts off the floor to keep the smear readable along the camera's depth axis.
            var crest = outline.Length;
            smear[crest] = _forward * (distance * 0.42f) + Vector3.up * 0.06f;
            smear[crest + 1] = _forward * (distance * 0.86f) + Vector3.up * (width * 0.42f);
            smear[crest + 2] = _forward * (distance * 0.97f) + Vector3.up * (width * 0.90f);
            for (var i = crest; i < smear.Length; i++)
                colors[i] = _dustColor * new Color(1.08f, 1.08f, 1.08f, 1f);
            var crestStart = (outline.Length - 2) * 3;
            triangles[crestStart] = 0;
            triangles[crestStart + 1] = crest;
            triangles[crestStart + 2] = 3;
            triangles[crestStart + 3] = crest;
            triangles[crestStart + 4] = crest + 1;
            triangles[crestStart + 5] = 4;
            triangles[crestStart + 6] = crest + 1;
            triangles[crestStart + 7] = crest + 2;
            triangles[crestStart + 8] = 5;
            _mesh.vertices = smear;
            _mesh.colors32 = colors;
            _mesh.triangles = triangles;

            // cosmetic randomness is independent of the weighted boss attack deck.
            var random = new System.Random(GetInstanceID());
            for (var i = 0; i < _fragments.Length; i++)
            {
                var along = i / (float)_fragments.Length + (float)random.NextDouble() / _fragments.Length;
                var side = Mathf.Lerp(-1f, 1f, (float)random.NextDouble());
                _fragments[i] = new Fragment
                {
                    Origin = _forward * (along * distance) + _side * (side * width * along)
                        + Vector3.up * Mathf.Lerp(0.04f, width * 0.45f, along),
                    Drift = _side * (side * width * 0.85f) - _forward * Mathf.Lerp(0.05f, 0.36f, along)
                        + Vector3.up * Mathf.Lerp(0.05f, 0.30f, along),
                    Size = Mathf.Lerp(0.075f, 0.24f, (float)random.NextDouble()) * Mathf.Lerp(0.7f, 1.2f, along),
                    End = Mathf.Lerp(0.48f, 1f, (float)random.NextDouble())
                };
            }
        }

        private bool _drawingFragments;

        private void Update()
        {
            var progress = (Time.time - _breakupAt) / _dustDuration;
            if (progress < 0f) return;
            if (progress >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            for (var i = 0; i < _fragments.Length; i++)
            {
                var fragment = _fragments[i];
                var age = Mathf.Clamp01(progress / fragment.End);
                var opacity = age < 0.32f ? 1f : age < 0.72f ? 0.68f : age < 1f ? 0.34f : 0f;
                var center = fragment.Origin + fragment.Drift * (1f - (1f - age) * (1f - age));
                var size = fragment.Size * (1f - age * 0.52f);
                var longEdge = _forward * size;
                var sideEdge = (_side + Vector3.up * 0.65f) * (size * 0.65f);
                var j = i * 4;
                _vertices[j] = center - longEdge;
                _vertices[j + 1] = center + sideEdge - longEdge * 0.12f;
                _vertices[j + 2] = center + longEdge;
                _vertices[j + 3] = center - sideEdge + longEdge * 0.35f;
                var color = _dustColor;
                color.a *= opacity;
                _colors[j] = _colors[j + 1] = _colors[j + 2] = _colors[j + 3] = color;
            }

            if (!_drawingFragments)
            {
                _drawingFragments = true;
                var triangles = new int[FragmentCount * 6];
                for (var i = 0; i < FragmentCount; i++)
                {
                    var j = i * 4;
                    var t = i * 6;
                    triangles[t] = triangles[t + 3] = j;
                    triangles[t + 1] = j + 1;
                    triangles[t + 2] = triangles[t + 4] = j + 2;
                    triangles[t + 5] = j + 3;
                }
                _mesh.Clear();
                _mesh.vertices = _vertices;
                _mesh.triangles = triangles;
            }
            else _mesh.vertices = _vertices;

            _mesh.colors32 = _colors;
            _mesh.RecalculateBounds();
        }

        private void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
        }
    }
}
