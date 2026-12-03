namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;

    public sealed class SpiralSurgeAttack : BaseBossAttack
    {
        private static readonly int TelegraphId = Shader.PropertyToID("_Telegraph");
        private static readonly int TelegraphColorId = Shader.PropertyToID("_TelegraphColor");
        private const int LandingSegments = 32;

        private struct BoltWarning
        {
            public LineRenderer Lane;
            public Vector3 Direction;
            public float FiresAt;
        }

        private sealed class BoltVolley
        {
            public ElectricKnifeProjectile Anchor;
            public Vector3 Origin;
            public BoltWarning[] Warnings;
            public float Speed;
            public float WidthScale;
            public float ShotInterval;
            public float WarningLead;
            public float NextWarningAt;
            public float NextShotAt;
            public int ShotsWarned;
            public int ShotsFired;

            public bool Complete => ShotsFired == Warnings.Length;
        }

        [SerializeField] private SpiralSurgeProjectile projectilePrefab;
        [SerializeField] private Material lightningMaterial;

        private Boss3Controller _bot;
        private readonly List<ElectricKnifeProjectile> _anchors = new();
        private readonly List<BoltVolley> _kunaiVolleys = new();
        private BoltVolley _bossVolley;
        private MeshRenderer _landingDisc;
        private Boss3ChannelVFX _channel;
        private Mesh _landingMesh;
        private MaterialPropertyBlock _landingProperties;
        private Vector3 _origin;
        private Vector3 _firstDirection;
        private float _speed;
        private int _shotCount;
        private float _firstBossShotAt = float.PositiveInfinity;
        private float _kunaiStartDelay;
        private Vector3 _landingCenter;
        private float _landingRadius;
        private float _landsAt;
        private Vector3 _takeoffPosition;
        private Vector3 _landingPosition;
        private bool _landed;
        private bool _running;
        private bool _completed;

        public override bool CanStart => _shotCount > 0;
        public override bool ControlsBoss => true;
        public override float BossControlTimeout => windUpTime + activeTime + 1f;

        public override BossPositioning EvaluatePositioning(BaseBoss owner, Player target,
            BossAttackPositioning settings, Vector3 destination, bool holding)
        {
            if (owner is not Boss3Controller bot)
                return base.EvaluatePositioning(owner, target, settings, destination, holding);

            var start = bot.Movement.Position;
            var toTarget = target.transform.position - start;
            toTarget.y = 0f;
            var distance = toTarget.magnitude;
            var closeRange = bot.Tuning.spiralCloseRange;
            var dashRange = bot.Tuning.spiralDashStartDistance;
            var gap = bot.Tuning.spiralApproachGap;
            var isRunningUp = owner.State == BossState.Positioning;
            if (distance <= (isRunningUp ? gap + 0.08f : closeRange))
                return new BossPositioning(start, canCast: true, arrived: true);

            // hold the long-range approach until the cast is ready so it can start with a dash.
            if (!bot.HasKnifeTethers && !isRunningUp && distance >= dashRange && !owner.Attacks.CanCast)
                return new BossPositioning(start, canCast: true, arrived: true);

            var approach = start + toTarget.normalized * (distance - gap);
            return new BossPositioning(approach, canCast: false, arrived: false);
        }

        public override void Setup(BaseBoss owner)
        {
            base.Setup(owner);
            _bot = owner as Boss3Controller;
            if (_bot == null || !_bot.HasArena || !_bot.Tuning || !projectilePrefab || !lightningMaterial
                || !_bot.AttackTarget || _bot.Movement is not Boss3Movement movement) return;

            var tuning = _bot.Tuning;
            _takeoffPosition = movement.Position;
            var targetPosition = _bot.AttackTarget.transform.position;
            _landingPosition = movement.GetReachableGroundPoint(targetPosition);
            var center = _landingPosition;
            center.y = _bot.ArenaGroundY + 0.15f;
            _origin = _bot.ClampToArena(center, tuning.spiralRadius);
            var toTarget = targetPosition - _takeoffPosition;
            toTarget.y = 0f;
            _firstDirection = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector3.forward;

            var meter = _bot.GetComponent<BossDiscordance>();
            // overcharge extends the volley while preserving both angular and temporal gaps.
            _shotCount = Mathf.CeilToInt(tuning.spiralShotCount * (meter ? meter.ProjectileCountMultiplier : 1f));
            _speed = tuning.spiralSpeed * (meter ? meter.ProjectileSpeedMultiplier : 1f);
            windUpTime = tuning.spiralTelegraphDuration;
            activeTime = Mathf.Max(0, _shotCount - 1) * tuning.spiralShotInterval;
            _kunaiStartDelay = tuning.spiralKunaiStartDelay;
            if (_bot.Phase == 2 && tuning.spiralKunaiShotCount > 0)
                _bot.CopyActiveKnifeAnchorsTo(_anchors);
            if (_anchors.Count > 0)
            {
                var firstKunaiShot = Mathf.Max(_kunaiStartDelay, tuning.spiralKunaiWarningLead - windUpTime);
                activeTime = Mathf.Max(activeTime,
                    firstKunaiShot + (tuning.spiralKunaiShotCount - 1) * tuning.spiralKunaiShotInterval);
            }
            recoveryTime = tuning.spiralRecoveryDuration;
        }

        public override void Attack()
        {
            _running = true;
            _bot.AttackAudio?.Play(_bot.AttackAudio.Tuning?.spiralBuildup);
            _bot.ActiveSpiralSurge = this;
            startTime = Time.time;
            _landsAt = startTime + _bot.BeginSpiralCharge();
            var tuning = _bot.Tuning;
            _landingRadius = tuning.spiralLandingRadius;
            _landingCenter = _landingPosition;
            _landingCenter.y = _bot.ArenaGroundY + 0.025f;
            _landingDisc = CreateLandingDisc(transform, _landingCenter, _landingRadius, lightningMaterial, out _landingMesh);
            _landingProperties = new MaterialPropertyBlock();
            var firstShotAt = startTime + windUpTime;
            _bossVolley = CreateVolley(_origin, _firstDirection, _shotCount, _speed, tuning.spiralDegreesPerShot,
                tuning.spiralShotInterval, tuning.spiralBoltWarningLead, firstShotAt, "Spiral Bolt Warning", 1f);

            foreach (var anchor in _anchors)
            {
                if (!_bot.IsActiveKnifeAnchor(anchor)) continue;
                var origin = anchor.transform.position;
                origin.y = _origin.y;
                origin = _bot.ClampToArena(origin, tuning.spiralRadius * tuning.spiralKunaiBoltWidthScale);
                var outward = origin - _origin;
                outward.y = 0f;
                var direction = outward.sqrMagnitude > 0.0001f ? outward.normalized : _firstDirection;
                direction = Quaternion.AngleAxis(tuning.spiralKunaiInitialAngle, Vector3.up) * direction;
                var volley = CreateVolley(origin, direction, tuning.spiralKunaiShotCount, tuning.spiralKunaiSpeed,
                    tuning.spiralKunaiDegreesPerShot, tuning.spiralKunaiShotInterval, tuning.spiralKunaiWarningLead,
                    firstShotAt + _kunaiStartDelay, "Kunai Spiral Bolt Warning", tuning.spiralKunaiBoltWidthScale);
                volley.Anchor = anchor;
                _kunaiVolleys.Add(volley);
            }

            Update();
        }

        private BoltVolley CreateVolley(Vector3 origin, Vector3 firstDirection, int count, float speed,
            float degreesPerShot, float interval, float warningLead, float firstShotAt, string warningName, float widthScale)
        {
            var tuning = _bot.Tuning;
            var radius = tuning.spiralRadius * widthScale;
            var warnings = new BoltWarning[count];
            var warningOrigin = new Vector3(origin.x, _bot.ArenaGroundY + 0.04f, origin.z);
            var lifetimeDistance = speed * tuning.spiralLifetime;
            for (var i = 0; i < count; i++)
            {
                var direction = Quaternion.AngleAxis(i * degreesPerShot, Vector3.up) * firstDirection;
                var distance = Mathf.Min(lifetimeDistance,
                    _bot.DistanceToArenaWall(origin, direction, radius, out _));
                var lane = CreateLightningLine(warningName, 2, radius * 2f);
                lane.SetPosition(0, warningOrigin);
                lane.SetPosition(1, warningOrigin + direction * distance);
                lane.enabled = false;
                warnings[i] = new BoltWarning { Lane = lane, Direction = direction };
            }

            return new BoltVolley
            {
                Origin = origin,
                Warnings = warnings,
                Speed = speed,
                WidthScale = widthScale,
                ShotInterval = interval,
                WarningLead = warningLead,
                NextWarningAt = firstShotAt - warningLead,
                NextShotAt = firstShotAt
            };
        }

        private void Update()
        {
            if (!_running) return;
            if (!_bot || !_bot.isActiveAndEnabled || _bot.IsDefeated)
            {
                Cancel();
                return;
            }

            var tuning = _bot.Tuning;
            var now = Time.time;
            var elapsed = now - startTime;
            if (!_landed)
            {
                var progress = now >= _landsAt ? 1f : Mathf.InverseLerp(startTime, _landsAt, now);
                _bot.SetPosition(Vector3.Lerp(_takeoffPosition, _landingPosition, progress));
            }
            if (!_landed && now >= _landsAt)
            {
                _landed = true;
                _bot.AttackAudio?.Play(_bot.AttackAudio.Tuning?.spiralSlam);
                _landingDisc.enabled = false;
                ResolveLandingDamage(_bot, _landingCenter, _landingRadius, () => _running);
                if (!_running) return;
                _bot.PlayElectricalImpact(_landingCenter, lightningMaterial, tuning.slamImpact, _landingRadius);
                if (_bot.ChannelShakePivot && _bot.ChannelSprite)
                {
                    _channel = gameObject.AddComponent<Boss3ChannelVFX>();
                    var feet = new Vector3(_landingPosition.x, _bot.ArenaGroundY, _landingPosition.z);
                    _channel.Begin(_bot.ChannelShakePivot, _bot.ChannelSprite, _origin, feet, lightningMaterial, tuning);
                    _channel.Surge(elapsed);
                }
            }

            // the volley can extend for warned kunai bolts, so clear the sustained effect on cast completion.
            if (_channel) _channel.Present(elapsed, _landsAt - startTime, float.PositiveInfinity, 0f);

            _landingProperties.Clear();
            _landingProperties.SetFloat(TelegraphId, 1f);
            _landingProperties.SetVector(TelegraphColorId, tuning.GetWarningPulseColor(elapsed));
            if (!_landed) _landingDisc.SetPropertyBlock(_landingProperties);

            var firstBossShot = _bossVolley.ShotsFired == 0;
            UpdateVolley(_bossVolley, now);
            if (firstBossShot && _bossVolley.ShotsFired > 0)
                _firstBossShotAt = now;

            var allComplete = _bossVolley.Complete;
            for (var i = _kunaiVolleys.Count - 1; i >= 0; i--)
            {
                var volley = _kunaiVolleys[i];
                if (volley.Complete) continue;
                if (!_bot.IsActiveKnifeAnchor(volley.Anchor))
                {
                    foreach (var warning in volley.Warnings) warning.Lane.enabled = false;
                    _kunaiVolleys.RemoveAt(i);
                    continue;
                }

                // warnings can start early, but the delay is measured from the actual boss launch.
                var earliestShotAt = volley.ShotsFired == 0 ? _firstBossShotAt + _kunaiStartDelay : 0f;
                UpdateVolley(volley, now, earliestShotAt);
                allComplete &= volley.Complete;
            }

            if (allComplete)
            {
                _completed = true;
                Cancel();
            }
        }

        private void UpdateVolley(BoltVolley volley, float now, float earliestShotAt = 0f)
        {
            if (volley.ShotsWarned < volley.Warnings.Length && now >= volley.NextWarningAt)
            {
                // a delayed frame can extend a warning, but a bolt still gets its full lead time.
                ref var warning = ref volley.Warnings[volley.ShotsWarned++];
                warning.Lane.enabled = true;
                warning.FiresAt = now + volley.WarningLead;
                volley.NextWarningAt = now + volley.ShotInterval;
            }

            for (var i = volley.ShotsFired; i < volley.ShotsWarned; i++)
                volley.Warnings[i].Lane.SetPropertyBlock(_landingProperties);

            if (volley.ShotsFired >= volley.ShotsWarned || now < volley.NextShotAt || now < earliestShotAt
                || now < volley.Warnings[volley.ShotsFired].FiresAt) return;

            var shot = volley.Warnings[volley.ShotsFired++];
            shot.Lane.enabled = false;
            _bot.LaunchSpiralBolt(projectilePrefab, volley.Origin, shot.Direction, volley.Speed, volley.WidthScale);
            if (volley.Anchor) _bot.SurgeKnifeAnchor(volley.Anchor);
            volley.NextShotAt = now + volley.ShotInterval;
        }

        internal static void ResolveLandingDamage(Boss3Controller bot, Vector3 center, float radius,
            System.Func<bool> isActive)
        {
            var targets = bot.Targets;
            for (var i = targets.Count - 1; i >= 0 && isActive(); i--)
            {
                if (i >= targets.Count) continue;
                var player = targets[i];
                if (!player || !player.Hurtbox || !player.Hurtbox.IsAvailable) continue;
                player.Hurtbox.GetWorldCapsule(out var bottom, out _, out var playerRadius);
                bottom.y = center.y;
                var toCenter = center - bottom;
                var reach = radius + playerRadius;
                if (toCenter.sqrMagnitude <= reach * reach)
                    player.Health.TryTakeDamage(bot.Tuning.spiralLandingDamage, toCenter.normalized, bot);
            }
        }

        internal static MeshRenderer CreateLandingDisc(Transform parent, Vector3 center, float radius,
            Material material, out Mesh mesh)
        {
            var disc = new GameObject("Spiral Landing Circle") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            disc.transform.SetParent(parent, false);
            disc.transform.position = center;
            var renderer = disc.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            // the intermediate ring keeps the shader fill solid across the warning.
            var vertices = new Vector3[1 + LandingSegments * 2];
            var uv = new Vector2[vertices.Length];
            var colors = new Color[vertices.Length];
            var indices = new int[LandingSegments * 9];
            uv[0] = new Vector2(0.5f, 0.5f);
            colors[0] = Color.white;
            for (var i = 0; i < LandingSegments; i++)
            {
                var direction = Quaternion.Euler(0f, i * (360f / LandingSegments), 0f) * Vector3.forward;
                var inner = 1 + i;
                var outer = inner + LandingSegments;
                var innerNext = 1 + (i + 1) % LandingSegments;
                var outerNext = innerNext + LandingSegments;
                vertices[inner] = direction * (radius * 0.35f);
                vertices[outer] = direction * radius;
                uv[inner] = new Vector2(0.5f, 0.60f);
                uv[outer] = new Vector2(0.5f, 0.78f);
                colors[inner] = colors[outer] = Color.white;
                var start = i * 9;
                indices[start] = 0;
                indices[start + 1] = inner;
                indices[start + 2] = innerNext;
                indices[start + 3] = inner;
                indices[start + 4] = outer;
                indices[start + 5] = outerNext;
                indices[start + 6] = inner;
                indices[start + 7] = outerNext;
                indices[start + 8] = innerNext;
            }
            mesh = new Mesh { name = "Spiral Landing Disc", vertices = vertices, uv = uv, colors = colors, triangles = indices };
            disc.AddComponent<MeshFilter>().sharedMesh = mesh;
            return renderer;
        }

        private LineRenderer CreateLightningLine(string objectName, int pointCount, float width)
        {
            var warning = new GameObject(objectName) { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            warning.transform.SetParent(transform, false);
            warning.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var line = warning.AddComponent<LineRenderer>();
            line.sharedMaterial = lightningMaterial;
            line.alignment = LineAlignment.TransformZ;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = pointCount;
            line.widthMultiplier = width;
            return line;
        }

        public override void Cancel()
        {
            if (!_running) return;
            _running = false;
            foreach (var warning in _bossVolley.Warnings) warning.Lane.enabled = false;
            foreach (var volley in _kunaiVolleys)
                foreach (var warning in volley.Warnings) warning.Lane.enabled = false;
            _landingDisc.enabled = false;
            if (_channel) _channel.Clear();
            if (_bot && _bot.ActiveSpiralSurge == this)
            {
                _bot.FinishSpiralCharge(_completed ? recoveryTime : 0f);
                _bot.ActiveSpiralSurge = null;
            }
            NotifyBossControlReleased();
        }

        private void OnDestroy()
        {
            if (_landingMesh) Destroy(_landingMesh);
        }
    }
}
