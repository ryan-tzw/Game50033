namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;

    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    internal sealed class LobbyZoneTitle : MonoBehaviour
    {
        private const int AtlasSize = 64;
        [SerializeField] private LobbyTuning tuning;
        [SerializeField] private StartZone startZone;
        [SerializeField] private Transform house;

        private Mesh _mesh;
        private MeshRenderer _renderer;
        private MaterialPropertyBlock _properties;
        private Vector3 _houseAnchor;
        private readonly List<Vector3> _positions = new();
        private readonly List<Vector2> _uv = new();
        private readonly List<Vector2> _glyphKind = new();
        private readonly List<int> _indices = new();
        private (Font font, string text, float size, float tracking, float radius, float span,
            float tilt, int count, int spawned, int inside) _geometry;
        private bool _atlasDirty = true;

        private void OnEnable()
        {
            _renderer = GetComponent<MeshRenderer>();
            _properties = new MaterialPropertyBlock();
            _mesh = new Mesh { name = "Lobby title glyphs" };
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            if (house)
            {
                // The imported house pivot is offset from its visible geometry.
                var bounds = new Bounds();
                bool found = false;
                foreach (var part in house.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (found) bounds.Encapsulate(part.bounds);
                    else bounds = part.bounds;
                    found = true;
                }

                if (found)
                    _houseAnchor = house.InverseTransformPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
            }
            Font.textureRebuilt += InvalidateAtlas;
        }

        private void LateUpdate()
        {
            if (!tuning || !tuning.zoneTitleFont || (!startZone && !house)) return;
            bool curved = startZone != null;
            var title = curved ? tuning.onwardTitle : tuning.changeClassTitle;
            var frame = Quaternion.Euler(0f, title.yaw, 0f);
            // The glyph front faces local -Z. The imported facade faces its local +Z.
            if (!curved) frame = Quaternion.Euler(0f, house.eulerAngles.y + 180f, 0f) * frame;
            var centre = curved ? startZone.transform.position : house.TransformPoint(_houseAnchor);
            var offset = title.offset;
            if (!curved) offset.z = -offset.z;
            var bob = title.bobAmplitude * Mathf.Sin(Time.time * (2f * Mathf.PI / Mathf.Max(.1f, title.bobPeriod)));
            transform.SetPositionAndRotation(centre + frame * offset + Vector3.up * bob, frame);

            float radius = curved ? Mathf.Max(.1f, startZone.Radius + title.radialOffset) : 0f;
            var key = (font: tuning.zoneTitleFont, text: title.text, size: title.size, tracking: title.tracking,
                radius, span: title.arcSpan, tilt: title.tilt,
                count: curved ? startZone.JoinedCount : 0, spawned: curved ? startZone.SpawnedMask : 0,
                inside: curved ? startZone.InsideMask : 0);
            if (_atlasDirty || _geometry != key)
            {
                _geometry = key;
                RebuildMesh();
            }

            _properties.SetTexture("_GlyphAtlas", key.font.material.mainTexture);
            _properties.SetColor("_ZoneTint", title.tint);
            _properties.SetColor("_Highlight", title.highlight);
            _properties.SetVector("_LightBands", new Vector4(title.bandIntensity, title.bandSpacing,
                title.bandSpeed, title.lightLevels));
            _properties.SetFloat("_Opacity", title.opacity);
            _renderer.SetPropertyBlock(_properties);
        }

        private void RebuildMesh()
        {
            var (font, text, size, tracking, radius, span, tilt, count, spawned, inside) = _geometry;
            font.RequestCharactersInTexture(text, AtlasSize);
            _atlasDirty = false;
            _positions.Clear();
            _uv.Clear();
            _glyphKind.Clear();
            _indices.Clear();

            var scale = size / AtlasSize;
            float width = 0f, minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            foreach (char letter in text)
            {
                if (!font.GetCharacterInfo(letter, out var glyph, AtlasSize)) continue;
                width += glyph.advance * scale + tracking;
                if (glyph.maxY <= glyph.minY) continue;
                minY = Mathf.Min(minY, glyph.minY);
                maxY = Mathf.Max(maxY, glyph.maxY);
            }
            width = Mathf.Max(0f, width - tracking);
            float verticalCentre = minY <= maxY ? (minY + maxY) * .5f : 0f;
            float fit = radius > 0f && width > 0f ? Mathf.Min(1f, radius * span * Mathf.Deg2Rad / width) : 1f;
            float cursor = -width * .5f;

            foreach (char letter in text)
            {
                if (!font.GetCharacterInfo(letter, out var glyph, AtlasSize)) continue;
                if (glyph.maxY > glyph.minY && glyph.maxX > glyph.minX)
                {
                    float mid = (glyph.minX + glyph.maxX) * .5f;
                    var basis = GlyphPose((cursor + mid * scale) * fit, radius, tilt);
                    float x0 = (glyph.minX - mid) * scale * fit, x1 = (glyph.maxX - mid) * scale * fit;
                    float y0 = (glyph.minY - verticalCentre) * scale, y1 = (glyph.maxY - verticalCentre) * scale;
                    AddQuad(basis, x0, y0, x1, y1,
                        glyph.uvBottomLeft, glyph.uvTopLeft, glyph.uvTopRight, glyph.uvBottomRight, 0f);
                }
                cursor += glyph.advance * scale + tracking;
            }

            for (int i = 0; i < count; ++i)
            {
                float spacing = size * .32f, half = size * .095f;
                float y = -size * .54f;
                var basis = GlyphPose((i - (count - 1) * .5f) * spacing, radius, tilt);
                int bit = 1 << i;
                float state = (inside & bit) != 0 ? 3f : (spawned & bit) != 0 ? 2f : 1f;
                AddQuad(basis, -half, y - half, half, y + half, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, state);
            }

            _mesh.Clear();
            _mesh.SetVertices(_positions);
            _mesh.SetUVs(0, _uv);
            _mesh.SetUVs(1, _glyphKind);
            _mesh.SetTriangles(_indices, 0);
        }

        private static (Vector3 origin, Vector3 right, Vector3 up) GlyphPose(float x, float radius, float tilt)
        {
            if (radius <= 0f)
                return (Vector3.right * x, Vector3.right, Quaternion.AngleAxis(tilt, Vector3.right) * Vector3.up);

            float angle = x / radius;
            var radial = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            var tangent = new Vector3(radial.z, 0f, -radial.x);
            return (radial * radius, tangent, Quaternion.AngleAxis(tilt, tangent) * Vector3.up);
        }

        private void AddQuad((Vector3 origin, Vector3 right, Vector3 up) pose, float x0, float y0, float x1, float y1,
            Vector2 bl, Vector2 tl, Vector2 tr, Vector2 br, float kind)
        {
            var first = _positions.Count;
            _positions.Add(pose.origin + pose.right * x0 + pose.up * y0);
            _positions.Add(pose.origin + pose.right * x0 + pose.up * y1);
            _positions.Add(pose.origin + pose.right * x1 + pose.up * y1);
            _positions.Add(pose.origin + pose.right * x1 + pose.up * y0);
            _uv.Add(bl);
            _uv.Add(tl);
            _uv.Add(tr);
            _uv.Add(br);
            for (int i = 0; i < 4; ++i) _glyphKind.Add(new Vector2(kind, 0f));
            _indices.Add(first);
            _indices.Add(first + 1);
            _indices.Add(first + 2);
            _indices.Add(first);
            _indices.Add(first + 2);
            _indices.Add(first + 3);
        }

        private void InvalidateAtlas(Font font)
        {
            if (tuning && font == tuning.zoneTitleFont) _atlasDirty = true;
        }

        private void OnDisable()
        {
            Font.textureRebuilt -= InvalidateAtlas;
            if (_mesh) Destroy(_mesh);
            _atlasDirty = true;
        }
    }
}
