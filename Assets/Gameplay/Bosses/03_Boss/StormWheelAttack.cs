namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;

    public sealed class StormWheelAttack : BaseBossAttack
    {
        private const int DirectionArcSegments = 20;
        private static readonly int TelegraphId = Shader.PropertyToID("_Telegraph");
        private static readonly int TelegraphColorId = Shader.PropertyToID("_TelegraphColor");

        private struct KunaiWheel
        {
            public ElectricKnifeProjectile Anchor;
            public LineRenderer[] Spokes;
            public LineRenderer DirectionArc;
            public LineRenderer Arrowhead;
            public Vector3 Origin;
        }

        [SerializeField] private Material lightningMaterial;

        private Boss3Controller _owner;
        private Boss3Tuning _tuning;
        private Vector3 _origin;
        private LineRenderer[] _spokes;
        private KunaiWheel[] _kunaiWheels;
        private float _kunaiHalfWidth;
        private float _kunaiLengthScale;
        private float _kunaiStartAngle;
        private float _kunaiSpokeSpacing;
        private float _spokeHalfWidth;
        private float _rotationSpeed;
        private LineRenderer _directionArc;
        private LineRenderer _arrowhead;
        private MaterialPropertyBlock _properties;
        private Boss3ChannelVFX _channel;
        private HashSet<Player> _contacts = new(4);
        private HashSet<Player> _previousContacts = new(4);
        private float _spokeSpacing;
        private float _lastAngle;
        private float _recoveryAt;
        private int _pose = -1;
        private bool _running;
        private bool _recovering;
        private bool _activated;

        public override bool CanStart => _owner != null;
        public override bool ControlsBoss => true;
        public override float BossControlTimeout => windUpTime + activeTime + 1f;

        public override Vector3 GetPositioningDestination(BaseBoss owner, BossAttackPositioning settings) =>
            owner is Boss3Controller bot && bot.HasArena ? bot.ArenaCenter : owner.Movement.Position;

        public override BossPositioning EvaluatePositioning(BaseBoss owner, Player target,
            BossAttackPositioning settings, Vector3 destination, bool holding) =>
            settings.mode == BossPositioningMode.ArenaCenter && owner is Boss3Controller bot && bot.HasArena
                ? bot.EvaluateArenaDashPositioning(settings, destination, holding, bot.Tuning.stormWheelDashStartDistance)
                : base.EvaluatePositioning(owner, target, settings, destination, holding);

        public override void Setup(BaseBoss owner)
        {
            base.Setup(owner);
            if (owner is not Boss3Controller bot || !bot.HasArena || !bot.Tuning || !lightningMaterial) return;

            _owner = bot;
            _tuning = bot.Tuning;
            _origin = bot.ClampToArena(bot.Movement.Position, _tuning.stormWheelSpokeWidth * 0.5f);
            _origin.y = bot.ArenaGroundY + 0.10f;
            windUpTime = _tuning.stormWheelTelegraphDuration;
            activeTime = _tuning.stormWheelActiveDuration;
            recoveryTime = _tuning.stormWheelRecoveryDuration;
            _spokeSpacing = 360f / _tuning.stormWheelSpokeCount;
            _spokeHalfWidth = _tuning.stormWheelSpokeWidth * 0.5f;
            _rotationSpeed = _tuning.stormWheelRotationSpeed;
            _kunaiHalfWidth = _spokeHalfWidth * _tuning.stormWheelKunaiWidthScale;
            _kunaiLengthScale = _tuning.stormWheelKunaiLengthScale;
            _kunaiStartAngle = _tuning.stormWheelKunaiStartAngle;
        }

        public override void Attack()
        {
            _running = true;
            _owner.AttackAudio?.Play(_owner.AttackAudio.Tuning?.stormCharge);
            IsChanneling = true;
            startTime = Time.time;
            _properties = new MaterialPropertyBlock();
            if (_owner.ChannelShakePivot && _owner.ChannelSprite)
            {
                _channel = gameObject.AddComponent<Boss3ChannelVFX>();
                var feet = _owner.Movement.Position;
                feet.y = _owner.ArenaGroundY;
                _channel.Begin(_owner.ChannelShakePivot, _owner.ChannelSprite, _origin, feet, lightningMaterial, _tuning);
            }
            _spokes = new LineRenderer[_tuning.stormWheelSpokeCount];
            for (var i = 0; i < _spokes.Length; i++)
                _spokes[i] = CreateLine("Storm Wheel Spoke", 2, _tuning.stormWheelSpokeWidth);

            if (_owner.Phase == 2 && _owner.HasActiveKnifeTethers)
            {
                var anchors = new List<ElectricKnifeProjectile>(4);
                _owner.CopyActiveKnifeAnchorsTo(anchors);
                var spokesPerKunai = _tuning.stormWheelKunaiSpokesPerAnchor;
                _kunaiSpokeSpacing = 360f / spokesPerKunai;
                _kunaiWheels = new KunaiWheel[anchors.Count];
                for (var i = 0; i < anchors.Count; i++)
                {
                    var anchor = anchors[i];
                    var origin = anchor.transform.position;
                    origin.y = _origin.y;
                    var spokes = new LineRenderer[spokesPerKunai];
                    for (var j = 0; j < spokes.Length; j++)
                        spokes[j] = CreateLine("Storm Wheel Kunai Beam", 2, _kunaiHalfWidth * 2f);
                    _kunaiWheels[i] = new KunaiWheel
                    {
                        Anchor = anchor,
                        Origin = origin,
                        Spokes = spokes
                    };
                    if (_rotationSpeed != 0f)
                    {
                        _kunaiWheels[i].DirectionArc = CreateLine("Storm Wheel Kunai Direction", DirectionArcSegments + 1, 0.095f);
                        _kunaiWheels[i].Arrowhead = CreateLine("Storm Wheel Kunai Arrowhead", 3, 0.095f);
                    }
                    _owner.SurgeKnifeAnchor(anchor);
                }
            }

            if (_rotationSpeed != 0f)
            {
                _directionArc = CreateLine("Storm Wheel Direction", DirectionArcSegments + 1, 0.12f);
                _arrowhead = CreateLine("Storm Wheel Arrowhead", 3, 0.12f);
            }
            Update();
        }

        private void Update()
        {
            if (!_running) return;
            if (!_owner || !_owner.isActiveAndEnabled || _owner.IsDefeated)
            {
                Cancel();
                return;
            }

            var elapsed = Time.time - startTime;
            if (elapsed >= windUpTime + activeTime)
            {
                if (!_recovering)
                {
                    _recovering = true;
                    _owner.AttackAudio?.RecoverStorm(this, recoveryTime);
                    IsChanneling = false;
                    _recoveryAt = Time.time;
                    HideWarningAndSpokes();
                    if (recoveryTime > 0f) SetPose(2);
                    NotifyBossControlReleased();
                }

                if (recoveryTime > 0f)
                {
                    var progress = Mathf.Clamp01((Time.time - _recoveryAt) / recoveryTime);
                    SetPose(2 + Mathf.Min(3, Mathf.FloorToInt(progress * 4f)));
                }
                if (_channel) _channel.Present(elapsed, windUpTime, activeTime, recoveryTime);
                return;
            }

            SetPose(elapsed < 1f / 12f ? 0 : 1);
            if (_channel) _channel.Present(elapsed, windUpTime, activeTime, recoveryTime);
            var warning = elapsed < windUpTime;
            var angle = warning ? 0f : (elapsed - windUpTime) * _rotationSpeed;
            _properties.SetFloat(TelegraphId, warning ? 1f : 0f);
            _properties.SetVector(TelegraphColorId, _tuning.GetWarningPulseColor(elapsed));
            const float defaultCueRadius = 1.4f;
            var cueRadius = _tuning.stormWheelSpokeLength > 0f
                ? Mathf.Min(defaultCueRadius, _tuning.stormWheelSpokeLength * 0.5f)
                : defaultCueRadius;
            var cueAngle = Mathf.Sign(_rotationSpeed) * Mathf.Clamp01(elapsed / windUpTime) * 360f;
            for (var i = 0; i < _spokes.Length; i++)
                DrawBeam(_spokes[i], _origin, angle + _spokeSpacing * i, auxiliary: false);

            if (_kunaiWheels != null)
            {
                for (var i = 0; i < _kunaiWheels.Length; i++)
                {
                    ref var wheel = ref _kunaiWheels[i];
                    if (!wheel.Anchor || _owner.Phase != 2 || !_owner.IsActiveKnifeAnchor(wheel.Anchor))
                    {
                        wheel.Anchor = null;
                        foreach (var spoke in wheel.Spokes) spoke.enabled = false;
                        UpdateDirectionCue(wheel.DirectionArc, wheel.Arrowhead, wheel.Origin, 0f, 0f, visible: false);
                        continue;
                    }
                    for (var j = 0; j < wheel.Spokes.Length; j++)
                        DrawBeam(wheel.Spokes[j], wheel.Origin, angle + _kunaiStartAngle + _kunaiSpokeSpacing * j, auxiliary: true);
                    UpdateDirectionCue(wheel.DirectionArc, wheel.Arrowhead, wheel.Origin, cueAngle + _kunaiStartAngle,
                        cueRadius * 0.52f, warning);
                    if (!warning && !_activated) _owner.SurgeKnifeAnchor(wheel.Anchor);
                }
            }

            UpdateDirectionCue(_directionArc, _arrowhead, _origin, cueAngle, cueRadius, warning);
            if (warning) return;
            if (!_activated)
            {
                _activated = true;
                _owner.AttackAudio?.StartStorm(this);
            }

            var targets = _owner.Targets;
            for (var playerIndex = targets.Count - 1; playerIndex >= 0 && _running; playerIndex--)
            {
                if (playerIndex >= targets.Count) continue;
                var player = targets[playerIndex];
                if (!player || !player.Hurtbox || !player.Hurtbox.IsAvailable) continue;

                player.Hurtbox.GetWorldCapsule(out var bottom, out _, out var radius);
                bottom.y = _origin.y;
                if (!TryContactSpoke(bottom, radius, angle, out var incoming, out var direction)) continue;

                _contacts.Add(player);
                // keep ability avoidance callbacks for new contacts, without retrying an immune overlap each frame.
                if (!_previousContacts.Contains(player) || !player.Health.IsInvulnerable)
                    player.Health.TryTakeDamage(_tuning.stormWheelDamage,
                        incoming.sqrMagnitude > 0.0001f ? incoming.normalized : -direction, _owner);
            }
            (_previousContacts, _contacts) = (_contacts, _previousContacts);
            _contacts.Clear();
            _lastAngle = angle;
        }

        private void DrawBeam(LineRenderer lane, Vector3 origin, float angle, bool auxiliary)
        {
            var direction = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward;
            var length = BeamLength(origin, direction, auxiliary);
            lane.enabled = length > 0.001f;
            if (!lane.enabled) return;
            lane.SetPosition(0, origin);
            lane.SetPosition(1, origin + direction * length);
            lane.SetPropertyBlock(_properties);
        }

        private void UpdateDirectionCue(LineRenderer arc, LineRenderer arrowhead, Vector3 origin, float angle,
            float radius, bool visible)
        {
            if (!arc) return;
            arc.enabled = arrowhead.enabled = visible;
            if (!visible) return;

            var sign = Mathf.Sign(_rotationSpeed);
            var center = origin + Vector3.up * 0.025f;
            for (var i = 0; i <= DirectionArcSegments; i++)
            {
                var point = Quaternion.AngleAxis(angle - sign * 125f * (1f - i / (float)DirectionArcSegments),
                    Vector3.up) * Vector3.forward;
                arc.SetPosition(i, center + point * radius);
            }

            // retain the original Spiral Surge arrowhead proportions at the wheel's cue radius.
            var headScale = radius / 0.88f;
            var radial = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward;
            var tangent = Vector3.Cross(Vector3.up, radial) * sign;
            var head = center + radial * radius;
            var back = head - tangent * (0.23f * headScale);
            var side = radial * (0.14f * headScale);
            arrowhead.SetPosition(0, back + side);
            arrowhead.SetPosition(1, head);
            arrowhead.SetPosition(2, back - side);
            arc.SetPropertyBlock(_properties);
            arrowhead.SetPropertyBlock(_properties);
        }

        private bool TryContactSpoke(Vector3 point, float radius, float angle, out Vector3 incoming, out Vector3 direction)
        {
            for (var i = 0; i < _spokes.Length; i++)
            {
                if (TryContactBeam(point, radius, angle, _origin, _spokeSpacing * i, auxiliary: false,
                    out incoming, out direction)) return true;
            }

            if (_kunaiWheels != null)
            {
                foreach (var wheel in _kunaiWheels)
                {
                    if (!wheel.Anchor) continue;
                    for (var i = 0; i < wheel.Spokes.Length; i++)
                    {
                        var offset = _kunaiStartAngle + _kunaiSpokeSpacing * i;
                        if (TryContactBeam(point, radius, angle, wheel.Origin, offset, auxiliary: true,
                            out incoming, out direction)) return true;
                    }
                }
            }

            incoming = default;
            direction = default;
            return false;
        }

        private bool TryContactBeam(Vector3 point, float radius, float angle, Vector3 origin, float offsetAngle,
            bool auxiliary, out Vector3 incoming, out Vector3 direction)
        {
            var offset = point - origin;
            var bearing = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
            var travel = Mathf.Abs(angle - _lastAngle);
            var sign = angle >= _lastAngle ? 1f : -1f;
            var before = _lastAngle + offsetAngle;
            var after = angle + offsetAngle;
            var nearest = bearing;
            // include contacts between the last and current rendered poses of the beam.
            if (Mathf.Repeat(sign * (bearing - before), 360f) > travel)
                nearest = Mathf.Abs(Mathf.DeltaAngle(before, bearing)) < Mathf.Abs(Mathf.DeltaAngle(after, bearing)) ? before : after;

            direction = Quaternion.AngleAxis(nearest, Vector3.up) * Vector3.forward;
            var length = BeamLength(origin, direction, auxiliary);
            var contact = origin + direction * Mathf.Clamp(Vector3.Dot(offset, direction), 0f, length);
            incoming = contact - point;
            var reach = radius + (auxiliary ? _kunaiHalfWidth : _spokeHalfWidth);
            return length > 0.001f && incoming.sqrMagnitude <= reach * reach;
        }

        private float BeamLength(Vector3 origin, Vector3 direction, bool auxiliary)
        {
            var mainLength = _owner.DistanceToArenaWall(_origin, direction, _spokeHalfWidth, out _);
            if (_tuning.stormWheelSpokeLength > 0f)
                mainLength = Mathf.Min(mainLength, _tuning.stormWheelSpokeLength);
            if (!auxiliary) return mainLength;

            var anchorWall = _owner.DistanceToArenaWall(origin, direction, _kunaiHalfWidth, out _);
            return Mathf.Min(mainLength * _kunaiLengthScale, anchorWall);
        }

        private LineRenderer CreateLine(string name, int points, float width)
        {
            var lineObject = new GameObject(name) { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            lineObject.transform.SetParent(transform, false);
            lineObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var line = lineObject.AddComponent<LineRenderer>();
            line.sharedMaterial = lightningMaterial;
            line.alignment = LineAlignment.TransformZ;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.useWorldSpace = true;
            line.positionCount = points;
            line.numCapVertices = 4;
            line.numCornerVertices = 2;
            line.widthMultiplier = width;
            return line;
        }

        private void SetPose(int frame)
        {
            if (_pose == frame) return;
            _pose = frame;
            _owner.SetStormWheelPose(frame);
        }

        private void HideWarningAndSpokes()
        {
            foreach (var spoke in _spokes) spoke.enabled = false;
            if (_kunaiWheels != null)
            {
                foreach (var wheel in _kunaiWheels)
                {
                    foreach (var spoke in wheel.Spokes) spoke.enabled = false;
                    UpdateDirectionCue(wheel.DirectionArc, wheel.Arrowhead, wheel.Origin, 0f, 0f, visible: false);
                }
            }
            UpdateDirectionCue(_directionArc, _arrowhead, _origin, 0f, 0f, visible: false);
        }

        public override void Cancel()
        {
            if (_owner) _owner.AttackAudio?.StopStorm(this);
            if (!_running) return;
            _running = false;
            IsChanneling = false;
            if (_channel) _channel.Clear();
            HideWarningAndSpokes();
            if (_owner) _owner.EndStormWheelPose();
            if (!_recovering) NotifyBossControlReleased();
        }
    }
}
