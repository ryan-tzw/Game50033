namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;

    public sealed class LightningDashAttack : BaseBossAttack
    {
        private static readonly int TelegraphId = Shader.PropertyToID("_Telegraph");
        private static readonly int TelegraphColorId = Shader.PropertyToID("_TelegraphColor");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int SilhouetteColorId = Shader.PropertyToID("_SilhouetteColor");

        [SerializeField] private Material lightningMaterial;

        private enum Stage { Idle, Warning, Moving, Recovery }

        private struct Afterimage
        {
            public SpriteRenderer Sprite;
            public float StartedAt;
        }

        private readonly HashSet<Player> _hitPlayers = new(4);
        private readonly Afterimage[] _afterimages = new Afterimage[8];
        private readonly LineRenderer[] _streaks = new LineRenderer[3];
        private Boss3Controller _owner;
        private Boss3Movement _movement;
        private Boss3Tuning _tuning;
        private SpriteRenderer _sprite;
        private MaterialPropertyBlock _properties;
        private LineRenderer _warning;
        private Stage _stage;
        private Vector3 _origin, _destination, _direction, _previousPosition;
        private float _length, _radius, _streakEndedAt, _distanceToAfterimage;
        private int _nextAfterimage;

        public override bool CanStart => _length > 0.05f && CanReserve(_owner);
        public override bool ControlsBoss => true;
        public override float BossControlTimeout => windUpTime + activeTime + 0.25f;

        internal override bool CanReserve(BaseBoss owner) =>
            owner is Boss3Controller { Phase: 2, HasActiveKnifeTethers: true };

        public override void Setup(BaseBoss owner)
        {
            base.Setup(owner);
            _owner = owner as Boss3Controller;
            if (!CanReserve(_owner) || _owner.Movement is not Boss3Movement movement || !lightningMaterial) return;

            var target = _owner.AttackTarget;
            if (!target || !target.isActiveAndEnabled || target.Health.IsDowned) return;

            _movement = movement;
            _tuning = _owner.Tuning;
            _sprite = _owner.ChannelSprite;
            _origin = movement.Position;
            _destination = movement.GetReachableGroundPoint(target.transform.position);
            _length = Vector3.Distance(_origin, _destination);
            if (_length <= 0.05f) return;

            _direction = (_destination - _origin) / _length;
            _radius = _tuning.lightningDashContactRadius;
            windUpTime = _tuning.lightningDashWarningDuration;
            activeTime = _length / _tuning.lightningDashSpeed;
            recoveryTime = _tuning.lightningDashRecoveryDuration;
        }

        public override void Attack()
        {
            if (!CanStart) return;
            _stage = Stage.Warning;
            startTime = Time.time;
            _movement.StopMovement();
            if (_sprite && Mathf.Abs(_direction.x) > 0.01f) _sprite.flipX = _direction.x < 0f;

            _properties = new MaterialPropertyBlock();
            _warning = CreateLine("Lightning Dash Warning", _radius * 2f, 2);
            var y = _owner.ArenaGroundY + 0.12f;
            _warning.SetPosition(0, new Vector3(_origin.x, y, _origin.z));
            _warning.SetPosition(1, new Vector3(_destination.x, y, _destination.z));
            Update();
        }

        private void FixedUpdate()
        {
            if (_stage is not (Stage.Warning or Stage.Moving)) return;
            if (!_owner || !_owner.isActiveAndEnabled || _owner.IsDefeated || _owner.IsCastInterrupted
                || !_owner.HasActiveKnifeTethers)
            {
                Cancel();
                return;
            }

            var position = _movement.Position;
            if (_stage == Stage.Warning)
            {
                if (Time.time - startTime < windUpTime) return;
                _warning.enabled = false;
                _stage = Stage.Moving;
                _previousPosition = position;
                BeginStreaks();
                AddAfterimage(position);
                _distanceToAfterimage = _tuning.lightningDashAfterimageSpacing;
            }

            // Resolve the segment actually travelled since the last physics tick.
            var travelled = position - _previousPosition;
            travelled.y = 0f;
            var distance = travelled.magnitude;
            if (distance > 0.0001f)
            {
                var targets = _owner.Targets;
                for (var i = targets.Count - 1; i >= 0 && _stage == Stage.Moving; i--)
                {
                    if (i >= targets.Count) continue;
                    var player = targets[i];
                    if (!player || _hitPlayers.Contains(player) || !player.Hurtbox || !player.Hurtbox.IsAvailable) continue;

                    player.Hurtbox.GetWorldCapsule(out var feet, out _, out var radius);
                    feet.y = _previousPosition.y;
                    var along = Mathf.Clamp01(Vector3.Dot(feet - _previousPosition, travelled) / (distance * distance));
                    var incoming = _previousPosition + travelled * along - feet;
                    var reach = _radius + radius;
                    if (incoming.sqrMagnitude <= reach * reach && player.Health.TryTakeDamage(_tuning.lightningDashDamage,
                            incoming.sqrMagnitude > 0.0001f ? incoming.normalized : -_direction, _owner))
                        _hitPlayers.Add(player);
                }
                if (_stage != Stage.Moving) return;

                for (; _distanceToAfterimage <= distance; _distanceToAfterimage += _tuning.lightningDashAfterimageSpacing)
                    AddAfterimage(Vector3.Lerp(_previousPosition, position, _distanceToAfterimage / distance));
                _distanceToAfterimage -= distance;
            }
            _previousPosition = position;

            var remaining = Vector3.Dot(_destination - position, _direction);
            var step = Mathf.Min(remaining, _tuning.lightningDashSpeed * Time.fixedDeltaTime);
            var next = _movement.GetReachableGroundPoint(position + _direction * step);
            var allowed = Vector3.Dot(next - position, _direction);
            if (step <= 0.005f || allowed <= 0.005f)
            {
                _movement.StopMovement();
                _streakEndedAt = Time.time;
                _stage = Stage.Recovery;
                NotifyBossControlReleased();
                return;
            }
            _movement.SetLightningDashVelocity(_direction * (allowed / Time.fixedDeltaTime));
        }

        private void Update()
        {
            if (_stage == Stage.Warning)
            {
                _properties.Clear();
                _properties.SetFloat(TelegraphId, 1f);
                _properties.SetVector(TelegraphColorId, _tuning.GetWarningPulseColor(Time.time - startTime));
                _warning.SetPropertyBlock(_properties);
            }
            if (_stage is not (Stage.Moving or Stage.Recovery)) return;

            var fade = _stage == Stage.Moving ? 1f
                : 1f - Mathf.Clamp01((Time.time - _streakEndedAt) / _tuning.lightningDashAfterimageLifetime);
            var position = _owner.transform.position;
            var side = Vector3.Cross(Vector3.up, _direction);
            for (var i = 0; i < _streaks.Length; i++)
            {
                var streak = _streaks[i];
                var head = position + side * ((i - 1) * 0.32f) + Vector3.up * (0.28f + i * 0.18f);
                var length = _tuning.lightningDashStreakLength * (i == 1 ? 1f : 0.66f);
                streak.SetPosition(0, head - _direction * length);
                streak.SetPosition(1, head - _direction * (length * 0.38f) + side * (i == 1 ? 0.06f : 0f));
                streak.SetPosition(2, head);
                _properties.Clear();
                _properties.SetFloat(FadeId, fade * (i == 1 ? 0.85f : 0.57f));
                streak.SetPropertyBlock(_properties);
            }
            foreach (var image in _afterimages)
            {
                if (!image.Sprite || !image.Sprite.enabled) continue;
                var alpha = 1f - Mathf.Clamp01((Time.time - image.StartedAt) / _tuning.lightningDashAfterimageLifetime);
                image.Sprite.enabled = alpha > 0f;
                _properties.Clear();
                _properties.SetColor(SilhouetteColorId, new Color(0.20f, 0.65f, 1f, alpha * alpha * 0.62f));
                image.Sprite.SetPropertyBlock(_properties);
            }
        }

        private void BeginStreaks()
        {
            for (var i = 0; i < _streaks.Length; i++)
            {
                var streak = CreateLine("Lightning Dash Streak", i == 1 ? 0.18f : 0.11f, 3);
                streak.widthCurve = AnimationCurve.Linear(0f, 0.18f, 1f, 1f);
                _streaks[i] = streak;
            }
        }

        private void AddAfterimage(Vector3 position)
        {
            if (!_sprite || !_sprite.sprite || !_tuning.lightningDashAfterimageMaterial) return;
            ref var image = ref _afterimages[_nextAfterimage];
            _nextAfterimage = (_nextAfterimage + 1) % _afterimages.Length;
            if (!image.Sprite)
            {
                var snapshot = new GameObject("Lightning Dash Afterimage") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
                snapshot.transform.SetParent(transform, false);
                image.Sprite = snapshot.AddComponent<SpriteRenderer>();
                image.Sprite.sharedMaterial = _tuning.lightningDashAfterimageMaterial;
                image.Sprite.shadowCastingMode = ShadowCastingMode.Off;
                image.Sprite.receiveShadows = false;
            }
            var source = _sprite.transform;
            image.Sprite.transform.SetPositionAndRotation(position + source.position - _owner.transform.position, source.rotation);
            image.Sprite.transform.localScale = source.lossyScale;
            image.Sprite.sprite = _sprite.sprite;
            image.Sprite.flipX = _sprite.flipX;
            image.Sprite.enabled = true;
            image.StartedAt = Time.time;
        }

        private LineRenderer CreateLine(string label, float width, int pointCount)
        {
            var child = new GameObject(label) { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            child.transform.SetParent(transform, false);
            var line = child.AddComponent<LineRenderer>();
            line.sharedMaterial = lightningMaterial;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = pointCount;
            line.numCapVertices = 4;
            line.widthMultiplier = width;
            if (pointCount == 2)
            {
                child.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                line.alignment = LineAlignment.TransformZ;
            }
            return line;
        }

        public override void Cancel()
        {
            if (_stage == Stage.Idle) return;
            var recovering = _stage == Stage.Recovery;
            _stage = Stage.Idle;
            if (_movement) _movement.StopMovement();
            if (_warning) _warning.enabled = false;
            foreach (var streak in _streaks)
                if (streak) streak.enabled = false;
            foreach (var image in _afterimages)
                if (image.Sprite) image.Sprite.enabled = false;
            if (!recovering) NotifyBossControlReleased();
        }
    }
}
