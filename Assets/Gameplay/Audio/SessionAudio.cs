namespace Game50033
{
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Audio;
    using UnityEngine.SceneManagement;

    /// <summary>
    /// Player and Resonance sounds driven by gameplay events
    /// Lives on the session root and reads PlayerAudioTuning and ResonanceAudioTuning
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SessionAudio : MonoBehaviour
    {
        // Mute ready cues briefly after scene changes
        private const float QuietAfterReset = 0.4f;
        private const PlayerAbility FirstReadyAbility = PlayerAbility.Secondary;

        [SerializeField] private GameSession session;
        [Tooltip("Mixer group")]
        [SerializeField] private AudioMixerGroup output;
        [SerializeField] private PlayerAudioTuning playerAudio;
        [SerializeField] private ResonanceAudioTuning resonanceAudio;

        private readonly Dictionary<Player, PlayerListener> _listeners = new();
        private readonly List<Player> _stale = new();
        private float _quietUntil;

        private void Awake()
        {
            if (session == null) session = GetComponent<GameSession>();
        }

        private void OnEnable()
        {
            if (session != null)
            {
                session.PlayerRegistered += HandleRegistered;
                session.PlayerUnregistered += HandleUnregistered;
                foreach (var player in session.Players) HandleRegistered(player);
            }
            ResonanceResolver.Activated += HandleResonance;
            Reverberation.Created += HandleReverberationCreated;
            SceneManager.activeSceneChanged += HandleSceneChanged;
        }

        private void OnDisable()
        {
            if (session != null)
            {
                session.PlayerRegistered -= HandleRegistered;
                session.PlayerUnregistered -= HandleUnregistered;
            }
            ResonanceResolver.Activated -= HandleResonance;
            Reverberation.Created -= HandleReverberationCreated;
            SceneManager.activeSceneChanged -= HandleSceneChanged;
            foreach (var listener in _listeners.Values) listener.Dispose();
            _listeners.Clear();
            StopAllCoroutines();
        }

        private void Update()
        {
            // Character swaps can leave old listeners behind
            _stale.Clear();
            foreach (var pair in _listeners)
                if (pair.Key == null) _stale.Add(pair.Key);
            foreach (var player in _stale) Remove(player);

            var quiet = Time.unscaledTime < _quietUntil || AudioListener.pause;
            foreach (var listener in _listeners.Values) listener.PollReadiness(quiet);
        }

        private void HandleRegistered(Player player)
        {
            if (player == null || _listeners.ContainsKey(player)) return;
            _listeners[player] = new PlayerListener(this, player);
        }

        private void HandleUnregistered(Player player) => Remove(player);

        private void Remove(Player player)
        {
            if (!_listeners.Remove(player, out var listener)) return;
            listener.Dispose();
        }

        private void HandleSceneChanged(Scene previous, Scene current)
        {
            _quietUntil = Time.unscaledTime + QuietAfterReset;
            StopAllCoroutines();
            foreach (var listener in _listeners.Values) listener.StopRevival();
        }

        private void Play(SoundCue cue) => cue?.Play(output, 1f, ignoreListenerPause: false);

        private void HandleReverberationCreated(Reverberation field)
        {
            if (resonanceAudio != null) Play(resonanceAudio.reverberationCreated);
        }

        // Layer the shared Resonance cue with the effect cue
        private void HandleResonance(ResonanceActivation activation)
        {
            if (resonanceAudio == null) return;
            StartCoroutine(PlayResonanceCompletion(activation));
        }

        private IEnumerator PlayResonanceCompletion(ResonanceActivation activation)
        {
            var visuals = activation.Effect.Visuals;
            if (visuals != null && visuals.rendering.material != null)
                yield return new WaitForSeconds(visuals.activation.completeDuration);
            if (resonanceAudio == null) yield break;
            Play(resonanceAudio.resonance);
            Play(activation.Effect switch
            {
                BurstEffect => resonanceAudio.burst,
                SustainEffect => resonanceAudio.sustain,
                RepriseEffect => resonanceAudio.reprise,
                EncoreEffect => resonanceAudio.encore,
                AmpEffect => resonanceAudio.amp,
                _ => null
            });
        }

        // one listener per player and it unsubscribes on leave or session end
        private sealed class PlayerListener
        {
            private readonly SessionAudio _owner;
            private readonly Player _player;
            private readonly PlayerMovement _movement;
            private readonly PlayerHealth _health;
            private readonly PlayerAbilities _abilities;
            private readonly bool[] _cooling = new bool[4];
            private readonly int[] _charges = new int[4];
            private int _resetFrame = -1;
            private bool _downedThisHit;
            private float _distanceWalked;
            private AudioSource _reviveSource;

            public PlayerListener(SessionAudio owner, Player player)
            {
                _owner = owner;
                _player = player;
                _movement = player.Movement;
                _health = player.Health;
                _abilities = player.Abilities;
                if (_movement != null)
                {
                    _movement.DodgeStarted += HandleDodge;
                    _movement.GroundDistanceWalked += OnWalked;
                }
                if (_health != null)
                {
                    _health.Damaged += HandleDamaged;
                    _health.Downed += HandleDowned;
                    _health.RevivalCompleted += HandleRevived;
                    _health.HealthReset += HandleReset;
                }
                SeedReadiness();
            }

            public void Dispose()
            {
                StopRevival();
                if (_reviveSource != null) Destroy(_reviveSource.gameObject);
                if (_movement != null)
                {
                    _movement.DodgeStarted -= HandleDodge;
                    _movement.GroundDistanceWalked -= OnWalked;
                }
                if (_health == null) return;
                _health.Damaged -= HandleDamaged;
                _health.Downed -= HandleDowned;
                _health.RevivalCompleted -= HandleRevived;
                _health.HealthReset -= HandleReset;
            }

            private PlayerAudioTuning Tuning => _owner.playerAudio;

            private void OnWalked(float distance)
            {
                if (Tuning == null || distance <= 0f) return;
                _distanceWalked += distance;
                var stride = Mathf.Max(0.1f, Tuning.stride);
                if (_distanceWalked < stride) return;
                _distanceWalked %= stride;
                _owner.Play(SceneManager.GetActiveScene().name == Tuning.softGroundScene
                    ? Tuning.softFootstep : Tuning.hardFootstep);
            }

            private void HandleDodge(Vector3 direction)
            {
                if (Tuning != null) _owner.Play(Tuning.dodge);
            }

            // Downed fires before Damaged on the same hit
            private void HandleDowned()
            {
                _downedThisHit = true;
                if (Tuning != null) _owner.Play(Tuning.downed);
            }

            private void HandleDamaged(int applied)
            {
                if (_downedThisHit)
                {
                    _downedThisHit = false;
                    return;
                }
                if (Tuning != null) _owner.Play(Tuning.hurt);
            }

            private void HandleReset()
            {
                _resetFrame = Time.frameCount;
                _downedThisHit = false;
                StopRevival();
            }

            public void StopRevival()
            {
                if (_reviveSource != null) _reviveSource.Stop();
            }

            private void HandleRevived()
            {
                var tuning = Tuning;
                var cue = tuning != null ? tuning.revived : null;
                if (cue == null || cue.IsEmpty || !_player.isActiveAndEnabled || GameManager.IsSceneLoading) return;
                if (_reviveSource == null)
                {
                    var child = new GameObject("Revival audio");
                    child.transform.SetParent(_player.transform, false);
                    _reviveSource = child.AddComponent<AudioSource>();
                    _reviveSource.outputAudioMixerGroup = _owner.output;
                }

                var level = tuning.RevivalLevelFor(SceneManager.GetActiveScene().name);
                cue.PlayOn(_reviveSource, level);
            }

            private void SeedReadiness()
            {
                for (var i = (int)FirstReadyAbility; i < _cooling.Length; i++)
                {
                    var state = _abilities != null ? _abilities.GetAbilityState((PlayerAbility)i) : default;
                    _cooling[i] = state.Supported && state.Remaining > 0.001f;
                    _charges[i] = state.Charges;
                }
            }

            public void PollReadiness(bool quiet)
            {
                if (_reviveSource != null && (!_player.isActiveAndEnabled || !_health.isActiveAndEnabled))
                    StopRevival();
                if (_abilities == null || !_abilities.isActiveAndEnabled) return;
                var tuning = Tuning;
                for (var i = (int)FirstReadyAbility; i < _cooling.Length; i++)
                {
                    var state = _abilities.GetAbilityState((PlayerAbility)i);
                    var cooling = state.Supported && state.Remaining > 0.001f;
                    var ready = false;
                    if (state.MaxCharges > 0)
                        ready = state.Charges > _charges[i];
                    else if (_cooling[i] && !cooling)
                        ready = state.Duration >= (tuning != null ? tuning.minCooldownForReadyCue : 0f);
                    _cooling[i] = cooling;
                    _charges[i] = state.Charges;
                    if (!ready || quiet || tuning == null || _health == null || _health.IsDowned) continue;
                    if (_resetFrame >= 0 && Time.frameCount - _resetFrame <= 2) continue;
                    _owner.Play(tuning.abilityReady);
                }
            }
        }
    }
}
