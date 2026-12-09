namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    // owns the shared quad and recycled renderers for one scene.
    internal sealed class ProceduralHitImpact : MonoBehaviour
    {
        private sealed class Impact
        {
            public MeshRenderer Renderer;
            public Vector3 Direction;
            public float StartTime;
            public float Duration;
            public Vector4 Parameters;
            public Vector4 EnergyColor;
            public Vector4 CoreColor;
        }

        private static readonly Dictionary<int, ProceduralHitImpact> Pools = new();
        private static readonly int ParametersId = Shader.PropertyToID("_ImpactParameters");
        private static readonly int AgeId = Shader.PropertyToID("_ImpactAge");
        private static readonly int EnergyColorId = Shader.PropertyToID("_EnergyColor");
        private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");

        private readonly List<Impact> _active = new();
        private readonly Stack<Impact> _available = new();
        private MaterialPropertyBlock _properties;
        private Mesh _mesh;
        private int _sceneHandle;
        private uint _nextSeed;

        public static void Play(in HitEffectRequest hit, ProceduralHitImpactTuning tuning, int layer)
        {
            var sceneHandle = SceneManager.GetActiveScene().handle;
            if (!Pools.TryGetValue(sceneHandle, out var pool) || pool == null)
            {
                pool = new GameObject("Procedural Hit Impacts").AddComponent<ProceduralHitImpact>();
                pool._sceneHandle = sceneHandle;
                Pools[sceneHandle] = pool;
            }

            pool.Spawn(hit, tuning, layer);
        }

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            _mesh = new Mesh
            {
                name = "Hit impact quad",
                vertices = new Vector3[] { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(-0.5f, 0.5f), new(0.5f, 0.5f) },
                uv = new Vector2[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                triangles = new[] { 0, 2, 1, 2, 3, 1 }
            };
            _mesh.UploadMeshData(true);
        }

        private void OnDestroy()
        {
            if (Pools.TryGetValue(_sceneHandle, out var pool) && pool == this)
                Pools.Remove(_sceneHandle);
            Destroy(_mesh);
        }

        private void Spawn(in HitEffectRequest hit, ProceduralHitImpactTuning tuning, int layer)
        {
            if (!_available.TryPop(out var impact))
            {
                var quad = new GameObject("Hit Impact");
                quad.transform.SetParent(transform, false);
                quad.AddComponent<MeshFilter>().sharedMesh = _mesh;
                var renderer = quad.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                impact = new Impact { Renderer = renderer };
            }

            var style = tuning.GetStyle(hit.DamageType);
            var variant = hit.DamageType switch
            {
                HitEffectRequest.Type.Big => 11,
                HitEffectRequest.Type.Resonance => 4,
                _ => 10
            };
            var linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            var quadTransform = impact.Renderer.transform;
            quadTransform.position = hit.Point;
            quadTransform.localScale = Vector3.one * Mathf.Max(0.01f, style.quadSize);
            impact.Renderer.gameObject.layer = layer;
            impact.Renderer.sharedMaterial = tuning.material;
            impact.Direction = hit.Direction;
            impact.StartTime = Time.time;
            impact.Duration = Mathf.Max(0.01f, style.duration);
            // keep cosmetic variation independent of the gameplay RNG.
            impact.Parameters = new Vector4(variant, style.directionalInfluence, ++_nextSeed % 997, style.fragments);
            impact.EnergyColor = linear ? style.energyColor.linear : style.energyColor;
            impact.CoreColor = linear ? style.coreColor.linear : style.coreColor;
            Draw(impact, Camera.main, 0f);
            _active.Add(impact);
            enabled = true;
        }

        private void LateUpdate()
        {
            var camera = Camera.main;
            var now = Time.time;
            for (var i = _active.Count - 1; i >= 0; i--)
            {
                var impact = _active[i];
                var age = now - impact.StartTime;
                if (age >= impact.Duration)
                {
                    impact.Renderer.enabled = false;
                    _available.Push(impact);
                    _active.RemoveAt(i);
                    continue;
                }

                Draw(impact, camera, age);
            }

            enabled = _active.Count > 0;
        }

        private void Draw(Impact impact, Camera camera, float age)
        {
            impact.Renderer.enabled = camera != null;
            if (camera == null) return;

            var view = camera.transform;
            var x = Vector3.Dot(impact.Direction, view.right);
            var y = Vector3.Dot(impact.Direction, view.up);
            var hasHeading = x * x + y * y > 0.000001f;
            var angle = hasHeading ? Mathf.Atan2(y, x) * Mathf.Rad2Deg : 0f;
            impact.Renderer.transform.rotation = view.rotation * Quaternion.AngleAxis(angle, Vector3.forward);

            var parameters = impact.Parameters;
            if (!hasHeading) parameters.y = 0f;
            _properties.SetVector(ParametersId, parameters);
            _properties.SetVector(AgeId, new Vector4(age / impact.Duration, age * 1000f, 0f, 0f));
            _properties.SetVector(EnergyColorId, impact.EnergyColor);
            _properties.SetVector(CoreColorId, impact.CoreColor);
            impact.Renderer.SetPropertyBlock(_properties);
        }
    }
}
