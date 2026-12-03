namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;

    [RequireComponent(typeof(LineRenderer))]
    public sealed class BouncingArcAttack : BaseBossAttack
    {
        private static readonly int TelegraphId = Shader.PropertyToID("_Telegraph");
        private static readonly int TelegraphColorId = Shader.PropertyToID("_TelegraphColor");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private const float EdgeInset = 0.001f;

        private readonly List<(ElectricKnifeProjectile Knife, float Distance)> _conductiveContacts = new(8);
        private int _nextConductiveContact;

        private sealed class BeamPath
        {
            public readonly List<Vector3> Points = new(14);
            public readonly List<float> Distances = new(14);
            public LineRenderer Line;
            public float Length;
            public float Traversed;

            public void Add(Vector3 point, float distance)
            {
                Length += distance;
                Points.Add(point);
                Distances.Add(Length);
            }
        }

        [SerializeField] private bool refracts;
        [SerializeField] private bool routesThroughKnives;
        private readonly BeamPath _main = new();
        private BeamPath[] _branches;
        private readonly HashSet<Player> _contacted = new();
        private readonly LineRenderer[] _sideFlashes = new LineRenderer[3];

        private Boss3Controller _bot;
        private Boss3Tuning _tuning;
        private LineRenderer _line;
        private MaterialPropertyBlock _properties;
        private float _startedAt;
        private float _travelLength;
        private bool _running;
        private bool _fired;

        public override bool CanStart => _travelLength > EdgeInset;
        public override bool ControlsBoss => true;
        public override float BossControlTimeout => windUpTime + activeTime + 1f;

        protected override void Awake()
        {
            base.Awake();
            _line = GetComponent<LineRenderer>();
            _line.enabled = false;
            _main.Line = _line;
            _properties = new MaterialPropertyBlock();
            // the shared scheduler instantiates attacks with identity rotation.
            transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }

        public override Vector3 GetPositioningDestination(BaseBoss owner, BossAttackPositioning settings)
        {
            if (owner is not Boss3Controller bot || !bot.HasArena)
                return base.GetPositioningDestination(owner, settings);
            if (settings.mode == BossPositioningMode.ArenaCenter)
                return bot.ArenaCenter;
            if (settings.mode != BossPositioningMode.ArenaPerimeter)
                return base.GetPositioningDestination(owner, settings);

            var origin = owner.transform.position;
            const float inset = 1f;
            if (bot.ArenaWalls)
                return bot.ArenaWalls.ConstrainToWallRing(origin, inset, perimeter: true);

            var bounds = bot.ArenaFloor.bounds;
            var left = bounds.min.x + inset;
            var right = bounds.max.x - inset;
            var back = bounds.min.z + inset;
            var front = bounds.max.z - inset;
            if (left > right || back > front) return origin;
            var point = new Vector3(Mathf.Clamp(origin.x, left, right), origin.y, Mathf.Clamp(origin.z, back, front));
            var xEdge = point.x < bounds.center.x ? left : right;
            var zEdge = point.z < bounds.center.z ? back : front;
            if (Mathf.Abs(point.x - xEdge) < Mathf.Abs(point.z - zEdge)) point.x = xEdge;
            else point.z = zEdge;
            return point;
        }

        public override BossPositioning EvaluatePositioning(BaseBoss owner, Player target,
            BossAttackPositioning settings, Vector3 destination, bool holding) =>
            settings.mode == BossPositioningMode.ArenaPerimeter && owner is Boss3Controller bot && bot.HasArena
                ? bot.EvaluateArenaDashPositioning(settings, destination, holding, bot.Tuning.beamDashStartDistance)
                : base.EvaluatePositioning(owner, target, settings, destination, holding);

        public override void Setup(BaseBoss owner)
        {
            base.Setup(owner);
            _bot = owner as Boss3Controller;
            if (_bot == null || !_bot.HasArena || !_bot.Tuning) return;

            var target = Vector3.zero;
            var closest = float.PositiveInfinity;
            foreach (var player in boss.Targets)
            {
                if (player == null) continue;
                var distance = (player.transform.position - owner.transform.position).sqrMagnitude;
                if (distance >= closest) continue;
                closest = distance;
                target = player.transform.position;
            }

            if (float.IsPositiveInfinity(closest)) return;
            _tuning = _bot.Tuning;
            var walls = _bot.ArenaWalls;
            var bounds = walls ? default : _bot.ArenaFloor.bounds;
            var point = owner.transform.position;
            point.y = _bot.ArenaGroundY + 0.10f;
            if (walls)
                point = walls.ConstrainToWallRing(point, EdgeInset);
            else
            {
                point.x = Mathf.Clamp(point.x, bounds.min.x + EdgeInset, bounds.max.x - EdgeInset);
                point.z = Mathf.Clamp(point.z, bounds.min.z + EdgeInset, bounds.max.z - EdgeInset);
            }
            var direction = target - point;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector3.forward;
            direction.Normalize();

            windUpTime = _tuning.telegraphDuration;
            recoveryTime = _tuning.recoveryDuration;
            _main.Add(point, 0f);
            if (refracts && _bot.Phase >= 2 && TryChooseKnife(point, walls, bounds, out var split, out var splitKnife))
            {
                var incoming = split - point;
                _main.Add(split, incoming.magnitude);
                _conductiveContacts.Add((splitKnife, _main.Length));
                _branches = new BeamPath[2];
                var longestBranch = 0f;
                for (var i = 0; i < _branches.Length; i++)
                {
                    var branch = new BeamPath { Line = CreateBranchRenderer() };
                    branch.Add(split, 0f);
                    var angle = i == 0 ? -_tuning.refractionAngle : _tuning.refractionAngle;
                    var outgoing = Quaternion.AngleAxis(angle, Vector3.up) * incoming.normalized;
                    if (!TraceReflections(branch, outgoing, _tuning.refractionBranchRicochets, walls, bounds)) return;
                    _branches[i] = branch;
                    longestBranch = Mathf.Max(longestBranch, branch.Length);
                }
                _travelLength = _main.Length + longestBranch;
            }
            else
            {
                var routed = routesThroughKnives && _bot.Phase >= 2 && TryBuildKnifeRoute(point, walls, bounds);
                if (!routed && !TraceReflections(_main, direction, _tuning.maxRicochets, walls, bounds)) return;
                _travelLength = _main.Length;
            }
            activeTime = _travelLength / _tuning.beamSpeed + _tuning.dissipationDuration;
        }

        private bool TryBuildKnifeRoute(Vector3 origin, Boss3ArenaWallBuilder walls, Bounds bounds)
        {
            var limit = Mathf.Clamp(_tuning.ricochetNetworkAnchorCount, 2, 8);
            var visited = new HashSet<ElectricKnifeProjectile>(limit);
            var route = new List<(Vector3 Point, ElectricKnifeProjectile Knife)>(limit);
            while (route.Count < limit && TryChooseKnife(origin, walls, bounds, out var point, out var knife, visited))
            {
                visited.Add(knife);
                route.Add((point, knife));
                origin = point;
            }

            if (route.Count < 2) return false;
            origin = _main.Points[0];
            foreach (var waypoint in route)
            {
                _main.Add(waypoint.Point, Vector3.Distance(origin, waypoint.Point));
                _conductiveContacts.Add((waypoint.Knife, _main.Length));
                origin = waypoint.Point;
            }
            return true;
        }

        private bool TryChooseKnife(Vector3 origin, Boss3ArenaWallBuilder walls, Bounds bounds, out Vector3 destination,
            out ElectricKnifeProjectile selected, HashSet<ElectricKnifeProjectile> visited = null)
        {
            destination = default;
            selected = null;
            var candidates = 0;
            foreach (var knife in _bot.Knives)
            {
                if (!knife || !knife.isActiveAndEnabled || !knife.IsEmbedded || visited?.Contains(knife) == true) continue;
                var point = knife.transform.position;
                point.y = origin.y;
                var offset = point - origin;
                var distance = offset.magnitude;
                if (distance <= EdgeInset) continue;
                if (walls)
                {
                    if (walls.WallCollider.Raycast(new Ray(origin, offset / distance), out _, distance)) continue;
                }
                else if (point.x < bounds.min.x || point.x > bounds.max.x || point.z < bounds.min.z || point.z > bounds.max.z)
                    continue;

                if (Random.Range(0, ++candidates) != 0) continue;
                destination = point;
                selected = knife;
            }
            return candidates > 0;
        }

        private static bool TraceReflections(BeamPath path, Vector3 direction, int ricochets,
            Boss3ArenaWallBuilder walls, Bounds bounds)
        {
            var point = path.Points[0];
            // zero ricochets still allows the final leg into a wall.
            for (var bounce = 0; bounce <= ricochets; bounce++)
            {
                if (walls)
                {
                    // offset the next ray without shifting the recorded impact off the wall.
                    var offset = bounce == 0 ? 0f : EdgeInset;
                    if (!walls.WallCollider.Raycast(new Ray(point + direction * offset, direction), out var hit, Mathf.Infinity))
                        return false;

                    var distance = hit.distance + offset;
                    if (distance <= EdgeInset) return false;
                    point = hit.point;
                    path.Add(point, distance);
                    if (bounce == ricochets) break;
                    var normal = Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
                    var reflected = Vector3.Reflect(direction, normal);
                    // at an exact corner, reverse if either face would send the beam out of the ring.
                    var probe = point + reflected * (EdgeInset * 2f);
                    direction = (walls.ConstrainToWallRing(probe, 0f) - probe).sqrMagnitude > EdgeInset * EdgeInset * 0.01f
                        ? -direction : reflected;
                    continue;
                }

                var toX = Mathf.Abs(direction.x) < 0.00001f ? float.PositiveInfinity
                    : ((direction.x > 0f ? bounds.max.x : bounds.min.x) - point.x) / direction.x;
                var toZ = Mathf.Abs(direction.z) < 0.00001f ? float.PositiveInfinity
                    : ((direction.z > 0f ? bounds.max.z : bounds.min.z) - point.z) / direction.z;
                var toEdge = Mathf.Min(toX, toZ);
                if (toEdge <= EdgeInset || float.IsInfinity(toEdge)) return false;
                point += direction * toEdge;
                path.Add(point, toEdge);
                if (bounce == ricochets) break;
                if (Mathf.Abs(toX - toEdge) <= EdgeInset) direction.x = -direction.x;
                if (Mathf.Abs(toZ - toEdge) <= EdgeInset) direction.z = -direction.z;
            }
            return path.Points.Count >= 2;
        }

        private LineRenderer CreateBranchRenderer()
        {
            var effect = new GameObject("Refraction Branch") { layer = gameObject.layer };
            effect.transform.SetParent(transform, false);
            var line = effect.AddComponent<LineRenderer>();
            line.sharedMaterial = _line.sharedMaterial;
            line.alignment = _line.alignment;
            line.widthMultiplier = _tuning.beamWidth;
            line.numCapVertices = _line.numCapVertices;
            line.numCornerVertices = _line.numCornerVertices;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        public override void Attack()
        {
            _running = true;
            _bot.AttackAudio?.Play(_bot.AttackAudio.Tuning?.arcWindup);
            _startedAt = Time.time;
            _bot.ActiveArc = this;
            _bot.BeginBatonWindup(windUpTime);
            _line.widthMultiplier = _tuning.beamWidth;
            _properties.SetVector(TelegraphColorId, _tuning.GetWarningPulseColor(0f));
            DrawPath(_main, _main.Length, telegraph: true, opacity: 1f);
            if (_branches != null)
                foreach (var branch in _branches)
                    DrawPath(branch, branch.Length, telegraph: true, opacity: 1f);
        }

        private void Update()
        {
            if (!_running) return;
            if (!boss || !boss.isActiveAndEnabled || boss.IsDefeated)
            {
                Cancel();
                return;
            }

            var elapsed = Time.time - _startedAt - windUpTime;
            if (elapsed < 0f)
            {
                _properties.SetVector(TelegraphColorId, _tuning.GetWarningPulseColor(Time.time - _startedAt));
                _line.SetPropertyBlock(_properties);
                if (_branches != null)
                    foreach (var branch in _branches)
                        branch.Line.SetPropertyBlock(_properties);
                return;
            }
            if (!_fired)
            {
                _fired = true;
                _bot.AttackAudio?.Play(_bot.AttackAudio.Tuning?.arcDischarge);
                _bot.SlashBaton();
            }

            var head = elapsed * _tuning.beamSpeed;
            var primaryHead = Mathf.Min(head, _main.Length);
            AdvanceDamage(_main, primaryHead);
            while (_nextConductiveContact < _conductiveContacts.Count
                && primaryHead >= _conductiveContacts[_nextConductiveContact].Distance)
                _bot.SurgeKnifeAnchor(_conductiveContacts[_nextConductiveContact++].Knife);
            var branchDistance = Mathf.Max(0f, head - _main.Length);
            if (_branches != null)
                foreach (var branch in _branches)
                    AdvanceDamage(branch, Mathf.Min(branchDistance, branch.Length));

            var fadeTime = elapsed - _travelLength / _tuning.beamSpeed;
            if (fadeTime > _tuning.dissipationDuration)
            {
                Cancel();
                return;
            }

            var opacity = fadeTime <= 0f ? 1f : 1f - fadeTime / _tuning.dissipationDuration;
            DrawPath(_main, primaryHead, telegraph: false, opacity);
            DrawSideFlashes(primaryHead);
            if (_branches != null)
                foreach (var branch in _branches)
                    DrawPath(branch, Mathf.Min(branchDistance, branch.Length), telegraph: false, opacity);
        }

        private void AdvanceDamage(BeamPath path, float head)
        {
            if (head <= path.Traversed) return;

            var radius = _tuning.beamWidth * 0.5f;
            for (var segment = 1; segment < path.Points.Count; segment++)
            {
                var from = Mathf.Max(path.Traversed, path.Distances[segment - 1]);
                var to = Mathf.Min(head, path.Distances[segment]);
                if (to <= from) continue;

                var span = path.Distances[segment] - path.Distances[segment - 1];
                var start = Vector3.Lerp(path.Points[segment - 1], path.Points[segment], (from - path.Distances[segment - 1]) / span);
                var end = Vector3.Lerp(path.Points[segment - 1], path.Points[segment], (to - path.Distances[segment - 1]) / span);
                var motion = end - start;
                var motionLengthSquared = motion.sqrMagnitude;
                if (motionLengthSquared <= 0f) continue;
                var targets = boss.Targets;
                // a hit can down a player and remove them from the live roster immediately.
                for (var i = targets.Count - 1; i >= 0; i--)
                {
                    var player = targets[i];
                    if (!player || _contacted.Contains(player) || !player.Hurtbox || !player.Hurtbox.IsAvailable) continue;

                    player.Hurtbox.GetWorldCapsule(out var bottom, out _, out var playerRadius);
                    bottom.y = start.y;
                    var along = Mathf.Clamp01(Vector3.Dot(bottom - start, motion) / motionLengthSquared);
                    var contact = start + motion * along;
                    var reach = radius + playerRadius;
                    if ((bottom - contact).sqrMagnitude > reach * reach) continue;

                    _contacted.Add(player);
                    player.Health.TryTakeDamage(_tuning.beamDamage, -motion, boss);
                }
            }
            for (var i = 1; i < path.Distances.Count - 1; i++)
                if (path.Traversed < path.Distances[i] && head >= path.Distances[i])
                    _bot.AttackAudio?.Play(_bot.AttackAudio.Tuning?.arcRicochet);
            path.Traversed = head;
        }

        private void DrawPath(BeamPath path, float length, bool telegraph, float opacity)
        {
            var line = path.Line;
            line.enabled = length > EdgeInset;
            if (!line.enabled) return;

            var segment = 1;
            while (segment < path.Points.Count - 1 && path.Distances[segment] < length) segment++;
            line.positionCount = segment + 1;
            for (var i = 0; i < segment; i++) line.SetPosition(i, path.Points[i]);
            var t = (length - path.Distances[segment - 1]) / (path.Distances[segment] - path.Distances[segment - 1]);
            line.SetPosition(segment, Vector3.Lerp(path.Points[segment - 1], path.Points[segment], t));
            _properties.SetFloat(TelegraphId, telegraph ? 1f : 0f);
            _properties.SetFloat(FadeId, opacity);
            line.SetPropertyBlock(_properties);
        }

        private void DrawSideFlashes(float length)
        {
            // keep each side strike fixed until it switches off. only decorate the portion already traversed.
            var interval = Mathf.Max(0.05f, _tuning.lightningFlashInterval);
            for (var i = 0; i < _sideFlashes.Length; i++)
            {
                var clock = (Time.time - _startedAt - windUpTime) / interval + i * 0.37f;
                var cycle = Mathf.FloorToInt(clock);
                var seed = Mathf.Repeat(GetInstanceID() * 0.03125f, 89f) + cycle * 17.3f + i * 53.1f;
                var sample = Mathf.Repeat(Mathf.Sin(seed * 11.31f) * 4731.83f, 1f);
                var duration = Mathf.Lerp(_tuning.lightningFlashDuration.x, _tuning.lightningFlashDuration.y, sample);
                var distance = (i + Mathf.Lerp(0.18f, 0.84f, sample)) / _sideFlashes.Length * _main.Length;
                var flash = _sideFlashes[i];
                if (_tuning.beamSideFlashReach <= 0f || (clock - cycle) * interval >= duration || distance > length)
                {
                    if (flash) flash.enabled = false;
                    continue;
                }

                if (flash == null)
                {
                    var effect = new GameObject("Arc Side Flash") { layer = gameObject.layer };
                    effect.transform.SetParent(transform, false);
                    flash = _sideFlashes[i] = effect.AddComponent<LineRenderer>();
                    flash.sharedMaterial = _line.sharedMaterial;
                    flash.alignment = LineAlignment.TransformZ;
                    flash.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    flash.receiveShadows = false;
                    flash.positionCount = 4;
                    flash.widthMultiplier = 0.10f;
                }

                var leg = 1;
                while (leg < _main.Points.Count - 1 && _main.Distances[leg] < distance) leg++;
                var forward = (_main.Points[leg] - _main.Points[leg - 1]).normalized;
                var side = Vector3.Cross(Vector3.up, forward) * (sample < 0.5f ? -1f : 1f);
                var origin = _main.Points[leg - 1] + forward * (distance - _main.Distances[leg - 1]);
                var reach = _tuning.beamSideFlashReach * Mathf.Lerp(0.55f, 1f, sample);
                flash.SetPosition(0, origin);
                flash.SetPosition(1, origin + reach * (side * 0.32f + forward * 0.24f));
                flash.SetPosition(2, origin + reach * (side * 0.62f + forward * 0.06f));
                flash.SetPosition(3, origin + reach * (side + forward * 0.32f));
                flash.SetPropertyBlock(_properties);
                flash.enabled = true;
            }
        }

        public override void Cancel()
        {
            if (!_running) return;
            _running = false;
            _line.enabled = false;
            foreach (var flash in _sideFlashes)
                if (flash) flash.enabled = false;
            if (_branches != null)
                foreach (var branch in _branches)
                    branch.Line.enabled = false;
            if (_bot && _bot.ActiveArc == this)
            {
                _bot.EndBatonCharge();
                _bot.ActiveArc = null;
            }
            NotifyBossControlReleased();
        }
    }
}
