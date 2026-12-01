namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Rendering;

    internal sealed class BossWarningRing : MonoBehaviour
    {
        internal const int Segments = 48;
        internal const float DefaultDuration = 0.3f;

        private static readonly int TelegraphId = Shader.PropertyToID("_Telegraph");
        private static readonly int TelegraphColorId = Shader.PropertyToID("_TelegraphColor");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly Vector3[] UnitCircle = new Vector3[Segments];
        private static readonly Vector3[] Positions = new Vector3[Segments];

        private LineRenderer _line;
        private MaterialPropertyBlock _properties;
        private Vector4 _baseColor;
        private Vector4 _flashColor;
        private float _baseRadius;
        private float _drawnRadius;
        private float _finishAt;
        private float _flashDuration;
        private float _fadeDuration;
        private bool _finishing;

        static BossWarningRing()
        {
            for (var i = 0; i < Segments; i++)
            {
                var angle = i * (2f * Mathf.PI / Segments);
                UnitCircle[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            }
        }

        internal static BossWarningRing Create(string name, Transform parent, Material material, float radius, int sortingOrder = 0)
        {
            var ring = new GameObject(name) { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            ring.transform.SetParent(parent, false);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var line = ring.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.useWorldSpace = false;
            line.alignment = LineAlignment.TransformZ;
            line.loop = true;
            line.widthMultiplier = Mathf.Min(0.1f, radius * 0.3f);
            line.positionCount = Segments;
            line.textureMode = LineTextureMode.Stretch;
            line.sortingOrder = sortingOrder;

            var warning = ring.AddComponent<BossWarningRing>();
            warning._line = line;
            warning._properties = new MaterialPropertyBlock();
            warning._properties.SetFloat(TelegraphId, 1f);
            warning._properties.SetFloat(FadeId, 1f);
            warning._baseRadius = radius;
            warning.SetRadius(radius);
            return warning;
        }

        internal void SetVisible(bool visible) => _line.enabled = visible && enabled;

        internal void SetColor(Vector4 color)
        {
            _baseColor = color;
            _properties.SetVector(TelegraphColorId, color);
            _line.SetPropertyBlock(_properties);
        }

        internal void SetClosing(float progress, float startScale = 1.6f, float peakRed = 3.4f)
        {
            SetRadius(_baseRadius * Mathf.Lerp(startScale, 1f, progress));
            var red = Mathf.SmoothStep(0.85f, peakRed, progress);
            SetColor(new Vector4(red, red * 0.05f, red * 0.07f, 0.98f));
        }

        internal void FlashAndFade(float flashDuration = DefaultDuration, float fadeDuration = DefaultDuration, float intensity = 5.5f)
        {
            _finishing = true;
            _finishAt = Time.time;
            _flashDuration = flashDuration;
            _fadeDuration = fadeDuration;
            _flashColor = new Vector4(intensity, intensity, intensity, _baseColor.w);
            Update();
        }

        private void Update()
        {
            if (!_finishing) return;

            var elapsed = Time.time - _finishAt;
            if (elapsed >= _fadeDuration)
            {
                _line.enabled = false;
                enabled = false;
                return;
            }

            // flash affects rgb, while fade controls how long the whole ring remains visible.
            var flashProgress = _flashDuration > 0f ? Mathf.SmoothStep(0f, 1f, elapsed / _flashDuration) : 1f;
            _properties.SetVector(TelegraphColorId, Vector4.Lerp(_flashColor, _baseColor, flashProgress));
            _properties.SetFloat(FadeId, 1f - Mathf.Clamp01(elapsed / _fadeDuration));
            _line.SetPropertyBlock(_properties);
        }

        private void SetRadius(float radius)
        {
            if (radius == _drawnRadius) return;
            _drawnRadius = radius;
            // setpositions copies the buffer, so rings can share it without allocating during the warning.
            for (var i = 0; i < Segments; i++)
                Positions[i] = UnitCircle[i] * radius;
            _line.SetPositions(Positions);
        }
    }
}
