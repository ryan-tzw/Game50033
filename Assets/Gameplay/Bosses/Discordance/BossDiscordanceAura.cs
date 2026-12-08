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
        private static readonly List<BossDiscordanceAura> Active = new();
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
        private readonly List<Vector4> _uvs = new(2400);
        private readonly List<int> _indices = new(2400);
        private readonly List<Vector2> _spriteOutline = new(128);
        private readonly Dictionary<Sprite, (Vector4 X, Vector4 Y, Vector4 Bounds)> _spriteUVs = new();
        private readonly SpriteRenderer[] _impressions = new SpriteRenderer[2];
        private BossDiscordance _meter;
        private Camera _camera;
        private MeshRenderer _ink, _rear, _outline, _volume;
        private Mesh _mesh, _rearMesh, _outlineMesh, _volumeMesh;
        private MaterialPropertyBlock _properties, _bodyProperties, _outlineProperties, _volumeProperties, _fieldProperties;
        private Matrix4x4 _worldToInk;
        private Vector3 _centre, _volumeCentre, _cameraForward, _cameraRight, _cameraUp;
        private float _unit, _time;
        private Sprite _measuredSprite, _uvSprite;
        private bool _hasSpriteUV;
        private Vector4 _uvX, _uvY, _uvBounds;
        private Bounds _spriteBounds, _smoothedBounds;

        internal static Material VolumeCompositeMaterial
        {
            get
            {
                foreach (var aura in Active)
                    if (aura._volume && aura._volume.enabled) return aura._volume.sharedMaterial;
                return null;
            }
        }

        private void Awake()
        {
            _meter = GetComponent<BossDiscordance>();
            if (!body) body = GetComponentInChildren<SpriteRenderer>(true);
        }

        private void OnEnable()
        {
            Active.Add(this);
            _feedback.Bind(_meter);
            _meter.PresentationCleared += Hide;
        }

        private void OnDisable()
        {
            Active.Remove(this);
            _feedback.Bind(null);
            if (_meter != null) _meter.PresentationCleared -= Hide;
            Hide();
        }

        private void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
            if (_rearMesh) Destroy(_rearMesh);
            if (_outlineMesh) Destroy(_outlineMesh);
            if (_volumeMesh) Destroy(_volumeMesh);
            if (_ink) Destroy(_ink.gameObject);
            if (_rear) Destroy(_rear.gameObject);
            if (_outline) Destroy(_outline.gameObject);
            if (_volume) Destroy(_volume.gameObject);
            foreach (var impression in _impressions)
                if (impression) Destroy(impression.gameObject);
        }

        private void Hide()
        {
            if (_ink) _ink.enabled = false;
            if (_rear) _rear.enabled = false;
            if (_outline) _outline.enabled = false;
            if (_volume) _volume.enabled = false;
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
                _rear = CreateInk("Discordance radiance and ink", body.sortingOrder - 3, out _rearMesh);
            }
            var source = body.transform;
            var scale = source.lossyScale;
            var bounds = MeasureBody(body.sprite);
            var height = Mathf.Max(.05f, bounds.size.y * Mathf.Abs(scale.y));
            var camera = _camera.transform;
            _cameraForward = camera.forward;
            _cameraRight = camera.right;
            _cameraUp = camera.up;
            _centre = source.position + _cameraRight * (bounds.center.x * Mathf.Abs(scale.x) * (body.flipX ? -1f : 1f))
                + camera.up * (bounds.center.y * Mathf.Abs(scale.y) * (body.flipY ? -1f : 1f)) + auraOffset;
            _unit = height / 2.2f * auraScale;
            _volumeCentre = source.TransformPoint(new Vector3(bounds.center.x * (body.flipX ? -1f : 1f),
                bounds.center.y * (body.flipY ? -1f : 1f), 0f)) + auraOffset;
            _time = Time.time * tuning.motionSpeed;
            var level = _meter.Level;
            var release = Ease(_feedback.ReleaseProgress(tuning.resonanceDuration));
            var strength = Mathf.Lerp(1f - tuning.resonanceSuppression, 1f, release);
            var impact = _feedback.PulseProgress(tuning.impactDuration);

            BeginMesh(_rear, body.sortingOrder - 3);
            if (level >= tuning.glowStage)
                SoftQuad(0f, -.05f, 1.15f * 1.22f, 2.65f * .62f * 1.22f, .95f,
                    Color.white, strength, 1f, tuning.glowStrength);
            if (level >= tuning.inkStage) DrawEruptingInk(strength);
            if (impact < 1f && tuning.impactStrength > 0f)
            {
                var extent = .68f + 2.52f * tuning.impactSize;
                SoftQuad(0f, -.08f, extent, extent * .73f, .92f, Color.white,
                    strength, 2f, impact);
            }
            Upload(_rear, _rearMesh);
            if (_rear.enabled)
            {
                _fieldProperties ??= new MaterialPropertyBlock();
                _fieldProperties.SetVector("_ImpactControls", new Vector4(tuning.impactSize,
                    tuning.impactStrength, tuning.impactPattern, transform.position.y + .035f * _unit));
                _rear.SetPropertyBlock(_fieldProperties);
            }

            BeginMesh(_ink, body.sortingOrder + 1);
            if (level >= tuning.shardStage) DrawShards(strength);
            if (level >= tuning.ribbonStage)
                for (var track = 0; track < 2; track++) DrawStroke(track, strength, level >= tuning.shardStage && tuning.shardDensity > 0f);
            if (impact < .77f) DrawImpactShards(impact / .77f, strength);
            Upload(_ink, _mesh);
            PresentImpressions(level >= tuning.printStage ? strength : 0f, bounds.center);
            PresentOutlineAndVolume(level, strength);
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

        private void SoftQuad(float x, float y, float width, float height, float depth, Color tint,
            float alpha, float shape, float parameter = 0f)
        {
            if (alpha <= .002f) return;
            var first = _vertices.Count;
            var color = WithAlpha(tint, alpha);
            Vector2 xy = shape == 1f ? Vector2.one * 1.22f : new Vector2(width, height);
            Vertex(Behind(x - width, y - height, depth), color, new Vector4(-xy.x, -xy.y, shape, parameter));
            Vertex(Behind(x + width, y - height, depth), color, new Vector4(xy.x, -xy.y, shape, parameter));
            Vertex(Behind(x + width, y + height, depth), color, new Vector4(xy.x, xy.y, shape, parameter));
            Vertex(Behind(x - width, y + height, depth), color, new Vector4(-xy.x, xy.y, shape, parameter));
            Triangle(first, first + 1, first + 2);
            Triangle(first, first + 2, first + 3);
        }

        private void DrawEruptingInk(float strength)
        {
            var count = Mathf.Clamp(Mathf.RoundToInt(24f * tuning.inkDensity), 0, 48);
            for (var i = 0; i < count; i++)
            {
                var clock = _time * (.53f + Hash(i + 12f) * .54f) + Hash(i + 18f);
                var cycle = Mathf.Floor(clock);
                var life = clock - cycle;
                var seed = i + cycle * 97f;
                var y = -1.10f + life * 2f;
                var length = Mathf.Max(.02f, Mathf.Min(1.94f - y, .38f + Hash(seed + 4f) * .62f));
                var direction = Radial(Tau * Hash(seed + 5f));
                var radius = (.45f + Hash(seed + 7f) * .55f) * .82f;
                var a = _volumeCentre + (Vector3.up * y + direction * (radius + life * .13f)) * _unit;
                var b = _volumeCentre + (Vector3.up * (y + length)
                    + direction * (radius + .10f + Hash(seed + 8f) * .18f)) * _unit;
                var alpha = Ease(life / .12f) * Ease((1f - life) / .26f) * strength * .83f * tuning.inkStrength;
                var width = (.056f + Hash(seed + 9f) * .09f) * 1.05f * tuning.inkWidth * _unit;
                Blade(a, b, width, i % 3 == 0 ? tuning.shardViolet : tuning.brightInk, alpha);
                if (i % 3 != 0)
                    Blade(a + Vector3.up * (.08f * _unit), Vector3.Lerp(a, b, .78f), width * .32f, tuning.lilacInk, alpha * .8f);
            }
        }

        private void DrawShards(float strength)
        {
            var count = Mathf.Clamp(Mathf.RoundToInt(15f * tuning.shardDensity), 0, 45);
            var size = .76f * tuning.shardSize;
            for (var i = 0; i < count; i++)
            {
                var group = i / 4;
                var clock = _time * (.74f + Hash(group + 4f) * .30f) * tuning.shardRate + Hash(group + 18f);
                var cycle = Mathf.Floor(clock);
                var life = (clock - cycle) * 1.38f;
                if (life >= 1f) continue;
                var seed = i + cycle * 71f;
                var radial = Radial(Hash(seed + 1f) * Tau);
                var direction = (radial * ((.24f + Hash(seed + 7f) * .46f) * tuning.shardSpread)
                    + Vector3.up * (.83f + Hash(seed + 6f) * .17f)).normalized;
                var a = _volumeCentre + (radial * (.52f + Hash(seed + 5f) * .24f)
                    + Vector3.up * (-.75f + Hash(seed + 2f) * 1.44f) + direction * (life * .62f)) * _unit;
                var b = a + direction * ((.22f + Hash(seed + 9f) * .30f) * size * (1f - life * .32f) * _unit);
                var alpha = Ease(life / .09f) * Mathf.Pow(1f - life, .58f) * strength;
                DrawShard(i, a, b, (.048f + Hash(seed + 12f) * .052f) * size * _unit, alpha);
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

        private void DrawStroke(int track, float strength, bool showFragments)
        {
            const float energy = 1.42f;
            var cycle = Mathf.Repeat(_time * (.55f + track * .11f) + Hash(track + 9f), 1f);
            var interval = StrokeInterval(cycle);
            var tail = interval.x;
            var head = interval.y;
            var extent = head - tail;
            if (extent <= .000001f) return;

            var direction = track == 0 ? 1f : -1f;
            var phase = _time * (.9f + energy * .65f) * direction + track * 2.15f;
            const float span = 1.9f + energy * .60f;
            var radius = (.79f + track * .10f) * _unit;
            var baseY = (-.03f + (track - .5f) * .33f) * _unit;
            var rise = .50f * direction * _unit;
            var width = (.022f + energy * .018f) * Ease(extent / .10f) * .43f * _unit * tuning.ribbonWidth;
            var opacity = tuning.ribbonOpacity * strength;
            DrawJoinedStrip(width * 1.30f, -.012f * _unit, tuning.shardViolet, .58f * opacity);
            DrawJoinedStrip(width, 0f, tuning.brightInk, .79f * opacity);
            DrawJoinedStrip(width * .32f, 0f, tuning.lilacInk, .78f * opacity);

            if (cycle < .44f || !showFragments) return;
            var progress = (cycle - .44f) / .42f;
            var envelope = Ease(progress / .18f) * Ease((1f - progress) / .24f);
            var origin = Sample(tail);
            var backward = -Tangent(tail).normalized;
            var side = Side(backward);
            for (var i = 0; i < 11; i++)
            {
                var seed = i + track * 37f;
                var distance = (.065f + Hash(seed + 8f) * .19f) * progress * _unit;
                var a = origin + backward * distance + side * ((Hash(seed + 6f) - .5f) * .08f * _unit);
                var b = a + backward * ((.055f + Hash(seed + 10f) * .11f) * _unit)
                    + side * ((Hash(seed + 11f) - .5f) * .06f * _unit);
                var alpha = (.40f + .30f * (1f - progress)) * envelope * strength;
                Blade(a, b, (.012f + Hash(seed + 13f) * .015f) * energy * _unit, tuning.brightInk, alpha);
            }

            Vector3 Sample(float u) => _volumeCentre + Radial(phase + u * span) * radius + Vector3.up * (baseY + (u - .5f) * rise);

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

        private void DrawImpactShards(float life, float strength)
        {
            var alpha = Ease(life / .065f) * Mathf.Pow(1f - life, .72f) * strength * tuning.impactStrength;
            var radius = .53f + (1f - Mathf.Pow(1f - life, 1.6f)) * 1.63f * tuning.impactSize;
            for (var i = 0; i < 15; i++)
            {
                var angle = Tau * (i + Hash(i + 71f) * .55f) / 15f;
                var direction = (Radial(angle) + Vector3.up * (.38f + Hash(i + 76f) * .35f)).normalized;
                var a = _volumeCentre + (direction * radius - Vector3.up * .60f) * _unit;
                var b = a + direction * ((.25f + Hash(i + 82f) * .34f) * (1f - life * .35f) * _unit);
                var width = (.062f + Hash(i + 87f) * .046f) * (1f - life * .25f) * _unit;
                var dark = i % 4 == 0;
                Blade(a, b, width * 1.15f, dark ? tuning.brightInk : tuning.shardPlum, alpha * .75f);
                Blade(a, b, width, dark ? tuning.shardViolet : tuning.brightInk, alpha);
            }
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

        private void Vertex(Vector3 world, Color32 color, Vector4 uv = default)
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

        private void PresentOutlineAndVolume(int level, float strength)
        {
            var outline = level >= tuning.outlineStage && tuning.outlineWidth > 0f && tuning.outlineOpacity > 0f;
            var volume = level >= tuning.shellStage && tuning.volumeMaterial && tuning.shellDensity > 0f;
            if (_outline) _outline.enabled = false;
            if (_volume) _volume.enabled = false;
            if (strength <= .001f || (!outline && !volume)) return;

            var sprite = body.sprite;
            UpdateSpriteUV(sprite);
            var transform = body.transform;
            var scale = transform.lossyScale;
            var scaleX = Mathf.Max(.001f, Mathf.Abs(scale.x));
            var scaleY = Mathf.Max(.001f, Mathf.Abs(scale.y));
            var flipX = body.flipX ? -1f : 1f;
            var flipY = body.flipY ? -1f : 1f;
            var rotation = BodyRotation(out var pivot);
            var pivotWS = transform.TransformPoint(new Vector3(pivot.x, pivot.y, 0f));

            if (outline && _hasSpriteUV)
            {
                if (!_outline)
                {
                    _outline = CreateInk("Discordance outline", body.sortingOrder - 3, out _outlineMesh);
                    _outline.transform.SetParent(transform, false);
                }
                var width = new Vector2(.0107f * _unit * tuning.outlineWidth / scaleX,
                    .0107f * _unit * tuning.outlineWidth / scaleY);
                var bounds = sprite.bounds;
                var min = (Vector2)bounds.min - width * 1.5f;
                var max = (Vector2)bounds.max + width * 1.5f;
                BeginMesh(_outline, body.sortingOrder - 3);
                AddQuad(min, max);
                Upload(_outline, _outlineMesh);
                _outline.localBounds = new Bounds(Vector3.zero, Vector3.one * (4f * (bounds.extents.magnitude + width.magnitude)));
                _outlineProperties ??= new MaterialPropertyBlock();
                SetSpriteUV(_outlineProperties, sprite);
                _outlineProperties.SetVector(Impression, new Vector4(flipX, flipY, rotation, 2f));
                _outlineProperties.SetVector(SpritePivot, pivot);
                _outlineProperties.SetVector("_OutlineWidth", width);
                _outlineProperties.SetColor(InkTint, new Color(.68f, .29f, .93f, tuning.outlineOpacity * strength * body.color.a));
                _outline.SetPropertyBlock(_outlineProperties);
            }

            if (!volume) return;
            if (!_volume)
            {
                _volume = CreateInk("Discordance pressure volume", body.sortingOrder, out _volumeMesh);
                _volume.gameObject.layer = LayerMask.NameToLayer("PixelWorldVFX");
            }
            _volume.sharedMaterial = tuning.volumeMaterial;
            BeginMesh(_volume, body.sortingOrder);
            // Bound the proxy by the projected ellipsoid. The shader resolves the actual ray interval.
            var centre = _volumeCentre + Vector3.up * (.11f * _unit);
            var yaw = Quaternion.Euler(0f, this.transform.eulerAngles.y, 0f);
            var inverse = Quaternion.Inverse(yaw);
            var radii = new Vector3(1.10f, 1.43f, .91f) * (tuning.shellSize * _unit * 2.20f);
            var x = Vector3.Scale(inverse * _cameraRight, radii).magnitude;
            var y = Vector3.Scale(inverse * _cameraUp, radii).magnitude;
            var right = _cameraRight * x * 1.08f;
            var up = _cameraUp * y * 1.08f;
            Vertex(centre - right - up, Color.white);
            Vertex(centre + right - up, Color.white);
            Vertex(centre + right + up, Color.white);
            Vertex(centre - right + up, Color.white);
            Triangle(0, 1, 2);
            Triangle(0, 2, 3);
            Upload(_volume, _volumeMesh);

            _volumeProperties ??= new MaterialPropertyBlock();
            _volumeProperties.SetMatrix("_VolumeWorldToLocal",
                Matrix4x4.TRS(_volumeCentre, yaw, Vector3.one * _unit).inverse);
            _volumeProperties.SetVector("_ShellShape", new Vector4(tuning.shellDensity * strength,
                tuning.shellSize, tuning.shellReach, tuning.shellTaper));
            _volumeProperties.SetVector("_ShellNoise", new Vector4(tuning.shellTexture,
                tuning.shellDetailScale, tuning.shellEdge, tuning.shellSoft));
            _volumeProperties.SetVector("_ShellMotion", new Vector4(_time * tuning.shellFlow,
                tuning.shellBreakup, tuning.shellWispSpread, tuning.shellAgitation));
            _volumeProperties.SetVector("_ShellLook", new Vector4(tuning.shellBands, tuning.shellRim,
                tuning.tint * strength, _hasSpriteUV ? body.color.a : 0f));

            SetSpriteUV(_volumeProperties, sprite);
            var sin = Mathf.Sin(rotation * Mathf.Deg2Rad);
            var cos = Mathf.Cos(rotation * Mathf.Deg2Rad);
            var imageX = _cameraRight * cos + _cameraUp * sin;
            var imageY = _cameraUp * cos - _cameraRight * sin;
            _volumeProperties.SetVector("_BossPivot", pivotWS);
            _volumeProperties.SetVector("_BossImageX", imageX * (flipX / scaleX));
            _volumeProperties.SetVector("_BossImageY", imageY * (flipY / scaleY));
            _volumeProperties.SetVector("_BossLocalPivot", new Vector2(pivot.x * flipX, pivot.y * flipY));
            _volumeProperties.SetVector("_BossDepthX", transform.TransformVector(Vector3.right * flipX));
            _volumeProperties.SetVector("_BossDepthY", transform.TransformVector(Vector3.up * flipY));
            _volume.SetPropertyBlock(_volumeProperties);
        }

        private void AddQuad(Vector2 min, Vector2 max)
        {
            Add(min.x, min.y);
            Add(max.x, min.y);
            Add(max.x, max.y);
            Add(min.x, max.y);
            Triangle(0, 1, 2);
            Triangle(0, 2, 3);

            void Add(float x, float y)
            {
                _vertices.Add(new Vector3(x, y, 0f));
                _colors.Add(Color.white);
                _uvs.Add(Vector4.zero);
            }
        }

        private float BodyRotation(out Vector4 pivot)
        {
            _bodyProperties ??= new MaterialPropertyBlock();
            body.GetPropertyBlock(_bodyProperties);
            var material = body.sharedMaterial;
            pivot = _bodyProperties.HasVector(SpritePivot) ? _bodyProperties.GetVector(SpritePivot)
                : material && material.HasProperty(SpritePivot) ? material.GetVector(SpritePivot) : Vector4.zero;
            return _bodyProperties.HasFloat(SpriteRotation) ? _bodyProperties.GetFloat(SpriteRotation)
                : material && material.HasProperty(SpriteRotation) ? material.GetFloat(SpriteRotation) : 0f;
        }

        private void SetSpriteUV(MaterialPropertyBlock properties, Sprite sprite)
        {
            properties.SetTexture("_DiscordanceSprite", sprite.texture);
            properties.SetVector("_SpriteUVX", _uvX);
            properties.SetVector("_SpriteUVY", _uvY);
            properties.SetVector("_SpriteUVBounds", _uvBounds);
        }

        private void UpdateSpriteUV(Sprite sprite)
        {
            if (_uvSprite == sprite) return;
            _uvSprite = sprite;
            _hasSpriteUV = false;
            if (_spriteUVs.TryGetValue(sprite, out var mapping))
            {
                (_uvX, _uvY, _uvBounds) = mapping;
                _hasSpriteUV = true;
                return;
            }
            // Use Unity's stable sprite mesh snapshots once per animation frame asset.
            var vertices = sprite.vertices;
            var uv = sprite.uv;
            var triangles = sprite.triangles;
            // Recover the atlas transform from the authored mesh, including rotated atlas entries.
            for (var i = 0; i < triangles.Length; i += 3)
            {
                var a = triangles[i];
                var b = triangles[i + 1];
                var c = triangles[i + 2];
                var u = vertices[b] - vertices[a];
                var v = vertices[c] - vertices[a];
                var det = u.x * v.y - u.y * v.x;
                if (Mathf.Abs(det) < 1e-8f) continue;
                var du = uv[b] - uv[a];
                var dv = uv[c] - uv[a];
                var x = (du * v.y - dv * u.y) / det;
                var y = (dv * u.x - du * v.x) / det;
                var offset = uv[a] - x * vertices[a].x - y * vertices[a].y;
                _uvX = new Vector4(x.x, y.x, offset.x, 0f);
                _uvY = new Vector4(x.y, y.y, offset.y, 0f);
                var min = uv[0];
                var max = min;
                foreach (var point in uv)
                {
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
                _uvBounds = new Vector4(min.x, min.y, max.x, max.y);
                _spriteUVs.Add(sprite, (_uvX, _uvY, _uvBounds));
                _hasSpriteUV = true;
                return;
            }
        }

        private void PresentImpressions(float strength, Vector2 centre)
        {
            if (strength <= .001f || tuning.printOpacity <= 0f)
            {
                foreach (var impression in _impressions)
                    if (impression) impression.enabled = false;
                return;
            }

            _properties ??= new MaterialPropertyBlock();
            var rotation = BodyRotation(out var pivot);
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
                var distance = (.171f + .045f * i) * (.70f + .45f * beat)
                    * 1.14f * _unit;
                var growth = 1f + (.035f + .020f * i) * (.7f + .6f * beat);
                impression.sprite = body.sprite;
                impression.maskInteraction = body.maskInteraction;
                impression.sortingLayerID = body.sortingLayerID;
                impression.sortingOrder = order;
                var tint = i == 0 ? new Color(.37f, .13f, .57f) : new Color(.81f, .48f, .98f);
                tint.a *= body.color.a * Mathf.Min(.85f, (.475f - .045f * i) * tuning.printOpacity * strength);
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
