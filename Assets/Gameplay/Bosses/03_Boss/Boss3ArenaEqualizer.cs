using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game50033
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Boss3MusicSpectrum))]
    public sealed class Boss3ArenaEqualizer : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int OpacityId = Shader.PropertyToID("_WallOpacity");
        private const float BaseElevation = 0.04f;
        private static readonly int[] BoxTriangles =
        {
            0, 4, 5, 0, 5, 1,
            1, 5, 6, 1, 6, 2,
            2, 6, 7, 2, 7, 3,
            3, 7, 4, 3, 4, 0,
            4, 7, 6, 4, 6, 5
        };

        [SerializeField] private Boss3ArenaWallBuilder arena;
        [SerializeField] private Boss3Controller boss;
        [SerializeField] private GameManager gameManager;
        [SerializeField] private SceneMusic music;
        [SerializeField] private Camera gameplayCamera;
        [SerializeField] private Boss3ArenaEqualizerTuning tuning;
        [SerializeField] private Material neonMaterial;

        private struct Bar
        {
            internal int Band;
            internal float Foreground;
        }

        private sealed class BarGroup
        {
            internal Mesh Mesh;
            internal MeshRenderer Renderer;
            internal readonly List<Bar> Bars = new();
            internal readonly List<Vector3> Points = new();
        }

        private readonly List<Vector2> _footprint = new(32);
        private Boss3MusicSpectrum _spectrum;
        private MaterialPropertyBlock _properties;
        private GameObject _generated;
        private Mesh _baseMesh;
        private MeshRenderer _baseRenderer;
        private BarGroup[] _groups;
        private (float spacing, float width, float depth, float stripWidth, int bands, int repetitions, int colors) _layout;
        private float _raised;
        private float _visibility;

        private void Awake()
        {
            _spectrum = GetComponent<Boss3MusicSpectrum>();
            _properties = new MaterialPropertyBlock();
            // Cache the closed ring before the walk-in swaps to the entrance collider.
            if (arena) arena.CopyWallFootprintTo(_footprint);
        }

        private void LateUpdate()
        {
            if (!arena || !boss || !gameManager || !tuning || !neonMaterial || !_spectrum) return;
            var delta = Time.unscaledDeltaTime;
            _spectrum.Sample(tuning, gameManager.IsGamePaused, delta);
            var active = music && music.IsPlaying && !boss.IsDefeated
                && gameManager.State is not (GameState.Victory or GameState.Defeat);

            var palette = tuning.barColors;
            var layout = (tuning.barSpacing, tuning.barWidth, tuning.barDepth, tuning.baseStripWidth,
                _spectrum.Levels.Length, tuning.spectrumRepetitions, palette?.Length ?? 0);
            if (_generated && _layout != layout) ClearGeometry();
            if (!_generated && !Build()) return;
            _layout = layout;
            _raised = Mathf.MoveTowards(_raised, active ? 1f : 0f, delta * 5f);
            var targetVisibility = active ? 1f : 0f;
            _visibility = tuning.fadeInDuration > 0f
                ? Mathf.MoveTowards(_visibility, targetVisibility, delta / tuning.fadeInDuration)
                : targetVisibility;
            Paint(_baseRenderer, tuning.baseStripColor, tuning.baseStripOpacity, tuning.baseStripEmission);

            var levels = _spectrum.Levels;
            for (var groupIndex = 0; groupIndex < _groups.Length; groupIndex++)
            {
                var group = _groups[groupIndex];
                if (!group.Renderer) continue;
                group.Renderer.enabled = _raised > 0f && _visibility > 0f;
                if (!group.Renderer.enabled) continue;
                var color = palette != null && groupIndex < palette.Length ? palette[groupIndex] : tuning.baseStripColor;
                Paint(group.Renderer, color, Mathf.Lerp(0f, tuning.barOpacity, _visibility), tuning.barEmission);
                for (var i = 0; i < group.Bars.Count; i++)
                {
                    var bar = group.Bars[i];
                    var maximum = Mathf.Lerp(tuning.maximumRearBarHeight, tuning.maximumForegroundBarHeight, bar.Foreground);
                    var level = levels[Mathf.Min(bar.Band, levels.Length - 1)];
                    var height = Mathf.Lerp(Mathf.Min(tuning.minimumBarHeight, maximum), maximum, level) * _raised;
                    for (var corner = 0; corner < 4; corner++)
                    {
                        var point = group.Points[i * 8 + corner];
                        point.y += height;
                        group.Points[i * 8 + corner + 4] = point;
                    }
                }
                group.Mesh.SetVertices(group.Points);
            }
        }

        private bool Build()
        {
            if (arena.WallCollider)
            {
                _footprint.Clear();
                arena.CopyWallFootprintTo(_footprint);
            }
            if (_footprint.Count < 3) return false;

            // Default-layer transparencies blend after SpriteVisual and test against its depth.
            _generated = new GameObject("Equalizer Geometry");
            _generated.transform.SetParent(transform, false);
            var count = _footprint.Count;
            var corners = new Vector3[count];
            var normals = new Vector3[count];
            var lengths = new float[count];
            var floorY = arena.transform.position.y + BaseElevation;
            var towardCamera = gameplayCamera ? -gameplayCamera.transform.forward : Vector3.back;
            towardCamera.y = 0f;
            towardCamera.Normalize();
            var perimeter = 0f;
            for (var i = 0; i < count; i++)
            {
                var point = _footprint[i];
                var next = _footprint[(i + 1) % count];
                corners[i] = new Vector3(point.x, floorY, point.y);
                var edge = new Vector3(next.x - point.x, 0f, next.y - point.y);
                normals[i] = Vector3.Cross(Vector3.up, edge).normalized;
                lengths[i] = edge.magnitude;
                perimeter += lengths[i];
            }

            var strip = new Vector3[count * 2];
            var stripTriangles = new int[count * 6];
            for (var i = 0; i < count; i++)
            {
                var previous = normals[(i + count - 1) % count];
                var miter = (previous + normals[i]) / (1f + Vector3.Dot(previous, normals[i]));
                strip[i * 2] = transform.InverseTransformPoint(corners[i]);
                strip[i * 2 + 1] = transform.InverseTransformPoint(corners[i] + miter * tuning.baseStripWidth);
                var next = ((i + 1) % count) * 2;
                var triangle = i * 6;
                stripTriangles[triangle] = i * 2;
                stripTriangles[triangle + 1] = next;
                stripTriangles[triangle + 2] = next + 1;
                stripTriangles[triangle + 3] = i * 2;
                stripTriangles[triangle + 4] = next + 1;
                stripTriangles[triangle + 5] = i * 2 + 1;
            }
            _baseMesh = new Mesh { name = "Equalizer Base Strip", vertices = strip, triangles = stripTriangles };
            _baseMesh.RecalculateNormals();
            _baseRenderer = CreateRenderer(_baseMesh);

            var palette = tuning.barColors;
            _groups = new BarGroup[Mathf.Max(1, palette?.Length ?? 0)];
            for (var i = 0; i < _groups.Length; i++)
                _groups[i] = new BarGroup();

            var bands = _spectrum.Levels.Length;
            var barCount = Mathf.Clamp(Mathf.RoundToInt(perimeter / Mathf.Max(0.10f, tuning.barSpacing)), 3, 2048);
            var spacing = perimeter / barCount;
            var width = Mathf.Min(tuning.barWidth, spacing * 0.9f);
            var edgeIndex = 0;
            var edgeStart = 0f;
            for (var i = 0; i < barCount; i++)
            {
                var alongRing = (i + 0.5f) * spacing;
                while (edgeIndex + 1 < count && alongRing >= edgeStart + lengths[edgeIndex])
                    edgeStart += lengths[edgeIndex++];
                var outward = normals[edgeIndex];
                var edge = corners[(edgeIndex + 1) % count] - corners[edgeIndex];
                var inwardFace = corners[edgeIndex] + edge.normalized * (alongRing - edgeStart);
                var tangent = -edge.normalized * (width * 0.5f);
                var depth = outward * tuning.barDepth;
                var band = Mathf.Min(bands - 1, (int)(Mathf.Repeat(i * tuning.spectrumRepetitions / (float)barCount, 1f) * bands));
                var group = _groups[band * _groups.Length / bands];
                var foreground = Mathf.SmoothStep(0f, 1f, Mathf.Max(0f, Vector3.Dot(towardCamera, outward)));
                group.Bars.Add(new Bar { Band = band, Foreground = foreground });
                var a = transform.InverseTransformPoint(inwardFace - tangent);
                var b = transform.InverseTransformPoint(inwardFace + tangent);
                var c = transform.InverseTransformPoint(inwardFace + tangent + depth);
                var d = transform.InverseTransformPoint(inwardFace - tangent + depth);
                group.Points.Add(a);
                group.Points.Add(b);
                group.Points.Add(c);
                group.Points.Add(d);
                group.Points.Add(a + Vector3.up);
                group.Points.Add(b + Vector3.up);
                group.Points.Add(c + Vector3.up);
                group.Points.Add(d + Vector3.up);
            }

            for (var i = 0; i < _groups.Length; i++)
            {
                var group = _groups[i];
                if (group.Bars.Count == 0) continue;
                var triangles = new int[group.Bars.Count * BoxTriangles.Length];
                for (var bar = 0; bar < group.Bars.Count; bar++)
                    for (var index = 0; index < BoxTriangles.Length; index++)
                        triangles[bar * BoxTriangles.Length + index] = 8 * bar + BoxTriangles[index];
                group.Mesh = new Mesh { name = $"Equalizer Bars {i + 1:00}" };
                group.Mesh.MarkDynamic();
                group.Mesh.SetVertices(group.Points);
                group.Mesh.SetTriangles(triangles, 0);
                group.Mesh.RecalculateNormals();
                group.Renderer = CreateRenderer(group.Mesh);
            }
            return true;
        }

        private MeshRenderer CreateRenderer(Mesh mesh)
        {
            var child = new GameObject(mesh.name);
            child.transform.SetParent(_generated.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = neonMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private void Paint(MeshRenderer renderer, Color color, float opacity, float emission)
        {
            _properties.SetColor(BaseColorId, color);
            _properties.SetColor(EmissionId, color * emission);
            _properties.SetFloat(OpacityId, opacity);
            renderer.SetPropertyBlock(_properties);
        }

        private void OnDisable()
        {
            ClearGeometry();
            _raised = 0f;
            _visibility = 0f;
        }

        private void ClearGeometry()
        {
            if (_generated)
            {
                _generated.SetActive(false);
                Destroy(_generated);
            }
            if (_baseMesh) Destroy(_baseMesh);
            if (_groups != null)
                foreach (var group in _groups)
                    if (group.Mesh) Destroy(group.Mesh);
            _generated = null;
            _groups = null;
        }
    }
}
