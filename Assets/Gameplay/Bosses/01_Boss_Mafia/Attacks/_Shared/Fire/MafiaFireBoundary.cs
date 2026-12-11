using UnityEngine;
using UnityEngine.Rendering;

namespace Game50033
{
    internal sealed class MafiaFireBoundary
    {
        private readonly Mesh _mesh;
        private readonly MeshRenderer _renderer;
        private readonly MaterialPropertyBlock _properties = new();
        private readonly Vector4 _shape;
        private readonly MafiaFireTuning _tuning;
        private readonly float _warningStartedAt;
        private RotatingTelegraphArrow _directionArrow;

        internal const int ScorchKind = 3;
        internal const int ScorchPatchKind = 4;
        internal Transform Transform => _renderer.transform;

        // Kind 0 is a disk, 1 an annulus, 2 an emitted sweep. Kinds 3 and 4 are cosmetic scorch.
        internal MafiaFireBoundary(MafiaFireTuning tuning, Transform parent, Vector3 position,
            Vector4 arena, int kind, float extent, float innerRadius = 0f)
        {
            _shape = new Vector4(kind, extent, innerRadius, 0f);
            _tuning = tuning;
            _warningStartedAt = Time.time;
            var go = new GameObject(kind >= ScorchKind ? "Ground scorch" : "Fire damage boundary") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            go.transform.SetParent(parent, true);
            go.transform.position = position + Vector3.up * .025f;
            _mesh = new Mesh
            {
                name = "Fire boundary",
                vertices = new[] { new Vector3(-extent, 0, -extent), new Vector3(extent, 0, -extent),
                    new Vector3(-extent, 0, extent), new Vector3(extent, 0, extent) },
                triangles = new[] { 0, 2, 1, 1, 2, 3 }
            };
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = tuning.boundaryMaterial;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _properties.SetVector("_Arena", arena);
        }

        internal void Present(float progress, float inner = -1f, bool outlineOnly = false, Vector4 scorch = default)
        {
            var shape = _shape;
            if (inner >= 0f) shape.z = inner;
            _properties.SetVector("_Footprint", shape);
            _properties.SetVector("_Scorch", scorch);
            _properties.SetVector("_Boundary", new Vector4(_tuning.outlineWidth,
                progress >= 0f ? .28f : _tuning.activeFill, progress, outlineOnly ? 1f : 0f));
            if ((progress >= 0f || outlineOnly) && _tuning.warningAppearance)
                _properties.SetVector("_TelegraphColor", _tuning.warningAppearance.Pulse(Time.time - _warningStartedAt));
            _renderer.SetPropertyBlock(_properties);
        }

        internal void PresentScorch(float front, Vector4 cooling, float reach, float opacity)
        {
            var shape = _shape;
            shape.z = front;
            shape.w = reach;
            _properties.SetVector("_Footprint", shape);
            _properties.SetVector("_Scorch", cooling);
            ApplyScorchSurface(opacity);
        }

        internal void PresentScorchPatch()
        {
            _properties.SetVector("_Footprint", _shape);
            ApplyScorchSurface(_tuning.scorchStrength);
        }

        private void ApplyScorchSurface(float opacity)
        {
            _properties.SetFloat("_ScorchOpacity", opacity);
            _properties.SetColor("_ScorchCharcoal", _tuning.scorchCharcoal);
            _properties.SetColor("_ScorchAsh", _tuning.scorchAsh);
            _properties.SetVector("_ScorchSurface", new Vector4(_tuning.scorchNoiseScale, _tuning.scorchPatchContrast,
                _tuning.scorchHeatIntensity, _tuning.scorchCoolingSeconds / _tuning.spreadSeconds));
            _properties.SetVector("_ScorchDetails", new Vector4(_tuning.scorchEmberDensity, _tuning.scorchFissureDensity, 0f, 0f));
            _renderer.SetPropertyBlock(_properties);
        }

        internal void PresentSweep(VolumetricFireSweep sweep, float progress, float now)
        {
            _properties.SetVector("_FireSweepShape", sweep.Shape);
            var timing = sweep.Timing(now);
            _properties.SetVector("_FireSweepTiming", timing);
            _properties.SetVector("_FireSweepTrail", sweep.Trail);
            Present(progress);

            var appearance = _tuning.warningAppearance;
            if (progress >= 0f && timing.z != 0f && appearance && appearance.RotatingArrowMaterial)
            {
                _directionArrow ??= new RotatingTelegraphArrow(Transform, appearance.RotatingArrowMaterial);
                var angle = timing.y * Mathf.Rad2Deg + Mathf.Sign(timing.z) * progress * 360f;
                _directionArrow.Present(sweep.Centre + Vector3.up * .02f, angle, Mathf.Min(1.4f, sweep.Shape.x * .5f),
                    timing.z, appearance.Pulse(now - _warningStartedAt));
            }
            else _directionArrow?.Hide();
        }

        internal void Remove()
        {
            if (_renderer)
            {
                _renderer.gameObject.SetActive(false);
                Object.Destroy(_renderer.gameObject);
            }
            Object.Destroy(_mesh);
        }
    }
}
