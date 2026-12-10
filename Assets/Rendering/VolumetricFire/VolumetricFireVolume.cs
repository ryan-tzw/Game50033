namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;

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
        [SerializeField] private FireLightFieldTuning lightField;

        private static readonly List<VolumetricFireVolume> Active = new();
        internal static IReadOnlyList<VolumetricFireVolume> ActiveVolumes => Active;
        internal FireLightFieldTuning LightField => lightField;
        internal float LightFieldFloor => _lightFieldFloor ?? transform.position.y;

        private float? _lightFieldFloor;

        internal bool IsExtendedLight => shape is Shape.ClosingRing or Shape.Sweep or Shape.Jet or Shape.Trail;

        private static readonly (int source, int target)[] PlanarVectors =
        {
            (Shader.PropertyToID("_FireShape"), Shader.PropertyToID("_FirePlanarShape")),
            (Shader.PropertyToID("_FireLife"), Shader.PropertyToID("_FirePlanarLife")),
            (Shader.PropertyToID("_FireFlow"), Shader.PropertyToID("_FirePlanarFlow")),
            (Shader.PropertyToID("_FireQuality"), Shader.PropertyToID("_FirePlanarQuality")),
            (Shader.PropertyToID("_FireGroundClip"), Shader.PropertyToID("_FirePlanarGroundClip")),
            (Shader.PropertyToID("_FireSweepShape"), Shader.PropertyToID("_FirePlanarSweepShape")),
            (Shader.PropertyToID("_FireSweepTiming"), Shader.PropertyToID("_FirePlanarSweepTiming")),
            (Shader.PropertyToID("_FireSweepTrail"), Shader.PropertyToID("_FirePlanarSweepTrail")),
            (Shader.PropertyToID("_FireRing"), Shader.PropertyToID("_FirePlanarRing")),
            (Shader.PropertyToID("_FireRingTiming"), Shader.PropertyToID("_FirePlanarRingTiming"))
        };
        private static readonly int WorldToLocalId = Shader.PropertyToID("_FireWorldToLocal");
        private static readonly int LocalToWorldId = Shader.PropertyToID("_FireLocalToWorld");
        private static readonly int PlanarWorldToLocalId = Shader.PropertyToID("_FirePlanarWorldToLocal");
        private static readonly int PlanarLocalToWorldId = Shader.PropertyToID("_FirePlanarLocalToWorld");
        private static readonly int JetHeightId = Shader.PropertyToID("_FireJetHeight");
        private static readonly int PlanarJetHeightId = Shader.PropertyToID("_FirePlanarJetHeight");
        private static readonly int LightSeedId = Shader.PropertyToID("_FireLightSeed");
        private Material _lightMaterial;
        private int _lightPass = -1;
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
        private Vector4 _ringTiming;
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

        internal void SetLightField(FireLightFieldTuning field, float floor)
        {
            lightField = field;
            _lightFieldFloor = floor;
        }

        internal bool CanIlluminate(int layerMask)
        {
            if (!LightField || !LightField.masterEnabled || LightField.intensity <= 0f || !_renderer.enabled ||
                (layerMask & (1 << gameObject.layer)) == 0) return false;

            var material = _renderer.sharedMaterial;
            if (material != _lightMaterial)
            {
                _lightMaterial = material;
                _lightPass = material ? material.FindPass("Fire Light Field") : -1;
            }
            return _lightPass >= 0;
        }

        internal void DrawIllumination(RasterCommandBuffer cmd, int instances = 1) =>
            cmd.DrawProcedural(Matrix4x4.identity, _lightMaterial, _lightPass, MeshTopology.Quads, 4, instances, _properties);

        internal void BindPlanarFootprint(RasterCommandBuffer cmd)
        {
            cmd.SetGlobalMatrix(PlanarWorldToLocalId, _properties.GetMatrix(WorldToLocalId));
            cmd.SetGlobalMatrix(PlanarLocalToWorldId, _properties.GetMatrix(LocalToWorldId));
            cmd.SetGlobalFloat(PlanarJetHeightId, _properties.GetFloat(JetHeightId));
            foreach (var (source, target) in PlanarVectors) cmd.SetGlobalVector(target, _properties.GetVector(source));
        }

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

        internal void SetRing(float front, float safeRadius, float width, float height, float embers, float settled,
            float spreadSeconds, float elapsed, float emission)
        {
            innerRadius = safeRadius;
            _ring = new Vector4(front, width, height, Mathf.SmoothStep(0f, 1f, settled));
            _ringTiming = new Vector4(spreadSeconds, elapsed, emission, 0f);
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
            var density = !tuning ? 0f : shape == Shape.ClosingRing ? _densityScale : tuning.density * _densityScale;
            _renderer.enabled = strength > .001f && (density > 0f || shape == Shape.Sweep && _sweep.Trail.w > 0f);
            if (!_renderer.enabled) return;

            var height = Mathf.Max(.1f, tuning.height * _heightScale);
            var horizontal = radius + tuning.boundsPadding + (shape == Shape.Jet ? Mathf.Abs(_jetWave.x) : 0f);
            var top = shape switch
            {
                Shape.Pool => height * (1.3f / .945f),
                Shape.Jet => height * .65f + radius,
                Shape.Trail => height * .34f * 1.5f,
                Shape.Exterior => height * .57f * 1.5f,
                Shape.Sweep => Mathf.Max(_jetHeight, _sweep.Trail.z * 1.59f * 1.5f),
                Shape.ClosingRing => _ring.z * 1.24f * 1.6f * (1f + .65f * (1f - _ring.w)),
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

            _properties.SetMatrix(WorldToLocalId, pose.inverse);
            _properties.SetMatrix(LocalToWorldId, pose);
            _properties.SetVector("_FireBoundsMin", min);
            _properties.SetVector("_FireBoundsMax", max);
            _properties.SetVector("_FireGroundClip", _groundClip);
            _properties.SetVector("_FireShape", new Vector4((int)shape, height, radius, length));
            var shading = _shadingOverride ? _shadingOverride : tuning;
            _properties.SetVector("_FireFlow", new Vector4(Time.time * tuning.speed + seed, tuning.turbulence, shading.noiseScale, density));
            _properties.SetVector("_FireLife", new Vector4(strength, innerRadius, _jetWave.x, _jetWave.y));
            _properties.SetVector("_FireQuality", new Vector4(tuning.raySamples, shading.colorBands, tuning.emission, _jetStartRadius));
            var poolAge = shape == Shape.Pool ? Mathf.Max(0f, Time.time - _ignitedAt) : 0f;
            _properties.SetVector("_FireCel", new Vector4(shading.silhouetteSharpness, shading.paletteWarmth, poolAge, 0f));
            if (shape == Shape.Sweep)
            {
                _properties.SetVector("_FireSweepShape", _sweep.Shape);
                _properties.SetVector("_FireSweepTiming", _sweep.Timing(Time.time));
                _properties.SetVector("_FireSweepTrail", _sweep.Trail);
                _properties.SetFloat(JetHeightId, _jetHeight);
            }
            if (shape == Shape.ClosingRing)
            {
                _properties.SetVector("_FireRing", _ring);
                _properties.SetVector("_FireRingTiming", _ringTiming);
                _properties.SetFloat("_FireEmbers", _ringEmbers);
            }
            if (LightField)
                _properties.SetFloat(LightSeedId, seed + transform.position.x * .37f + transform.position.z * .61f);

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
