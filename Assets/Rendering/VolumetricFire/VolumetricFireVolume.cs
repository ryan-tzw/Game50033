namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;

    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class VolumetricFireVolume : MonoBehaviour
    {
        public enum Shape { Campfire, Pool, Jet, Trail, Exterior, Sweep, ClosingRing }

        [SerializeField] private VolumetricFireTuning tuning;
        [SerializeField] private Shape shape;
        [SerializeField, Min(.05f)] private float radius = .83f;
        [SerializeField, Min(.05f)] private float length = 6f;
        [SerializeField, Min(0f)] private float innerRadius;
        [SerializeField] private float seed;
        [SerializeField] private bool igniteOnEnable = true;

        private static readonly List<VolumetricFireVolume> Active = new();
        private MeshRenderer _renderer;
        private MaterialPropertyBlock _properties;
        private VolumetricFireTuning _shadingOverride;
        private Vector4 _groundClip;
        private Vector2 _jetWave;
        private float _jetStartRadius = -1f;
        [SerializeField, Min(.01f)] private float _heightScale = 1f;
        [SerializeField, Min(0f)] private float _densityScale = 1f;
        private VolumetricFireSweep _sweep;
        private float _jetHeight;
        private Vector4 _ring;
        private float _ringEmbers;
        internal float ExtinguishSeconds => tuning ? tuning.extinguishSeconds : 0f;

        private float _ignitedAt;
        private float _extinguishedAt;
        private float _strengthAtExtinguish;
        private float _fadeDuration;

        internal static Material CompositeMaterial
        {
            get
            {
                foreach (var volume in Active)
                    if (volume._renderer.enabled) return volume._renderer.sharedMaterial;
                return null;
            }
        }

        private void OnEnable()
        {
            _renderer = GetComponent<MeshRenderer>();
            _properties ??= new MaterialPropertyBlock();
            Active.Add(this);
            _ignitedAt = igniteOnEnable ? Time.time : float.PositiveInfinity;
            _extinguishedAt = float.PositiveInfinity;
            Present();
        }

        private void OnDisable()
        {
            Active.Remove(this);
            _renderer.enabled = false;
        }

        private void LateUpdate() => Present();

        internal void SetShadingOverride(VolumetricFireTuning value) => _shadingOverride = value;

        public void SetShape(Shape value, float widthRadius, float jetLength = 6f, float safeRadius = 0f)
        {
            shape = value;
            radius = Mathf.Max(.05f, widthRadius);
            length = Mathf.Max(.05f, jetLength);
            innerRadius = Mathf.Clamp(safeRadius, 0f, radius);
        }

        internal void SetReadability(float heightMultiplier, float densityMultiplier)
        {
            _heightScale = heightMultiplier;
            _densityScale = densityMultiplier;
        }

        internal void SetGroundClip(Vector4 worldRect) => _groundClip = worldRect;

        internal void SetJetProfile(float startRadius, Vector2 wave)
        {
            _jetStartRadius = startRadius;
            _jetWave = wave;
        }

        internal void SetSweep(VolumetricFireSweep sweep, float jetHeight)
        {
            _sweep = sweep;
            _jetHeight = jetHeight;
        }

        internal void SetRing(float front, float safeRadius, float width, float height, float embers, float settled)
        {
            innerRadius = safeRadius;
            _ring = new Vector4(front, width, height, settled);
            _ringEmbers = embers;
        }

        public void Ignite()
        {
            _ignitedAt = Time.time;
            _extinguishedAt = float.PositiveInfinity;
        }

        internal void IgniteImmediately()
        {
            _ignitedAt = Time.time - tuning.ignitionSeconds;
            _extinguishedAt = float.PositiveInfinity;
        }

        public void Extinguish() => ExtinguishOver(ExtinguishSeconds);

        internal void ExtinguishOver(float seconds)
        {
            if (!float.IsPositiveInfinity(_extinguishedAt) || !tuning) return;
            _strengthAtExtinguish = Strength();
            _fadeDuration = seconds;
            _extinguishedAt = Time.time;
        }

        private float Strength()
        {
            if (!float.IsPositiveInfinity(_extinguishedAt))
                return _strengthAtExtinguish * (1f - Ease(Time.time - _extinguishedAt, _fadeDuration));
            return float.IsPositiveInfinity(_ignitedAt) ? 0f : Ease(Time.time - _ignitedAt, tuning.ignitionSeconds);
        }

        private static float Ease(float age, float duration) =>
            duration <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, age / duration);

        private void Present()
        {
            var strength = tuning ? Strength() : 0f;
            _renderer.enabled = strength > .001f && tuning.density > 0f;
            if (!_renderer.enabled) return;

            var height = Mathf.Max(.1f, tuning.height * _heightScale);
            var horizontal = radius + tuning.boundsPadding + (shape == Shape.Jet ? Mathf.Abs(_jetWave.x) : 0f);
            var top = shape switch
            {
                Shape.Pool => height * .56f * 1.45f,
                Shape.Jet => height * .65f + radius,
                Shape.Trail => height * .34f * 1.5f,
                Shape.Exterior => height * .57f * 1.5f,
                Shape.Sweep => Mathf.Max(_jetHeight, _sweep.Trail.z * 1.3f),
                Shape.ClosingRing => _ring.z * 1.55f,
                _ => height * 1.45f
            };
            var directional = shape is Shape.Jet or Shape.Trail;
            var min = new Vector3(-horizontal, 0f, directional ? 0f : -horizontal);
            var max = new Vector3(horizontal, top, directional ? length : horizontal);

            // The authored transform is the floor/emitter origin. The shader expands a unit cube
            // into the selected bound while the renderer uses the same world AABB for culling/sorting.
            var pose = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            var bounds = GeometryUtility.CalculateBounds(BoundsCorners(min, max), pose);
            _renderer.bounds = bounds;

            _properties.SetMatrix("_FireWorldToLocal", pose.inverse);
            _properties.SetMatrix("_FireLocalToWorld", pose);
            _properties.SetVector("_FireBoundsMin", min);
            _properties.SetVector("_FireBoundsMax", max);
            _properties.SetVector("_FireGroundClip", _groundClip);
            _properties.SetVector("_FireShape", new Vector4((int)shape, height, radius, length));
            var shading = _shadingOverride ? _shadingOverride : tuning;
            _properties.SetVector("_FireFlow", new Vector4(Time.time * tuning.speed + seed, tuning.turbulence, shading.noiseScale, tuning.density * _densityScale));
            _properties.SetVector("_FireLife", new Vector4(strength, innerRadius, _jetWave.x, _jetWave.y));
            _properties.SetVector("_FireQuality", new Vector4(tuning.raySamples, shading.colorBands, tuning.emission, _jetStartRadius));
            _properties.SetVector("_FireCel", new Vector4(shading.silhouetteSharpness, shading.paletteWarmth, 0f, 0f));
            if (shape == Shape.Sweep)
            {
                _properties.SetVector("_FireSweepShape", _sweep.Shape);
                _properties.SetVector("_FireSweepTiming", _sweep.Timing(Time.time));
                _properties.SetVector("_FireSweepTrail", _sweep.Trail);
                _properties.SetFloat("_FireJetHeight", _jetHeight);
            }
            if (shape == Shape.ClosingRing)
            {
                _properties.SetVector("_FireRing", _ring);
                _properties.SetFloat("_FireEmbers", _ringEmbers);
            }
            _properties.SetVector("_Cool", tuning.cool);
            _properties.SetVector("_Warm", tuning.warm);
            _properties.SetVector("_Hot", tuning.hot);
            _properties.SetVector("_Core", tuning.core);
            _renderer.SetPropertyBlock(_properties);
        }

        private readonly Vector3[] _corners = new Vector3[8];

        private Vector3[] BoundsCorners(Vector3 min, Vector3 max)
        {
            for (var i = 0; i < _corners.Length; i++)
                _corners[i] = new Vector3((i & 1) == 0 ? min.x : max.x,
                    (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
            return _corners;
        }
    }
}
