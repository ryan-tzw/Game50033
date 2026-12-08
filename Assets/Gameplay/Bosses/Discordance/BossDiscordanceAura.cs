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
        private static readonly int InkScale = Shader.PropertyToID("_InkScale");
        private static readonly int SpriteRotation = Shader.PropertyToID("_SpriteRotation");
        private static readonly int SpritePivot = Shader.PropertyToID("_SpritePivot");

        [SerializeField] private DiscordanceVisualTuning tuning;
        [SerializeField] private SpriteRenderer body;
        [SerializeField, Min(.1f)] private float auraScale = 1f;
        [SerializeField] private Vector3 auraOffset;

        private readonly DiscordanceVisualFeedback _feedback = new();
        private readonly List<Vector3> _vertices = new(2400);
        private readonly List<Color32> _colors = new(2400);
        private readonly List<Vector3> _uvs = new(2400);
        private readonly List<int> _indices = new(2400);
        private readonly List<Vector2> _spriteOutline = new(128);
        private readonly SpriteRenderer[] _impressions = new SpriteRenderer[2];
        private BossDiscordance _meter;
        private Camera _camera;
        private MeshRenderer _ink, _rear;
        private Mesh _mesh, _rearMesh;
        private MaterialPropertyBlock _properties, _bodyProperties;
        private Matrix4x4 _worldToInk;
        private Vector3 _centre, _cameraForward, _cameraRight, _cameraUp;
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
            if (_rearMesh) Destroy(_rearMesh);
        }

        private void Hide()
        {
            if (_ink) _ink.enabled = false;
            if (_rear) _rear.enabled = false;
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

            if (!_ink)
            {
                _ink = CreateInk("Discordance strokes and shards", body.sortingOrder + 1, out _mesh);
                _rear = CreateInk("Discordance rising field", body.sortingOrder - 3, out _rearMesh);
            }
            var source = body.transform;
            var scale = source.lossyScale;
            var bounds = MeasureBody(body.sprite);
            var height = Mathf.Max(.05f, bounds.size.y * Mathf.Abs(scale.y));
            var width = bounds.size.x * Mathf.Abs(scale.x);
            var camera = _camera.transform;
            _cameraForward = camera.forward;
            _cameraRight = camera.right;
            _cameraUp = camera.up;
            _centre = source.position + _cameraRight * (bounds.center.x * Mathf.Abs(scale.x) * (body.flipX ? -1f : 1f))
                + camera.up * (bounds.center.y * Mathf.Abs(scale.y) * (body.flipY ? -1f : 1f)) + auraOffset;
            _radius = Mathf.Max(width * .57f, height * .30f) * auraScale;
            _unit = height / 2.2f * auraScale;
            _time = Time.time * tuning.motionSpeed;
            var level = Mathf.Min(3, _meter.Level);
            var release = Ease(_feedback.ReleaseProgress(tuning.resonanceDuration));
            var silence = Mathf.Lerp(1f - tuning.resonanceSuppression, 1f, release);
            var energy = Mathf.Min(1.7f, tuning.Intensity(level));
            var strength = Mathf.Min(1.45f, energy * silence / (level == 1 ? .45f : level == 2 ? .95f : 1.42f));
            var pulse = 1f - Ease(_feedback.PulseProgress(tuning.thresholdPulseDuration));

            BeginMesh(_rear, body.sortingOrder - 3);
            if (strength > .001f)
            {
                DrawField(level, strength, pulse);
                DrawPressure(level, strength);
                DrawRisingInk(level, strength);
            }
            Upload(_rear, _rearMesh);

            BeginMesh(_ink, body.sortingOrder + 1);
            if (strength > .001f)
            {
                DrawShards(level, strength, energy);
                if (level == 3)
                    for (var track = 0; track < 3; track++) DrawStroke(track, 3, energy, silence);
            }
            var impactWindow = tuning.bossImpactDuration + .15f;
            var impact = _feedback.PulseProgress(impactWindow);
            if (impact < 1f) DrawPulse(impact * impactWindow, level, strength * tuning.thresholdPulseStrength);
            Upload(_ink, _mesh);
            PresentImpressions(level, strength, bounds.center);
        }

        private void BeginMesh(MeshRenderer renderer, int order)
        {
            renderer.sortingLayerID = body.sortingLayerID;
            renderer.sortingOrder = order;
            _worldToInk = renderer.transform.worldToLocalMatrix;
            _vertices.Clear();
            _indices.Clear();
            _colors.Clear();
            _uvs.Clear();
        }

        private void Upload(MeshRenderer renderer, Mesh mesh)
        {
            renderer.enabled = _vertices.Count > 0;
            if (!renderer.enabled) return;
            mesh.Clear();
            mesh.SetVertices(_vertices);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_indices, 0);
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

        private Vector3 Behind(float x, float y, float depth = .85f) =>
            _centre + (_cameraRight * x + _cameraUp * y + _cameraForward * depth) * _unit;

        private void DrawField(int level, float strength, float pulse)
        {
            var radius = level == 1 ? .72f : level == 2 ? .94f : 1.12f;
            var height = level == 1 ? 1.55f : level == 2 ? 2.53f : 3.02f;
            var xExtent = radius * 1.15f * 1.22f;
            var yExtent = height * .62f * 1.22f;
            var centre = -1f + height * .47f;
            var opacity = strength * (.24f + .075f * level) * (1f + .16f * pulse);
            SoftQuad(0f, centre, xExtent, yExtent, .95f, tuning.violetInk, opacity, 1f);

            for (var i = 0; i < 12 + level * 10; i++)
            {
                var clock = _time * (.44f + Hash(i + 13f) * .55f) + Hash(i + 25f);
                var cycle = Mathf.Floor(clock);
                var life = clock - cycle;
                var seed = i + cycle * 61f;
                var x = (Hash(seed + 3f) * 2f - 1f) * radius * (.82f + .21f * Hash(seed + 21f));
                var length = (.20f + .61f * Hash(seed + 4f)) * (.75f + level * .13f);
                var y = -1.15f + life * (height + length * .5f) - length * .35f;
                var width = (.012f + .035f * Hash(seed + 6f)) * (.80f + level * .18f);
                var fade = Ease(life / .10f) * Ease((1f - life) / .26f);
                var boundary = Ease((y + 1.75f) / .27f) * Ease((2.01f - y) / .28f);
                var alpha = fade * boundary * Mathf.Min(1f, strength) * (.54f + .22f * Hash(seed + 8f));
                var tint = Hash(seed + 7f) < .37f ? tuning.darkInk
                    : Color.Lerp(tuning.brightInk, tuning.lilacInk, Hash(seed + 9f));
                SoftQuad(x, y, width + .008f, length * .5f + .025f, .92f, tint, alpha, 2f);
            }
        }

        private void SoftQuad(float x, float y, float width, float height, float depth, Color tint, float alpha, float shape)
        {
            if (alpha <= .002f) return;
            var first = _vertices.Count;
            var color = WithAlpha(tint, alpha);
            Vertex(Behind(x - width, y - height, depth), color, new Vector3(-1, -1, shape));
            Vertex(Behind(x + width, y - height, depth), color, new Vector3(1, -1, shape));
            Vertex(Behind(x + width, y + height, depth), color, new Vector3(1, 1, shape));
            Vertex(Behind(x - width, y + height, depth), color, new Vector3(-1, 1, shape));
            Triangle(first, first + 1, first + 2);
            Triangle(first, first + 2, first + 3);
        }

        private void DrawPressure(int level, float strength)
        {
            var count = level + 1;
            for (var j = 0; j < count; j++)
            {
                var life = Mathf.Repeat(_time * (.32f + .045f * level) + j / (float)count, 1f);
                var radius = .54f + life * .71f;
                var alpha = (.80f - life * .43f) * strength * Ease(life / .12f) * Ease((1f - life) / .24f);
                if (alpha <= .002f) continue;
                var width = (.052f + .009f * level) * (1f - life * .40f) * _unit;
                var dark = j % 2 != 0;
                for (var i = 0; i < 32; i++)
                {
                    if (i % 8 >= 6) continue;
                    var a = Point(i);
                    var b = Point(i + 1);
                    Line(a, b, width, dark ? tuning.shardPlum : tuning.shardViolet, alpha);
                    Line(a, b, width * .62f, dark ? tuning.shardViolet : tuning.brightInk, alpha);
                    if (!dark) Line(a, b, width * .22f, tuning.lilacInk, alpha * .70f);
                }

                Vector3 Point(int index)
                {
                    var angle = Tau * index / 32f;
                    var jagged = 1f + (.055f + .017f * level) * Mathf.Sin(angle * 7f + j * 2f)
                        + .035f * Mathf.Cos(angle * 11f + j);
                    return Behind(Mathf.Cos(angle) * radius * jagged,
                        Mathf.Sin(angle) * Mathf.Min(1.84f, radius * 1.62f) * jagged, .90f + j * .025f);
                }
            }
        }

        private void DrawRisingInk(int level, float strength)
        {
            var count = level == 1 ? 13 : level == 2 ? 23 : 34;
            for (var i = 0; i < count; i++)
            {
                var clock = _time * (.53f + Hash(i + 12f) * .54f) + Hash(i + 18f);
                var cycle = Mathf.Floor(clock);
                var life = clock - cycle;
                var seed = i + cycle * 97f;
                var sign = Hash(seed + 5f) < .5f ? -1f : 1f;
                var x = sign * (.30f + Hash(seed + 7f) * .65f);
                var y = -1.05f + life * (1.32f + .32f * level);
                var length = Mathf.Min(1.94f - y, (.32f + Hash(seed + 4f) * .64f) * (.70f + .16f * level));
                var a = Behind(x + sign * life * .16f, y);
                var b = Behind(x + sign * (.14f + Hash(seed + 8f) * .23f), y + length);
                var alpha = Ease(life / .13f) * Ease((1f - life) / .29f) * Mathf.Min(1f, strength) * .82f * .76f;
                var width = (.045f + Hash(seed + 9f) * .10f) * (.72f + level * .14f) * .88f * _unit;
                Blade(a, b, width, i % 3 == 0 ? tuning.shardViolet : tuning.brightInk, alpha);
                if (i % 3 != 0)
                    Blade(Behind(x - .015f, y + .08f), Vector3.Lerp(a, b, .78f), width * .32f, tuning.lilacInk, alpha * .8f);
            }
        }

        private void DrawShards(int level, float strength, float energy)
        {
            var baseCount = level == 3 ? 55 : level == 2 ? 28 : 12;
            var count = Mathf.Min(100, Mathf.RoundToInt(baseCount * tuning.shardDensity));
            var size = strength * (level == 3 ? 1.40f : level == 2 ? 1.05f : .70f) * tuning.shardSize;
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
                var direction = radial + Vector3.up * (.13f + Hash(seed + 7f) * .38f);
                var reach = _unit * tuning.shardReach;
                var y = (-.60f + Hash(seed + 2f) * 1.55f) * _unit;
                var travel = life * (.58f + energy * .35f) * reach * 1.22f;
                var a = _centre + radial * (_radius * (.65f + Hash(seed + 5f) * .33f))
                    + Vector3.up * y + direction * travel;
                var b = a + direction * ((.12f + Hash(seed + 9f) * .22f) * size * (1f - life * .45f) * 1.85f * _unit);
                var width = (.040f + Hash(seed + 12f) * .055f) * _unit * size;
                var alpha = Ease(life / .065f) * Mathf.Pow(1f - life, .6f) * .95f * Mathf.Min(1f, strength);
                DrawShard(i, a, b, width, alpha);
            }
        }

        private void DrawShard(int index, Vector3 a, Vector3 b, float width, float alpha)
        {
            tuning.ShardColors(index, out var fill, out var backing);
            Blade(a, b, width * 1.18f, backing, alpha * .8f);
            Blade(a, b, width, fill, alpha);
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
                DrawShard(i, a, b, (.022f + Hash(seed + 13f) * .024f) * energy * _unit * tuning.shardSize, alpha);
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

        private void DrawPulse(float age, int level, float power)
        {
            for (var front = 0; front < 2; front++)
            {
                var life = (age - front * .15f) / tuning.bossImpactDuration;
                if (life < 0f || life >= 1f) continue;
                var spread = 1f - Mathf.Pow(1f - life, 1.65f);
                var radius = (_radius * .72f) + (1.88f + .34f * level) * spread * _unit * tuning.bossImpactReach;
                var width = (.105f + .034f * level) * (1f - life * .48f) * (1f - front * .22f)
                    * _unit * tuning.bossImpactWidth;
                var alpha = Mathf.Pow(1f - life, .52f) * Mathf.Min(1f, power) * (.96f - front * .18f);
                var highlight = Vector3.up * (.035f * _unit);
                for (var i = 0; i < 48; i++)
                {
                    if (i % 12 >= 10) continue;
                    var a = Point(i);
                    var b = Point(i + 1);
                    Line(a, b, width, tuning.shardPlum, alpha);
                    Line(a, b, width * .66f, tuning.brightInk, alpha);
                    Line(a + highlight, b + highlight, width * .27f, tuning.lilacInk, alpha * .95f);
                }

                Vector3 Point(int index) =>
                    _centre + Radial(Tau * index / 48f) * (radius + (.5f - Hash(index / 3 + front * 29)) * .045f * _unit)
                    + Vector3.up * ((-.60f + front * .10f) * _unit);
            }
        }

        private void Line(Vector3 a, Vector3 b, float width, Color tint, float alpha)
        {
            if (width <= 0f || alpha <= .002f) return;
            var side = Side(b - a) * width;
            var index = _vertices.Count;
            var color = WithAlpha(tint, alpha);
            Vertex(a + side, color);
            Vertex(a - side, color);
            Vertex(b + side, color);
            Vertex(b - side, color);
            Triangle(index, index + 1, index + 2);
            Triangle(index + 1, index + 3, index + 2);
        }

        private void Blade(Vector3 a, Vector3 b, float width, Color tint, float alpha)
        {
            if (width <= 0f || alpha <= .002f) return;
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

        private void Vertex(Vector3 world, Color32 color, Vector3 uv = default)
        {
            _vertices.Add(_worldToInk.MultiplyPoint3x4(world));
            _colors.Add(color);
            _uvs.Add(uv);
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

        private MeshRenderer CreateInk(string label, int order, out Mesh mesh)
        {
            var child = new GameObject(label) { layer = body.gameObject.layer };
            child.transform.SetParent(transform, false);
            mesh = new Mesh { name = label };
            mesh.MarkDynamic();
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            Configure(renderer, order);
            return renderer;
        }

        private void Configure(Renderer renderer, int order)
        {
            renderer.sharedMaterial = tuning.auraMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingLayerID = body.sortingLayerID;
            renderer.sortingOrder = order;
        }

        private void PresentImpressions(int level, float strength, Vector2 centre)
        {
            if (strength <= .001f || tuning.overprintOffset <= 0f)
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
            for (var i = 0; i < _impressions.Length; i++)
            {
                var order = body.sortingOrder - 1 - i;
                if (!_impressions[i])
                {
                    var child = new GameObject("Discordance silhouette overprint") { layer = body.gameObject.layer };
                    child.transform.SetParent(body.transform, false);
                    _impressions[i] = child.AddComponent<SpriteRenderer>();
                    Configure(_impressions[i], order);
                }
                var impression = _impressions[i];
                var beat = .5f + .5f * Mathf.Sin(_time * (2.2f + i * .39f) + i * 2.16f);
                var distance = (.075f + .048f * level + .045f * i) * strength * (.70f + .45f * beat)
                    * 1.14f * _unit * tuning.overprintOffset;
                var growth = 1f + (.035f + .020f * i) * strength * (.7f + .6f * beat);
                impression.sprite = body.sprite;
                impression.maskInteraction = body.maskInteraction;
                impression.sortingLayerID = body.sortingLayerID;
                impression.sortingOrder = order;
                var tint = i == 0 ? tuning.shardViolet : tuning.brightInk;
                tint.a *= body.color.a * Mathf.Clamp((tuning.overprintOpacity[level - 1] - .045f * i) * strength, 0f, .70f);
                impression.enabled = tint.a > .001f;
                var flipX = body.flipX ? -1f : 1f;
                var flipY = body.flipY ? -1f : 1f;
                _properties.SetColor(InkTint, tint);
                _properties.SetVector(Impression, new Vector4(flipX, flipY, rotation, 1f));
                _properties.SetVector(SpritePivot, pivot);
                _properties.SetVector(InkScale, new Vector4(centre.x * flipX, centre.y * flipY, growth, 0f));
                _properties.SetVector(InkOffset, new Vector4(distance * (i == 0 ? -1f : 1f),
                    .05f * _unit + distance * (.35f + .15f * i), (.12f + i * .055f) * _unit, 0f));
                impression.SetPropertyBlock(_properties);
            }
        }
    }
}
