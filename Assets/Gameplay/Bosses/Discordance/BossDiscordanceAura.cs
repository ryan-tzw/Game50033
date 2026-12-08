using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Game50033.DiscordanceVisualFeedback;

namespace Game50033
{
    [RequireComponent(typeof(BossDiscordance))]
    [DisallowMultipleComponent]
    public sealed class BossDiscordanceAura : MonoBehaviour
    {
        private const float Tau = 2f * Mathf.PI;
        private static readonly int Impression = Shader.PropertyToID("_InkImpression");
        private static readonly int InkTint = Shader.PropertyToID("_InkTint");
        private static readonly int InkOffset = Shader.PropertyToID("_InkOffset");
        private static readonly int SpriteRotation = Shader.PropertyToID("_SpriteRotation");
        private static readonly int SpritePivot = Shader.PropertyToID("_SpritePivot");

        [SerializeField] private DiscordanceVisualTuning tuning;
        [SerializeField] private SpriteRenderer body;
        [SerializeField, Min(.1f)] private float auraScale = 1f;
        [SerializeField] private Vector3 auraOffset;

        private readonly DiscordanceVisualFeedback _feedback = new();
        private readonly List<Vector3> _vertices = new(2400);
        private readonly List<Color32> _colors = new(2400);
        private readonly List<int> _indices = new(2400);
        private readonly List<Vector2> _spriteOutline = new(128);
        private readonly SpriteRenderer[] _impressions = new SpriteRenderer[2];
        private BossDiscordance _meter;
        private Camera _camera;
        private MeshRenderer _ink;
        private Mesh _mesh;
        private MaterialPropertyBlock _properties, _bodyProperties;
        private Matrix4x4 _worldToInk;
        private Vector3 _centre, _cameraForward, _cameraRight;
        private float _unit, _radius, _time;
        private Sprite _measuredSprite;
        private Bounds _spriteBounds, _smoothedBounds;

        private void Awake()
        {
            _meter = GetComponent<BossDiscordance>();
            if (!body) body = GetComponentInChildren<SpriteRenderer>(true);
        }

        private void OnEnable()
        {
            _feedback.Bind(_meter);
            _meter.PresentationCleared += Hide;
        }

        private void OnDisable()
        {
            _feedback.Bind(null);
            if (_meter != null) _meter.PresentationCleared -= Hide;
            Hide();
        }

        private void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
        }

        private void Hide()
        {
            if (_ink) _ink.enabled = false;
            foreach (var impression in _impressions)
                if (impression) impression.enabled = false;
        }

        private void LateUpdate()
        {
            if (!_meter.IsActive || _meter.Level == 0 || !tuning || !tuning.auraMaterial
                || !body || !body.enabled || !body.sprite || !body.gameObject.activeInHierarchy
                || body.forceRenderingOff)
            {
                Hide();
                return;
            }

            if (!_camera || !_camera.isActiveAndEnabled) _camera = Camera.main;
            if (!_camera) { Hide(); return; }

            if (!_ink) CreateInk();
            var source = body.transform;
            var scale = source.lossyScale;
            var bounds = MeasureBody(body.sprite);
            var height = Mathf.Max(.05f, bounds.size.y * Mathf.Abs(scale.y));
            var width = bounds.size.x * Mathf.Abs(scale.x);
            var camera = _camera.transform;
            _cameraForward = camera.forward;
            _cameraRight = camera.right;
            _centre = source.position + _cameraRight * (bounds.center.x * Mathf.Abs(scale.x) * (body.flipX ? -1f : 1f))
                + camera.up * (bounds.center.y * Mathf.Abs(scale.y) * (body.flipY ? -1f : 1f)) + auraOffset;
            _radius = Mathf.Max(width * .57f, height * .30f) * auraScale;
            _unit = height / 2.2f * auraScale;
            _time = Time.time * tuning.motionSpeed;
            _worldToInk = _ink.transform.worldToLocalMatrix;
            _vertices.Clear();
            _indices.Clear();
            _colors.Clear();

            var level = Mathf.Min(3, _meter.Level);
            var release = Ease(_feedback.ReleaseProgress(tuning.resonanceDuration));
            var silence = Mathf.Lerp(1f - tuning.resonanceSuppression, 1f, release);
            var energy = Mathf.Min(1.7f, tuning.Intensity(level));
            if (energy * silence > .001f)
            {
                DrawShards(level, energy, silence);
                for (var track = 0; track < level; track++) DrawStroke(track, level, energy, silence);
            }
            var pulse = _feedback.PulseProgress(tuning.thresholdPulseDuration);
            if (pulse < 1f) DrawPulse(pulse, energy * tuning.thresholdPulseStrength * silence);

            _ink.enabled = _vertices.Count > 0;
            if (_ink.enabled)
            {
                _mesh.Clear();
                _mesh.SetVertices(_vertices);
                _mesh.SetColors(_colors);
                _mesh.SetTriangles(_indices, 0);
            }
            PresentImpressions(level == 3 ? energy * silence : 0f);
        }

        private Bounds MeasureBody(Sprite sprite)
        {
            var first = !_measuredSprite;
            if (_measuredSprite != sprite)
            {
                _measuredSprite = sprite;
                _spriteBounds = sprite.bounds;
                var largestArea = 0f;
                // Trim transparent padding and ignore disconnected specks without reading atlas pixels.
                for (var shape = 0; shape < sprite.GetPhysicsShapeCount(); shape++)
                {
                    sprite.GetPhysicsShape(shape, _spriteOutline);
                    if (_spriteOutline.Count < 3) continue;
                    var min = _spriteOutline[0];
                    var max = min;
                    foreach (var point in _spriteOutline)
                    {
                        min = Vector2.Min(min, point);
                        max = Vector2.Max(max, point);
                    }
                    var size = max - min;
                    var area = size.x * size.y;
                    if (area <= largestArea) continue;
                    largestArea = area;
                    _spriteBounds = new Bounds((min + max) * .5f, size);
                }
            }
            var blend = first ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 24f);
            _smoothedBounds.center = Vector3.Lerp(_smoothedBounds.center, _spriteBounds.center, blend);
            _smoothedBounds.size = Vector3.Lerp(_smoothedBounds.size, _spriteBounds.size, blend);
            return _smoothedBounds;
        }

        private void DrawShards(int level, float energy, float silence)
        {
            var baseCount = level == 3 ? 55 : level == 2 ? 28 : 12;
            var count = Mathf.Min(100, Mathf.RoundToInt(baseCount * tuning.shardDensity));
            for (var i = 0; i < count; i++)
            {
                var group = i / 5;
                var clock = _time * (.72f + Hash(group + 4f) * .35f) / (tuning.shardLifetime * 2f) + Hash(group + 18f);
                var cycle = Mathf.Floor(clock);
                var life = (clock - cycle) * 2.25f;
                if (life >= 1f) continue;
                var seed = i + cycle * 71f;
                var angle = Hash(seed + 1f) * Tau;
                var radial = Radial(angle);
                var reach = _unit * tuning.shardReach;
                var y = (Hash(seed + 2f) - .5f) * 1.5f * _unit;
                var travel = (.25f + Hash(seed + 5f) * .56f) * life * energy * reach;
                var a = _centre + radial * (_radius * (.58f + Hash(seed + 8f) * .52f) + travel)
                    + Vector3.up * (y + life * .35f * reach);
                var b = a + radial * ((.08f + Hash(seed + 3f) * .25f) * reach * energy * (1f - .48f * life))
                    + Vector3.up * ((.04f + Hash(seed + 6f) * .14f) * reach);
                var width = (.011f + Hash(seed + 9f) * .030f) * _unit * energy;
                var alpha = Ease(life / .12f) * (1f - Ease((life - .35f) / .65f)) * Mathf.Min(1f, energy) * silence;
                var ink = Color.Lerp(tuning.violetInk, tuning.lilacInk, Hash(seed + 11f));
                Blade(a - _cameraRight * .035f * _unit, b - _cameraRight * .035f * _unit, width * 1.25f, tuning.darkInk, alpha * .8f);
                Blade(a, b, width, ink, alpha);
                Blade(Vector3.Lerp(a, b, .16f), Vector3.Lerp(a, b, .78f), width * .3f, tuning.lilacInk, alpha * .55f);
            }
        }

        // The tail always follows the head towards the same endpoint. No mesh is emitted in the gap.
        internal static Vector2 StrokeInterval(float cycle)
        {
            if (cycle >= .86f) return Vector2.one;
            if (cycle < .44f) return new Vector2(0f, Ease(cycle / .44f));
            return new Vector2(Ease((cycle - .44f) / .42f), 1f);
        }

        private void DrawStroke(int track, int tracks, float energy, float silence)
        {
            var cycle = Mathf.Repeat(_time * (.55f + track * .11f) * tuning.strokeRate + Hash(track + 9f), 1f);
            var interval = StrokeInterval(cycle);
            var tail = interval.x;
            var head = interval.y;
            var extent = head - tail;
            if (extent <= .000001f) return;

            var direction = track % 2 == 0 ? 1f : -1f;
            var phase = _time * (.9f + energy * .65f) * direction + track * 2.15f;
            var span = (1.9f + energy * .60f) * direction;
            var radius = _radius * (1f + track * .12f) * tuning.strokeRadius;
            var baseY = ((track - (tracks - 1) * .5f) * .33f) * _unit;
            var rise = .50f * direction * _unit;
            var width = (.022f + energy * .018f) * Ease(extent / .10f) * _unit * tuning.strokeWidth;
            DrawJoinedStrip(width * 1.55f, -.04f * _unit, tuning.darkInk, .75f * silence);
            DrawJoinedStrip(width, 0f, tuning.brightInk, .92f * silence);
            DrawJoinedStrip(width * .32f, 0f, tuning.lilacInk, .95f * silence);

            if (cycle < .44f || tuning.shardDensity <= 0f) return;
            var progress = (cycle - .44f) / .42f;
            var envelope = Ease(progress / .18f) * Ease((1f - progress) / .24f);
            var origin = Sample(tail);
            var backward = -Tangent(tail).normalized;
            var side = Side(backward);
            var count = Mathf.Min(24, Mathf.RoundToInt((5f + tracks * 2f) * tuning.shardDensity));
            for (var i = 0; i < count; i++)
            {
                var seed = i + track * 37f;
                var distance = (.065f + Hash(seed + 8f) * .19f) * progress * _unit * tuning.shardReach;
                var a = origin + backward * distance + side * ((Hash(seed + 6f) - .5f) * .08f * _unit);
                var b = a + backward * ((.055f + Hash(seed + 10f) * .11f) * _unit)
                    + side * ((Hash(seed + 11f) - .5f) * .06f * _unit);
                var alpha = (.40f + .30f * (1f - progress)) * envelope * Mathf.Min(1f, energy) * silence;
                Blade(a, b, (.012f + Hash(seed + 13f) * .015f) * energy * _unit, tuning.brightInk, alpha);
            }

            Vector3 Sample(float u) => _centre + Radial(phase + u * span) * radius + Vector3.up * (baseY + (u - .5f) * rise);

            Vector3 Tangent(float u)
            {
                var angle = phase + u * span;
                return new Vector3(-Mathf.Sin(angle) * radius * span, rise, Mathf.Cos(angle) * radius * span);
            }

            void DrawJoinedStrip(float halfWidth, float yOffset, Color ink, float alpha)
            {
                const int segments = 22;
                var tint = WithAlpha(ink, alpha);
                var previous = AddEdge(tail);
                for (var i = Mathf.FloorToInt(tail * segments) + 1; i < segments && i / (float)segments < head; i++)
                    Join(i / (float)segments);
                Join(head);

                int AddEdge(float u)
                {
                    var p = Sample(u) + Vector3.up * yOffset;
                    var side = Side(Tangent(u)) * halfWidth;
                    var index = _vertices.Count;
                    Vertex(p + side, tint);
                    Vertex(p - side, tint);
                    return index;
                }

                void Join(float u)
                {
                    var next = AddEdge(u);
                    Triangle(previous, previous + 1, next);
                    Triangle(previous + 1, next + 1, next);
                    previous = next;
                }
            }
        }

        private void DrawPulse(float progress, float power)
        {
            var radius = _radius * (.70f + progress * 1.55f);
            var alpha = (1f - Ease(progress)) * Mathf.Min(1f, power);
            for (var i = 0; i < 36; i++)
            {
                if (i % 8 >= 5) continue;
                var angle = i * Tau / 36f + _time * .32f;
                var jitter = (Hash(i + 19f) - .5f) * .17f * _unit;
                var a = _centre + Radial(angle) * (radius + jitter);
                var b = _centre + Radial(angle + Tau / 36f) * (radius + jitter + .09f * _unit) + Vector3.up * (.07f * _unit);
                Blade(a, b, (.037f + .025f * power) * _unit, tuning.darkInk, alpha);
                Blade(a, Vector3.Lerp(a, b, .8f), .019f * _unit, tuning.lilacInk, alpha * .8f);
            }
        }

        private void Blade(Vector3 a, Vector3 b, float width, Color tint, float alpha)
        {
            if (alpha <= .002f) return;
            var side = Side(b - a) * width;
            var index = _vertices.Count;
            var color = WithAlpha(tint, alpha);
            Vertex(a, color);
            Vertex(Vector3.Lerp(a, b, .28f) + side, color);
            Vertex(b, color);
            Vertex(Vector3.Lerp(a, b, .6f) - side * .55f, color);
            Triangle(index, index + 1, index + 2);
            Triangle(index, index + 2, index + 3);
        }

        private Vector3 Side(Vector3 direction)
        {
            var side = Vector3.Cross(direction, _cameraForward);
            return side.sqrMagnitude > .000001f ? side.normalized : _cameraRight;
        }

        private static Vector3 Radial(float angle) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

        private void Vertex(Vector3 world, Color32 color)
        {
            _vertices.Add(_worldToInk.MultiplyPoint3x4(world));
            _colors.Add(color);
        }

        private void Triangle(int a, int b, int c)
        {
            _indices.Add(a);
            _indices.Add(b);
            _indices.Add(c);
        }

        private static Color32 WithAlpha(Color tint, float opacity)
        {
            tint.a *= Mathf.Clamp01(opacity);
            return tint;
        }

        private void CreateInk()
        {
            var child = new GameObject("Discordance strokes and shards") { layer = body.gameObject.layer };
            child.transform.SetParent(transform, false);
            _mesh = new Mesh { name = "Discordance ink geometry" };
            _mesh.MarkDynamic();
            child.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _ink = child.AddComponent<MeshRenderer>();
            Configure(_ink);
        }

        private void Configure(Renderer renderer)
        {
            renderer.sharedMaterial = tuning.auraMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingLayerID = body.sortingLayerID;
            renderer.sortingOrder = body.sortingOrder + 1;
        }

        private void PresentImpressions(float energy)
        {
            if (energy <= .001f)
            {
                foreach (var impression in _impressions)
                    if (impression) impression.enabled = false;
                return;
            }

            _properties ??= new MaterialPropertyBlock();
            _bodyProperties ??= new MaterialPropertyBlock();
            body.GetPropertyBlock(_bodyProperties);
            var material = body.sharedMaterial;
            var rotation = _bodyProperties.HasFloat(SpriteRotation) ? _bodyProperties.GetFloat(SpriteRotation)
                : material && material.HasProperty(SpriteRotation) ? material.GetFloat(SpriteRotation) : 0f;
            var pivot = _bodyProperties.HasVector(SpritePivot) ? _bodyProperties.GetVector(SpritePivot)
                : material && material.HasProperty(SpritePivot) ? material.GetVector(SpritePivot) : Vector4.zero;
            var beat = .5f + .5f * Mathf.Sin(_time * 8.6f);
            var distance = (.025f + .10f * energy) * (.35f + beat * beat * .65f) * .55f * _unit * tuning.overprintOffset;
            for (var i = 0; i < _impressions.Length; i++)
            {
                if (!_impressions[i])
                {
                    var child = new GameObject("Discordance silhouette overprint") { layer = body.gameObject.layer };
                    child.transform.SetParent(body.transform, false);
                    _impressions[i] = child.AddComponent<SpriteRenderer>();
                    Configure(_impressions[i]);
                }
                var impression = _impressions[i];
                impression.sprite = body.sprite;
                impression.maskInteraction = body.maskInteraction;
                impression.sortingLayerID = body.sortingLayerID;
                impression.sortingOrder = body.sortingOrder + 1;
                impression.enabled = distance > .001f;
                var tint = i == 0 ? tuning.darkInk : tuning.brightInk;
                tint.a *= body.color.a * Mathf.Clamp01(energy * (i == 0 ? .38f : .26f));
                _properties.SetColor(InkTint, tint);
                _properties.SetVector(Impression, new Vector4(body.flipX ? -1f : 1f, body.flipY ? -1f : 1f, rotation, 1f));
                _properties.SetVector(SpritePivot, pivot);
                _properties.SetVector(InkOffset, new Vector4(distance * (i == 0 ? -1f : 1.5f),
                    distance * (i == 0 ? .4f : -.3f), (.06f + i * .055f) * _unit, 0f));
                impression.SetPropertyBlock(_properties);
            }
        }
    }
}
