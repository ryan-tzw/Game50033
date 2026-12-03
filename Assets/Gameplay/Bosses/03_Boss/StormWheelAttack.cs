namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;

    public sealed class StormWheelAttack : BaseBossAttack
    {
        private static readonly int TelegraphId = Shader.PropertyToID("_Telegraph");
        private static readonly int TelegraphColorId = Shader.PropertyToID("_TelegraphColor");

        [SerializeField] private Material lightningMaterial;

        private Boss3Controller _owner;
        private Boss3Tuning _tuning;
        private Vector3 _origin;
        private LineRenderer[] _spokes;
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
        private bool _audioActive;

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

            var spin = _tuning.stormWheelRotationSpeed;
            if (spin != 0f)
            {
                // keep the cue between two spokes so it reads separately from the damage lanes.
                var radius = _tuning.stormWheelSpokeLength > 0f
                    ? Mathf.Min(1.7f, _tuning.stormWheelSpokeLength * 0.5f)
                    : 1.7f;
                var sign = Mathf.Sign(spin);
                var endAngle = sign * _spokeSpacing * 0.78f;
                _directionArc = CreateLine("Storm Wheel Direction", 16, 0.16f);
                for (var i = 0; i < _directionArc.positionCount; i++)
                {
                    var angle = Mathf.Lerp(sign * _spokeSpacing * 0.22f, endAngle, i / 15f);
                    var radial = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward;
                    _directionArc.SetPosition(i, _origin + radial * radius + Vector3.up * 0.015f);
                }

                var tip = _directionArc.GetPosition(15);
                var outward = Quaternion.AngleAxis(endAngle, Vector3.up) * Vector3.forward;
                var tangent = Vector3.Cross(Vector3.up, outward) * sign;
                var back = tip - tangent * Mathf.Min(0.32f, radius * 0.45f);
                var halfWidth = Mathf.Min(0.20f, radius * 0.28f);
                _arrowhead = CreateLine("Storm Wheel Arrowhead", 3, 0.16f);
                _arrowhead.SetPosition(0, back - outward * halfWidth);
                _arrowhead.SetPosition(1, tip);
                _arrowhead.SetPosition(2, back + outward * halfWidth);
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
            var angle = warning ? 0f : (elapsed - windUpTime) * _tuning.stormWheelRotationSpeed;
            var halfWidth = _tuning.stormWheelSpokeWidth * 0.5f;
            _properties.SetFloat(TelegraphId, warning ? 1f : 0f);
            _properties.SetVector(TelegraphColorId, _tuning.GetWarningPulseColor(elapsed));
            for (var i = 0; i < _spokes.Length; i++)
            {
                var direction = Quaternion.AngleAxis(angle + _spokeSpacing * i, Vector3.up) * Vector3.forward;
                _spokes[i].SetPosition(0, _origin);
                _spokes[i].SetPosition(1, SpokeEnd(direction, halfWidth));
                _spokes[i].SetPropertyBlock(_properties);
            }

            if (_directionArc)
            {
                _directionArc.enabled = warning;
                _arrowhead.enabled = warning;
                if (warning)
                {
                    _directionArc.SetPropertyBlock(_properties);
                    _arrowhead.SetPropertyBlock(_properties);
                }
            }
            if (warning) return;
            if (!_audioActive)
            {
                _audioActive = true;
                _owner.AttackAudio?.StartStorm(this);
            }

            // test each player's nearest angle within the frame's sweep, including between rendered poses.
            var travel = Mathf.Abs(angle - _lastAngle);
            var sign = angle >= _lastAngle ? 1f : -1f;
            var targets = _owner.Targets;
            for (var playerIndex = targets.Count - 1; playerIndex >= 0 && _running; playerIndex--)
            {
                if (playerIndex >= targets.Count) continue;
                var player = targets[playerIndex];
                if (!player || !player.Hurtbox || !player.Hurtbox.IsAvailable) continue;

                player.Hurtbox.GetWorldCapsule(out var bottom, out _, out var radius);
                bottom.y = _origin.y;
                var offset = bottom - _origin;
                var bearing = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
                var reach = halfWidth + radius;
                for (var i = 0; i < _spokes.Length; i++)
                {
                    var before = _lastAngle + _spokeSpacing * i;
                    var after = angle + _spokeSpacing * i;
                    var nearest = bearing;
                    if (Mathf.Repeat(sign * (bearing - before), 360f) > travel)
                        nearest = Mathf.Abs(Mathf.DeltaAngle(before, bearing)) < Mathf.Abs(Mathf.DeltaAngle(after, bearing)) ? before : after;

                    var direction = Quaternion.AngleAxis(nearest, Vector3.up) * Vector3.forward;
                    var length = Vector3.Distance(_origin, SpokeEnd(direction, halfWidth));
                    var contact = _origin + direction * Mathf.Clamp(Vector3.Dot(offset, direction), 0f, length);
                    var incoming = contact - bottom;
                    if (incoming.sqrMagnitude > reach * reach) continue;

                    _contacts.Add(player);
                    // keep ability avoidance callbacks for new contacts, without retrying an immune overlap each frame.
                    if (!_previousContacts.Contains(player) || !player.Health.IsInvulnerable)
                        player.Health.TryTakeDamage(_tuning.stormWheelDamage,
                            incoming.sqrMagnitude > 0.0001f ? incoming.normalized : -direction, _owner);
                    break;
                }
            }
            (_previousContacts, _contacts) = (_contacts, _previousContacts);
            _contacts.Clear();
            _lastAngle = angle;
        }

        private Vector3 SpokeEnd(Vector3 direction, float halfWidth)
        {
            var distance = _owner.DistanceToArenaWall(_origin, direction, halfWidth, out _);
            if (_tuning.stormWheelSpokeLength > 0f)
                distance = Mathf.Min(distance, _tuning.stormWheelSpokeLength);
            return _origin + direction * distance;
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
            if (_directionArc) _directionArc.enabled = false;
            if (_arrowhead) _arrowhead.enabled = false;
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
