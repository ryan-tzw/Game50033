namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;

    // visuals 
    public sealed class ResonanceFootprintPulse : MonoBehaviour
    {
        private ResonanceVisualTuning _tuning;
        private readonly List<LineRenderer> _outlines = new();
        private readonly List<LineRenderer> _receptors = new();
        private readonly List<Vector3[]> _contours = new();
        private Mesh _mesh;
        private MeshRenderer _fill;
        private Color[] _fillColors;
        private Vector3[] _vertices, _fillVertices;
        private Vector3 _pivot;
        private float _startedAt;
        private bool _landed;
        private HarmonicMotif _motif, _transfer;
        private Vector3 _contact;
        private float _fillReach;
        private ResonatingAttack _carrier;

        internal static void Play(ResonanceVisualTuning tuning, Reverberation field, Vector3 contact, ResonatingAttack carrier = null)
        {
            if (tuning == null || tuning.rendering.material == null) return;
            var strip = new ReverberationOverlap.FootprintStrip(field);
            var count = strip.SegmentCount + 1;
            if (count < 2) return;
            var pulse = new GameObject("Resonance footprint completion") { layer = tuning.Layer }
                .AddComponent<ResonanceFootprintPulse>();
            pulse._tuning = tuning;
            pulse._carrier = carrier != null && carrier.HasPendingSustain ? carrier : null;
            pulse._startedAt = Time.time;
            pulse._pivot = field.GroundAimPoint;
            pulse._pivot.y = tuning.rendering.groundHeight;
            pulse.transform.position = pulse._pivot;
            pulse._contact = contact - pulse._pivot;
            pulse._contact.y = 0f;
            pulse._motif = HarmonicMotif.Create(pulse.transform, tuning, tuning.motif.fieldSize);
            pulse._motif.transform.position = pulse._pivot + Vector3.up * tuning.motif.height;
            pulse._transfer = HarmonicMotif.Create(pulse.transform, tuning, tuning.motif.attackSize);
            var origin = field.GroundOrigin;
            origin.y = pulse._pivot.y;
            var vertices = new Vector3[count * 2];
            var outer = new List<Vector3>(count);
            var inner = new List<Vector3>(count);
            var innerAtCentre = true;
            for (var i = 0; i < count; i++)
            {
                strip.GetEdge(i, out var a, out var b);
                innerAtCentre &= a.sqrMagnitude < 0.0001f;
                vertices[2 * i] = origin + a * field.FootprintScale - pulse._pivot;
                vertices[2 * i + 1] = origin + b * field.FootprintScale - pulse._pivot;
                inner.Add(vertices[2 * i]);
                outer.Add(vertices[2 * i + 1]);
            }
            var closed = (outer[0] - outer[count - 1]).sqrMagnitude < 0.0001f;
            if (closed)
            {
                // full annulus is two separate loops, no seam
                outer.RemoveAt(count - 1);
                pulse.AddContour(outer.ToArray());
                if (!innerAtCentre)
                {
                    inner.RemoveAt(count - 1);
                    pulse.AddContour(inner.ToArray());
                }
            }
            else
            {
                inner.Reverse();
                outer.AddRange(innerAtCentre ? new[] { inner[0] } : inner.ToArray());
                pulse.AddContour(outer.ToArray());
            }

            // strip keeps the concave shape and empty centre of a crescent or annulus
            var triangles = new int[(count - 1) * 6];
            for (var i = 0; i < count - 1; i++)
            {
                var v = 2 * i;
                var t = 6 * i;
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 3;
                triangles[t + 3] = v; triangles[t + 4] = v + 3; triangles[t + 5] = v + 2;
            }
            pulse._mesh = new Mesh { name = "Completed REV silhouette" };
            pulse._mesh.vertices = vertices;
            pulse._vertices = vertices;
            foreach (var vertex in vertices) pulse._fillReach = Mathf.Max(pulse._fillReach, Vector3.Distance(vertex, pulse._contact));
            pulse._fillVertices = new Vector3[vertices.Length];
            pulse._mesh.triangles = triangles;
            pulse._mesh.uv = new Vector2[vertices.Length];
            pulse._fillColors = new Color[vertices.Length];
            pulse._mesh.colors = pulse._fillColors;
            pulse._mesh.RecalculateBounds();
            pulse.gameObject.AddComponent<MeshFilter>().sharedMesh = pulse._mesh;
            pulse._fill = pulse.gameObject.AddComponent<MeshRenderer>();
            pulse._fill.sharedMaterial = tuning.rendering.material;
            pulse._fill.sortingOrder = tuning.rendering.sortingOrder + 2;
            pulse._fill.shadowCastingMode = ShadowCastingMode.Off;
            pulse._fill.receiveShadows = false;
            var properties = new MaterialPropertyBlock();
            properties.SetTexture("_MainTex", Texture2D.whiteTexture);
            properties.SetColor("_RendererColor", Color.white);
            pulse._fill.SetPropertyBlock(properties);
            pulse.Apply(0f);
        }

        private void AddContour(Vector3[] contour)
        {
            _contours.Add(contour);
            _outlines.Add(CreateLine("Contracting outline", contour.Length, 1f));
            _receptors.Add(CreateLine("Matching footprint", contour.Length, 0.5f));
        }

        private LineRenderer CreateLine(string name, int count, float width)
        {
            var go = new GameObject(name) { layer = _tuning.Layer };
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = _tuning.rendering.material;
            line.useWorldSpace = false;
            line.loop = true;
            line.numCornerVertices = 2;
            line.widthMultiplier = _tuning.activation.outlineWidth * width;
            line.sortingOrder = _tuning.rendering.sortingOrder + 3;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = count;
            return line;
        }

        private void Update()
        {
            var settings = _tuning.activation;
            var elapsed = Time.time - _startedAt;
            if (!_landed && elapsed >= settings.completeDuration)
            {
                _landed = true;
                // shaped release draws the expanding outline instead of a circle
                _tuning.PlayActivationBurst(_pivot, false);
            }
            if (elapsed >= settings.completeDuration + settings.snapDuration + settings.releaseDuration)
            {
                Destroy(gameObject);
                return;
            }
            Apply(elapsed);
        }

        private void Apply(float elapsed)
        {
            var settings = _tuning.activation;
            var travel = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, settings.completeDuration));
            var after = elapsed - settings.completeDuration;
            var fillProgress = Mathf.Clamp01(after / Mathf.Max(0.01f, settings.snapDuration));
            var release = Mathf.Clamp01((after - settings.snapDuration) / Mathf.Max(0.01f, settings.releaseDuration));
            // land at exactly 1 before punching out back to the silhouette
            var punch = 1f + (settings.snapScale - 1f) * Mathf.Sin(fillProgress * Mathf.PI);
            var scale = travel < 1f ? Mathf.Lerp(settings.convergeScale, 1f, travel * travel)
                : after <= settings.snapDuration ? punch : Mathf.Lerp(1f, settings.releaseScale, release);
            var color = Color.Lerp(_tuning.colors.res, _tuning.colors.activation, travel);
            color.a = travel < 1f ? 0.95f : 1f - release;
            for (var c = 0; c < _contours.Count; c++)
            {
                var contour = _contours[c];
                for (var i = 0; i < contour.Length; i++)
                {
                    _outlines[c].SetPosition(i, contour[i] * scale);
                    _receptors[c].SetPosition(i, contour[i]);
                }
                _outlines[c].startColor = _outlines[c].endColor = color;
                var receptorColor = _tuning.colors.activation;
                receptorColor.a = 0.35f;
                _receptors[c].startColor = _receptors[c].endColor = receptorColor;
                _receptors[c].enabled = travel < 1f;
            }
            _motif.Set(travel, color, 1f - release, punch);
            _transfer.gameObject.SetActive(travel < 1f);
            _transfer.transform.position = _pivot + Vector3.Lerp(_contact, Vector3.zero, travel * travel)
                + Vector3.up * (_tuning.motif.height + Mathf.Sin(travel * Mathf.PI) * 0.35f);
            _transfer.Set(1f, _tuning.colors.activation, 1f - travel * 0.5f);
            if (travel >= 1f && _carrier != null && _carrier.HasPendingSustain && after < settings.snapDuration)
            {
                _transfer.gameObject.SetActive(true);
                _transfer.transform.position = Vector3.Lerp(_motif.transform.position, _carrier.HitVolume.bounds.center,
                    Mathf.Clamp01(after / Mathf.Max(0.01f, settings.snapDuration)));
                _transfer.Set(1f, _tuning.colors.activation, 1f);
            }
            _fill.enabled = release < 0.65f;
            if (_fill.enabled)
            {
                var colorFill = _tuning.colors.activation;
                for (var i = 0; i < _fillColors.Length; i++)
                {
                    colorFill.a = settings.fillAlpha * (1f - release)
                        * Mathf.Clamp01((travel * 1.2f - Vector3.Distance(_vertices[i], _contact)
                            / Mathf.Max(0.01f, _fillReach)) * 5f);
                    _fillColors[i] = colorFill;
                }
                _mesh.colors = _fillColors;
                for (var i = 0; i < _vertices.Length; i++) _fillVertices[i] = _vertices[i] * punch;
                _mesh.vertices = _fillVertices;
                _mesh.RecalculateBounds();
            }
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
