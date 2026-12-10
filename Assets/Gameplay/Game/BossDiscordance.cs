namespace Game50033
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    internal readonly struct DiscordanceReduction
    {
        internal readonly float Amount, DepartureDelay;
        internal readonly Vector3 GlyphCentre;

        internal DiscordanceReduction(float amount, Vector3 glyphCentre, float departureDelay)
        {
            Amount = amount;
            GlyphCentre = glyphCentre;
            DepartureDelay = departureDelay;
        }
    }

    [DisallowMultipleComponent]
    public sealed class BossDiscordance : MonoBehaviour
    {
        [SerializeField] private DiscordanceTuning tuning;

        private readonly HashSet<PlayerHealth> _subscribedHealth = new();
        private readonly HashSet<ResonanceHitSource> _confirmedResonances = new();
        private IEncounterBoss _boss;
        private GameSession _session;
        private float _resonancePartyScale;

        public float Value { get; private set; }
        public float Maximum => tuning != null ? tuning.max : 100f;
        public IReadOnlyList<float> Thresholds => tuning != null ? tuning.thresholds ?? Array.Empty<float>() : Array.Empty<float>();
        public int Level { get; private set; }
        private int ActiveLevel => _session != null ? Level : 0;
        public float ConventionalDamageMultiplier => ActiveLevel >= 3 ? tuning.overchargeDamageMultiplier
            : ActiveLevel >= 1 ? tuning.conventionalDamageMultiplier : 1f;
        public float AttackDelayMultiplier => ActiveLevel >= 3 ? tuning.overchargeAttackDelayMultiplier
            : ActiveLevel >= 2 ? tuning.attackDelayMultiplier : 1f;
        internal float RecoveryMultiplier => ActiveLevel >= 3 ? tuning.overchargeRecoveryMultiplier : 1f;
        internal float IdleMultiplier => ActiveLevel >= 3 ? tuning.overchargeIdleMultiplier : 1f;
        public event Action<float> ValueChanged;
        public event Action<int, int> LevelChanged;
        internal event Action<DiscordanceReduction> ResonanceReduced;
        internal event Action PresentationCleared;
        internal bool IsActive => _session != null && _boss != null && !_boss.IsDefeated;

        private void Awake()
        {
            _boss = GetComponent<IEncounterBoss>();
        }

        private void OnDisable() => StopEncounter();

        internal void StartEncounter(GameSession session, int startingPlayers)
        {
            StopEncounter();
            SetValue(0f);
            if (!isActiveAndEnabled || session == null || tuning == null || _boss == null || _boss.IsDefeated) return;

            _session = session;
            _resonancePartyScale = tuning.referencePlayers / (float)Mathf.Max(1, startingPlayers);
            _session.PlayerRegistered += SubscribeToDamage;
            _session.PlayerUnregistered += UnsubscribeFromDamage;
            foreach (var player in _session.Players) SubscribeToDamage(player);
            _boss.Damaged += HandleDamaged;
        }

        internal void StopEncounter()
        {
            if (ReferenceEquals(_session, null)) return;

            _boss.Damaged -= HandleDamaged;
            _session.PlayerRegistered -= SubscribeToDamage;
            _session.PlayerUnregistered -= UnsubscribeFromDamage;
            _session = null;

            foreach (var health in _subscribedHealth)
                health.DamagedByBoss -= HandleBossDamage;
            _subscribedHealth.Clear();
            _confirmedResonances.Clear();
            PresentationCleared?.Invoke();
        }

        internal void ResetMeter()
        {
            SetValue(0f);
            PresentationCleared?.Invoke();
        }

        internal void SetDebugValue(float value)
        {
            if (IsActive) SetValue(value);
        }

        private void Update()
        {
            if (_session != null && !_boss.IsDefeated && !_session.Debug.DisableDiscordanceIncrease)
                SetValue(Value + tuning.RateForPhase(_boss.Phase) * Time.deltaTime);
        }

        private void SubscribeToDamage(Player player)
        {
            if (player != null && player.Health != null && _subscribedHealth.Add(player.Health))
                player.Health.DamagedByBoss += HandleBossDamage;
        }

        private void UnsubscribeFromDamage(Player player)
        {
            // a destroyed Unity object can still hold the managed event subscription.
            if (!ReferenceEquals(player, null) && !ReferenceEquals(player.Health, null) && _subscribedHealth.Remove(player.Health))
                player.Health.DamagedByBoss -= HandleBossDamage;
        }

        private void HandleBossDamage(IEncounterBoss bossSource, int pipsLost)
        {
            if (_session != null && !_session.Debug.DisableDiscordanceIncrease && ReferenceEquals(_boss, bossSource) && !_boss.IsDefeated)
                SetValue(Value + pipsLost * tuning.gainPerHit);
        }

        private void HandleDamaged(HitInfo hit, float applied)
        {
            if (!IsActive || applied <= 0f) return;
            for (var source = hit.ResonanceSource; source != null; source = source.PreviousAmp)
            {
                if (source.Session != _session || !_confirmedResonances.Add(source)) continue;
                var before = Value;
                SetValue(Value - tuning.reductionPerResonance * _resonancePartyScale);
                if (Value < before)
                    ResonanceReduced?.Invoke(new DiscordanceReduction(before - Value, source.GlyphCentre,
                        Mathf.Max(0f, source.DischargeAt - Time.time)));
            }
        }

        private void SetValue(float value)
        {
            value = Mathf.Clamp(value, 0f, Maximum);
            var previousValue = Value;
            var previousLevel = Level;
            Value = value;
            Level = tuning != null ? tuning.LevelFor(value) : 0;

            if (Value != previousValue) ValueChanged?.Invoke(Value);
            if (Level != previousLevel) LevelChanged?.Invoke(previousLevel, Level);
        }
    }
}
