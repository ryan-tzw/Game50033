namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;

    public sealed class StaticGridAttack : BaseBossAttack
    {
        private enum Pattern { Checkerboard, Rows, Columns }
        private enum Discharge { GroundArc, Spark }

        private sealed class Cell
        {
            public Vector2[] Polygon;
            public Vector2 Centre;
            public int Parity;
        }

        private struct BoltPath
        {
            public int FirstPoint, PointCount;
            public float Brightness, LifetimeScale;
        }

        private struct BoltPoint
        {
            public Vector3 Position, Across;
            public float Along;
        }

        private struct Stroke
        {
            public Vector3 Start, End, Impact;
            public float Width, Brightness, LifetimeScale;
            public Discharge Type;
        }

        private static readonly int TelegraphId = Shader.PropertyToID("_Telegraph");
        private static readonly int TelegraphColorId = Shader.PropertyToID("_TelegraphColor");
        private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        private static readonly int GlowIntensityId = Shader.PropertyToID("_GlowIntensity");
        private static readonly int ThicknessId = Shader.PropertyToID("_Thickness");
        private static readonly int JaggednessId = Shader.PropertyToID("_Jaggedness");
        private static readonly int DistortionId = Shader.PropertyToID("_Distortion");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");

        [SerializeField] private Material lightningMaterial;

        private readonly Mesh[] _tiles = new Mesh[2];
        private readonly HashSet<Player> _contacted = new(4);
        private readonly List<BoltPath> _bolts = new(128);
        private readonly List<BoltPoint> _boltPoints = new(512);
        private readonly List<Stroke> _strokes = new(512);
        private readonly List<Vector3> _vertices = new(2048);
        private readonly List<Vector2> _uv = new(2048);
        private readonly List<Color> _colors = new(2048);
        private readonly List<int> _indices = new(3072);
        private Boss3Controller _owner;
        private Boss3Tuning _tuning;
        private Boss3ChannelVFX _channel;
        private Transform _shakeCamera;
        private Vector3 _cameraShakeOffset;
        private readonly List<Vector2> _footprint = new(24);
        private Cell[] _cells;
        private Pattern _pattern;
        private int _columns, _rows, _firstParity, _strikeCount, _strikes;
        private int _liveParity;
        private float _interval, _damageWindow, _tileY, _nextStrikeAt, _lastStrikeAt;
        private Vector2 _minimum, _cellSize;
        private Vector3 _takeoff, _destination, _landingCentre, _viewForward;
        private MeshRenderer _landingWarning, _tileWarning, _tileFlash, _lightning;
        private MeshFilter _warningFilter, _flashFilter;
        private Mesh _landingMesh, _strikeMesh;
        private MaterialPropertyBlock _warningProperties, _flashProperties;
        private System.Random _random;
        private bool _running, _completed;

        public override bool CanStart => _owner != null;
        public override bool ControlsBoss => true;
        public override float BossControlTimeout => windUpTime + activeTime + 1f;

        internal override bool CanReserve(BaseBoss owner) => owner is Boss3Controller { Phase: 2, HasArena: true };

        public override Vector3 GetPositioningDestination(BaseBoss owner, BossAttackPositioning settings) =>
            owner is Boss3Controller { HasArena: true } bot ? bot.ArenaCenter : owner.Movement.Position;

        public override BossPositioning EvaluatePositioning(BaseBoss owner, Player target,
            BossAttackPositioning settings, Vector3 destination, bool holding)
        {
            if (owner is not Boss3Controller { HasArena: true } bot)
                return base.EvaluatePositioning(owner, target, settings, destination, holding);
            var offset = destination - bot.Movement.Position;
            offset.y = 0f;
            var radius = bot.Tuning.staticGridCentreApproach;
            var arrived = offset.sqrMagnitude <= radius * radius;
            return new BossPositioning(destination, arrived, arrived);
        }

        public override void Setup(BaseBoss owner)
        {
            base.Setup(owner);
            if (!CanReserve(owner) || !lightningMaterial || owner is not Boss3Controller bot
                || !bot.Tuning || bot.Movement is not Boss3Movement movement) return;

            _tuning = bot.Tuning;
            _takeoff = movement.Position;
            _destination = movement.GetReachableGroundPoint(bot.ArenaCenter);
            _landingCentre = new Vector3(_destination.x, bot.ArenaGroundY + 0.095f, _destination.z);
            _tileY = bot.ArenaGroundY + 0.065f;
            windUpTime = Mathf.Max(_tuning.staticGridWindup, _tuning.spiralRiseDuration + _tuning.spiralDropDuration);
            _strikeCount = _tuning.staticGridStrikeCount;
            _interval = _tuning.staticGridStrikeInterval;
            _damageWindow = Mathf.Min(_interval, _tuning.staticGridDamageWindow);
            activeTime = _strikeCount * _interval;
            recoveryTime = _tuning.staticGridRecovery;
            _columns = _tuning.staticGridColumns;
            _rows = _tuning.staticGridRows;
            if (BuildCells(bot, (Pattern)Random.Range(0, 3)))
                _owner = bot;
        }

        public override void Attack()
        {
            _running = true;
            IsChanneling = true;
            startTime = Time.time;
            _nextStrikeAt = startTime + _owner.BeginSpiralCharge(windUpTime);
            _firstParity = Random.Range(0, 2);
            _random = new System.Random(GetInstanceID());
            var camera = Camera.main;
            _viewForward = camera ? camera.transform.forward : Vector3.down;
            _warningProperties = new MaterialPropertyBlock();
            _warningProperties.SetFloat(TelegraphId, 1f);
            _flashProperties = new MaterialPropertyBlock();
            _flashProperties.SetFloat(JaggednessId, 0f);
            _flashProperties.SetFloat(DistortionId, 0f);
            _flashProperties.SetFloat(ThicknessId, 0.82f);
            _flashProperties.SetVector(CoreColorId, new Vector4(0.45f, 1.1f, 2.7f, 1f));

            _landingWarning = SpiralSurgeAttack.CreateLandingDisc(transform, _landingCentre,
                _tuning.spiralLandingRadius, lightningMaterial, out _landingMesh);
            _tileWarning = CreateRenderer("Static Grid Warning", out _warningFilter);
            _tileFlash = CreateRenderer("Static Grid Impact Flash", out _flashFilter);
            _lightning = CreateRenderer("Static Grid Lightning", out var lightningFilter);
            BuildTileMeshes();
            _strikeMesh = new Mesh { name = "Static Grid Discharges" };
            _strikeMesh.MarkDynamic();
            lightningFilter.sharedMesh = _strikeMesh;
            var properties = new MaterialPropertyBlock();
            var intensity = _tuning.staticGridStrikeIntensity;
            properties.SetColor(CoreColorId, lightningMaterial.GetColor(CoreColorId) * Mathf.Sqrt(intensity));
            properties.SetFloat(ThicknessId, 0.42f);
            properties.SetFloat(JaggednessId, 0.05f);
            properties.SetFloat(DistortionId, 0f);
            properties.SetFloat(GlowIntensityId, intensity);
            _lightning.SetPropertyBlock(properties);
            Update();
        }

        private void Update()
        {
            if (!_running) return;
            if (!_owner || !_owner.isActiveAndEnabled || _owner.IsDefeated || _owner.Phase != 2)
            {
                Cancel();
                return;
            }

            var now = Time.time;
            var elapsed = now - startTime;
            if (_strikes == 0)
            {
                _owner.SetPosition(Vector3.Lerp(_takeoff, _destination, Mathf.Clamp01(elapsed / windUpTime)));
                if (now >= _nextStrikeAt)
                {
                    _owner.SetPosition(_destination);
                    _landingWarning.enabled = false;
                    SpiralSurgeAttack.ResolveLandingDamage(_owner, _landingCentre, _tuning.spiralLandingRadius, () => _running);
                    if (!_running) return;
                    _owner.PlayElectricalImpact(_landingCentre, lightningMaterial, _tuning.slamImpact, _tuning.spiralLandingRadius);
                    if (_owner.ChannelShakePivot && _owner.ChannelSprite)
                    {
                        _channel = gameObject.AddComponent<Boss3ChannelVFX>();
                        _channel.Begin(_owner.ChannelShakePivot, _owner.ChannelSprite, _landingCentre,
                            new Vector3(_destination.x, _owner.ArenaGroundY, _destination.z), lightningMaterial, _tuning);
                    }
                }
            }

            if (now >= _nextStrikeAt)
            {
                if (_strikes >= _strikeCount)
                {
                    _completed = true;
                    Cancel();
                    return;
                }

                _liveParity = (_firstParity + _strikes) & 1;
                _strikes++;
                _lastStrikeAt = now;
                if (_strikes == 1) _shakeCamera = Camera.main ? Camera.main.transform : null;
                // keep the next warning readable even when a delayed frame shifts the current beat.
                _nextStrikeAt = now + _interval;
                _contacted.Clear();
                _flashFilter.sharedMesh = _tiles[_liveParity];
                BuildDischarges(_liveParity);
                if (_channel) _channel.Surge(elapsed);
            }

            var age = now - _lastStrikeAt;
            if (_strikes > 0)
            {
                if (_shakeCamera)
                {
                    var amplitude = _strikes == 1 ? _tuning.staticGridFirstStrikeShake : _tuning.staticGridFollowupStrikeShake;
                    var offset = Boss3Controller.GetCameraShakeOffset(_shakeCamera, age, amplitude,
                        _tuning.staticGridShakeDuration, startAtPeak: true);
                    _shakeCamera.position += offset - _cameraShakeOffset;
                    _cameraShakeOffset = offset;
                }
                if (_channel) _channel.Present(elapsed, windUpTime, activeTime, 0f);
                if (age < _damageWindow) ResolveGridDamage();
                if (!_running) return;
                PresentDischarges(age);
            }

            var showWarning = _strikes < _strikeCount && (_strikes == 0 || age >= _damageWindow);
            _tileWarning.enabled = showWarning;
            if (showWarning)
            {
                _warningFilter.sharedMesh = _tiles[(_firstParity + _strikes) & 1];
                _warningProperties.SetVector(TelegraphColorId,
                    _tuning.GetWarningPulseColor(elapsed, _tuning.staticGridWarningPulseAmplitude));
                _warningProperties.SetFloat(FadeId, _tuning.staticGridWarningFillOpacity);
                _tileWarning.SetPropertyBlock(_warningProperties);
                if (_landingWarning.enabled)
                {
                    _warningProperties.SetVector(TelegraphColorId, _tuning.GetWarningPulseColor(elapsed));
                    _warningProperties.SetFloat(FadeId, 1f);
                    _landingWarning.SetPropertyBlock(_warningProperties);
                }
            }
        }

        private void ResolveGridDamage()
        {
            var targets = _owner.Targets;
            for (var i = targets.Count - 1; i >= 0 && _running; i--)
            {
                if (i >= targets.Count) continue;
                var player = targets[i];
                if (!player || !player.Hurtbox || !player.Hurtbox.IsAvailable || _contacted.Contains(player)) continue;
                player.Hurtbox.GetWorldCapsule(out var feet, out _, out _);
                var point = new Vector2(feet.x, feet.z);
                var offset = point - _minimum;
                var x = Mathf.FloorToInt(offset.x / _cellSize.x);
                var z = Mathf.FloorToInt(offset.y / _cellSize.y);
                if (x < 0 || x >= _columns || z < 0 || z >= _rows) continue;
                var cell = _cells[z * _columns + x];
                if (cell == null || cell.Parity != _liveParity || !Contains(cell.Polygon, point)) continue;

                _contacted.Add(player);
                player.Health.TryTakeDamage(_tuning.staticGridDamage, Vector3.zero, _owner);
            }
        }

        private bool BuildCells(Boss3Controller bot, Pattern pattern)
        {
            _pattern = pattern;
            _footprint.Clear();
            if (bot.ArenaWalls) bot.ArenaWalls.CopyWallFootprintTo(_footprint);
            if (_footprint.Count < 3)
            {
                if (!bot.ArenaFloor) return false;
                var bounds = bot.ArenaFloor.bounds;
                _footprint.Clear();
                _footprint.Add(new Vector2(bounds.min.x, bounds.min.z));
                _footprint.Add(new Vector2(bounds.max.x, bounds.min.z));
                _footprint.Add(new Vector2(bounds.max.x, bounds.max.z));
                _footprint.Add(new Vector2(bounds.min.x, bounds.max.z));
            }

            _minimum = _footprint[0];
            var maximum = _minimum;
            foreach (var corner in _footprint)
            {
                _minimum = Vector2.Min(_minimum, corner);
                maximum = Vector2.Max(maximum, corner);
            }

            _cellSize = (maximum - _minimum) / new Vector2(_columns, _rows);
            if (_cellSize.x <= 0f || _cellSize.y <= 0f) return false;

            _cells = new Cell[_columns * _rows];
            var clipped = new List<Vector2>(_footprint.Count + 4);
            var scratch = new List<Vector2>(_footprint.Count + 4);
            for (var z = 0; z < _rows; z++)
            for (var x = 0; x < _columns; x++)
            {
                var min = _minimum + Vector2.Scale(new Vector2(x, z), _cellSize);
                var max = min + _cellSize;
                ClipFootprint(min, max, clipped, scratch);
                if (scratch.Count < 3) continue;
                var centre = Vector2.zero;
                var area = 0f;
                for (var i = 0; i < scratch.Count; i++)
                {
                    var point = scratch[i];
                    centre += point;
                    area += Cross(point - min, scratch[(i + 1) % scratch.Count] - min);
                }
                if (area < 0.0001f) continue;
                _cells[z * _columns + x] = new Cell
                {
                    Polygon = scratch.ToArray(),
                    Centre = centre / scratch.Count,
                    Parity = (pattern == Pattern.Rows ? z : pattern == Pattern.Columns ? x : x + z) & 1
                };
            }
            return true;
        }

        private void ClipFootprint(Vector2 min, Vector2 max, List<Vector2> intermediate, List<Vector2> result)
        {
            Clip(_footprint, intermediate, 0, min.x, true);
            Clip(intermediate, result, 0, max.x, false);
            Clip(result, intermediate, 1, min.y, true);
            Clip(intermediate, result, 1, max.y, false);
        }

        private static void Clip(List<Vector2> input, List<Vector2> output, int axis, float edge, bool keepGreater)
        {
            output.Clear();
            if (input.Count == 0) return;
            var previous = input[^1];
            var sign = keepGreater ? 1f : -1f;
            var distance = (previous[axis] - edge) * sign;
            foreach (var point in input)
            {
                var next = (point[axis] - edge) * sign;
                if ((distance >= 0f) != (next >= 0f))
                    output.Add(Vector2.LerpUnclamped(previous, point, distance / (distance - next)));
                if (next >= 0f) output.Add(point);
                previous = point;
                distance = next;
            }
        }

        private static bool Contains(Vector2[] polygon, Vector2 point)
        {
            var previous = polygon[^1];
            foreach (var next in polygon)
            {
                if (Cross(next - previous, point - previous) < -0.0001f) return false;
                previous = next;
            }
            return true;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private void BuildTileMeshes()
        {
            var clipped = new List<Vector2>(_footprint.Count + 4);
            var stripe = new List<Vector2>(_footprint.Count + 4);
            for (var parity = 0; parity < _tiles.Length; parity++)
            {
                ClearGeometry();
                if (_pattern == Pattern.Checkerboard)
                {
                    foreach (var cell in _cells)
                        if (cell != null && cell.Parity == parity)
                            AddMarkedArea(cell.Polygon, cell.Centre);
                }
                else
                {
                    var rows = _pattern == Pattern.Rows;
                    var count = rows ? _rows : _columns;
                    for (var i = parity; i < count; i += 2)
                    {
                        var min = _minimum + Vector2.Scale(new Vector2(rows ? 0 : i, rows ? i : 0), _cellSize);
                        var max = min + Vector2.Scale(new Vector2(rows ? _columns : 1, rows ? 1 : _rows), _cellSize);
                        ClipFootprint(min, max, clipped, stripe);
                        if (stripe.Count < 3) continue;

                        var centre = Vector2.zero;
                        foreach (var point in stripe) centre += point;
                        // the outer edges of the whole stripe carry the border, leaving the intervening cells seamless.
                        AddMarkedArea(stripe, centre / stripe.Count);
                    }
                }

                var mesh = new Mesh { name = "Static Grid Parity " + parity };
                UploadGeometry(mesh);
                _tiles[parity] = mesh;
            }
        }

        private void AddMarkedArea(IReadOnlyList<Vector2> polygon, Vector2 centre)
        {
            var first = _vertices.Count;
            _vertices.Add(OnFloor(centre));
            _uv.Add(new Vector2(0.5f, 0.5f));
            _colors.Add(Color.white);
            for (var i = 0; i < polygon.Count; i++)
            {
                _vertices.Add(OnFloor(polygon[i]));
                _uv.Add(new Vector2(0.5f, 0.87f));
                _colors.Add(Color.white);
                _indices.Add(first);
                _indices.Add(first + 1 + (i + 1) % polygon.Count);
                _indices.Add(first + 1 + i);
            }
        }

        private void BuildDischarges(int parity)
        {
            _bolts.Clear();
            _boltPoints.Clear();
            _strokes.Clear();
            System.Span<Vector3> trunk = stackalloc Vector3[7];
            System.Span<Vector3> branch = stackalloc Vector3[3];
            foreach (var cell in _cells)
            {
                if (cell == null || cell.Parity != parity) continue;
                var point = Vector2.Lerp(cell.Centre, cell.Polygon[_random.Next(cell.Polygon.Length)], Range(0f, 0.42f));
                var impact = OnFloor(point) + Vector3.up * 0.035f;
                var width = _tuning.staticGridBoltWidth * Range(0.82f, 1.24f);
                var brightness = Range(0.72f, 1f);
                var lifetime = Range(0.86f, 1.13f);
                var height = _tuning.staticGridBoltHeight * Range(0.88f, 1.14f);
                trunk[0] = impact;

                // a full bolt appears on the beat, with irregular bends and offshoots above its ground contact.
                for (var i = 1; i <= 6; i++)
                {
                    var fraction = i / 6f;
                    var jitter = Vector2.Lerp(point, cell.Polygon[_random.Next(cell.Polygon.Length)], Range(0.12f, 0.55f));
                    trunk[i] = OnFloor(jitter) + Vector3.up * (height * fraction);
                    if (i == 2 || i == 4)
                    {
                        var side = cell.Polygon[_random.Next(cell.Polygon.Length)];
                        branch[0] = trunk[i];
                        branch[1] = OnFloor(Vector2.Lerp(jitter, side, Range(0.29f, 0.53f)))
                            + Vector3.up * (height * (fraction - 0.08f));
                        branch[2] = OnFloor(Vector2.Lerp(jitter, side, Range(0.66f, 0.91f)))
                            + Vector3.up * (height * (fraction - 0.17f));
                        AddBoltPath(branch, width * 0.44f, 0.59f, brightness * 0.72f, lifetime);
                    }
                }
                AddBoltPath(trunk, width, 1f, brightness, lifetime);

                for (var i = 0; i < 3; i++)
                {
                    var edge = cell.Polygon[_random.Next(cell.Polygon.Length)];
                    var elbow = Vector2.Lerp(Vector2.Lerp(point, edge, Range(0.30f, 0.59f)),
                        cell.Centre, Range(0.05f, 0.30f));
                    var end = Vector2.Lerp(point, edge, Range(0.66f, 0.96f));
                    var elbowWorld = OnFloor(elbow) + Vector3.up * 0.05f;
                    var endWorld = OnFloor(end) + Vector3.up * 0.055f;
                    AddStroke(impact, elbowWorld, impact, width * 0.43f, brightness, lifetime, Discharge.GroundArc);
                    AddStroke(elbowWorld, endWorld, impact, width * 0.29f, brightness, lifetime, Discharge.GroundArc);
                    AddStroke(impact, endWorld + Vector3.up * Range(0.28f, 0.74f), impact, width * 0.24f,
                        brightness * 0.76f, Range(0.83f, 1.08f), Discharge.Spark);
                }
            }
        }

        private void AddBoltPath(System.ReadOnlySpan<Vector3> positions, float width, float tipScale,
            float brightness, float lifetime)
        {
            _bolts.Add(new BoltPath
            {
                FirstPoint = _boltPoints.Count, PointCount = positions.Length,
                Brightness = brightness, LifetimeScale = lifetime
            });
            var firstNormal = Vector3.Cross(_viewForward, positions[1] - positions[0]).normalized;
            var previousNormal = firstNormal;
            for (var i = 0; i < positions.Length; i++)
            {
                var nextNormal = i + 1 < positions.Length
                    ? Vector3.Cross(_viewForward, positions[i + 1] - positions[i]).normalized
                    : previousNormal;
                var across = (previousNormal + nextNormal).normalized;
                if (across.sqrMagnitude < 0.0001f) across = nextNormal;
                // both faces meet at this edge. limit the miter length at very acute bends.
                var miter = 1f / Mathf.Max(0.55f, Vector3.Dot(across, nextNormal));
                var along = i / (float)(positions.Length - 1);
                _boltPoints.Add(new BoltPoint
                {
                    Position = positions[i],
                    Across = across * (width * 0.5f * miter * Mathf.Lerp(1f, tipScale, along)),
                    Along = along
                });
                previousNormal = nextNormal;
            }
        }

        private void AddStroke(Vector3 start, Vector3 end, Vector3 impact, float width, float brightness, float lifetime,
            Discharge type)
        {
            _strokes.Add(new Stroke
            {
                Start = start, End = end, Impact = impact, Width = width,
                Brightness = brightness, LifetimeScale = lifetime, Type = type
            });
        }

        private void PresentDischarges(float age)
        {
            var hold = _tuning.staticGridBoltHold;
            var flashFade = 1f - Mathf.Clamp01((age - hold) / _tuning.staticGridBoltFade);
            _tileFlash.enabled = flashFade > 0f;
            if (_tileFlash.enabled)
            {
                _flashProperties.SetFloat(FadeId, Mathf.Clamp01(flashFade * 0.15f * _tuning.staticGridStrikeIntensity));
                _flashProperties.SetFloat(GlowIntensityId, _tuning.staticGridStrikeIntensity);
                _tileFlash.SetPropertyBlock(_flashProperties);
            }

            var longestDischarge = Mathf.Max(hold + _tuning.staticGridBoltFade * 1.13f,
                Mathf.Max(_tuning.staticGridGroundArcDuration * 1.13f, _tuning.staticGridSparkDuration * 1.08f));
            if (age >= longestDischarge)
            {
                _lightning.enabled = false;
                return;
            }

            ClearGeometry();
            foreach (var bolt in _bolts)
            {
                var fade = 1f - Mathf.Clamp01((age - hold) / (_tuning.staticGridBoltFade * bolt.LifetimeScale));
                if (fade > 0.005f) DrawBoltPath(bolt, fade);
            }

            foreach (var stroke in _strokes)
            {
                var from = stroke.Start;
                var to = stroke.End;
                var width = stroke.Width;
                float fade;
                switch (stroke.Type)
                {
                    case Discharge.GroundArc:
                        var expansion = Mathf.Clamp01(age / (hold + _tuning.staticGridBoltFade * 0.5f));
                        expansion = 1f - (1f - expansion) * (1f - expansion);
                        from = Vector3.Lerp(stroke.Impact, from, expansion);
                        to = Vector3.Lerp(stroke.Impact, to, expansion);
                        fade = 1f - Mathf.Clamp01((age - hold) /
                            Mathf.Max(0.01f, _tuning.staticGridGroundArcDuration * stroke.LifetimeScale - hold));
                        width *= Mathf.Lerp(0.30f, 1f, fade);
                        break;
                    default:
                        var time = Mathf.Clamp01(age / (_tuning.staticGridSparkDuration * stroke.LifetimeScale));
                        fade = 1f - time;
                        from = Vector3.Lerp(stroke.Start, stroke.End, Mathf.Max(0f, time - 0.19f));
                        to = Vector3.Lerp(stroke.Start, stroke.End, time);
                        break;
                }
                if (fade > 0.005f) AddRibbon(from, to, width, stroke.Brightness * fade);
            }

            _lightning.enabled = _vertices.Count > 0;
            if (_lightning.enabled) UploadGeometry(_strikeMesh);
        }

        private void DrawBoltPath(BoltPath path, float fade)
        {
            var first = _vertices.Count;
            var widthScale = Mathf.Lerp(0.20f, 1f, fade);
            var color = new Color(1f, 1f, 1f, path.Brightness * fade);
            for (var i = 0; i < path.PointCount; i++)
            {
                var point = _boltPoints[path.FirstPoint + i];
                var across = point.Across * widthScale;
                _vertices.Add(point.Position - across);
                _vertices.Add(point.Position + across);
                _uv.Add(new Vector2(point.Along, 0f));
                _uv.Add(new Vector2(point.Along, 1f));
                _colors.Add(color);
                _colors.Add(color);
                if (i > 0) AddRibbonFace(first + (i - 1) * 2);
            }
        }

        private void AddRibbon(Vector3 from, Vector3 to, float width, float opacity)
        {
            var axis = to - from;
            if (axis.sqrMagnitude < 0.00001f) return;
            var across = Vector3.Cross(_viewForward, axis).normalized * (width * 0.5f);
            if (across.sqrMagnitude < 0.000001f) return;

            var first = _vertices.Count;
            _vertices.Add(from - across);
            _vertices.Add(from + across);
            _vertices.Add(to - across);
            _vertices.Add(to + across);
            _uv.Add(new Vector2(0f, 0f));
            _uv.Add(new Vector2(0f, 1f));
            _uv.Add(new Vector2(1f, 0f));
            _uv.Add(new Vector2(1f, 1f));
            var color = new Color(1f, 1f, 1f, opacity);
            for (var i = 0; i < 4; i++) _colors.Add(color);
            AddRibbonFace(first);
        }

        private void AddRibbonFace(int first)
        {
            _indices.Add(first);
            _indices.Add(first + 1);
            _indices.Add(first + 2);
            _indices.Add(first + 2);
            _indices.Add(first + 1);
            _indices.Add(first + 3);
        }

        private Vector3 OnFloor(Vector2 point) => new(point.x, _tileY, point.y);
        private float Range(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());

        private void ClearGeometry()
        {
            _vertices.Clear();
            _uv.Clear();
            _colors.Clear();
            _indices.Clear();
        }

        private void UploadGeometry(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uv);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_indices, 0);
        }

        private MeshRenderer CreateRenderer(string name, out MeshFilter filter)
        {
            var effect = new GameObject(name) { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            effect.transform.SetParent(transform, true);
            filter = effect.AddComponent<MeshFilter>();
            var renderer = effect.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = lightningMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        public override void Cancel()
        {
            if (!_running) return;
            _running = false;
            ClearCameraShake();
            IsChanneling = false;
            if (_landingWarning) _landingWarning.enabled = false;
            if (_tileWarning) _tileWarning.enabled = false;
            if (_tileFlash) _tileFlash.enabled = false;
            if (_lightning) _lightning.enabled = false;
            if (_channel) _channel.Clear();
            if (_owner)
            {
                var getUpDuration = _completed ? Mathf.Min(recoveryTime, _tuning.spiralRecoveryDuration) : 0f;
                _owner.FinishSpiralCharge(getUpDuration);
            }
            NotifyBossControlReleased();
        }

        private void ClearCameraShake()
        {
            if (_shakeCamera) _shakeCamera.position -= _cameraShakeOffset;
            _shakeCamera = null;
            _cameraShakeOffset = Vector3.zero;
        }

        private void OnDisable() => ClearCameraShake();

        private void OnDestroy()
        {
            if (_landingMesh) Destroy(_landingMesh);
            if (_strikeMesh) Destroy(_strikeMesh);
            foreach (var tile in _tiles)
                if (tile) Destroy(tile);
        }
    }
}
