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
        private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        private static readonly int FlowSpeedId = Shader.PropertyToID("_FlowSpeed");
        private static readonly int ReleaseId = Shader.PropertyToID("_Release");
        private const float ScaleInDuration = 0.045f;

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
        private MaterialPropertyBlock _shroudProperties;
        private MeshRenderer _shroud;
        private Mesh _shroudMesh;
        private MeshRenderer _slash;
        private Mesh _slashMesh;
        private Camera _camera;
        private LineRenderer _warning;
        private Stage _stage;
        private Vector3 _origin, _destination, _direction, _previousPosition;
        private Vector3 _releaseOrigin;
        private Vector3 _restSpriteScale;
        private float _length, _radius, _streakEndedAt, _distanceToAfterimage;
        private float _slashReach, _slashInner, _slashHalfAngle;
        private float _dashStartedAt, _recoveryDeformation;
        private int _nextAfterimage;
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
                BeginStreaks();
                BeginShroud();
                AddAfterimage(position);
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
                _releaseOrigin = position;
                _streakEndedAt = Time.time;
                _recoveryDeformation = deformation;
                SetSlashPose(3);
                _slash.transform.position = new Vector3(position.x, _slash.transform.position.y, position.z);
                _stage = Stage.Recovery;
                ResolveSlash(position);
                if (_stage == Stage.Recovery) UpdateSlash();
                if (_stage != Stage.Recovery) return;
                NotifyBossControlReleased();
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
                _properties.SetColor(SilhouetteColorId, new Color(0.20f, 0.65f, 1f,
                    alpha * alpha * _tuning.lightningDashAfterimageOpacity));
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
            var elapsed = Mathf.Max(0f, Time.time - _streakEndedAt);
            SetSlashPose(Mathf.Min(5, 3 + Mathf.FloorToInt(elapsed * 12f)));
            var duration = _tuning.lightningDashScaleRecoveryDuration;
            var recovery = duration > 0f ? Mathf.SmoothStep(0f, 1f, elapsed / duration) : 1f;
            SetDashDeformation(_recoveryDeformation * (1f - recovery));
            var fade = 1f - Mathf.Clamp01(elapsed / _tuning.lightningDashSlashEffectDuration);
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

        private void BeginShroud()
        {
            if (!_tuning.lightningDashShroudMaterial || !_sprite) return;
            _camera = Camera.main;
            if (!_camera) return;

            // Queue 2500 puts this sprite-layer effect in the existing foreground pass.
            var effect = new GameObject("Lightning Dash Shroud") { layer = _sprite.gameObject.layer };
            effect.transform.SetParent(transform, false);
            _shroudMesh = new Mesh
            {
                name = "Lightning Dash Shroud",
                vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f),
                    new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                triangles = new[] { 0, 2, 1, 2, 3, 1 }
            };
            effect.AddComponent<MeshFilter>().sharedMesh = _shroudMesh;
            _shroud = effect.AddComponent<MeshRenderer>();
            _shroud.sharedMaterial = _tuning.lightningDashShroudMaterial;
            _shroud.shadowCastingMode = ShadowCastingMode.Off;
            _shroud.receiveShadows = false;
            _shroudProperties = new MaterialPropertyBlock();
            _shroudProperties.SetColor(CoreColorId, lightningMaterial.GetColor(CoreColorId));
            _shroudProperties.SetColor(GlowColorId, lightningMaterial.GetColor(GlowColorId));
            _shroudProperties.SetFloat(FlowSpeedId, _tuning.lightningDashShroudFlowSpeed);
            _shroud.enabled = false;
        }

        private void LateUpdate()
        {
            if (!_shroud || !_camera || _stage is not (Stage.Moving or Stage.Recovery)) return;

            var fadeDuration = _tuning.lightningDashShroudFadeDuration;
            var release = _stage == Stage.Moving ? 0f : fadeDuration > 0f
                ? Mathf.Clamp01((Time.time - _streakEndedAt) / fadeDuration) : 1f;
            var fade = 1f - release;
            _shroud.enabled = fade > 0f;
            if (fade <= 0f) return;

            // Project the committed movement onto the gameplay camera so the bow reads in all headings.
            var viewForward = _camera.transform.forward;
            var right = Vector3.ProjectOnPlane(_direction, viewForward).normalized;
            var up = Vector3.Cross(viewForward, right);
            var nose = _tuning.lightningDashShroudNose;
            var tail = _tuning.lightningDashShroudTail;
            var halfWidth = _tuning.lightningDashShroudHalfWidth;
            var morph = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.32f, release));
            var expansion = Mathf.Lerp(1f, _tuning.lightningDashShroudReleaseExpansion, Mathf.InverseLerp(0.18f, 1f, release));
            var centre = _stage == Stage.Moving ? _owner.transform.position : _releaseOrigin;
            centre += Vector3.up * _tuning.lightningDashShroudHeight;
            centre += _direction * (_tuning.lightningDashShroudReleaseDistance * (1f - fade * fade));
            _shroud.transform.SetPositionAndRotation(centre + right * ((nose - tail) * 0.5f * (1f - morph)),
                Quaternion.LookRotation(viewForward, up));
            _shroud.transform.localScale = new Vector3(Mathf.Lerp(nose + tail, halfWidth * 2f, morph) * expansion,
                halfWidth * 2f * expansion, 1f);
            _shroudProperties.SetFloat(FadeId, fade);
            _shroudProperties.SetFloat(ReleaseId, release);
            _shroud.SetPropertyBlock(_shroudProperties);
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
            ClearCharge();
            if (_movement) _movement.StopMovement();
            if (_warning) _warning.enabled = false;
            if (_shroud) _shroud.enabled = false;
            if (_slash) _slash.enabled = false;
            SetDashDeformation(0f);
            if (_owner && _slashPose >= 0) SetSlashPose(-1);
            foreach (var streak in _streaks)
                if (streak) streak.enabled = false;
            foreach (var image in _afterimages)
                if (image.Sprite) image.Sprite.enabled = false;
            if (!recovering) NotifyBossControlReleased();
        }

        private void OnDestroy()
        {
            if (_shroudMesh) Destroy(_shroudMesh);
            if (_slashMesh) Destroy(_slashMesh);
        }
    }
}
