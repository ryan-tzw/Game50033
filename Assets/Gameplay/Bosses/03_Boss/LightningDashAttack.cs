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
        private const float ScaleInDuration = 0.045f;

        [SerializeField] private Material lightningMaterial;

        private enum Stage { Idle, Warning, Moving, Recovery }

        private readonly HashSet<Player> _hitPlayers = new(4);
        private Boss3Controller _owner;
        private Boss3Movement _movement;
        private Boss3Tuning _tuning;
        private SpriteRenderer _sprite;
        private MaterialPropertyBlock _properties;
        private LightningDashTrail _trail;
        private MeshRenderer _slash;
        private Mesh _slashMesh;
        private LineRenderer _warning;
        private Stage _stage;
        private Vector3 _origin, _destination, _direction, _previousPosition;
        private Vector3 _restSpriteScale;
        private float _length, _radius, _distanceToAfterimage;
        private float _slashReach, _slashInner, _slashHalfAngle;
        private float _dashStartedAt, _recoveryDeformation;
        private int _slashPose = -1;
        private bool _chargingDash;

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
            var offset = target.transform.position - _origin;
            offset.y = 0f;
            var bearing = offset.sqrMagnitude > 0.000001f ? offset.normalized
                : _sprite && _sprite.flipX ? Vector3.left : Vector3.right;
            _destination = movement.GetReachableGroundPoint(
                _origin + bearing * Mathf.Max(offset.magnitude, _tuning.lightningDashMinimumDistance));
            _length = Vector3.Distance(_origin, _destination);
            if (_length <= 0.05f) return;

            _direction = (_destination - _origin) / _length;
            _radius = _tuning.lightningDashContactRadius;
            _slashReach = _tuning.lightningDashSlashReach;
            _slashInner = _slashReach * _tuning.lightningDashSlashInnerFraction;
            _slashHalfAngle = _tuning.lightningDashSlashAngle * 0.5f;
            windUpTime = _tuning.lightningDashWarningDuration;
            activeTime = _length / _tuning.lightningDashSpeed;
            recoveryTime = _tuning.lightningDashRecoveryDuration;
        }

        public override void Attack()
        {
            if (!CanStart) return;
            _stage = Stage.Warning;
            _owner.AttackAudio?.Play(_owner.AttackAudio.Tuning?.dashWarning);
            startTime = Time.time;
            _movement.StopMovement();
            if (_sprite) _restSpriteScale = _sprite.transform.localScale;
            if (_sprite && Mathf.Abs(_direction.x) > 0.01f) _sprite.flipX = _direction.x < 0f;

            _properties = new MaterialPropertyBlock();
            _warning = CreateLine("Lightning Dash Warning", _radius * 2f, 2);
            var y = _owner.ArenaGroundY + 0.12f;
            _warning.SetPosition(0, new Vector3(_origin.x, y, _origin.z));
            _warning.SetPosition(1, new Vector3(_destination.x, y, _destination.z));
            CreateSlashCrescent(y + 0.01f);
            Update();
        }

        private void FixedUpdate()
        {
            if (_stage is not (Stage.Warning or Stage.Moving)) return;
            if (!_owner || !_owner.isActiveAndEnabled || !_movement.isActiveAndEnabled || _owner.IsDefeated || _owner.IsCastInterrupted
                || !_owner.HasActiveKnifeTethers)
            {
                Cancel();
                return;
            }

            var position = _movement.Position;
            if (_stage == Stage.Warning)
            {
                if (Time.time - startTime < windUpTime) return;
                ClearCharge();
                _warning.enabled = false;
                _stage = Stage.Moving;
                _owner.AttackAudio?.Play(_owner.AttackAudio.Tuning?.dashMovement);
                _dashStartedAt = Time.time;
                SetSlashPose(2);
                _previousPosition = position;
                var trail = new GameObject("Lightning Dash Trail");
                trail.transform.SetParent(transform, false);
                _trail = trail.AddComponent<LightningDashTrail>();
                _trail.Begin(_owner, _sprite, lightningMaterial, _direction);
                _trail.AddAfterimage(position);
                _distanceToAfterimage = _tuning.lightningDashAfterimageSpacing;
            }

            var deformation = Mathf.SmoothStep(0f, 1f, (Time.time - _dashStartedAt) / ScaleInDuration);
            SetDashDeformation(deformation);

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
                    _trail.AddAfterimage(Vector3.Lerp(_previousPosition, position, _distanceToAfterimage / distance));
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
                _recoveryDeformation = deformation;
                SetSlashPose(3);
                _slash.transform.position = new Vector3(position.x, _slash.transform.position.y, position.z);
                _stage = Stage.Recovery;
                ResolveSlash(position);
                if (_stage != Stage.Recovery) return;
                _trail.Release(position);
                _trail = null;
                NotifyBossControlReleased();
                UpdateSlash();
                return;
            }
            _movement.SetLightningDashVelocity(_direction * (allowed / Time.fixedDeltaTime));
        }

        private void Update()
        {
            if (_stage == Stage.Warning)
            {
                var elapsed = Time.time - startTime;
                SetSlashPose(elapsed < windUpTime * 0.5f ? 0 : 1);
                var chargeDuration = Mathf.Min(windUpTime, _tuning.dashAnticipationDuration);
                var chargeStart = windUpTime - chargeDuration;
                if (chargeDuration > 0f && elapsed >= chargeStart)
                {
                    if (!_chargingDash)
                    {
                        _movement.BeginDashAnticipation(_origin);
                        _chargingDash = true;
                    }
                    _movement.PresentDashAnticipation(Mathf.InverseLerp(chargeStart, windUpTime, elapsed));
                }
                _properties.Clear();
                _properties.SetFloat(TelegraphId, 1f);
                _properties.SetVector(TelegraphColorId, _tuning.GetWarningPulseColor(elapsed));
                _warning.SetPropertyBlock(_properties);
                _slash.SetPropertyBlock(_properties);
            }
            if (_stage is not (Stage.Moving or Stage.Recovery)) return;
            if (_stage == Stage.Moving)
                SetDashDeformation(Mathf.SmoothStep(0f, 1f, (Time.time - _dashStartedAt) / ScaleInDuration));
            else
                UpdateSlash();
        }

        private void CreateSlashCrescent(float y)
        {
            const int segments = 24;
            var vertices = new Vector3[(segments + 1) * 2];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[segments * 6];
            var colours = new Color[vertices.Length];
            for (var i = 0; i <= segments; i++)
            {
                var t = i / (float)segments;
                var direction = Quaternion.AngleAxis(Mathf.Lerp(-_slashHalfAngle, _slashHalfAngle, t), Vector3.up) * _direction;
                var vertex = i * 2;
                vertices[vertex] = direction * _slashInner;
                vertices[vertex + 1] = direction * _slashReach;
                uv[vertex] = new Vector2(t, 0f);
                uv[vertex + 1] = new Vector2(t, 1f);
                colours[vertex] = colours[vertex + 1] = Color.white;
                if (i == segments) continue;
                var index = i * 6;
                triangles[index] = vertex;
                triangles[index + 1] = vertex + 1;
                triangles[index + 2] = vertex + 2;
                triangles[index + 3] = vertex + 1;
                triangles[index + 4] = vertex + 3;
                triangles[index + 5] = vertex + 2;
            }
            _slashMesh = new Mesh { name = "Lightning Dash Crescent", vertices = vertices, uv = uv, colors = colours, triangles = triangles };
            var effect = new GameObject("Lightning Dash Crescent") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            effect.transform.SetParent(transform, false);
            effect.transform.position = new Vector3(_destination.x, y, _destination.z);
            effect.AddComponent<MeshFilter>().sharedMesh = _slashMesh;
            _slash = effect.AddComponent<MeshRenderer>();
            _slash.sharedMaterial = lightningMaterial;
            _slash.shadowCastingMode = ShadowCastingMode.Off;
            _slash.receiveShadows = false;
        }

        private void ResolveSlash(Vector3 origin)
        {
            _owner.AttackAudio?.Play(_owner.AttackAudio.Tuning?.dashSlash);
            var targets = _owner.Targets;
            for (var i = targets.Count - 1; i >= 0 && _stage == Stage.Recovery; i--)
            {
                if (i >= targets.Count) continue;
                var player = targets[i];
                if (!player || !player.Hurtbox || !player.Hurtbox.IsAvailable) continue;

                player.Hurtbox.GetWorldCapsule(out var feet, out _, out var radius);
                var offset = feet - origin;
                offset.y = 0f;
                if (offset.sqrMagnitude > (_slashReach + radius) * (_slashReach + radius)) continue;
                var angle = Vector3.SignedAngle(_direction, offset, Vector3.up);
                var bearing = Quaternion.AngleAxis(Mathf.Clamp(angle, -_slashHalfAngle, _slashHalfAngle), Vector3.up) * _direction;
                var nearest = bearing * Mathf.Clamp(Vector3.Dot(bearing, offset), _slashInner, _slashReach);
                if ((offset - nearest).sqrMagnitude <= radius * radius)
                    player.Health.TryTakeDamage(_tuning.lightningDashSlashDamage,
                        offset.sqrMagnitude > 0.0001f ? -offset.normalized : -_direction, _owner);
            }
        }

        private void UpdateSlash()
        {
            var elapsed = _owner.Attacks.RecoveryProgress * recoveryTime;
            var frameDuration = Mathf.Min(1f / 12f, recoveryTime / 3f);
            if (frameDuration > 0f) SetSlashPose(3 + Mathf.Min(2, Mathf.FloorToInt(elapsed / frameDuration)));
            var duration = Mathf.Min(recoveryTime, _tuning.lightningDashScaleRecoveryDuration);
            var recovery = duration > 0f ? Mathf.SmoothStep(0f, 1f, elapsed / duration) : 1f;
            SetDashDeformation(_recoveryDeformation * (1f - recovery));
            var fadeDuration = Mathf.Min(recoveryTime, _tuning.lightningDashSlashEffectDuration);
            var fade = fadeDuration > 0f ? 1f - Mathf.Clamp01(elapsed / fadeDuration) : 0f;
            _slash.enabled = fade > 0f;
            _properties.Clear();
            _properties.SetFloat(FadeId, fade * fade);
            _slash.SetPropertyBlock(_properties);
        }

        private void SetSlashPose(int frame)
        {
            if (_slashPose == frame) return;
            _slashPose = frame;
            _owner.SetLightningDashSlashPose(frame);
        }

        private void SetDashDeformation(float amount)
        {
            if (!_sprite) return;
            // The katana frames share an authored pivot at the feet.
            _sprite.transform.localScale = new Vector3(
                _restSpriteScale.x * (1f + _tuning.lightningDashStretch * amount),
                _restSpriteScale.y * (1f - _tuning.lightningDashSquash * amount),
                _restSpriteScale.z);
        }

        private void ClearCharge()
        {
            if (!_chargingDash) return;
            _chargingDash = false;
            if (_movement) _movement.ClearDashAnticipation();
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
            ClearCharge();
            if (_movement) _movement.StopMovement();
            if (_warning) _warning.enabled = false;
            if (_trail)
            {
                _trail.gameObject.SetActive(false);
                Destroy(_trail.gameObject);
                _trail = null;
            }
            if (_slash) _slash.enabled = false;
            SetDashDeformation(0f);
            if (_owner && _slashPose >= 0) SetSlashPose(-1);
            if (!recovering) NotifyBossControlReleased();
        }

        private void OnDestroy()
        {
            if (_slashMesh) Destroy(_slashMesh);
        }
    }
}
