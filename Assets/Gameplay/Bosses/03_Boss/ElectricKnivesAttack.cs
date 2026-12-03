namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Rendering;

    public sealed class ElectricKnivesAttack : BaseBossAttack
    {
        internal const int KnivesPerCast = 8;
        private static readonly int TelegraphColorId = Shader.PropertyToID("_TelegraphColor");
        private static readonly int TelegraphId = Shader.PropertyToID("_Telegraph");
        private static readonly int ThrowState = Animator.StringToHash("Base Layer.ThrowKunai");
        private static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");
        private static readonly int ThrowSpeed = Animator.StringToHash("KunaiSpeed");
        private const int ReleaseFrame = 4;
        private const int FallTransitionFrame = 8;
        private const int FirstFallLoopFrame = 9;
        private const float FallFrameDuration = 1f / 12f;
        private const float ThrowClipSamples = 12f;
        private const int SamplesPerSector = 8;
        private const int CircleSegments = BossWarningRing.Segments;
        private const float LowRed = 1.7f;
        private const float HighRed = 3.4f;

        private struct Landing
        {
            public Player Target;
            public bool Placed;
            public Vector3 Position;
            public MeshFilter Marker;
        }

        [SerializeField] private ElectricKnifeProjectile projectilePrefab;
        [SerializeField] private Material lightningMaterial;

        private readonly Landing[] _landings = new Landing[KnivesPerCast];
        private readonly Vector3[] _fillerCandidates = new Vector3[KnivesPerCast * SamplesPerSector];
        private readonly int[] _candidateSectors = new int[KnivesPerCast * SamplesPerSector];
        private readonly int[] _sectorOccupancy = new int[KnivesPerCast];
        private Vector3 _arenaCenter;
        private float _firstSectorAngle;
        private float _fillerSpacingSquared;
        private MeshRenderer[] _warningRenderers;
        private readonly BossWarningRing[] _warningOutlines = new BossWarningRing[KnivesPerCast];
        private MaterialPropertyBlock _warningProperties;
        private float _impactRadius;
        private float _targetingDuration;
        private float _reactionDuration;
        private float _lockedAt;
        private float _frame02HoldFraction;
        private bool _trackingStarted;
        private bool _locked;
        private bool _canStart;
        private Boss3Controller _bot;
        private Animator _animator;
        private Vector3 _origin;
        private Vector3 _takeoff;
        private Vector3 _driftDestination;
        private float _speed;
        private float _throwAt;
        private float _riseAt;
        private float _apexAt;
        private float _fallAt;
        private float _touchdownAt;
        private float _riseDuration;
        private float _preReleaseHold;
        private float _postReleaseHold;
        private float _dropDuration;
        private float _jumpHeight;
        private float _apexDrift;
        private float _spriteRestY;
        private int _pose = -1;
        private bool _animating;
        private bool _running;
        private bool _released;
        internal float FallProgress => _released ? Mathf.InverseLerp(_fallAt, _touchdownAt, Time.time) : 0f;
        public override bool CanStart => _canStart && _bot && !_bot.HasKnifeBatch;
        internal override bool CanReserve(BaseBoss owner) => owner is Boss3Controller bot && !bot.HasKnifeBatch;
        public override bool ControlsBoss => true;
        public override float BossControlTimeout => windUpTime + activeTime + 1f;

        public override Vector3 GetPositioningDestination(BaseBoss owner, BossAttackPositioning settings) =>
            owner is Boss3Controller bot && bot.HasArena ? bot.ArenaCenter : base.GetPositioningDestination(owner, settings);

        public override BossPositioning EvaluatePositioning(BaseBoss owner, Player target,
            BossAttackPositioning settings, Vector3 destination, bool holding)
        {
            if (owner is Boss3Controller bot && bot.Tuning)
            {
                settings.mode = BossPositioningMode.ArenaCenter;
                settings.requireArrival = true;
                settings.preferredDistance = bot.Tuning.knifeCentralCastRadius;
            }
            return base.EvaluatePositioning(owner, target, settings, destination, holding);
        }

        public override void Setup(BaseBoss owner)
        {
            base.Setup(owner);
            _bot = owner as Boss3Controller;
            if (!_bot || !_bot.HasArena || !_bot.Tuning || !projectilePrefab || !lightningMaterial) return;

            var tuning = _bot.Tuning;
            var arena = _bot.ArenaBounds;
            _impactRadius = Mathf.Max(0.01f, tuning.knifeBlastRadius);
            if (arena.extents.x < _impactRadius || arena.extents.z < _impactRadius) return;

            _animator = _bot.GetComponentInChildren<Animator>();
            _takeoff = _bot.Movement.Position;
            _driftDestination = _takeoff;
            _origin = _takeoff;
            _origin.y = _bot.ArenaGroundY + 0.05f;
            _arenaCenter = _bot.ArenaCenter;
            _arenaCenter.y = _origin.y;
            _fillerSpacingSquared = tuning.knifeFillerSpacing * tuning.knifeFillerSpacing;
            if (_bot.Movement is Boss3Movement movement && movement.JustFinishedKnifeApproach && tuning.knifeApproachDrift > 0f)
            {
                var towardCenter = _arenaCenter - _takeoff;
                towardCenter.y = 0f;
                _driftDestination = movement.GetReachableGroundPoint(
                    _takeoff + Vector3.ClampMagnitude(towardCenter, tuning.knifeApproachDrift));
            }
            var meter = _bot.GetComponent<BossDiscordance>();
            _speed = tuning.knifeSpeed * (meter ? meter.ProjectileSpeedMultiplier : 1f);

            _riseDuration = Mathf.Max(0.01f, tuning.knifeRiseDuration);
            _targetingDuration = Mathf.Max(0.01f, tuning.knifeTargetingDuration);
            _reactionDuration = Mathf.Max(0.01f, tuning.knifeLockReactionDuration);
            _preReleaseHold = _targetingDuration + _reactionDuration;
            _postReleaseHold = Mathf.Max(0.01f, tuning.knifePostReleaseHold);
            _frame02HoldFraction = Mathf.Clamp01(tuning.knifeFrame02HoldFraction);
            windUpTime = _riseDuration + _preReleaseHold;
            _dropDuration = Mathf.Max(0.01f, tuning.knifeDropDuration);
            _jumpHeight = Mathf.Max(0f, tuning.knifeJumpHeight);
            _apexDrift = _jumpHeight * Mathf.Clamp01(tuning.knifeApexDriftFraction);
            activeTime = _postReleaseHold + _dropDuration;
            recoveryTime = tuning.knifeRecoveryDuration - activeTime;
            _canStart = true;
        }

        public override void Attack()
        {
            if (!CanStart) return;
            _running = true;
            _released = false;
            _bot.ActiveElectricKnives = this;
            _riseAt = Time.time;
            _apexAt = _riseAt + _riseDuration;
            _animating = _animator && _animator.isActiveAndEnabled && _animator.HasState(0, ThrowState);
            if (_animating)
            {
                _spriteRestY = _animator.transform.localPosition.y;
                _animator.SetFloat(ThrowSpeed, 0f);
            }

        }

        private void BeginTracking()
        {
            _trackingStarted = true;
            _bot.AttackAudio?.StartTracking(this);
            _lockedAt = Time.time + _targetingDuration;
            _throwAt = _lockedAt + _reactionDuration;
            SampleFillerCandidates();
            _warningProperties = new MaterialPropertyBlock();
            _warningRenderers = new MeshRenderer[KnivesPerCast];
            var playerCount = 0;
            foreach (var player in _bot.Targets)
            {
                if (!player || !player.isActiveAndEnabled || player.Health.IsDowned) continue;
                ref var landing = ref _landings[playerCount++];
                landing.Target = player;
                landing.Position = ClampLanding(player.transform.position);
                landing.Placed = true;
                if (playerCount == KnivesPerCast) break;
            }

            for (var i = playerCount; i < KnivesPerCast; i++) PlaceFiller(i);

            var vertices = new Vector3[1 + CircleSegments * 2];
            var uvs = new Vector2[vertices.Length];
            var colors = new Color[vertices.Length];
            var triangles = new int[CircleSegments * 9];
            uvs[0] = new Vector2(0.5f, 0.5f);
            colors[0] = Color.white;
            for (var i = 0; i < CircleSegments; i++)
            {
                var angle = i * (2f * Mathf.PI / CircleSegments);
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * _impactRadius;
                var inner = i + 1;
                var outer = inner + CircleSegments;
                var next = (i + 1) % CircleSegments + 1;
                vertices[inner] = radial * 0.82f;
                vertices[outer] = radial;
                uvs[inner] = uvs[0];
                uvs[outer] = new Vector2(0.5f, 0.93f);
                colors[inner] = colors[outer] = Color.white;
                var triangle = i * 9;
                triangles[triangle] = 0;
                triangles[triangle + 1] = next;
                triangles[triangle + 2] = inner;
                triangles[triangle + 3] = inner;
                triangles[triangle + 4] = next;
                triangles[triangle + 5] = outer;
                triangles[triangle + 6] = outer;
                triangles[triangle + 7] = next;
                triangles[triangle + 8] = next + CircleSegments;
            }

            for (var i = 0; i < _landings.Length; i++)
            {
                ref var landing = ref _landings[i];
                var circle = new GameObject("Kunai Landing Warning") { layer = LayerMask.NameToLayer("PixelWorldVFX") };
                circle.transform.SetParent(transform, false);
                circle.transform.position = landing.Position;
                var mesh = new Mesh { name = "Kunai Landing Disc", vertices = vertices, uv = uvs, colors = colors, triangles = triangles };
                landing.Marker = circle.AddComponent<MeshFilter>();
                landing.Marker.sharedMesh = mesh;
                var renderer = circle.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = lightningMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                _warningRenderers[i] = renderer;

                // the outline follows the disc and transfers with it when the knife launches.
                var outline = BossWarningRing.Create("Kunai Lock Outline", circle.transform, lightningMaterial, _impactRadius,
                    sortingOrder: renderer.sortingOrder + 1);
                outline.transform.localPosition = Vector3.up * 0.015f;
                _warningOutlines[i] = outline;
            }
            _warningProperties.SetFloat(TelegraphId, 1f);
            _bot.BeginKnifeTetherWarning(_warningRenderers, _animator ? _animator.transform : null);
        }

        private Vector3 ClampLanding(Vector3 point)
        {
            point.y = _origin.y;
            return _bot.ClampToArena(point, _impactRadius);
        }

        private void SampleFillerCandidates()
        {
            var tuning = _bot.Tuning;
            var random = new System.Random(GetInstanceID());
            var inset = Mathf.Max(_impactRadius, tuning.knifeFillerWallClearance);
            _firstSectorAngle = (float)random.NextDouble() * 360f;
            var sectorSize = 360f / KnivesPerCast;
            for (var sector = 0; sector < KnivesPerCast; sector++)
            {
                for (var sample = 0; sample < SamplesPerSector; sample++)
                {
                    var angle = _firstSectorAngle + sector * sectorSize
                        + Mathf.Lerp(-tuning.knifeAngularVariation, tuning.knifeAngularVariation, (float)random.NextDouble());
                    var direction = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward;
                    var radius = tuning.knifeThrowRadius * Mathf.Lerp(1f - tuning.knifeRadiusVariation,
                        1f + tuning.knifeRadiusVariation, (float)random.NextDouble());
                    var limit = _bot.DistanceToArenaWall(_arenaCenter, direction, inset, out _);
                    var index = sector * SamplesPerSector + sample;
                    _fillerCandidates[index] = _arenaCenter + direction * Mathf.Min(radius, limit);
                    _candidateSectors[index] = GetSector(angle);
                }
            }
        }

        private void PlaceFiller(int index)
        {
            _landings[index].Placed = false;
            System.Array.Clear(_sectorOccupancy, 0, _sectorOccupancy.Length);
            foreach (var landing in _landings)
            {
                if (!landing.Placed) continue;
                _sectorOccupancy[GetSector(landing.Position)]++;
            }

            var best = _arenaCenter;
            var bestClearance = -1f;
            var bestOccupancy = int.MaxValue;
            for (var i = 0; i < _fillerCandidates.Length; i++)
            {
                var candidate = _fillerCandidates[i];
                var clearance = float.PositiveInfinity;
                foreach (var other in _landings)
                {
                    if (other.Placed)
                        clearance = Mathf.Min(clearance, (candidate - other.Position).sqrMagnitude);
                }

                // prefer empty sectors among spaced options. if none fit, take the least crowded point.
                var occupancy = clearance >= _fillerSpacingSquared ? _sectorOccupancy[_candidateSectors[i]] : int.MaxValue;
                if (occupancy > bestOccupancy || (occupancy == bestOccupancy && clearance <= bestClearance)) continue;
                best = candidate;
                bestOccupancy = occupancy;
                bestClearance = clearance;
            }

            _landings[index].Position = best;
            _landings[index].Placed = true;
        }

        private int GetSector(float angle)
        {
            const float sectorSize = 360f / KnivesPerCast;
            return Mathf.FloorToInt(Mathf.Repeat(angle - _firstSectorAngle + sectorSize * 0.5f, 360f) / sectorSize) % KnivesPerCast;
        }

        private int GetSector(Vector3 point)
        {
            var offset = point - _arenaCenter;
            return GetSector(Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg);
        }

        private void Update()
        {
            if (!_running) return;
            if (!_bot || !_bot.isActiveAndEnabled || _bot.IsDefeated)
            {
                Cancel();
                return;
            }
            var now = Time.time;
            if (!_trackingStarted && now >= _apexAt)
            {
                // measure both warning windows from the frames on which players actually see them.
                _apexAt = now;
                BeginTracking();
            }

            if (_trackingStarted && !_released)
            {
                var tuning = _bot.Tuning;
                if (!_locked)
                {
                    var coverageChanged = false;
                    for (var i = 0; i < _landings.Length; i++)
                    {
                        ref var landing = ref _landings[i];
                        if (ReferenceEquals(landing.Target, null)) continue;
                        var eligible = false;
                        if (landing.Target && landing.Target.isActiveAndEnabled && !landing.Target.Health.IsDowned)
                        {
                            foreach (var player in _bot.Targets)
                            {
                                if (player != landing.Target) continue;
                                eligible = true;
                                break;
                            }
                        }

                        if (eligible)
                        {
                            var point = ClampLanding(landing.Target.transform.position);
                            coverageChanged |= GetSector(landing.Position) != GetSector(point);
                            landing.Position = point;
                        }
                        else
                        {
                            landing.Target = null;
                            landing.Placed = false;
                        }
                        landing.Marker.transform.position = landing.Position;
                    }
                    // move only fillers crowded by tracking or sharing a newly occupied sector.
                    for (var i = 0; i < _landings.Length; i++)
                    {
                        ref var filler = ref _landings[i];
                        if (filler.Target) continue;
                        if (filler.Placed)
                        {
                            var sector = GetSector(filler.Position);
                            foreach (var tracked in _landings)
                            {
                                if (!tracked.Target) continue;
                                var crowded = (tracked.Position - filler.Position).sqrMagnitude < _fillerSpacingSquared;
                                if (!crowded && !(coverageChanged && GetSector(tracked.Position) == sector)) continue;
                                filler.Placed = false;
                                break;
                            }
                        }
                        if (filler.Placed) continue;
                        PlaceFiller(i);
                        filler.Marker.transform.position = filler.Position;
                    }
                    if (now >= _lockedAt)
                    {
                        _locked = true;
                        _bot.AttackAudio?.StopTracking(this);
                        _bot.AttackAudio?.Play(_bot.AttackAudio.Tuning?.knifeLock);
                        _lockedAt = now;
                        _throwAt = now + _reactionDuration;
                        foreach (var outline in _warningOutlines)
                        {
                            outline.SetClosing(1f, tuning.knifeLockOutlineStartScale, HighRed);
                            outline.FlashAndFade(tuning.knifeLockFlashDuration, tuning.knifeLockFadeDuration,
                                tuning.knifeLockFlashIntensity);
                        }
                    }
                }

                var elapsed = now - _apexAt;
                var trackingProgress = _locked ? 1f : Mathf.Clamp01(elapsed / _targetingDuration);
                var startHz = tuning.knifeTrackingPulseHz.x;
                var endHz = tuning.knifeTrackingPulseHz.y;
                var cycles = elapsed * (startHz + 0.5f * (endHz - startHz) * trackingProgress);
                var red = _locked ? LowRed + 0.35f : Mathf.Lerp(LowRed, HighRed, 0.5f - 0.5f * Mathf.Cos(cycles * 2f * Mathf.PI));
                _warningProperties.SetVector(TelegraphColorId, new Vector4(red, red * 0.035f, red * 0.055f, 0.90f));
                foreach (var warning in _warningRenderers) warning.SetPropertyBlock(_warningProperties);

                if (!_locked)
                {
                    foreach (var outline in _warningOutlines)
                        outline.SetClosing(trackingProgress, tuning.knifeLockOutlineStartScale, HighRed);
                }
            }

            var apexElapsed = Mathf.Min(now, _throwAt) - _apexAt;
            if (_released) apexElapsed += now - (_fallAt - _postReleaseHold);
            var apexProgress = Mathf.Clamp01(apexElapsed / (_preReleaseHold + _postReleaseHold));
            var apexLift = _jumpHeight - _apexDrift * apexProgress * apexProgress;
            int pose;
            float spriteLift;
            if (now < _apexAt)
            {
                var riseProgress = Mathf.InverseLerp(_riseAt, _apexAt, now);
                pose = riseProgress < 0.5f ? 0 : 1;
                spriteLift = _jumpHeight * riseProgress;
            }
            else if (!_locked || now < _throwAt)
            {
                pose = now - _apexAt < _preReleaseHold * _frame02HoldFraction ? 2 : 3;
                spriteLift = apexLift;
            }
            else if (!_released)
            {
                // show the smear on the same update that spawns the airborne knives.
                pose = ReleaseFrame;
                spriteLift = apexLift;
                _fallAt = now + _postReleaseHold;
                _touchdownAt = _fallAt + _dropDuration;
            }
            else if (now < _fallAt)
            {
                pose = ReleaseFrame + Mathf.Min(3, Mathf.FloorToInt((now - (_fallAt - _postReleaseHold)) / _postReleaseHold * 4f));
                spriteLift = apexLift;
            }
            else if (now < _touchdownAt)
            {
                var fallProgress = FallProgress;
                var fallElapsed = now - _fallAt;
                var transitionDuration = Mathf.Min(FallFrameDuration, _dropDuration / 3f);
                // fit both loop poses into short falls, then keep alternating at the clip cadence.
                var loopFrameDuration = Mathf.Min(FallFrameDuration, (_dropDuration - transitionDuration) * 0.5f);
                pose = fallElapsed < transitionDuration ? FallTransitionFrame
                    : FirstFallLoopFrame + Mathf.FloorToInt((fallElapsed - transitionDuration) / loopFrameDuration) % 2;
                spriteLift = (_jumpHeight - _apexDrift) * (1f - Mathf.SmoothStep(0f, 1f, fallProgress));
            }
            else
            {
                Cancel();
                return;
            }

            if (!_released && _takeoff != _driftDestination)
            {
                var progress = Mathf.InverseLerp(_riseAt, _apexAt + _preReleaseHold, now);
                _bot.SetPosition(Vector3.Lerp(_takeoff, _driftDestination, 1f - (1f - progress) * (1f - progress)));
            }

            if (_animating && _animator)
            {
                if (pose != _pose)
                {
                    _pose = pose;
                    _animator.Play(ThrowState, 0, (pose + 0.25f) / ThrowClipSamples);
                    _animator.Update(0f);
                }
                var visual = _animator.transform;
                var position = visual.localPosition;
                position.y = _spriteRestY + spriteLift;
                visual.localPosition = position;
            }

            if (_released || pose != ReleaseFrame) return;
            _released = true;
            var launch = _bot.transform.position;
            var releaseHeight = Mathf.Max(0f, launch.y + _spriteRestY + spriteLift + ElectricKnifeProjectile.ThrowHandHeight - _origin.y);
            launch.y = _origin.y;
            for (var i = 0; i < _landings.Length; i++)
            {
                ref var landing = ref _landings[i];
                _bot.LaunchKnife(projectilePrefab, launch, landing.Position, _speed, releaseHeight, _impactRadius, landing.Marker);
                landing.Marker = null;
                _warningRenderers[i] = null;
            }
        }

        public override void Cancel()
        {
            if (_bot) _bot.AttackAudio?.StopTracking(this);
            if (!_running) return;
            _running = false;
            foreach (var landing in _landings)
            {
                if (!landing.Marker) continue;
                landing.Marker.gameObject.SetActive(false);
                Destroy(landing.Marker.sharedMesh);
                Destroy(landing.Marker.gameObject);
            }
            if (_animating && _animator)
            {
                var visual = _animator.transform;
                var position = visual.localPosition;
                position.y = _spriteRestY;
                visual.localPosition = position;
                _animator.SetFloat(ThrowSpeed, 1f);
                if (_animator.isActiveAndEnabled)
                {
                    _animator.Play(IdleState, 0, 0f);
                    _animator.Update(0f);
                }
                if (_bot && _bot.KunaiOverlay) _bot.KunaiOverlay.sprite = null;
            }
            if (_bot && _bot.ActiveElectricKnives == this)
            {
                if (!_released) _bot.ClearKnifeTethers();
                _bot.ActiveElectricKnives = null;
            }
            NotifyBossControlReleased();
        }
    }
}
