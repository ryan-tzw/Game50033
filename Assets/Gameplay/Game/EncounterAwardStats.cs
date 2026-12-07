namespace Game50033
{
    using System;
    using System.Collections.Generic;

    internal sealed class EncounterAwardStats
    {
        internal sealed class Entry
        {
            public PlayerHealth Health;
            public int DamageReceived, Downings, Dodges, Setups, Resonances, RemainingHealth, MaximumHealth;
            public bool LastStand, Standing;
            public readonly HashSet<int> Partners = new();
            public readonly HashSet<ReverberationGlyph> Types = new();
        }

        private readonly Dictionary<int, Entry> _entries = new();
        private readonly List<Action> _unsubscribe = new();
        private int? _lastStanding;
        internal IReadOnlyDictionary<int, Entry> Entries => _entries;

        internal void Start(IReadOnlyList<Player> players)
        {
            Reset();
            foreach (var player in players)
            {
                if (player == null || player.Health == null) continue;
                var health = player.Health;
                var entry = new Entry { Health = health, Standing = !health.IsDowned };
                _entries.Add(player.PlayerIndex, entry);
                health.Damaged += OnDamage;
                health.Downed += OnDowned;
                health.Revived += OnRevived;
                health.DodgeHitAvoided += OnDodged;
                _unsubscribe.Add(() =>
                {
                    health.Damaged -= OnDamage;
                    health.Downed -= OnDowned;
                    health.Revived -= OnRevived;
                    health.DodgeHitAvoided -= OnDodged;
                });

                void OnDamage(int damage) => entry.DamageReceived += damage;
                void OnDodged() => entry.Dodges++;
                void OnDowned()
                {
                    entry.Downings++;
                    entry.Standing = false;
                    UpdateLastStanding();
                }
                void OnRevived()
                {
                    if (_lastStanding is int survivor && survivor != player.PlayerIndex)
                        _entries[survivor].LastStand = true;
                    entry.Standing = true;
                    UpdateLastStanding();
                }
            }
            ResonanceResolver.Activated += OnResonance;
        }

        internal void Finish(bool victory)
        {
            if (victory && _lastStanding is int survivor && _entries[survivor].Standing)
                _entries[survivor].LastStand = true;
            foreach (var entry in _entries.Values)
            {
                entry.RemainingHealth = entry.Health != null ? entry.Health.CurrentHealth : 0;
                entry.MaximumHealth = entry.Health != null ? entry.Health.MaxHealth : 0;
            }
            Stop();
        }

        internal void Reset()
        {
            Stop();
            _entries.Clear();
        }

        internal void Stop()
        {
            ResonanceResolver.Activated -= OnResonance;
            foreach (var unsubscribe in _unsubscribe) unsubscribe();
            _unsubscribe.Clear();
            _lastStanding = null;
        }

        private void UpdateLastStanding()
        {
            _lastStanding = null;
            if (_entries.Count < 2) return;
            foreach (var (slot, entry) in _entries)
            {
                if (!entry.Standing) continue;
                if (_lastStanding.HasValue)
                {
                    _lastStanding = null;
                    return;
                }
                _lastStanding = slot;
            }
        }

        private void OnResonance(ResonanceActivation activation)
        {
            if (activation.Creator == null || activation.Resonator == null || activation.Creator == activation.Resonator) return;
            var creator = activation.Creator.PlayerIndex;
            var resonator = activation.Resonator.PlayerIndex;
            if (!_entries.TryGetValue(creator, out var setup) || !_entries.TryGetValue(resonator, out var trigger)) return;
            setup.Setups++;
            trigger.Resonances++;
            setup.Partners.Add(resonator);
            trigger.Partners.Add(creator);
            trigger.Types.Add(activation.Effect.Glyph);
        }
    }
}
