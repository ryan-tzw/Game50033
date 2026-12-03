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
            var fired = false;
            foreach (var target in _targets)
            {
                if (!HomingSparkProjectile.CanTrack(target)) continue;
                fired = true;
                _bot.LaunchSpark(projectilePrefab, target, origin, _speed);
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
