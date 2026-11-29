namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;

    internal sealed class HomingSparkWarning : MonoBehaviour
    {
        private Boss3Controller _owner;
        private IReadOnlyList<Player> _targets;
        private (BossWarningRing Inner, BossWarningRing Outer)[] _rings;
        private float _windup;
        private float _launchAt;
        private float _flashedAt;
        private float _fadeDuration;
        private bool _launched;

        internal void Initialize(Boss3Controller owner, IReadOnlyList<Player> targets, Material material, float launchAt, float windup)
        {
            _owner = owner;
            _targets = targets;
            _launchAt = launchAt;
            _windup = windup;
            var radius = owner.Tuning.sparkWarningRadius;
            _rings = new (BossWarningRing, BossWarningRing)[targets.Count];
            for (var i = 0; i < targets.Count; i++)
            {
                var inner = BossWarningRing.Create("Spark Target Warning", transform, material, radius);
                var outer = BossWarningRing.Create("Spark Closing Outline", transform, material, radius, sortingOrder: 1);
                _rings[i] = (inner, outer);
            }
        }

        internal void FlashOnLaunch()
        {
            _launched = true;
            _flashedAt = Time.time;
            var tuning = _owner.Tuning;
            _fadeDuration = tuning.sparkWarningFadeDuration;
            foreach (var (inner, outer) in _rings)
            {
                inner.SetColor(tuning.GetWarningPulseColor(_windup));
                inner.FlashAndFade(0f, _fadeDuration);
                outer.SetClosing(1f, tuning.sparkWarningOutlineStartScale, tuning.warningGlow.y);
                outer.FlashAndFade(tuning.sparkWarningFlashDuration, _fadeDuration, tuning.sparkWarningFlashIntensity);
            }

            // the scene owns the warning tail after launch, so attack recovery can finish independently.
            transform.SetParent(null, true);
        }

        private void LateUpdate()
        {
            if (!_owner || !_owner.isActiveAndEnabled || _owner.IsDefeated
                || (_launched && Time.time - _flashedAt >= _fadeDuration))
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            var tuning = _owner.Tuning;
            var elapsed = Time.time - (_launchAt - _windup);
            var progress = Mathf.InverseLerp(0f, _windup, elapsed);
            var innerColor = tuning.GetWarningPulseColor(elapsed);
            var floorHeight = _owner.ArenaFloor.bounds.max.y;
            for (var i = 0; i < _rings.Length; i++)
            {
                var player = _targets[i];
                var (inner, outer) = _rings[i];
                var visible = HomingSparkProjectile.CanTrack(player);
                inner.SetVisible(visible);
                outer.SetVisible(visible);
                if (!visible) continue;

                var position = player.transform.position;
                position.y = floorHeight + 0.04f;
                inner.transform.position = position;
                outer.transform.position = position + Vector3.up * 0.005f;
                if (_launched) continue;

                inner.SetColor(innerColor);
                outer.SetClosing(progress, tuning.sparkWarningOutlineStartScale, tuning.warningGlow.y);
            }
        }
    }
}
