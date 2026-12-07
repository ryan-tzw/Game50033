namespace Game50033
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Unity.VisualScripting;
    using UnityEngine;
    using UnityEngine.InputSystem;
    using UnityEngine.UI;

    /// <summary>
    /// Scene-local owner of one encounter: places the players carried over from the previous scene,
    /// starts the fight through the scene's GameManager, decides victory (every boss defeated) or
    /// defeat (every player downed at once), and keeps the fight's stats.
    ///
    /// It also runs the Discordance meter: the value, its fill and its levels, raising
    /// <see cref="DiscordanceChanged"/> and <see cref="DiscordanceLevelChanged"/>. It does not apply any
    /// level's effect; bosses listen to the level and change their own stats.
    ///
    /// The results screen is two plain GameObject groups switched on when the fight ends; any Text
    /// listed under Results is filled with the stats or the defeat ready-up count.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EncounterManager : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;

        [Tooltip("This boss's Discordance numbers. Without one, the meter stays at 0.")]
        [SerializeField] private DiscordanceTuning discordance;

        [Tooltip("Bosses that must all be defeated to win. Each must implement IEncounterBoss (BaseBoss does).")]
        [SerializeField] private MonoBehaviour[] bosses = System.Array.Empty<MonoBehaviour>();

        [Tooltip("Where players start the fight, in player index order.")]
        [SerializeField] private Transform[] spawnPoints = System.Array.Empty<Transform>();

        [Tooltip("Start the fight as soon as the encounter begins. Leave off when an intro (e.g. EntryPoint) calls StartFight() when it ends.")]
        [SerializeField] private bool startFightOnLoad;

        [Header("Results")]
        [SerializeField] private GameObject resultMenu;
        [Tooltip("Filled with how to move on: the ready-up prompt and count on defeat, the victory circle on a win.")]
        [SerializeField] private Text[] readyLabels = System.Array.Empty<Text>();

        private readonly List<IEncounterBoss> _bosses = new();
        private readonly List<BossDiscordance> _bossMeters = new();
        private GameSession _session;
        private readonly Dictionary<Player, int> _damage = new();
        private readonly Dictionary<Player, int> _lastHealth = new();
        private readonly Dictionary<Player, int> _knockdowns = new();
        private readonly Dictionary<Player, int> _resRevActivation = new();
        [Tooltip("Most DMG, HP left, Knockdowns, Res-Rev activated.")]
        private readonly Dictionary<int, Player> _achievements = new();
        public string BattleOutcome { get; private set; }
        private float _startedAt = -1f;
        private float _endedAt = -1f;
        private int _bossPhase = 1;
        private int _startingPlayers = 1;
        private bool _defeatPending;
        private Func<IReadOnlyList<Player>, IEnumerator> _intro;
        private bool UsesLegacyDiscordance => discordance != null && _bossMeters.Count == 0;
        public int TargetFightTime = 120;

        public IReadOnlyList<Player> LivingPlayers => _session != null ? _session.LivingPlayers : Array.Empty<Player>();
        private IReadOnlyList<Player> Players => _session != null ? _session.Players : Array.Empty<Player>();

        /// <summary>Seconds since the fight started (0 before it starts), frozen when the encounter ends.</summary>
        public float FightTime => _startedAt < 0f ? 0f : (_endedAt >= 0f ? _endedAt - _startedAt : Time.time - _startedAt);
        internal GameManager FlowManager => gameManager;

        /// <summary>True once the fight has started: bosses act and can be hit, Discordance and the fight timer run.</summary>
        public bool IsFightStarted { get; private set; }

        /// <summary>
        /// Raised once per encounter when the fight starts. Before it, players can walk in and watch an intro
        /// while bosses stay dormant (no attacks, no damage, not targetable) and Discordance stays at 0.
        /// </summary>
        public event Action FightStarted;
        public DiscordanceTuning DiscordanceSettings => discordance;
        public float Discordance { get; private set; }
        public float DiscordanceMax => discordance != null ? discordance.max : 100f;

        /// <summary>0 below the first threshold, then 1, 2, 3... as each threshold is reached.</summary>
        public int DiscordanceLevel { get; private set; }

        /// <summary>The meter's new value, whenever it moves.</summary>
        public event Action<float> DiscordanceChanged;

        /// <summary>Previous level, new level. Fires going up and coming back down; treat the level as a state.</summary>
        public event Action<int, int> DiscordanceLevelChanged;

        internal bool ManagesBoss(IEncounterBoss boss) => gameManager && _bosses.Contains(boss);

        internal void SetIntro(Func<IReadOnlyList<Player>, IEnumerator> intro) => _intro = intro;

        internal BossHealth GetDebugDamageTarget()
        {
            if (!isActiveAndEnabled || !gameManager || gameManager.State != GameState.Encounter || _defeatPending)
                return null;

            foreach (var entry in _bosses)
            {
                if (entry is BaseBoss boss && boss && boss.isActiveAndEnabled
                    && boss.Health && boss.Health.isActiveAndEnabled && !boss.IsDefeated)
                    return boss.Health;
            }
            return null;
        }

        private void Awake()
        {
            _session = FindFirstObjectByType<GameSession>();
            if (resultMenu) resultMenu.SetActive(false);

            foreach (var behaviour in bosses)
            {
                if (behaviour is IEncounterBoss boss)
                {
                    _bosses.Add(boss);
                    if (behaviour.TryGetComponent(out BossDiscordance meter)) _bossMeters.Add(meter);
                }
                else if (behaviour != null) Debug.LogError($"{behaviour.name} does not implement {nameof(IEncounterBoss)}.", behaviour);
            }

            if (gameManager == null)
            {
                // test scenes: still place players, but run no fight (no win/loss, stats, Discordance or targets).
                Debug.LogWarning($"{nameof(EncounterManager)} has no {nameof(GameManager)}: players are placed, but the fight has no win/loss. Bosses target the session's players.", this);
                return;
            }

            if (discordance == null && _bossMeters.Count == 0)
                Debug.LogWarning($"{nameof(EncounterManager)} has no {nameof(DiscordanceTuning)}; the Discordance meter stays at 0.", this);
        }

        private void OnEnable()
        {
            if (gameManager == null) return;
            gameManager.StateChanged += HandleStateChanged;
            gameManager.EncounterEnding += CaptureResults;
            gameManager.ReadyChanged += RefreshReadyLabels;
            if (UsesLegacyDiscordance) ResonanceResolver.Activated += HandleResonance;
            // boss-owned meters: pass their value and level on through this encounter's events, so listeners
            // (the Discordance rise/drop sounds) work the same for every boss.
            foreach (var meter in _bossMeters)
            {
                if (!meter) continue;
                meter.ValueChanged += RelayBossMeterValue;
                meter.LevelChanged += RelayBossMeterLevel;
            }
            foreach (var boss in _bosses)
            {
                boss.Defeated += HandleBossDefeated;
                boss.Damaged += HandleBossDamaged;
                boss.PhaseChanged += HandleBossPhaseChanged;
            }
        }

        private void OnDisable()
        {
            if (gameManager == null) return;
            gameManager.StateChanged -= HandleStateChanged;
            gameManager.EncounterEnding -= CaptureResults;
            gameManager.ReadyChanged -= RefreshReadyLabels;
            ResonanceResolver.Activated -= HandleResonance;
            foreach (var meter in _bossMeters)
            {
                if (!meter) continue;
                meter.ValueChanged -= RelayBossMeterValue;
                meter.LevelChanged -= RelayBossMeterLevel;
                meter.StopEncounter();
            }
            foreach (var boss in _bosses)
            {
                boss.Defeated -= HandleBossDefeated;
                boss.Damaged -= HandleBossDamaged;
                boss.PhaseChanged -= HandleBossPhaseChanged;
            }
        }

        private void Start()
        {
            if (gameManager == null)
            {
                PlacePlayers();
                enabled = false;
                return;
            }

            var intro = _intro?.Invoke(Players);
            if (intro != null)
            {
                StartCoroutine(BeginAfterIntro(intro));
                return;
            }

            PlacePlayers();
            BeginFight();
        }

        private IEnumerator BeginAfterIntro(IEnumerator intro)
        {
            yield return intro;
            if (!isActiveAndEnabled) yield break;
            PlacePlayers(useSpawnPoints: false);
            BeginFight();
        }

        private void BeginFight()
        {
            foreach (var boss in _bosses) boss.SetTargets(LivingPlayers);
            gameManager.BeginEncounter();
            ResetDictionary();
        }

        private void Update()
        {
            if (gameManager.State != GameState.Encounter) return;

            // register a wipe as soon as everyone is down. results wait for the death poses.
            var players = 0;
            var downed = 0;
            var deathAnimationPlaying = false;
            var heartsLost = 0;
            var roster = Players;
            for (var i = 0; i < roster.Count; i++)
            {
                var player = roster[i];
                if (player == null) continue;
                players++;
                if (player.Health.IsDowned)
                {
                    _knockdowns[player] = _knockdowns[player] + 1;
                    downed++;
                }
                deathAnimationPlaying |= player.Health.LifeState == PlayerLifeState.Dying;

                if (!UsesLegacyDiscordance) continue;
                // a boss hit costs one heart, so every heart lost since last frame is one hit.
                var health = player.Health.CurrentHealth;
                if (_lastHealth.TryGetValue(player, out var last) && health < last) heartsLost += last - health;
                _lastHealth[player] = health;
            }

            if (UsesLegacyDiscordance && IsFightStarted)
                AddDiscordance(discordance.RateForPhase(_bossPhase) * Time.deltaTime + heartsLost * discordance.gainPerHit);

            if (!_defeatPending && players > 0 && downed == players)
            {
                _defeatPending = true;
                for (var i = 0; i < roster.Count; i++)
                    if (roster[i] != null) roster[i].Health.PreventRevival();
                foreach (var boss in _bosses)
                {
                    boss.SetTargets(Array.Empty<Player>());
                    boss.RequestEncounterCancellation();
                }
            }

            if (_defeatPending && !deathAnimationPlaying)
                gameManager.EndEncounter(victory: false);
        }

        private void PlacePlayers(bool useSpawnPoints = true)
        {
            if (Players.Count == 0)
            {
                Debug.LogWarning($"No players were carried over. Start from the {SceneNames.Lobby} scene to join and pick characters first.");
                return;
            }

            var spawnIndex = 0;
            foreach (var player in Players.Where(player => player != null).OrderBy(player => player.PlayerIndex))
            {
                if (useSpawnPoints && spawnPoints.Length > 0)
                {
                    var spawn = spawnPoints[spawnIndex % spawnPoints.Length];
                    var characterController = player.GetComponent<CharacterController>();
                    if (characterController) characterController.enabled = false;
                    player.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
                    if (characterController) characterController.enabled = true;
                }

                player.GetComponent<PlayerInput>().ActivateInput();
                player.enabled = true;
                spawnIndex++;
            }
        }

        private void HandleStateChanged(GameState previous, GameState next)
        {
            if (previous == GameState.Encounter && next != GameState.Encounter)
                foreach (var meter in _bossMeters)
                    if (meter) meter.StopEncounter();

            switch (next)
            {
                case GameState.Encounter:
                    // the encounter has begun, but the fight waits for StartFight (an intro, or start on load).
                    _defeatPending = false;
                    IsFightStarted = false;
                    foreach (var boss in _bosses) boss.SetTargets(LivingPlayers);
                    ResetDictionary();
                    _startedAt = -1f;
                    _endedAt = -1f;
                    if (startFightOnLoad) StartFight();
                    break;

                case GameState.Victory:
                case GameState.Defeat:
                    if (next == GameState.Victory)
                    {
                        FreezeBosses();
                        ClearEnemyObjects<BaseBossAttack>();
                        ClearEnemyObjects<BaseBossProjectile>();
                        ClearEnemyObjects<BaseTelegraphEffect>();
                    }
                    if (resultMenu) resultMenu.SetActive(true);
                    RefreshReadyLabels();
                    break;
            }
        }

        private void CaptureResults(bool victory)
        {
            _endedAt = Time.time;
            BattleOutcome = victory ? "VICTORY" : "DEFEAT";
            SetPlayerAchievements();
            if (_session == null || _session.Mode != GameMode.FullSet) return;

            var index = gameManager.Flow.RunIndex(gameObject.scene.name);
            if (index < 0) return;
            var bossName = _bosses.OfType<BaseBoss>().FirstOrDefault()?.DisplayName ?? gameManager.Flow.FullSetBossName(index);
            var health = HealthAwardRecipient;
            var resonance = ResonanceAwardRecipient;
            var participants = Players.Where(player => player != null).Select(player => new RunPlayerResult(player.PlayerIndex,
                player.Character, player == health, player == resonance)).ToArray();
            _session.RecordFullSetEncounter(new RunEncounterResult(index, bossName, victory, GetBattleScoreGrade(), FightTime, participants));
        }


        /// <summary>
        /// Starts the fight: bosses wake up, Discordance and the fight timer start, and <see cref="FightStarted"/>
        /// is raised. Called by an intro when it ends, or on load when Start Fight On Load is set. Once per encounter.
        /// </summary>
        public void StartFight()
        {
            if (IsFightStarted || gameManager == null || gameManager.State != GameState.Encounter) return;
            IsFightStarted = true;
            _startedAt = Time.time;
            foreach (var boss in _bosses) boss.StartEncounter();
            if (UsesLegacyDiscordance) StartDiscordance();
            foreach (var meter in _bossMeters)
                if (meter) meter.StartEncounter(_session);
            FightStarted?.Invoke();
        }

        private void HandleBossDefeated(IEncounterBoss _)
        {
            if (_defeatPending || gameManager.State != GameState.Encounter) return;
            foreach (var boss in _bosses)
                if (!boss.DeathPresentationComplete) return;
            gameManager.EndEncounter(victory: true);
        }

        private void HandleBossDamaged(HitInfo hit, float applied)
        {
            if (gameManager.State != GameState.Encounter || applied <= 0f || hit.Attacker == null) return;
            var player = hit.Attacker.GetComponentInParent<Player>();
            if (player == null) return;
            _damage.TryGetValue(player, out var total);
            _damage[player] = total + (int)applied;
        }

        private void HandleBossPhaseChanged(int phase) => _bossPhase = Mathf.Max(1, phase);

        private void HandleResonance(ResonanceActivation activation)
        {
            if (discordance == null || gameManager.State != GameState.Encounter) return;
            var scale = discordance.referencePlayers / (float)Mathf.Max(1, _startingPlayers);
            AddDiscordance(-discordance.reductionPerResonance * scale);
            _resRevActivation[activation.Resonator] += 1;
        }

        // every encounter starts the meter at 0, in the boss's current phase, with the team at fight start.
        private void StartDiscordance()
        {
            _bossPhase = 1;
            foreach (var boss in _bosses) _bossPhase = Mathf.Max(_bossPhase, boss.Phase);

            _lastHealth.Clear();
            _startingPlayers = 0;
            foreach (var player in Players)
            {
                if (player == null) continue;
                _startingPlayers++;
                _lastHealth[player] = player.Health.CurrentHealth;
            }

            SetDiscordance(0f);
            DiscordanceChanged?.Invoke(Discordance);
        }

        internal bool HasDiscordance => UsesLegacyDiscordance || _bossMeters.Count > 0;

        internal void ResetDiscordance()
        {
            if (UsesLegacyDiscordance) SetDiscordance(0f);
            foreach (var meter in _bossMeters)
                if (meter) meter.ResetMeter();
        }

        private void RelayBossMeterValue(float value)
        {
            Discordance = value;
            DiscordanceChanged?.Invoke(value);
        }

        private void RelayBossMeterLevel(int previous, int level)
        {
            DiscordanceLevel = level;
            DiscordanceLevelChanged?.Invoke(previous, level);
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

        private void FreezeBosses()
        {
            // victory is reported after the bosses' defeat presentation completes.
            foreach (var boss in bosses)
                if (boss != null) boss.enabled = false;
        }

        private void ClearEnemyObjects<T>() where T : MonoBehaviour
        {
            // Hide attacks now because Destroy waits until the end of the frame
            foreach (var instance in FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (instance == null || instance.gameObject.scene != gameObject.scene) continue;
                instance.CancelInvoke();
                instance.StopAllCoroutines();
                instance.gameObject.SetActive(false);
                Destroy(instance.gameObject);
            }
        }

        /* For Result Menu:
        */
        private void ResetDictionary()
        {
            foreach (Player player in Players)
            {
                _damage[player] = 0;
                _lastHealth[player] = 5;
                _knockdowns[player] = 0;
                _resRevActivation[player] = 0;
            }
        }
        public int GetPlayerTotalDMG(Player player)
        {
            return Mathf.RoundToInt(_damage.TryGetValue(player, out var damage) ? damage : 0f);
        }
        private void SetPlayerAchievements()
        {
            // Determine most dmg, need to fix this
            Player playerDMG = GetHighestStatPlayer(_damage);
            if (playerDMG != null)
            {
                _achievements[0] = playerDMG;
            }
            // Determine most hp left
            Player playerHP = GetHighestStatPlayer(_lastHealth);
            if (playerHP != null)
            {
                _achievements[1] = playerHP;
            }
            // Determine most knockdowns, need to fix this
            Player playerKD = GetHighestStatPlayer(_knockdowns);
            if (playerKD != null)
            {
                _achievements[2] = playerKD;
            }
            // Determine most res-rev activated
            Player playerRSRV = GetHighestStatPlayer(_resRevActivation);
            if (playerRSRV != null)
            {
                _achievements[3] = playerRSRV;
            }
        }
        private Player GetHighestStatPlayer(Dictionary<Player, int> dict)
        {
            if (dict.Count == 0) return null;
            int highest = dict.Values.Max();
            int count = 0;
            Player player = null;
            foreach (var keyValue in dict)
            {
                if (keyValue.Value == highest)
                {
                    count++;
                    player = keyValue.Key;
                }
                if (count > 1) return null;
            }
            return player;
        }
        public int GetPlayerAchievements(Player player)
        {
            foreach (var keyValue in _achievements)
            {
                if ( keyValue.Value == player)
                {
                    return keyValue.Key;
                }
            }
            return -1;
        }
        internal Player HealthAwardRecipient => _achievements.GetValueOrDefault(1);
        internal Player ResonanceAwardRecipient => _achievements.GetValueOrDefault(3);

        private int CalculateBattleScore()
        {
            float timeScore = (100 * Mathf.Min((TargetFightTime / FightTime), 1));
            float knockdownScore = (100 * (1 - UniqueKnockdown / Players.Count()) * Mathf.Pow(0.9f, (TotalKnockdown - UniqueKnockdown)));
            float healthScore = (100 * (TotalHealthLeft / 5 * Players.Count()));
            return (int)(0.5*timeScore + 0.1*knockdownScore + 0.4*healthScore);
        }
        private int UniqueKnockdown => _knockdowns.Values.Distinct().Count();
        private int TotalKnockdown => _knockdowns.Values.Sum();
        private int TotalHealthLeft => _lastHealth.Values.Sum();
        public string GetBattleScoreGrade()
        {
            if (BattleOutcome != "VICTORY")
            {
                return "F";
            }
            int rawScore = CalculateBattleScore();
            if (rawScore >= 90 && rawScore <= 100)
            {
                return "S";
            }
            else if (rawScore >= 75 && rawScore <= 89)
            {
                return "A";
            }
            else if (rawScore >= 60 && rawScore <= 74)
            {
                return "B";
            }
            return "C";
        }

        // the results screen's line says how to move on: ready presses after a defeat, the circle after a win.
        private void RefreshReadyLabels()
        {
            string text;
            if (gameManager.UsesResultReadyUp)
            {
                var action = gameManager.SelectedDefeatAction == DefeatAction.RetryEncounter ? "retry the encounter" : "return to the lobby";
                text = $"Press A / E to {action}  ({gameManager.ReadyCount}/{gameManager.PlayerCount} ready)";
            }
            else if (gameManager.State == GameState.Victory)
                text = "Everyone stand in the glowing circle to continue.";
            else return;
            if (resultMenu != null && resultMenu.TryGetComponent<ResultMenu>(out var view))
            {
                if (gameManager.UsesResultReadyUp) view.SetDefeatReadyCount(gameManager.ReadyCount, gameManager.PlayerCount);
                else view.SetContinueText(text);
            }
            foreach (var label in readyLabels) if (label) label.text = text;
        }
    }
}
