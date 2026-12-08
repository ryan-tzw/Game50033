using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Game50033
{
    internal sealed class BossAshDissolve
    {
        private static readonly int MaskId = Shader.PropertyToID("_BossAshMask");
        private static readonly int UvId = Shader.PropertyToID("_BossAshUV");
        private static readonly int ProgressId = Shader.PropertyToID("_BossAshProgress");
        private static readonly int EdgeColorId = Shader.PropertyToID("_BossAshEdgeColor");
        private static readonly int EdgeWidthId = Shader.PropertyToID("_BossAshEdgeWidth");

        private readonly FinalStrikeTuning _tuning;
        private readonly SpriteRenderer _sprite;
        private readonly MaterialPropertyBlock _properties = new();
        private Texture2D _mask;
        private GameObject _particles;
        private Mesh _mesh;
        private Material _material;
        private Fragment[] _fragments;
        private List<Vector3> _vertices;
        private List<Color> _colors;
        private List<int> _indices;
        private Vector3 _right, _up;
        private float _pixelWidth, _pixelHeight;
        private float _lastParticleEnd;

        internal float Duration { get; private set; }
        internal float EndTime => Mathf.Max(Duration, _lastParticleEnd);

        private struct Fragment
        {
            internal Vector3 Origin;
            internal Color Color;
            internal float Release, Lifetime, Size, Seed, Speed, Lift, Accent;
            internal int ParentIndex;
        }

        internal BossAshDissolve(SpriteRenderer sprite, FinalStrikeTuning tuning, Camera camera)
        {
            _sprite = sprite;
            _tuning = tuning;
            var frame = sprite ? sprite.sprite : null;
            if (!frame || !frame.texture.isReadable || frame.packed || !tuning.ashParticleShader)
            {
                Debug.LogWarning("Boss ash needs a readable, unpacked sprite and its particle shader.", sprite);
                return;
            }

            var rect = frame.rect;
            var width = Mathf.RoundToInt(rect.width);
            var height = Mathf.RoundToInt(rect.height);
            var texture = frame.texture;
            var colors = texture.GetPixels32();
            var thresholds = new Color32[width * height];
            var textureX = Mathf.RoundToInt(rect.x);
            var textureY = Mathf.RoundToInt(rect.y);
            var minX = width;
            var maxX = 0;
            var opaque = 0;
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                if (colors[(textureY + y) * texture.width + textureX + x].a < 128) continue;
                minX = Mathf.Min(x, minX);
                maxX = Mathf.Max(x, maxX);
                opaque++;
            }
            if (opaque == 0) return;

            var fineCount = Mathf.Clamp(tuning.fineAshParticlesPerPixel, 0, 4);
            _fragments = new Fragment[opaque * (fineCount + 1)];
            _vertices = new List<Vector3>(_fragments.Length * 4);
            _colors = new List<Color>(_fragments.Length * 4);
            _indices = new List<int>(_fragments.Length * 6);
            Duration = Mathf.Max(0.01f, tuning.dissolveDuration);

            _right = camera ? camera.transform.right : Vector3.right;
            _up = camera ? camera.transform.up : Vector3.up;
            var scale = sprite.transform.lossyScale;
            _pixelWidth = Mathf.Abs(scale.x) / frame.pixelsPerUnit;
            _pixelHeight = Mathf.Abs(scale.y) / frame.pixelsPerUnit;
            var pivot = frame.pivot;
            var position = sprite.transform.position;
            var linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            var minLife = Mathf.Max(0.01f, tuning.minAshLifetime);
            var maxLife = Mathf.Max(minLife, tuning.maxAshLifetime);

            var index = 0;
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var source = colors[(textureY + y) * texture.width + textureX + x];
                if (source.a < 128) continue;

                var along = sprite.flipX ? maxX - x : x - minX;
                var normalized = along / (float)Mathf.Max(1, maxX - minX);
                var grain = Hash(x, y, 1) - 0.5f;
                var noise = Noise(along * tuning.erosionNoiseScale, (height - 1 - y) * tuning.erosionNoiseScale);
                var erosion = Mathf.Clamp01(Mathf.Lerp(1f - normalized, noise, tuning.erosionNoiseWeight)
                    + grain * tuning.erosionGrain);
                var encoded = (byte)Mathf.RoundToInt(erosion * 255f);
                thresholds[y * width + x] = new Color32(encoded, 0, 0, 255);
                // Use the same quantized threshold for the GPU mask and CPU release.
                var release = encoded / 255f * Duration;

                var offsetX = (x + 0.5f - pivot.x) * (sprite.flipX ? -_pixelWidth : _pixelWidth);
                var offsetY = (y + 0.5f - pivot.y) * (sprite.flipY ? -_pixelHeight : _pixelHeight);
                var origin = position + _right * offsetX + _up * offsetY;
                var color = (Color)source * sprite.color;
                var coarseFragment = index;
                for (var i = 0; i <= fineCount; i++)
                {
                    var seed = Hash(x, y, i + 12);
                    var start = release + (i == 0 ? 0f : Mathf.Lerp(0.02f, 0.08f, seed));
                    var lifetime = Mathf.Lerp(minLife, maxLife, seed);
                    _fragments[index++] = new Fragment
                    {
                        Origin = origin,
                        Color = linear ? color.linear : color,
                        Release = start,
                        Lifetime = lifetime,
                        Size = i == 0 ? Mathf.Lerp(0.45f, 0.80f, seed) : Mathf.Lerp(0.1875f, 0.4625f, seed),
                        Seed = seed,
                        Speed = Mathf.Lerp(6.25f, 23.75f, Hash(y, x, i + 21)),
                        Lift = Mathf.Lerp(2.5f, 9.375f, Hash(x, y, i + 31)),
                        Accent = Hash(x, y, i + 61),
                        ParentIndex = i == 0 ? -1 : coarseFragment
                    };
                    _lastParticleEnd = Mathf.Max(_lastParticleEnd, start + lifetime);
                }
            }

            _mask = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
                { name = "Boss ash thresholds", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            _mask.SetPixels32(thresholds);
            _mask.Apply(false, true);
            sprite.GetPropertyBlock(_properties);
            _properties.SetTexture(MaskId, _mask);
            _properties.SetVector(UvId, new Vector4((float)texture.width / width, (float)texture.height / height,
                -(float)textureX / width, -(float)textureY / height));
            _properties.SetFloat(EdgeWidthId, tuning.erosionEdgeDuration / Duration);
            _properties.SetColor(EdgeColorId, tuning.erosionEdgeColor);
            _properties.SetFloat(ProgressId, 0f);
            sprite.SetPropertyBlock(_properties);

            _material = new Material(tuning.ashParticleShader) { name = "Boss ash particles" };
            _mesh = new Mesh { name = "Boss ash fragments", indexFormat = IndexFormat.UInt32 };
            _mesh.MarkDynamic();
            _particles = new GameObject("Boss ash fragments") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            SceneManager.MoveGameObjectToScene(_particles, sprite.gameObject.scene);
            _particles.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = _particles.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        internal void Draw(float age)
        {
            if (!_mask) return;

            _sprite.GetPropertyBlock(_properties);
            _properties.SetFloat(ProgressId, Mathf.Clamp01(age / Duration));
            _sprite.SetPropertyBlock(_properties);

            _vertices.Clear();
            _colors.Clear();
            _indices.Clear();
            var wind = _tuning.ashWindDirection.sqrMagnitude > 0.0001f
                ? _tuning.ashWindDirection.normalized : Vector2.right;
            var minimumBrightness = _tuning.ashMinimumBrightness;
            if (QualitySettings.activeColorSpace == ColorSpace.Gamma)
                minimumBrightness = Mathf.LinearToGammaSpace(minimumBrightness);
            foreach (var fragment in _fragments)
            {
                var elapsed = age - fragment.Release;
                if (elapsed < 0f || elapsed >= fragment.Lifetime) continue;
                var life = elapsed / fragment.Lifetime;
                var fine = fragment.ParentIndex >= 0;
                var center = fragment.Origin + Drift(fragment, elapsed, wind);
                if (fine)
                {
                    var parent = _fragments[fragment.ParentIndex];
                    center += Drift(parent, fragment.Release - parent.Release, wind);
                }
                var sizeMultiplier = fine ? _tuning.fineAshSizeMultiplier : _tuning.coarseAshSizeMultiplier;
                var size = fragment.Size * (1f - _tuning.ashLifetimeShrinkage * life)
                    * _tuning.ashParticleSize * sizeMultiplier;
                var color = fragment.Color;
                var peak = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
                var brightness = 1f + _tuning.ashEmission;
                if (fragment.Accent < _tuning.ashAccentChance) brightness += _tuning.ashAccentBoost;
                if (peak > 0f)
                {
                    brightness *= Mathf.Max(1f, minimumBrightness / peak);
                    color.r *= brightness;
                    color.g *= brightness;
                    color.b *= brightness;
                }
                else color.r = color.g = color.b = minimumBrightness * brightness;

                var fade = Mathf.InverseLerp(_tuning.ashFadeStart, 1f, life);
                color.a *= (1f - Mathf.SmoothStep(0f, 1f, fade)) * (fine ? 0.7f : 0.97f);

                var dx = _right * (_pixelWidth * size * 0.5f);
                var dy = _up * (_pixelHeight * size * 0.5f);
                var first = _vertices.Count;
                _vertices.Add(center - dx - dy);
                _vertices.Add(center + dx - dy);
                _vertices.Add(center + dx + dy);
                _vertices.Add(center - dx + dy);
                for (var i = 0; i < 4; i++) _colors.Add(color);
                _indices.Add(first);
                _indices.Add(first + 1);
                _indices.Add(first + 2);
                _indices.Add(first);
                _indices.Add(first + 2);
                _indices.Add(first + 3);
            }

            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_indices, 0);
        }

        private Vector3 Drift(in Fragment fragment, float elapsed, Vector2 direction)
        {
            var t = elapsed * _tuning.ashDispersalSpeed;
            var wind = (fragment.Speed * t + 4.375f * t * t) * _tuning.ashWindStrength;
            var lift = fragment.Lift * t * 0.55f * _tuning.ashLiftStrength
                + Mathf.Sin(t * 5f + fragment.Seed * 12f) * 1.5f * t * _tuning.ashTurbulence;
            return _right * (direction.x * wind * _pixelWidth) + _up * ((direction.y * wind + lift) * _pixelHeight);
        }

        internal void Dispose()
        {
            if (!_mask) return;
            if (_sprite)
            {
                _sprite.GetPropertyBlock(_properties);
                _properties.SetFloat(ProgressId, -1f);
                _properties.SetTexture(MaskId, Texture2D.whiteTexture);
                _sprite.SetPropertyBlock(_properties);
            }
            if (_particles) _particles.SetActive(false);
            Object.Destroy(_particles);
            Object.Destroy(_mesh);
            Object.Destroy(_material);
            Object.Destroy(_mask);
        }

        private static float Hash(int x, int y, int seed = 0)
        {
            var value = Mathf.Sin(x * 127.1f + y * 311.7f + seed * 74.7f) * 43758.5453f;
            return value - Mathf.Floor(value);
        }

        private static float Noise(float x, float y)
        {
            var ix = Mathf.FloorToInt(x);
            var iy = Mathf.FloorToInt(y);
            var u = Mathf.SmoothStep(0f, 1f, x - ix);
            var v = Mathf.SmoothStep(0f, 1f, y - iy);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), u),
                Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), u), v);
        }
    }
}
