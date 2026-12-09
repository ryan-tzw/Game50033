namespace Game50033
{
    using System.Collections;
    using NUnit.Framework;
    using UnityEngine;
    public class LingeringEffect : BaseBossProjectile
    {
        public float lifetime;
        public bool persistOnContact;
        [SerializeField] private BossAttackAudioTuning hazardAudio;
        private static AudioSource _audibleFire;
        private AudioSource _fire;
        private GameManager _game;

        // a stationary hazard: blocked from the front like any damage, but never stopped by a parry shield.
        public override bool CanBeParried => false;

        private IEnumerator FireAudio()
        {
            _game = FindFirstObjectByType<GameManager>();
            if (_game != null && _game.IsShowingResults) yield break;
            hazardAudio.landing.Play(hazardAudio.output);
            while (_elapsed < lifetime && (_game == null || !_game.IsShowingResults))
            {
                if (_audibleFire == null)
                {
                    _fire = gameObject.AddComponent<AudioSource>();
                    _fire.outputAudioMixerGroup = hazardAudio.output;
                    hazardAudio.fireLoop.PlayOn(_fire, 0f, true);
                    _audibleFire = _fire;
                }
                if (_fire != null)
                    _fire.volume = hazardAudio.fireLoop.volume * Mathf.Clamp01(Mathf.Min(_elapsed, lifetime - _elapsed) * 5f);
                yield return null;
            }
            if (_fire != null)
            {
                _fire.Stop();
                if (_audibleFire == _fire) _audibleFire = null;
            }
        }

        void Awake()
        {
            _start = transform.position;
            _target = transform.position;

            _targetDirection = (_target - _start).normalized;

            _windUpDuration = 0f;
            _activeDuration = lifetime;
            _homing = false;
            _projectileSpeed = 1.0f;
            _elapsed = 0f;
            _initialized = true;
            if (hazardAudio != null && !hazardAudio.fireLoop.IsEmpty) StartCoroutine(FireAudio());
            if (persistOnContact) _piercing = true;

            try { _animator = GetComponentInChildren<Animator>(); }
            catch { }
            try { _trail = GetComponentInChildren<TrailRenderer>(); }
            catch { }
        }

        protected override void StrikePosition()
        {
            if (_elapsed >= _windUpDuration + _activeDuration + 0.1f) DestroyProjectile();
        }

        public override void DestroyProjectile()
        {
            StartCoroutine(PlayHitThenDestroy());
        }

        private IEnumerator PlayHitThenDestroy()
        {
            if (_animator)
            {
                _animator.Play("Hit");
                yield return new WaitUntil(() => _animator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1f);
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
