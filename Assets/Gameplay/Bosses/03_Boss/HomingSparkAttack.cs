namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;

    public sealed class HomingSparkAttack : BaseBossAttack
    {
        [SerializeField] private HomingSparkProjectile projectilePrefab;
        [SerializeField] private Material lightningMaterial;

        private readonly List<Player> _targets = new(4);
        private Boss3Controller _bot;
        private HomingSparkWarning _warning;
        private float _speed;
        private float _nextReleaseAt;
        private bool _running;

        public override bool CanStart => _targets.Count > 0;
        public override bool ControlsBoss => true;
        public override float BossControlTimeout => windUpTime + 1f;
        public override BossPositioning EvaluatePositioning(BaseBoss owner, Player target,
            BossAttackPositioning settings, Vector3 destination, bool holding)
        {
            var current = owner.Movement.Position;
            var offset = current - destination;
            offset.y = 0f;
            var arrived = offset.sqrMagnitude <= 0.12f * 0.12f;
            return owner is Boss3Controller bot && bot.Tuning
                ? bot.EvaluateSparkPositioning(destination, arrived)
                : new BossPositioning(destination, canCast: true, arrived: arrived);
        }

        public override Vector3 GetPositioningDestination(BaseBoss owner, BossAttackPositioning settings)
        {
            var current = owner.Movement.Position;
            if (owner is not Boss3Controller bot || !bot.Tuning || !bot.HasArena
                || bot.Movement is not Boss3Movement movement)
                return current;

            var tuning = bot.Tuning;
            var currentNearest = GetNearestPlayerDistanceSquared(bot, current);
            if (currentNearest >= tuning.sparkMinimumCastDistance * tuning.sparkMinimumCastDistance)
                return current;

            var best = current;
            var bestNearest = currentNearest;
            var bestTravel = 0f;
            var bounds = bot.ArenaBounds;
            var center = bot.ArenaCenter;
            var spacing = tuning.sparkCandidateSpacing;
            var tethered = bot.HasKnifeTethers;
            var budget = tuning.sparkRepositionTimeBudget;
            var radius = tuning.runSpeed * budget;
            if (!tethered) radius *= tuning.sparkUntetheredRangeMultiplier;
            var firstX = Mathf.CeilToInt((Mathf.Max(bounds.min.x, current.x - radius) - center.x) / spacing);
            var lastX = Mathf.FloorToInt((Mathf.Min(bounds.max.x, current.x + radius) - center.x) / spacing);
            var firstZ = Mathf.CeilToInt((Mathf.Max(bounds.min.z, current.z - radius) - center.z) / spacing);
            var lastZ = Mathf.FloorToInt((Mathf.Min(bounds.max.z, current.z + radius) - center.z) / spacing);

            const float positionToleranceSquared = 0.001f * 0.001f;
            // only check wall clearance and sweep points that could improve the destination.
            for (var x = firstX; x <= lastX; x++)
            for (var z = firstZ; z <= lastZ; z++)
            {
                var candidate = new Vector3(center.x + x * spacing, current.y, center.z + z * spacing);
                var travel = (candidate - current).sqrMagnitude;
                if (travel > radius * radius) continue;
                if (tethered)
                {
                    var distance = Mathf.Sqrt(travel);
                    var walkDistance = distance <= tuning.runStartDistance ? distance : tuning.runStopDistance;
                    var travelTime = walkDistance / tuning.walkSpeed + (distance - walkDistance) / tuning.runSpeed;
                    if (travelTime > budget) continue;
                }

                var nearest = GetNearestPlayerDistanceSquared(bot, candidate);
                if (nearest < bestNearest || (nearest == bestNearest && travel >= bestTravel)) continue;
                if ((bot.ClampToArena(candidate, tuning.sparkWallInset) - candidate).sqrMagnitude > positionToleranceSquared)
                    continue;
                if ((movement.GetReachableGroundPoint(candidate) - candidate).sqrMagnitude > positionToleranceSquared)
                    continue;

                best = candidate;
                bestNearest = nearest;
                bestTravel = travel;
            }
            return Mathf.Sqrt(bestNearest) - Mathf.Sqrt(currentNearest) >= tuning.sparkMinimumPositionImprovement
                ? best : current;
        }

        private static float GetNearestPlayerDistanceSquared(Boss3Controller boss, Vector3 position)
        {
            var nearest = float.PositiveInfinity;
            var targets = boss.Targets;
            for (var index = 0; index < targets.Count; index++)
            {
                var player = targets[index];
                if (!HomingSparkProjectile.CanTrack(player)) continue;
                var offset = player.transform.position - position;
                offset.y = 0f;
                nearest = Mathf.Min(nearest, offset.sqrMagnitude);
            }
            return nearest;
        }

        public override void Setup(BaseBoss owner)
        {
            base.Setup(owner);
            _bot = owner as Boss3Controller;
            if (_bot == null || !_bot.HasArena || !_bot.Tuning || !projectilePrefab || !lightningMaterial) return;

            var tuning = _bot.Tuning;
            var meter = _bot.GetComponent<BossDiscordance>();
            _speed = tuning.sparkSpeed * (meter != null ? meter.ProjectileSpeedMultiplier : 1f);
            foreach (var player in _bot.Targets)
                if (HomingSparkProjectile.CanTrack(player)) _targets.Add(player);

            windUpTime = tuning.sparkTelegraphDuration;
            recoveryTime = tuning.sparkRecoveryDuration;
        }

        public override void Attack()
        {
            _running = true;
            _bot.AttackAudio?.StartSparkWarning(this);
            _bot.ActiveSparkAttack = this;
            _bot.BeginBatonWindup(windUpTime);
            _nextReleaseAt = Time.time + windUpTime;
            var warning = new GameObject("Homing Spark Warnings");
            warning.transform.SetParent(transform, false);
            _warning = warning.AddComponent<HomingSparkWarning>();
            _warning.Initialize(_bot, _targets, lightningMaterial, _nextReleaseAt, windUpTime);
            Update();
        }

        private void Update()
        {
            if (!_running) return;
            if (!_bot || !_bot.isActiveAndEnabled || _bot.IsDefeated)
            {
                Cancel();
                return;
            }

            if (Time.time < _nextReleaseAt) return;
            var origin = _bot.transform.position;
            origin.y = _bot.ArenaGroundY + 0.19f;
            var useSpread = _bot.Phase == 2;
            var spread = _bot.Tuning.sparkPhaseTwoSpreadAngle;
            var fired = false;
            foreach (var target in _targets)
            {
                if (!HomingSparkProjectile.CanTrack(target)) continue;
                fired = true;
                _bot.LaunchSpark(projectilePrefab, target, origin, _speed, 0f);
                if (useSpread)
                {
                    _bot.LaunchSpark(projectilePrefab, target, origin, _speed, -spread);
                    _bot.LaunchSpark(projectilePrefab, target, origin, _speed, spread);
                }
            }
            if (fired)
            {
                _bot.SlashBaton();
                _warning.FlashOnLaunch();
                _warning = null;
            }
            Cancel();
        }

        public override void Cancel()
        {
            if (_bot) _bot.AttackAudio?.StopSparkWarning(this);
            if (!_running) return;
            _running = false;
            if (_warning)
            {
                _warning.gameObject.SetActive(false);
                Destroy(_warning.gameObject);
                _warning = null;
            }
            if (_bot && _bot.ActiveSparkAttack == this)
            {
                _bot.EndBatonCharge();
                _bot.ActiveSparkAttack = null;
            }
            NotifyBossControlReleased();
        }
    }
}
