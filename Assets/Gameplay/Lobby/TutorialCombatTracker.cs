namespace Game50033
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    public enum TutorialGoal
    {
        None,
        DealDamage,
        LandHits,
        Dodge,
        Resonance,
        Reverberation,
        ReduceDiscordance
    }

    [DisallowMultipleComponent]
    public sealed class TutorialCombatTracker : MonoBehaviour
    {
        [Tooltip("Dummies whose hits count as the players' attacks.")]
        [SerializeField] private TrainingDummy dummy;

        [Header("Discordance")]
        [Tooltip("The meter's numbers. Without one, the meter stays at 0.")]
        [SerializeField] private DiscordanceTuning discordance;
        [Tooltip("Rise over time while running. Off = only hits and Resonances move it.")]
        [SerializeField] private bool riseOverTime = true;

        // ---------------- running totals since the scene started

        public float DamageDealt { get; private set; }
        public int Hits { get; private set; }
        public int Dodges { get; private set; }
        public int Resonances { get; private set; }
        public int Reverberations { get; private set; }

        public event Action<Player, float> PlayerHitDummy;
        public event Action<Player> PlayerDodged;
        public event Action ResonanceTriggered;
        public event Action ReverberationCreated;

        // ---------------- discordance (same shape as EncounterManager's)

        public DiscordanceTuning DiscordanceSettings => discordance;
        public bool IsDiscordanceRunning { get; private set; }
        public float Discordance { get; private set; }
        public float DiscordanceMax => discordance != null ? discordance.max : 100f;

        /// <summary>0 below the first threshold, then 1, 2, 3... as each threshold is reached.</summary>
        public int DiscordanceLevel { get; private set; }

        /// <summary>The meter's new value, whenever it moves.</summary>
        public event Action<float> DiscordanceChanged;

        /// <summary>Previous level, new level.</summary>
        public event Action<int, int> DiscordanceLevelChanged;

        // ---------------- goals

        /// <summary>Raised once when the current goal is met.</summary>
        public event Action GoalReached;

        public TutorialGoal CurrentGoal { get; private set; }
        public float GoalProgress { get; private set; }
        public float GoalTarget { get; private set; }

        private GameSession _session;
        private readonly HashSet<Player> _dodging = new();
        private readonly HashSet<Reverberation> _knownFields = new();
        private readonly HashSet<ResonanceHitSource> _confirmedResonances = new();
        private readonly Dictionary<Player, int> _lastHealth = new();

        private IReadOnlyList<Player> Players => _session != null ? _session.Players : Array.Empty<Player>();

        private void Awake()
        {
            _session = FindFirstObjectByType<GameSession>();
        }

        private void OnEnable()
        {
            ResonanceResolver.Activated += HandleResonance;
            if (dummy != null) dummy.Hit += HandleDummyHit;

            // fields that already exist don't count as new
            _knownFields.Clear();
            var fields = Reverberation.Active;
            for (var i = 0; i < fields.Count; i++)
                if (fields[i] != null) _knownFields.Add(fields[i]);
        }

        private void OnDisable()
        {
            ResonanceResolver.Activated -= HandleResonance;
            if (dummy != null) dummy.Hit -= HandleDummyHit;
            _confirmedResonances.Clear();
        }

        // ================================================== goals

        /// <summary>Starts counting towards a goal from 0. Amount is damage for DealDamage, meter points for ReduceDiscordance, a count for the rest.</summary>
        public void StartGoal(TutorialGoal goal, float amount)
        {
            Debug.Log($"[Tracker] goal started: {goal} {amount}");
            CurrentGoal = goal;
            GoalTarget = Mathf.Max(0.0001f, amount);
            GoalProgress = 0f;
        }

        public void ClearGoal() => CurrentGoal = TutorialGoal.None;

        private void Progress(TutorialGoal goal, float amount)
        {
            if (CurrentGoal != goal || amount <= 0f) return;
            GoalProgress += amount;
            if (GoalProgress < GoalTarget) return;

            CurrentGoal = TutorialGoal.None;   // fire once
            GoalReached?.Invoke();
        }

        // ================================================== discordance controls (hook these to tutorial step events)

        /// <summary>Starts the meter at a value (e.g. 60, so players can practise bringing it down).</summary>
        public void StartDiscordance(float startValue)
        {
            if (discordance == null) return;
            IsDiscordanceRunning = true;

            // hearts are counted from now, so damage taken before doesn't add to the meter
            _lastHealth.Clear();
            foreach (var player in Players)
                if (player != null) _lastHealth[player] = player.Health.CurrentHealth;

            SetDiscordance(startValue);
            DiscordanceChanged?.Invoke(Discordance);
        }

        /// <summary>Freezes the meter where it is.</summary>
        public void StopDiscordance() => IsDiscordanceRunning = false;

        /// <summary>Stops the meter and empties it.</summary>
        public void ResetDiscordance()
        {
            IsDiscordanceRunning = false;
            SetDiscordance(0f);
        }

        private void AddDiscordance(float delta)
        {
            if (delta > 0f && _session != null && _session.Debug.DisableDiscordanceIncrease) return;
            if (delta != 0f) SetDiscordance(Discordance + delta);
        }

        private void SetDiscordance(float value)
        {
            value = Mathf.Clamp(value, 0f, DiscordanceMax);
            if (value != Discordance)
            {
                Discordance = value;
                DiscordanceChanged?.Invoke(value);
            }

            var level = discordance != null ? discordance.LevelFor(value) : 0;
            if (level == DiscordanceLevel) return;
            var previous = DiscordanceLevel;
            DiscordanceLevel = level;
            DiscordanceLevelChanged?.Invoke(previous, level);
        }

        // ================================================== tracking

        private void Update()
        {
            TrackDodges();
            TrackReverberations();
            if (IsDiscordanceRunning) TrackDiscordance();
        }

        // over time, plus one gainPerHit for every heart a player lost since last frame
        private void TrackDiscordance()
        {
            var heartsLost = 0;
            foreach (var player in Players)
            {
                if (player == null) continue;
                var health = player.Health.CurrentHealth;
                if (_lastHealth.TryGetValue(player, out var last) && health < last) heartsLost += last - health;
                _lastHealth[player] = health;
            }

            var rise = riseOverTime ? discordance.RateForPhase(1) * Time.deltaTime : 0f;
            AddDiscordance(rise + heartsLost * discordance.gainPerHit);
        }

        // a dodge counts once, on the frame it starts
        private void TrackDodges()
        {
            var players = Players;
            for (var i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player == null || player.Movement == null) continue;

                if (player.Movement.IsDodging)
                {
                    if (!_dodging.Add(player)) continue;   // already counted this dodge
                    Dodges++;
                    PlayerDodged?.Invoke(player);
                    Progress(TutorialGoal.Dodge, 1f);
                }
                else _dodging.Remove(player);
            }
        }

        // any field that wasn't there before is a new Reverberation
        private void TrackReverberations()
        {
            _knownFields.RemoveWhere(field => field == null);
            var fields = Reverberation.Active;
            for (var i = 0; i < fields.Count; i++)
            {
                var field = fields[i];
                if (field == null || !_knownFields.Add(field)) continue;
                Reverberations++;
                ReverberationCreated?.Invoke();
                Progress(TutorialGoal.Reverberation, 1f);
            }
        }

        private void HandleDummyHit(HitInfo hit, float landed)
        {
            Debug.Log($"[Tracker] dummy hit: {landed} by {(hit.Attacker != null ? hit.Attacker.name : "nobody")}, goal {CurrentGoal} {GoalProgress}/{GoalTarget}");
            if (landed <= 0f || hit.Attacker == null) return;
            var player = hit.Attacker.GetComponentInParent<Player>();
            if (player == null) return;

            Hits++;
            DamageDealt += landed;
            PlayerHitDummy?.Invoke(player, landed);
            Progress(TutorialGoal.LandHits, 1f);
            Progress(TutorialGoal.DealDamage, landed);
            ReduceDiscordanceForHit(hit.ResonanceSource);
        }

        private void HandleResonance(ResonanceActivation activation)
        {
            Resonances++;
            ResonanceTriggered?.Invoke();
            Progress(TutorialGoal.Resonance, 1f);
        }

        private void ReduceDiscordanceForHit(ResonanceHitSource source)
        {
            if (discordance == null || source == null) return;

            // same scaling as the encounter: fewer players = each Resonance counts for more
            var playerCount = 0;
            foreach (var player in Players) if (player != null) playerCount++;
            var scale = discordance.referencePlayers / (float)Mathf.Max(1, playerCount);

            var before = Discordance;
            for (; source != null; source = source.PreviousAmp)
                if (_confirmedResonances.Add(source))
                    AddDiscordance(-discordance.reductionPerResonance * scale);
            Progress(TutorialGoal.ReduceDiscordance, before - Discordance);
        }

        [Tooltip("How long DemoFill takes to fill the bar.")]
        [SerializeField, Min(0.01f)] private float demoFillSeconds = 1.2f;

        /// <summary>Animates the meter to a value for show (e.g. 100 = full). Doesn't start it running.</summary>
        public void DemoFill(float target)
        {
            StopCoroutine(nameof(DemoFillRoutine));
            StartCoroutine(DemoFillRoutine(target));
        }

        private System.Collections.IEnumerator DemoFillRoutine(float target)
        {
            var from = Discordance;
            for (var t = 0f; t < demoFillSeconds; t += Time.unscaledDeltaTime)
            {
                // ease out: fast at first, settling at the end
                var k = 1f - Mathf.Pow(1f - t / demoFillSeconds, 3f);
                SetDiscordance(Mathf.Lerp(from, target, k));
                yield return null;
            }
            SetDiscordance(target);
        }
    }
}
