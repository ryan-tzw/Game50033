namespace Game50033
{
    using UnityEngine;

    [DisallowMultipleComponent]
    public sealed class Boss3AttackAudio : MonoBehaviour
    {
        [SerializeField] private Boss3AttackAudioTuning tuning;
        internal Boss3AttackAudioTuning Tuning => tuning;
        private Boss3Controller _boss;
        private AudioSource _tracking, _recall, _storm, _tether, _reposition, _sparkWarning;
        private Object _trackingOwner, _recallOwner, _stormOwner, _tetherOwner, _sparkOwner;
        private float _stormFadeRemaining, _stormFadeDuration, _stormFadeVolume;

        private void Awake() => _boss = GetComponent<Boss3Controller>();

        internal void Play(SoundCue cue)
        {
            if (CanPlay) cue?.Play(tuning.output, tuning.volume);
        }

        private bool CanPlay => isActiveAndEnabled && tuning && _boss && _boss.isActiveAndEnabled
            && !_boss.IsDefeated && !SoundCue.IsChangingScene && !AudioListener.pause
            && _boss.State is not (BossState.Inactive or BossState.PhaseTransition or BossState.Dead);

        private AudioSource Source(ref AudioSource source)
        {
            if (!source)
            {
                source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.ignoreListenerPause = false;
            }
            source.outputAudioMixerGroup = tuning.output;
            return source;
        }

        internal void StartSparkWarning(Object owner)
        {
            if (!CanPlay) return;
            _sparkOwner = owner;
            tuning.sparkWarning?.PlayOn(Source(ref _sparkWarning), tuning.volume);
        }

        internal void StopSparkWarning(Object owner)
        {
            if (_sparkOwner != owner) return;
            Stop(_sparkWarning);
            _sparkOwner = null;
        }

        internal void StartTracking(Object owner, bool recall = false)
        {
            if (!CanPlay) return;
            if (recall)
            {
                Stop(_recall);
                _recallOwner = owner;
                tuning.recallWarning?.PlayOn(Source(ref _recall), tuning.volume, loop: true);
            }
            else
            {
                Stop(_tracking);
                _trackingOwner = owner;
                tuning.knifeTracking?.PlayOn(Source(ref _tracking), tuning.volume, loop: true);
            }
        }

        internal void StopTracking(Object owner)
        {
            if (_trackingOwner == owner) { Stop(_tracking); _trackingOwner = null; }
            if (_recallOwner == owner) { Stop(_recall); _recallOwner = null; }
        }

        internal void StartStorm(Object owner)
        {
            if (!CanPlay) return;
            _stormOwner = owner;
            _stormFadeRemaining = 0f;
            tuning.stormLoop?.PlayOn(Source(ref _storm), tuning.volume, loop: true);
        }

        internal void RecoverStorm(Object owner, float recoverySeconds)
        {
            if (_stormOwner != owner || !_storm) return;
            _stormFadeDuration = Mathf.Min(tuning.stormFadeSeconds, Mathf.Max(0f, recoverySeconds));
            _stormFadeRemaining = _stormFadeDuration;
            _stormFadeVolume = _storm.volume;
            if (_stormFadeDuration <= 0f) StopStorm(owner);
        }

        internal void StopStorm(Object owner)
        {
            if (_stormOwner != owner) return;
            Stop(_storm);
            _stormOwner = null;
            _stormFadeRemaining = 0f;
        }

        internal void StartTether(Object owner)
        {
            if (!CanPlay) return;
            _tetherOwner = owner;
            Play(tuning.tetherActivation);
            tuning.tetherLoop?.PlayOn(Source(ref _tether), tuning.volume, loop: true);
        }

        internal void StopTether(Object owner)
        {
            if (_tetherOwner != owner) return;
            Stop(_tether);
            _tetherOwner = null;
        }

        internal void Reposition()
        {
            if (!CanPlay) return;
            if (tuning.reposition?.PlayOn(Source(ref _reposition), tuning.volume) == true)
                _reposition.pitch = tuning.repositionPitch;
        }

        internal void StopReposition() => Stop(_reposition);

        private void LateUpdate()
        {

            if (!_boss || !_boss.isActiveAndEnabled || _boss.IsDefeated || SoundCue.IsChangingScene
                || _boss.State is BossState.Inactive or BossState.PhaseTransition or BossState.Dead)
            {
                StopAll();
                return;
            }
            if (!_sparkOwner) Stop(_sparkWarning);
            if (!_trackingOwner) Stop(_tracking);
            if (!_recallOwner) Stop(_recall);
            if (!_tetherOwner) Stop(_tether);
            if (!_stormOwner) Stop(_storm);
            if (AudioListener.pause || _stormFadeRemaining <= 0f || !_storm) return;
            _stormFadeRemaining = Mathf.Max(0f, _stormFadeRemaining - Time.deltaTime);
            _storm.volume = _stormFadeVolume * (_stormFadeRemaining / _stormFadeDuration);
            if (_stormFadeRemaining <= 0f) StopStorm(_stormOwner);
        }

        internal void StopAll()
        {
            Stop(_tracking); Stop(_recall); Stop(_storm); Stop(_tether); Stop(_reposition); Stop(_sparkWarning);
            _trackingOwner = _recallOwner = _stormOwner = _tetherOwner = _sparkOwner = null;
            _stormFadeRemaining = 0f;
        }

        private static void Stop(AudioSource source)
        {
            if (!source) return;
            source.Stop();
            source.clip = null;
        }

        private void OnDisable() => StopAll();
    }
}
