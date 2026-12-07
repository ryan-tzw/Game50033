namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Rendering;

    [DisallowMultipleComponent]
    public sealed class TromboneZoneVisual : MonoBehaviour
    {
        [SerializeField] private TromboneTuning tuning;
        [SerializeField] private LineRenderer boundary;
        [SerializeField] private LineRenderer sweep;

        private const int Samples = 72;
        private const int Rings = 7;
        private readonly Vector3[] _vertices = new Vector3[Samples * Rings];
        private readonly Color[] _colors = new Color[Samples * Rings];
        private readonly Vector3[] _directions = new Vector3[Samples];
        private Mesh _mesh;
        private float _startedAt, _consumedAt;
        private const float ConsumeDuration = .3f;
        private Color _tint;

        private void Awake()
        {
            var surface = new GameObject("Command Zone energy") { layer = boundary.gameObject.layer };
            surface.transform.SetParent(transform, false);
            var renderer = surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = tuning.presentation.effectMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingLayerID = boundary.sortingLayerID;
            renderer.sortingOrder = boundary.sortingOrder;
            _mesh = new Mesh { name = "Command Zone energy" };
            _mesh.MarkDynamic();
            surface.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var indices = new int[6 * Samples * (Rings - 1)];
            for (int i = 0; i < Samples; i++)
            {
                var angle = i * Mathf.PI * 2f / Samples;
                _directions[i] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                for (int ring = 0; ring < Rings - 1; ring++)
                {
                    int a = ring * Samples + i;
                    int b = ring * Samples + (i + 1) % Samples;
                    int index = (ring * Samples + i) * 6;
                    indices[index] = a;
                    indices[index + 1] = a + Samples;
                    indices[index + 2] = b;
                    indices[index + 3] = b;
                    indices[index + 4] = a + Samples;
                    indices[index + 5] = b + Samples;
                }
            }
            _mesh.vertices = _vertices;
            _mesh.triangles = indices;
            boundary.enabled = sweep.enabled = false;
        }

        private void OnEnable()
        {
            _startedAt = Time.time;
            _consumedAt = float.PositiveInfinity;
            var owner = GetComponentInParent<TromboneCommandZone>().PresentationOwner;
            _tint = owner ? owner.CharacterTint : Color.cyan;
            Draw();
        }

        internal float PlayConsumption()
        {
            _consumedAt = Time.time;
            return ConsumeDuration;
        }

        private void LateUpdate() => Draw();
        private void OnDestroy() => Destroy(_mesh);

        private void Draw()
        {
            if (_mesh == null) return;
            var settings = tuning.presentation;
            var age = Time.time - _startedAt;
            var deploy = Mathf.Clamp01(age / settings.zoneDeployDuration);
            var consume = Mathf.Clamp01((Time.time - _consumedAt) / ConsumeDuration);
            float pulse = Mathf.SmoothStep(0f, 1f, deploy);
            float radius = tuning.commandZone.radius * (1f - .65f * consume * consume);
            Color tint = Color.Lerp(_tint, Color.white, consume * .65f);
            for (int ring = 0; ring < Rings; ring++)
            {
                float u = ring switch { 0 => 0f, 1 => .28f, 2 => .52f, 3 => .74f, 4 => .91f, 5 => .978f, _ => 1f };
                float rim = ring == 5 ? settings.zoneOpacity : 0f;
                for (int i = 0; i < Samples; i++)
                {
                    int index = ring * Samples + i;
                    _vertices[index] = _directions[i] * (u * radius) + Vector3.up * settings.zoneHeight;
                    float ripple = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(u - pulse) * 5f);
                    float current = .66f + .25f * Mathf.Sin(i * .262f + ring * 2.1f - age * 2.8f);
                    float accent = ring == 5 ? .75f + .25f * Mathf.Sin(i * .524f - age * 3f) : 1f;
                    var ink = Color.Lerp(tint, Color.white, rim * .33f + ripple * (1f - deploy) * .5f);
                    ink.a = ring == Rings - 1 ? 0f : (rim * accent + settings.zoneInteriorOpacity * current
                        + ripple * (1f - deploy) * .52f) * (1f - consume);
                    _colors[index] = ink;
                }
            }
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.RecalculateBounds();
        }
    }
}
