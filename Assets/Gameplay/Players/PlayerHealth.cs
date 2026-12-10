namespace Game50033
{
    using System;
    using UnityEngine;

    public enum PlayerLifeState
    {
        Alive,
        Dying,
        Dead
    }

    [DisallowMultipleComponent]
    public sealed class PlayerHealth : MonoBehaviour
    {
        [SerializeField] private PlayerHealthTuning tuning;

        private Player _player;
        private PlayerMovement _movement;
        private PlayerHitstop _hitstop;
        private float _abilityImmuneUntil;
        private float _avoidanceImmuneUntil;
        private bool _abilityGraceTriggered;
        private bool _initialized;
        private bool _revivalPrevented;
        private float _reviveAt;
        private float _immuneUntil;
        private float _postHitImmuneUntil;
        private UnityEngine.Object _encounterIntroProtection;

        public int CurrentHealth { get; private set; }
        public int MaxHealth => tuning.maxHealth;
        public PlayerLifeState LifeState { get; private set; }
        public bool IsDowned => LifeState != PlayerLifeState.Alive;
        public bool RevivalPrevented => _revivalPrevented;
        public float RevivalRemaining => IsDowned && !_revivalPrevented ? Mathf.Max(0f, _reviveAt - Time.time) : 0f;
        public float PostHitInvulnerabilityRemaining => Mathf.Max(0f, _postHitImmuneUntil - Time.time);
        public float RevivalImmunityRemaining => Mathf.Max(0f, _immuneUntil - Time.time);
        public float AbilityInvulnerabilityRemaining => Mathf.Max(0f, _abilityImmuneUntil - (_hitstop != null ? _hitstop.ActionTime : Time.time));
        internal bool HasAvoidanceGrace => Time.time < _avoidanceImmuneUntil;
        private bool DebugInvulnerable => _player != null && _player.Session != null && _player.Session.Debug.ForPlayer(_player).Invincibility;
        public bool IsInvulnerable => _encounterIntroProtection || DebugInvulnerable || HasAvoidanceGrace
            || PostHitInvulnerabilityRemaining > 0f || RevivalImmunityRemaining > 0f || AbilityInvulnerabilityRemaining > 0f
            || (_movement != null && _movement.IsInvulnerable);

        public event Action<int, int> HealthChanged;
        public event Action HealthReset;
        public event Action<int> Damaged;
        internal event Action<IEncounterBoss, int> DamagedByBoss;
        public event Action Downed;
        public event Action Revived;
        internal event Action RevivalCompleted;
        // Report real hit attempts rejected specifically by ability immunity.
        public event Action AbilityHitAvoided;
        internal event Action DodgeHitAvoided;

        private void Awake()
        {
            Initialize();
        }

        internal void Initialize()
        {
            if (_initialized) return;
            if (tuning == null)
                throw new InvalidOperationException($"{name} requires a player health tuning asset.");

            _player = GetComponent<Player>();
            _movement = GetComponent<PlayerMovement>();
            _hitstop = GetComponent<PlayerHitstop>();
            CurrentHealth = MaxHealth;
            _initialized = true;
        }

        private void Update()
        {
            if (!IsDowned || _revivalPrevented || Time.time < _reviveAt) return;

            Revive();
        }

        internal bool DebugRevive()
        {
            if (!isActiveAndEnabled || !IsDowned || _revivalPrevented) return false;
            Revive();
            return true;
        }

        private void Revive()
        {
            LifeState = PlayerLifeState.Alive;
            CurrentHealth = Mathf.Clamp(tuning.reviveHealth, 1, MaxHealth);
            _immuneUntil = Time.time + tuning.revivalImmunityDuration;
            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
            Revived?.Invoke();
            RevivalCompleted?.Invoke();
        }

        internal void CompleteDeathAnimation()
        {
            if (LifeState == PlayerLifeState.Dying) LifeState = PlayerLifeState.Dead;
        }

        internal void PreventRevival() => _revivalPrevented = true;

        // one active ability owns this deadline; clearing it never removes dodge or revival immunity.
        public void GrantAbilityInvulnerability(float duration)
        {
            Initialize();
            if (!isActiveAndEnabled || IsDowned || duration <= 0f || float.IsNaN(duration) || float.IsInfinity(duration)) return;
            var now = _hitstop != null ? _hitstop.ActionTime : Time.time;
            if (now >= _abilityImmuneUntil) _abilityGraceTriggered = false;
            _abilityImmuneUntil = Mathf.Max(_abilityImmuneUntil, now + duration);
        }

        public void ClearAbilityInvulnerability() => _abilityImmuneUntil = 0f;

        internal void ClearPostHitInvulnerability() => _postHitImmuneUntil = 0f;

        internal void SetEncounterIntroProtection(UnityEngine.Object owner, bool enabled)
        {
            if (enabled) _encounterIntroProtection = owner;
            else if (_encounterIntroProtection == owner) _encounterIntroProtection = null;
        }

        // Called on the first confirmed dodge, ability evade, or directional parry of an activation.
        internal void BeginAvoidanceGrace()
        {
            var duration = tuning.avoidanceGraceDuration;
            if (isActiveAndEnabled && !IsDowned && !HasAvoidanceGrace && duration > 0f && !float.IsInfinity(duration))
                _avoidanceImmuneUntil = Time.time + duration;
        }

        private void OnDisable()
        {
            ClearAbilityInvulnerability();
            ClearPostHitInvulnerability();
            _avoidanceImmuneUntil = 0f;
        }

        public bool TryTakeDamage(int damage)
        {
            return TryTakeDamage(damage, Vector3.zero);
        }

        // incomingFrom points toward the hit source; zero represents damage with no direction.
        public bool TryTakeDamage(int damage, Vector3 incomingFrom) => TryTakeDamage(damage, incomingFrom, null);

        internal bool TryTakeDamage(int damage, Vector3 incomingFrom, IEncounterBoss bossSource)
        {
            if (_encounterIntroProtection || damage <= 0 || CurrentHealth <= 0 || IsDowned || HasAvoidanceGrace || DebugInvulnerable
                || PostHitInvulnerabilityRemaining > 0f || RevivalImmunityRemaining > 0f) return false;
            if (_movement != null && _movement.IsInvulnerable)
            {
                if (AbilityInvulnerabilityRemaining <= 0f && _movement.ReportDodgeAvoidance())
                {
                    BeginAvoidanceGrace();
                    DodgeHitAvoided?.Invoke();
                }
                return false;
            }
            if (AbilityInvulnerabilityRemaining > 0f)
            {
                if (!_abilityGraceTriggered)
                {
                    _abilityGraceTriggered = true;
                    BeginAvoidanceGrace();
                }
                AbilityHitAvoided?.Invoke();
                return false;
            }
            if (incomingFrom != Vector3.zero && _player != null && _player.isActiveAndEnabled
                && _player.Abilities != null && _player.Abilities.TryParryHit(incomingFrom)) return false;

            return ApplyDamage(damage, bossSource);
        }

        internal bool TakeDebugDamage(int damage)
        {
            if (_encounterIntroProtection || !isActiveAndEnabled || damage <= 0 || IsDowned) return false;
            return ApplyDamage(damage, null);
        }

        private bool ApplyDamage(int damage, IEncounterBoss bossSource)
        {
            var applied = Mathf.Min(CurrentHealth, damage);
            CurrentHealth -= applied;
            if (CurrentHealth == 0)
            {
                ClearPostHitInvulnerability();
                _avoidanceImmuneUntil = 0f;
                LifeState = PlayerLifeState.Dying;
                _reviveAt = Time.time + tuning.downedDuration;
                // cancel actions before observers of the health change can start more work.
                Downed?.Invoke();
            }
            else
            {
                _postHitImmuneUntil = Time.time + tuning.postHitInvulnerabilityDuration;
            }

            Damaged?.Invoke(applied);
            if (bossSource != null) DamagedByBoss?.Invoke(bossSource, applied);

            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
            return true;
        }

        // encounter boundary: full hearts, standing, and no leftover revive timer or immunity.
        public void ResetForEncounter()
        {
            Initialize();
            var wasDowned = IsDowned;
            _revivalPrevented = false;
            LifeState = PlayerLifeState.Alive;
            CurrentHealth = MaxHealth;
            _reviveAt = 0f;
            _immuneUntil = 0f;
            ClearPostHitInvulnerability();
            ClearAbilityInvulnerability();
            _avoidanceImmuneUntil = 0f;
            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
            HealthReset?.Invoke();
            if (wasDowned) Revived?.Invoke();
        }

        public void Heal(int amount)
        {
            if (amount <= 0 || IsDowned || CurrentHealth >= MaxHealth) return;

            CurrentHealth = (int)Math.Min(MaxHealth, (long)CurrentHealth + amount);
            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }
    }
}
