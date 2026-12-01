namespace Game50033
{
    using UnityEngine;

    public class MusicalNotesProjectile : BaseBossProjectile
    {
        [Header("Side-to-side wave (moves the collider)")]
        [SerializeField] private float waveAmplitude = 0.4f;          // how far it swings left/right
        [SerializeField] private float waveFrequency = 1.5f;          // swings per second
        [SerializeField, Range(0f, 1f)] private float arrivalTaper = 0.2f; // last part of the flight where the wave eases out (destroyOnArrival only)

        [Header("Float (visual child only, collider unaffected)")]
        [SerializeField] private Transform visual;                    // child with the SpriteRenderer; auto-found if empty
        [SerializeField] private float bobHeight = 0.1f;
        [SerializeField] private float bobFrequency = 2.5f;
        [SerializeField] private float tiltAngle = 10f;               // leans into each swing

        private Vector3 _pathPosition;     // centre line of the flight, without the wave
        private Vector3 _lastDirection;
        private Vector3 _visualBaseLocalPosition;
        private Quaternion _visualBaseLocalRotation;

        protected override void Initialize(Vector3 target)
        {
            base.Initialize(target);

            _pathPosition = transform.position;
            _lastDirection = _targetDirection;

            if (visual == null)
            {
                var sprite = GetComponentInChildren<SpriteRenderer>();
                if (sprite != null && sprite.transform != transform) visual = sprite.transform;
            }
            if (visual != null)
            {
                _visualBaseLocalPosition = visual.localPosition;
                _visualBaseLocalRotation = visual.localRotation;
            }
        }

        protected override void StrikePosition()
        {
            float activeTime = _elapsed - _windUpDuration;
            float t = Mathf.Clamp01(activeTime / _activeDuration);

            // a wall bounce changed the direction: re-anchor the centre line so the projectile doesn't jump
            if (_targetDirection != _lastDirection)
            {
                _pathPosition = transform.position - GetSideways(_targetDirection) * GetWaveOffset(activeTime, t);
                _lastDirection = _targetDirection;
            }

            // same movement as the base class, but on the centre line instead of transform.position
            if (_targetedBossAttack.projectileHomingHeight > 0f)
                _pathPosition = Vector3.Lerp(_start, _target, t * t);
            else
                _pathPosition += _targetDirection * _projectileSpeed * Time.deltaTime;

            Vector3 sideways = GetSideways(_targetDirection);
            float offset = GetWaveOffset(activeTime, t);

            HideBoss();
            MoveTowards(_pathPosition + sideways * offset);
            AnimateVisual(activeTime);

            if (t >= 1f && _destroyOnArrival) DestroyProjectile();
            if (_elapsed >= _windUpDuration + _activeDuration + 0.1f) DestroyProjectile();
        }

        private float GetWaveOffset(float activeTime, float t)
        {
            // starts at 0 on spawn, so no sideways jump
            float wave = Mathf.Sin(activeTime * waveFrequency * Mathf.PI * 2f) * waveAmplitude;

            // ease the wave out near the end so it still lands on the target
            if (_destroyOnArrival && arrivalTaper > 0f)
                wave *= Mathf.Clamp01((1f - t) / arrivalTaper);

            return wave;
        }

        private static Vector3 GetSideways(Vector3 direction)
        {
            Vector3 flat = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (flat.sqrMagnitude < 0.0001f) return Vector3.zero;   // straight drop from above: no sideways wave
            return Vector3.Cross(Vector3.up, flat.normalized);
        }

        private void AnimateVisual(float activeTime)
        {
            if (visual == null) return;

            float bob = Mathf.Sin(activeTime * bobFrequency * Mathf.PI * 2f) * bobHeight;
            float lean = Mathf.Cos(activeTime * waveFrequency * Mathf.PI * 2f) * tiltAngle;

            Transform parent = visual.parent != null ? visual.parent : transform;
            visual.localPosition = _visualBaseLocalPosition + parent.InverseTransformVector(Vector3.up * bob);
            visual.localRotation = _visualBaseLocalRotation * Quaternion.AngleAxis(lean, Vector3.forward);
        }
    }
}