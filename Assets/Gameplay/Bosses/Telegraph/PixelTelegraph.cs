using UnityEngine;
using UnityEngine.Rendering;

namespace Game50033
{
    // Places the authored warning footprint and drives its optional progressive fill.
    public abstract class PixelTelegraph : BaseTelegraphEffect
    {
        private static readonly int ColorId = Shader.PropertyToID("_TelegraphColor");
        private static readonly int ShapeId = Shader.PropertyToID("_WarningShape");
        private static readonly int SweepBoundsId = Shader.PropertyToID("_SweepBounds");
        private static readonly int FillId = Shader.PropertyToID("_WarningFill");
        private static readonly int FootprintInkId = Shader.PropertyToID("_FootprintInk");
        private static readonly int ConeOpacityId = Shader.PropertyToID("_ConeOpacity");
        private static readonly int ConeBrightnessId = Shader.PropertyToID("_ConeBrightness");
        private static readonly int ConeStrokeId = Shader.PropertyToID("_ConeStroke");
        private static readonly int ConeRevealId = Shader.PropertyToID("_ConeReveal");

        [SerializeField] private BossTelegraphAppearance appearance;
        [SerializeField] private bool showFill = true;
        [SerializeField] private float heightAboveGround = .02f;
        [SerializeField, Range(0f, 1f)] private float areaOpacity = 1f;
        [SerializeField, Range(0f, 1f)] private float fillOpacity = 1f;

        [Header("Timing")]
        [SerializeField] private bool easeIn;
        [SerializeField] private bool flash = true;
        [SerializeField, Range(0f, 1f)] private float flashStart = .85f;
        [SerializeField, Min(.001f)] private float flashInterval = .08f;

        private MaterialPropertyBlock _properties;
        private MeshRenderer _area, _fill;
        private float _duration, _elapsed, _startedAt;

        protected abstract void Place(TelegraphInfo info);
        protected abstract Rect LocalBounds { get; }
        protected abstract Vector4 WarningShape { get; }
        protected virtual float ResolveHeight(float authoredOffset) => authoredOffset;
        protected virtual bool UsesRadialFill => false;
        protected bool ShowFill => showFill;
        protected virtual bool UsesDefinedBoundary => false;
        protected virtual Vector4? SweepBounds => null;

        public sealed override void Begin(TelegraphInfo info)
        {
            _duration = Mathf.Max(info.Duration, .01f);
            _elapsed = 0f;
            _startedAt = Time.time;
            Place(info);
            if (!appearance || !appearance.Material) return;
            _properties ??= new MaterialPropertyBlock();

            if (!_area) _area = CreateQuad("Area");
            if (showFill && !UsesRadialFill && !UsesDefinedBoundary && !_fill) _fill = CreateQuad("Fill");
            var bounds = LocalBounds;
            var scale = new Vector3(bounds.width, bounds.height, 1f);
            _area.transform.localScale = scale;
            _area.transform.localPosition = new Vector3(bounds.center.x, ResolveHeight(heightAboveGround), bounds.center.y);
            if (_fill)
            {
                _fill.transform.localScale = scale;
                _fill.transform.localPosition = _area.transform.localPosition + Vector3.up * .01f;
            }
            _properties.SetVector(ShapeId, WarningShape);
            _properties.SetVector(SweepBoundsId, SweepBounds ?? Vector4.zero);
            _properties.SetVector(FootprintInkId, UsesDefinedBoundary
                ? appearance.FootprintInk(fillOpacity) : Vector4.zero);
            Present(0f, false);
        }

        protected virtual void Update()
        {
            if (!_area) return;
            _elapsed = UsesRadialFill ? Time.time - _startedAt : _elapsed + Time.deltaTime;
            var progress = Mathf.Clamp01(_elapsed / _duration);
            var fill = easeIn ? progress * progress : progress;
            var flashOn = flash && progress >= flashStart
                && Mathf.FloorToInt(_elapsed / Mathf.Max(.001f, flashInterval)) % 2 == 0;
            Present(fill, flashOn);
        }

        private void Present(float fill, bool flashOn)
        {
            if (this is ConeTelegraph)
            {
                _properties.SetVector(ColorId, appearance.ColorAt(1f));
                _properties.SetVector(ConeOpacityId, appearance.ConeOpacity(_elapsed));
                _properties.SetVector(ConeBrightnessId, appearance.ConeBrightness);
                _properties.SetVector(ConeStrokeId, appearance.ConeStroke);
                if (UsesRadialFill) _properties.SetVector(ConeRevealId, appearance.ConeReveal(fillOpacity));
            }
            else
            {
                _properties.SetVector(ColorId, appearance.Pulse(_elapsed));
            }
            // Cone radial fill is an independent prefab option. Show Fill controls
            // the conventional countdown, including the single-quad circle and lane countdowns.
            var reveal = UsesRadialFill || (UsesDefinedBoundary && showFill);
            _properties.SetVector(FillId, new Vector4(2f, areaOpacity,
                UsesDefinedBoundary && reveal && flashOn ? 1f : 0f, reveal ? 1f + fill : 0f));
            _area.SetPropertyBlock(_properties);
            if (!_fill) return;
            _fill.enabled = showFill && !UsesRadialFill && !UsesDefinedBoundary && fill > 0f;
            _properties.SetVector(FillId, new Vector4(fill, fillOpacity, flashOn ? 1f : 0f, 0f));
            _fill.SetPropertyBlock(_properties);
        }

        private MeshRenderer CreateQuad(string quadName)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = quadName;
            var collider = quad.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            quad.layer = LayerMask.NameToLayer("PixelWorldVFX");
            quad.transform.SetParent(transform, false);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = appearance.Material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }
    }
}
