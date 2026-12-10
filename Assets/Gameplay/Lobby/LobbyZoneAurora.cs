namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Rendering;

    [DisallowMultipleComponent]
    public sealed class LobbyZoneAurora : MonoBehaviour
    {
        private const int Segments = 96;
        private static readonly int Geometry = Shader.PropertyToID("_Geometry");
        private static readonly int State = Shader.PropertyToID("_State");
        private static readonly int Rings = Shader.PropertyToID("_Rings");
        private static readonly int Style = Shader.PropertyToID("_Style");
        private static readonly int ZoneTint = Shader.PropertyToID("_ZoneTint");
        private static readonly int Highlight = Shader.PropertyToID("_Highlight");
        private static readonly int CurtainOpacity = Shader.PropertyToID("_CurtainOpacity");

        [SerializeField] private LobbyTuning tuning;
        [SerializeField] private Material material;
        [SerializeField, Min(0f)] private float floorHeight;

        private StartZone _start;
        private UnreadyZone _unready;
        private MeshRenderer _renderer;
        private Mesh _mesh;
        private MaterialPropertyBlock _properties;
        private Vector4 _geometry;
        private float _completedAt = -1f;
        private float _startSweep;
        private float _unreadyBlend;
        private TrainingZone _training;
        private float _trainingRadius;
        private bool _trainingOpen;

        internal static LobbyZoneAurora CreateTrainingMarker(TrainingZone zone, LobbyTuning tuning, Material material,
            float radius, float floorHeight)
        {
            // Keep the curtain's usual fade-out when tutorial progression disables the trigger.
            var host = new GameObject(zone.name + " aurora");
            host.transform.SetParent(zone.transform.parent, false);
            host.transform.SetPositionAndRotation(zone.transform.position, Quaternion.identity);
            var aurora = host.AddComponent<LobbyZoneAurora>();
            aurora.tuning = tuning;
            aurora.material = material;
            aurora.floorHeight = floorHeight;
            aurora._training = zone;
            aurora._trainingRadius = radius;
            aurora.BuildRenderer();
            return aurora;
        }

        internal void OpenTrainingMarker()
        {
            _trainingOpen = true;
            enabled = true;
        }

        internal void CloseTrainingMarker() => _trainingOpen = false;

        private void Awake()
        {
            _start = GetComponent<StartZone>();
            _unready = GetComponent<UnreadyZone>();
            if (_start || _unready) BuildRenderer();
        }

        private void BuildRenderer()
        {
            int layer = LayerMask.NameToLayer("PixelWorldVFX");
            if (!tuning || !material || layer < 0) return;

            var visual = new GameObject("Zone aurora") { layer = layer };
            visual.transform.SetParent(transform, false);
            _mesh = BuildMesh();
            visual.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = visual.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _properties = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            if (_renderer) _renderer.enabled = true;
        }

        private void OnDisable()
        {
            _startSweep = 0f;
            _unreadyBlend = 0f;
            if (_renderer) _renderer.enabled = false;
        }

        private void LateUpdate()
        {
            if (!_renderer) return;

            var settings = tuning.zoneAurora;
            float age = 0f;
            bool complete = _start && _start.HasStarted;
            if (complete)
            {
                if (_completedAt < 0f) _completedAt = Time.unscaledTime;
                age = Mathf.Clamp01((Time.unscaledTime - _completedAt) / Mathf.Max(.01f, settings.completionPulseSeconds));
            }
            _renderer.enabled = age < 1f;
            if (!_renderer.enabled) return;

            float radius = _start ? _start.Radius : _unready ? _unready.Radius : _trainingRadius;
            float height = settings.curtainHeight * (_start ? 1f : settings.unreadyHeightMultiplier);
            float halfWidth = Mathf.Min(settings.haloHalfWidth, radius * .95f);
            SetGeometry(radius, height, halfWidth);

            float progress = 1f;
            float curtainOpacity = 1f;
            if (_start)
            {
                float countdown = _start.CountdownProgress;
                float duration = Mathf.Max(.001f, _start.CountdownSeconds);
                // During re-entry the curtain meets the new countdown without snapping to zero.
                _startSweep = Mathf.Max(countdown,
                    _startSweep - Time.deltaTime * settings.startRewindSpeedMultiplier / duration);
                progress = _startSweep;
                if (!complete && settings.startFadeInSeconds > 0f)
                    curtainOpacity = Mathf.SmoothStep(0f, 1f, progress * duration / settings.startFadeInSeconds);
            }
            else
            {
                bool active = _unready ? _unready.IsCountingDown : _trainingOpen && _training.PlayersInside > 0;
                float target = active ? 1f : 0f;
                float duration = active ? settings.unreadyFadeInSeconds : settings.unreadyFadeOutSeconds;
                _unreadyBlend = duration > 0f
                    ? Mathf.MoveTowards(_unreadyBlend, target, Time.deltaTime / duration)
                    : target;
                curtainOpacity = Mathf.SmoothStep(0f, 1f, _unreadyBlend);
                if (_training && !_trainingOpen && _unreadyBlend <= 0f)
                {
                    enabled = false;
                    return;
                }
            }
            var title = _start ? tuning.onwardTitle : tuning.changeClassTitle;
            _properties.SetVector(State, new Vector4(progress, _start && !complete ? 1f : 0f,
                complete ? Mathf.Sin(age * Mathf.PI) : 0f, 1f - Mathf.SmoothStep(0f, 1f, age)));
            _properties.SetVector(Rings, new Vector4(settings.upwardSpeed, settings.ringsPerHeight,
                settings.ringWidth, settings.crestWidth));
            _properties.SetVector(Style, new Vector4(settings.intensity, settings.idleHaloVisibility,
                settings.toonStylisation, settings.lightLevels));
            _properties.SetFloat("_CrestIntensity", settings.crestIntensity);
            _properties.SetFloat(CurtainOpacity, curtainOpacity);
            _properties.SetColor(ZoneTint, title.tint);
            _properties.SetColor(Highlight, title.highlight);
            _renderer.SetPropertyBlock(_properties);
        }

        private void SetGeometry(float radius, float height, float halfWidth)
        {
            var geometry = new Vector4(radius, height, halfWidth, floorHeight);
            if (_geometry != geometry)
            {
                _geometry = geometry;
                float diameter = 2f * (radius + halfWidth);
                _mesh.bounds = new Bounds(Vector3.up * (floorHeight + height * .5f),
                    new Vector3(diameter, height + .02f, diameter));
                _properties.SetVector(Geometry, geometry);
            }
        }

        private void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
        }

        // Each surface has two rows. UV.x follows the clockwise angle from the rear of the zone.
        // Geometry is sized by the shader so visual tuning requires no mesh rebuild.
        private static Mesh BuildMesh()
        {
            int rowPair = (Segments + 1) * 2;
            var positions = new Vector3[rowPair * 2];
            var uv = new Vector2[positions.Length];
            var triangles = new int[Segments * 12];
            for (int surface = 0; surface < 2; surface++)
            {
                for (int i = 0; i <= Segments; i++)
                {
                    float u = (float)i / Segments;
                    float angle = (u - .0625f) * Mathf.PI * 2f;
                    int index = surface * rowPair + i * 2;
                    positions[index] = positions[index + 1] = new Vector3(Mathf.Sin(angle), surface, Mathf.Cos(angle));
                    uv[index] = new Vector2(u, 0f);
                    uv[index + 1] = new Vector2(u, 1f);
                    if (i == Segments) continue;
                    int face = (surface * Segments + i) * 6;
                    triangles[face] = index;
                    triangles[face + 1] = index + 1;
                    triangles[face + 2] = index + 2;
                    triangles[face + 3] = index + 2;
                    triangles[face + 4] = index + 1;
                    triangles[face + 5] = index + 3;
                }
            }

            return new Mesh { name = "Lobby zone curtain and halo", vertices = positions, uv = uv, triangles = triangles };
        }
    }
}
