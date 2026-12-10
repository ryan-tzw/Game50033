namespace Game50033
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.InputSystem;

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
        internal event Action<DiscordanceReduction> ResonanceReduced;

        /// <summary>Previous level, new level.</summary>
        public event Action<int, int> DiscordanceLevelChanged;

        // ---------------- goals

        /// <summary>Raised once when the current goal is met.</summary>
        public event Action GoalReached;
        internal event Action<float, float> GoalProgressChanged;
        internal event Action<Player, float, float> PlayerProgressChanged;

        private readonly Dictionary<Player, float> _playerProgress = new();
        private readonly Dictionary<Player, DashAttempt> _dashAttempts = new();
        private int _lessonResonanceBaseline;

        internal bool IsIndividualGoal => CurrentGoal is TutorialGoal.DealDamage or TutorialGoal.Dodge;
        internal float ProgressFor(Player player) => _playerProgress.TryGetValue(player, out var progress) ? progress : 0f;

        internal static bool IsConnected(PlayerInput input) =>
            input && input.inputIsActive && !input.hasMissingRequiredDevices && input.devices.Count > 0;

        internal void BeginLesson() => _lessonResonanceBaseline = Resonances;

        public TutorialGoal CurrentGoal { get; private set; }
        public float GoalProgress { get; private set; }
        public float GoalTarget { get; private set; }

        private GameSession _session;
        private Coroutine _demoFill;
        private float _demoTarget;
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
            ClearGoal();
        }

        // ================================================== goals

        /// <summary>Starts counting towards a goal from 0. Amount is damage for DealDamage, meter points for ReduceDiscordance, a count for the rest.</summary>
        public void StartGoal(TutorialGoal goal, float amount)
        {
            ClearGoal();

            if (goal == TutorialGoal.ReduceDiscordance && _demoFill != null)
            {
                StopCoroutine(_demoFill);
                _demoFill = null;
                SetDiscordance(_demoTarget);
            }

            CurrentGoal = goal;
            GoalTarget = Mathf.Max(0.0001f, amount);
            GoalProgress = 0f;
            if (CurrentGoal == TutorialGoal.Dodge)
            {
                foreach (var player in Players)
                    if (player && player.Movement)
                        _dashAttempts.Add(player, new DashAttempt(this, player));
            }

            if (CurrentGoal == TutorialGoal.Resonance)
                Progress(goal, Mathf.Max(0, Resonances - _lessonResonanceBaseline));
            if (GoalProgress == 0f) GoalProgressChanged?.Invoke(0f, GoalTarget);
        }

        public void ClearGoal()
        {
            CurrentGoal = TutorialGoal.None;
            foreach (var attempt in _dashAttempts.Values) attempt.Unbind();
            _dashAttempts.Clear();
            _playerProgress.Clear();
        }

        private void Progress(TutorialGoal goal, float amount)
        {
            if (CurrentGoal != goal || amount <= 0f) return;
            GoalProgress = Mathf.Min(GoalTarget, GoalProgress + amount);
            GoalProgressChanged?.Invoke(GoalProgress, GoalTarget);
            if (GoalProgress >= GoalTarget) FinishGoal();
        }

        private void ProgressPlayer(Player player, float amount)
        {
            var before = ProgressFor(player);
            var progress = Mathf.Min(GoalTarget, before + amount);
            if (progress <= before) return;
            _playerProgress[player] = progress;
            PlayerProgressChanged?.Invoke(player, progress, GoalTarget);
            CheckIndividualGoal();
        }

        private void CheckIndividualGoal()
        {
            var participants = 0;
            foreach (var player in Players)
            {
                if (!player || !IsConnected(player.GetComponent<PlayerInput>())) continue;
                participants++;
                if (ProgressFor(player) < GoalTarget) return;
            }
            if (participants > 0) FinishGoal();
        }

        private void FinishGoal()
        {
            CurrentGoal = TutorialGoal.None;
            GoalReached?.Invoke();
        }

        // a dash counts for its player once it finishes
        private sealed class DashAttempt
        {
            private readonly TutorialCombatTracker _tracker;
            private readonly Player _player;

            internal DashAttempt(TutorialCombatTracker tracker, Player player)
            {
                _tracker = tracker;
                _player = player;
                player.Movement.DodgeEnded += HandleEnd;
            }

            internal void Unbind()
            {
                if (_player && _player.Movement) _player.Movement.DodgeEnded -= HandleEnd;
            }

            private void HandleEnd(bool completed)
            {
                if (completed && _tracker.CurrentGoal == TutorialGoal.Dodge) _tracker.ProgressPlayer(_player, 1f);
            }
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
            if (_demoFill != null) StopCoroutine(_demoFill);
            _demoFill = null;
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

        private void LateUpdate()
        {
            if (!IsIndividualGoal) return;
            CheckIndividualGoal();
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
            if (!(landed > 0f) || float.IsInfinity(landed) || hit.Attacker == null) return;
            var player = hit.Attacker.GetComponentInParent<Player>();
            if (!IsParticipating(player)) return;

            Hits++;
            DamageDealt += landed;
            PlayerHitDummy?.Invoke(player, landed);
            Progress(TutorialGoal.LandHits, 1f);
            if (CurrentGoal == TutorialGoal.DealDamage) ProgressPlayer(player, landed);
            ReduceDiscordanceForHit(hit.ResonanceSource);
        }

        private bool IsParticipating(Player candidate)
        {
            if (!candidate) return false;
            foreach (var player in Players)
                if (player == candidate) return true;
            return false;
        }

        private void HandleResonance(ResonanceActivation activation)
        {
            if (activation.Creator == activation.Resonator || !IsParticipating(activation.Creator)
                || !IsParticipating(activation.Resonator)) return;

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
            {
                if (!_confirmedResonances.Add(source)) continue;
                var previous = Discordance;
                AddDiscordance(-discordance.reductionPerResonance * scale);
                if (Discordance < previous)
                    ResonanceReduced?.Invoke(new DiscordanceReduction(previous - Discordance, source.GlyphCentre,
                        Mathf.Max(0f, source.DischargeAt - Time.time)));
            }
            Progress(TutorialGoal.ReduceDiscordance, before - Discordance);
        }

        [Tooltip("How long DemoFill takes to fill the bar.")]
        [SerializeField, Min(0.01f)] private float demoFillSeconds = 1.2f;

        /// <summary>Animates the meter to a value for show (e.g. 100 = full). Doesn't start it running.</summary>
        public void DemoFill(float target)
        {
            if (_demoFill != null) StopCoroutine(_demoFill);
            _demoTarget = target;
            _demoFill = StartCoroutine(DemoFillRoutine(target));
        }

        private System.Collections.IEnumerator DemoFillRoutine(float target)
        {
            var from = Discordance;
            for (var t = 0f; t < demoFillSeconds; t += Time.deltaTime)
            {
                // ease out: fast at first, settling at the end
                var k = 1f - Mathf.Pow(1f - t / demoFillSeconds, 3f);
                SetDiscordance(Mathf.Lerp(from, target, k));
                yield return null;
            }
            SetDiscordance(target);
            _demoFill = null;
        }
    }
}
