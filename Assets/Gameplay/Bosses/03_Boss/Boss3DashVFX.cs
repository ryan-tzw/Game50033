namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Rendering;

    internal sealed class Boss3DashVFX : MonoBehaviour
    {
        private const int FragmentCount = 18;
        private const int InwardDustCount = 14;
        private const int DustPuffSides = 8;
        private const int DustPuffVertices = 1 + DustPuffSides * 2;

        private struct Fragment
        {
            public Vector3 Origin;
            public Vector3 Drift;
            public float Size;
            public float End;
        }

        private struct EnergyStreak
        {
            public Vector3 Offset;
            public Vector3 Side;
            public float Length;
            public float End;
        }

        private struct DustPuff
        {
            public Vector3 Offset;
            public Vector3 Side;
            public float Radius;
            public float Lift;
            public float Drift;
            public float Phase;
            public float Start;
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
        private bool _drawingFragments;
        private bool _absorbing;
        private EnergyStreak[] _streaks;
        private DustPuff[] _puffs;
        private Vector3[] _inwardVertices;
        private Color32[] _inwardColors;
        private Vector3 _view;
        private Vector3 _viewRight;
        private Vector3 _viewUp;
        private Vector3 _chest;
        private Color _puffColor;

        internal void BeginAnticipation(Vector3 start, float groundY, float torsoY, Boss3Tuning tuning)
        {
            PrepareMesh(tuning.dashDustMaterial);
            _absorbing = true;
            start.y = groundY;
            transform.position = start;
            var camera = Camera.main;
            _viewRight = camera ? camera.transform.right : Vector3.right;
            _viewUp = camera ? camera.transform.up : Vector3.forward;
            _view = camera ? camera.transform.forward : Vector3.down;
            // the billboard projects below its upright bounds; aim at the visible breastplate.
            _chest = Vector3.up * Mathf.Max(0.1f, (torsoY - groundY) * 0.64f);
            _puffColor = Color.Lerp(tuning.dashDustColor, new Color(0.34f, 0.32f, 0.28f, tuning.dashDustColor.a), 0.72f);
            _puffColor.a *= tuning.dashInwardDustIntensity;
            _streaks = new EnergyStreak[tuning.dashStreakCount];
            _puffs = new DustPuff[_puffColor.a > 0f ? InwardDustCount : 0];
            var streakVertices = _streaks.Length * 4;
            var vertexCount = streakVertices + _puffs.Length * DustPuffVertices;
            _inwardVertices = new Vector3[vertexCount];
            _inwardColors = new Color32[vertexCount];
            var triangles = new int[_streaks.Length * 6 + _puffs.Length * DustPuffSides * 9];
            var random = new System.Random(GetInstanceID());
            var rotation = (float)random.NextDouble() * (Mathf.PI * 2f);
            for (var i = 0; i < _streaks.Length; i++)
            {
                var jitter = Mathf.Lerp(-0.27f, 0.27f, (float)random.NextDouble());
                var angle = rotation + (i + jitter) * (Mathf.PI * 2f / _streaks.Length);
                var direction = _viewRight * Mathf.Cos(angle) + _viewUp * Mathf.Sin(angle);
                _streaks[i] = new EnergyStreak
                {
                    Offset = direction * (tuning.dashConvergenceRadius * Mathf.Lerp(0.69f, 1.06f, (float)random.NextDouble())),
                    Side = Vector3.Cross(direction, _view).normalized * Mathf.Lerp(0.018f, 0.030f, (float)random.NextDouble()),
                    Length = Mathf.Lerp(0.43f, 0.68f, (float)random.NextDouble()),
                    End = Mathf.Lerp(0.88f, 1.03f, (float)random.NextDouble())
                };

                var vertex = i * 4;
                var index = i * 6;
                triangles[index] = triangles[index + 3] = vertex;
                triangles[index + 1] = vertex + 1;
                triangles[index + 2] = triangles[index + 4] = vertex + 2;
                triangles[index + 5] = vertex + 3;
            }

            var triangle = _streaks.Length * 6;
            for (var i = 0; i < _puffs.Length; i++)
            {
                // overlapping clusters, with offset timings, keep the dust from forming a second ring.
                var angle = rotation + i % 3 * 2.25f + Mathf.Lerp(-0.62f, 0.62f, (float)random.NextDouble());
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                _puffs[i] = new DustPuff
                {
                    Offset = direction * (tuning.dashConvergenceRadius * Mathf.Lerp(0.40f, 0.91f, (float)random.NextDouble())),
                    Side = Vector3.Cross(direction, Vector3.up),
                    Radius = Mathf.Lerp(0.08f, 0.17f, (float)random.NextDouble()),
                    Lift = Mathf.Lerp(0.11f, 0.28f, (float)random.NextDouble()),
                    Drift = Mathf.Lerp(0.11f, 0.26f, (float)random.NextDouble()),
                    Phase = (float)random.NextDouble() * (Mathf.PI * 2f),
                    Start = (float)random.NextDouble() * 0.22f,
                    End = Mathf.Lerp(0.72f, 1.02f, (float)random.NextDouble())
                };

                var center = streakVertices + i * DustPuffVertices;
                for (var side = 0; side < DustPuffSides; side++)
                {
                    var inner = center + side + 1;
                    var next = center + (side + 1) % DustPuffSides + 1;
                    var outer = inner + DustPuffSides;
                    var outerNext = next + DustPuffSides;
                    triangles[triangle++] = center;
                    triangles[triangle++] = inner;
                    triangles[triangle++] = next;
                    triangles[triangle++] = inner;
                    triangles[triangle++] = outer;
                    triangles[triangle++] = outerNext;
                    triangles[triangle++] = inner;
                    triangles[triangle++] = outerNext;
                    triangles[triangle++] = next;
                }
            }

            UpdateAnticipation(0f);
            _mesh.triangles = triangles;
        }

        internal void UpdateAnticipation(float progress)
        {
            for (var i = 0; i < _streaks.Length; i++)
            {
                var streak = _streaks[i];
                var travel = Mathf.Clamp01(progress / streak.End);
                var head = _chest + streak.Offset * (1f - travel * travel);
                var tail = head + streak.Offset.normalized * (streak.Length * (1f - travel * 0.54f));
                var middle = Vector3.Lerp(head, tail, 0.20f);
                var vertex = i * 4;
                _inwardVertices[vertex] = KeepAboveFloor(tail);
                _inwardVertices[vertex + 1] = KeepAboveFloor(middle + streak.Side);
                _inwardVertices[vertex + 2] = KeepAboveFloor(head);
                _inwardVertices[vertex + 3] = KeepAboveFloor(middle - streak.Side);
                var opacity = Mathf.Lerp(0.76f, 1f, progress)
                    * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.89f, 1f, travel)));
                _inwardColors[vertex] = new Color(0.58f, 0.91f, 1f, opacity * 0.48f);
                _inwardColors[vertex + 1] = _inwardColors[vertex + 3] = new Color(0.9f, 0.99f, 1f, opacity);
                _inwardColors[vertex + 2] = new Color(1f, 1f, 1f, opacity);
            }

            var dustStart = _streaks.Length * 4;
            for (var i = 0; i < _puffs.Length; i++)
            {
                var puff = _puffs[i];
                var travel = Mathf.InverseLerp(puff.Start, puff.End, progress);
                var lift = puff.Lift * (1f - Mathf.Exp(-7f * travel)) * (1f - travel * 0.5f);
                var drift = puff.Drift * Mathf.Sin(travel * 8f + puff.Phase) * Mathf.Sin(travel * Mathf.PI);
                var center = puff.Offset * (1f - travel * 0.62f) + Vector3.up * lift + puff.Side * drift;
                var radius = puff.Radius * Mathf.Lerp(0.65f, 1.25f, travel);
                var vertex = dustStart + i * DustPuffVertices;
                _inwardVertices[vertex] = center;
                var color = _puffColor;
                color.a *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.25f, travel))
                    * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.54f, 1f, travel)));
                _inwardColors[vertex] = color;
                for (var side = 0; side < DustPuffSides; side++)
                {
                    var angle = side * (Mathf.PI * 2f / DustPuffSides);
                    var roughness = 1f + 0.19f * Mathf.Sin(angle * 3f + puff.Phase + travel * 2f)
                        + 0.12f * Mathf.Cos(angle * 5f - puff.Phase);
                    var offset = radius * roughness *
                        (_viewRight * Mathf.Cos(angle) + _viewUp * (Mathf.Sin(angle) * 0.62f));
                    var inner = vertex + side + 1;
                    var outer = inner + DustPuffSides;
                    _inwardVertices[inner] = KeepAboveFloor(center + offset * 0.48f);
                    _inwardVertices[outer] = KeepAboveFloor(center + offset);
                    _inwardColors[inner] = new Color(color.r, color.g, color.b, color.a * 0.77f);
                    _inwardColors[outer] = new Color(color.r, color.g, color.b, 0f);
                }
            }
            _mesh.vertices = _inwardVertices;
            _mesh.colors32 = _inwardColors;
            _mesh.RecalculateBounds();
        }

        private Vector3 KeepAboveFloor(Vector3 point)
        {
            // slide along the camera ray so the lower streaks retain their screen position.
            if (point.y >= 0f) return point;
            if (Mathf.Abs(_view.y) > 0.001f) return point - _view * (point.y / _view.y);
            point.y = 0f;
            return point;
        }

        private void PrepareMesh(Material material)
        {
            if (_mesh)
            {
                _mesh.Clear();
                return;
            }
            _mesh = new Mesh { name = "Boss 3 Dash Effect" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        internal void Play(Vector3 start, Vector3 end, float groundY, Boss3Tuning tuning, float concealment)
        {
            PrepareMesh(tuning.dashDustMaterial);
            _absorbing = false;
            _streaks = null;
            _puffs = null;
            _inwardVertices = null;
            _inwardColors = null;
            start.y = end.y = groundY;
            transform.position = start;
            _forward = (end - start).normalized;
            _side = Vector3.Cross(Vector3.up, _forward);
            _dustColor = tuning.dashDustColor;
            _breakupAt = Time.time + concealment;
            _dustDuration = Mathf.Max(0.01f, tuning.dashDustDuration);
            var width = Mathf.Max(0.01f, tuning.dashDustWidth);
            var distance = Vector3.Distance(start, end);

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

        private void Update()
        {
            if (_absorbing) return;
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
