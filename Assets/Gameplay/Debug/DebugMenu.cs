namespace Game50033
{
    using System.Collections.Generic;
    using System.Text.RegularExpressions;
    using UnityEngine;
    using UnityEngine.InputSystem;
    using UnityEngine.SceneManagement;
    using UnityEngine.UIElements;

    [DefaultExecutionOrder(-1100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class DebugMenu : MonoBehaviour
    {
        [SerializeField] private StyleSheet styleSheet;
        [SerializeField] private DebugVisualizationTuning visualizationTuning;
        private GameSession _session;
        private UIDocument _document;
        private VisualElement _panel;
        private HitboxDebugOverlay _hitboxOverlay;
        private VisualElement _damageReadout;
        private readonly List<VisualElement> _damageRows = new();
        private float _nextDamageRefresh;
        private GameManager _gameManager;
        private EncounterManager _encounter;
        private VisualElement _encounterControls;
        private Label _encounterHint;
        private Button _restartEncounter;
        private Button _returnToLobby;
        private Button _playEnding;
        private Button _playBusRide;
        private const string FinaleScenePath = "Assets/Scenes/Boss3.unity";
        private Button _resetDiscordance, _previewResonance;
        private Slider _bossDiscordance;
        private int _shownDiscordancePercent = -1;
        private Button _damageBossButton;
        private Button _killBossButton;
        private Button _restoreBossButton;
        private Label _bossHealth;
        private Toggle _discordanceGain;
        private Button _healAll;
        private Button _reviveAll;
        private Toggle _allInvincible;
        private readonly List<Player> _players = new();
        private DropdownField _playerChoice;
        private Label _playerHealth;
        private VisualElement _playerActions;
        private Button _takeDamage;
        private Button _healPlayer;
        private Button _restorePlayer;
        private Button _downPlayer;
        private Button _revivePlayer;
        private Toggle _invincibility;
        private Toggle _noCooldowns;
        private Toggle _infiniteDodge;
        private DropdownField _damageMultiplier;
        private static readonly List<string> DamageOptions = new() { "1x", "2x", "5x", "10x", "100x" };
        private static readonly float[] DamageMultipliers = { 1f, 2f, 5f, 10f, 100f };
        private Player SelectedPlayer => _playerChoice.index >= 0 && _playerChoice.index < _players.Count
            ? _players[_playerChoice.index] : null;

        private static readonly (string Label, string ScenePath)[] TestEncounters =
        {
            ("Load Boss 1", "Assets/Scenes/TestScenes/BossOneScene.unity"),
            ("Load Boss 2 (Mafia)", "Assets/Scenes/TestScenes/MafiaTest.unity"),
            ("Load Boss 3", "Assets/Scenes/Boss3.unity")
        };
        private readonly Button[] _loadEncounter = new Button[TestEncounters.Length];

        private readonly List<BaseBoss> _bosses = new();
        private readonly List<GameObject> _attackPrefabs = new();
        private VisualElement _bossControls;
        private DropdownField _bossChoice;
        private DropdownField _attackChoice;
        private Button _phaseTwoButton;
        private Button _queueAttack;
        private Toggle _repeatAttack;
        private Label _queuedAttack;
        private Button _dashButton;
        private Label _dashHint;
        private bool _dashArmed;
        private bool _suppressDashClick;
        private Scene _bossScene;
        private int _shownAttackPhase;

        private BaseBoss SelectedBoss => _bossChoice.index >= 0 && _bossChoice.index < _bosses.Count
            ? _bosses[_bossChoice.index] : null;
        private GameObject SelectedAttack => _attackChoice.index >= 0 && _attackChoice.index < _attackPrefabs.Count
            ? _attackPrefabs[_attackChoice.index] : null;

        public bool IsOpen { get; private set; }

        public void Initialize(GameSession session)
        {
            _session = session;
            BuildPanel();
        }

        private void OnEnable()
        {
            if (_session != null) BuildPanel();
        }

        private void BuildPanel()
        {
            _document = GetComponent<UIDocument>();
            var root = _document.rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            if (styleSheet != null && !root.styleSheets.Contains(styleSheet)) root.styleSheets.Add(styleSheet);
            if (visualizationTuning == null) Debug.LogError("DebugMenu requires a DebugVisualizationTuning asset.", this);
            _hitboxOverlay = new HitboxDebugOverlay(_session.Debug, visualizationTuning, _session.Players);
            root.Add(_hitboxOverlay);
            _panel = new VisualElement { name = "debug-panel", pickingMode = PickingMode.Position };
            _panel.AddToClassList("debug-panel");

            _panel.RegisterCallback<AttachToPanelEvent>(evt =>
            {
                var panelRoot = evt.destinationPanel.visualTree;
                panelRoot.RegisterCallback<KeyDownEvent>(BlockMenuKeyboardInput, TrickleDown.TrickleDown);
                panelRoot.RegisterCallback<KeyUpEvent>(BlockMenuKeyboardInput, TrickleDown.TrickleDown);
                panelRoot.RegisterCallback<NavigationMoveEvent>(BlockMenuNavigation, TrickleDown.TrickleDown);
                panelRoot.RegisterCallback<NavigationSubmitEvent>(BlockMenuNavigation, TrickleDown.TrickleDown);
                panelRoot.RegisterCallback<NavigationCancelEvent>(BlockMenuNavigation, TrickleDown.TrickleDown);
            });
            _panel.RegisterCallback<DetachFromPanelEvent>(evt =>
            {
                var panelRoot = evt.originPanel.visualTree;
                panelRoot.UnregisterCallback<KeyDownEvent>(BlockMenuKeyboardInput, TrickleDown.TrickleDown);
                panelRoot.UnregisterCallback<KeyUpEvent>(BlockMenuKeyboardInput, TrickleDown.TrickleDown);
                panelRoot.UnregisterCallback<NavigationMoveEvent>(BlockMenuNavigation, TrickleDown.TrickleDown);
                panelRoot.UnregisterCallback<NavigationSubmitEvent>(BlockMenuNavigation, TrickleDown.TrickleDown);
                panelRoot.UnregisterCallback<NavigationCancelEvent>(BlockMenuNavigation, TrickleDown.TrickleDown);
            });
            root.Add(_panel);

            root.RegisterCallback<GeometryChangedEvent>(evt =>
                _panel.style.maxHeight = Mathf.Max(120f, evt.newRect.height - 24f));
            var content = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Auto
            };
            content.AddToClassList("debug-scroll");
            _panel.Add(content);
            _bossScene = default;
            _players.Clear();
            var title = new Label("Debug / Cheats");
            title.AddToClassList("debug-title");
            content.Add(title);
            var hint = new Label("F1 to close · game keeps running");
            hint.AddToClassList("debug-hint");
            content.Add(hint);
            _encounterControls = new Foldout { text = "Encounter Testing", value = true };
            _encounterControls.AddToClassList("debug-foldout");
            content.Add(_encounterControls);
            _encounterHint = new Label { name = "encounter-testing-hint" };
            _encounterHint.AddToClassList("debug-hint");
            _encounterControls.Add(_encounterHint);
            for (var i = 0; i < TestEncounters.Length; i++)
            {
                var (label, path) = TestEncounters[i];
                _loadEncounter[i] = new Button(() => _gameManager?.LoadDebugEncounter(path))
                { name = $"load-boss-{i + 1}", text = label, focusable = false };
                _encounterControls.Add(_loadEncounter[i]);
            }

            var navigation = new VisualElement();
            navigation.AddToClassList("debug-navigation");
            _restartEncounter = new Button(() => _gameManager?.RestartDebugEncounter())
            { name = "restart-encounter", text = "Restart current encounter", focusable = false };
            _returnToLobby = new Button(() => _gameManager?.ReturnToLobby())
            { name = "return-to-lobby", text = "Return to lobby", focusable = false };
            navigation.Add(_restartEncounter);
            navigation.Add(_returnToLobby);
            _encounterControls.Add(navigation);
            _playEnding = new Button(() => _gameManager?.DebugPlayEnding(FinaleScenePath))
            { name = "play-ending", text = "Play ending (wins Boss 3)", focusable = false };
            _encounterControls.Add(_playEnding);
            _playBusRide = new Button(() => _gameManager?.DebugLoseWithRide())
            { name = "lose-with-ride", text = "Lose fight (bus ride)", focusable = false };
            _encounterControls.Add(_playBusRide);

            _discordanceGain = new Toggle("Disable Discordance increase")
            { name = "disable-discordance-increase", focusable = false };
            _discordanceGain.RegisterValueChangedCallback(evt => _session.Debug.DisableDiscordanceIncrease = evt.newValue);
            _encounterControls.Add(_discordanceGain);
            _bossDiscordance = new Slider("Boss Discordance", 0f, 100f)
            { name = "boss-discordance", focusable = false };
            _bossDiscordance.SetEnabled(false);
            _bossDiscordance.RegisterValueChangedCallback(evt =>
            {
                var boss = SelectedBoss;
                if (!GameManager.IsSceneLoading && boss && boss.TryGetComponent(out BossDiscordance meter))
                    meter.SetDebugValue(meter.Maximum * (evt.newValue / 100f));
            });
            _encounterControls.Add(_bossDiscordance);
            _resetDiscordance = new Button(() => _encounter?.ResetDiscordance())
            { name = "reset-discordance", text = "Reset Discordance", focusable = false };
            _encounterControls.Add(_resetDiscordance);
            _previewResonance = new Button(PreviewResonance)
            { name = "preview-resonance", text = "Preview RES comet from boss", focusable = false };
            _previewResonance.SetEnabled(false);
            _encounterControls.Add(_previewResonance);


            // all things global
            var global = new Foldout { text = "Global", value = true };
            global.AddToClassList("debug-foldout");

            _healAll = new Button(() => _session.Debug.HealToFull())
            { name = "heal-to-full", text = "Heal all living players", focusable = false };

            _reviveAll = new Button(() => _session.Debug.ReviveAll())
            { text = "Revive all players", focusable = false };
            global.Add(_healAll);
            global.Add(_reviveAll);

            _allInvincible = new Toggle("All players invincible") { name = "all-invincible", focusable = false };

            _allInvincible.RegisterValueChangedCallback(evt =>
            {
                foreach (var player in _session.Players)
                    if (player != null) _session.Debug.ForPlayer(player).Invincibility = evt.newValue;
            });
            global.Add(_allInvincible);
            var globalDamage = new SliderInt("Default player damage (×)", 1, DebugState.MaxPlayerDamageMultiplier)
            {
                name = "player-damage-multiplier",
                focusable = false,
                showInputField = true,
                tooltip = "Applies to players without an individual damage override."
            };
            globalDamage.SetValueWithoutNotify(_session.Debug.PlayerDamageMultiplier);
            globalDamage.RegisterValueChangedCallback(evt => _session.Debug.PlayerDamageMultiplier = evt.newValue);
            global.Add(globalDamage);
            var trackDamage = new Toggle("Track player damage")
            {
                name = "track-player-damage",
                focusable = false,
                tooltip = "Show total damage, average DPS and the REV/RES share for each player."
            };
            trackDamage.SetValueWithoutNotify(_session.Debug.IsDamageTracking);
            trackDamage.RegisterValueChangedCallback(evt =>
            {
                _session.Debug.SetDamageTracking(evt.newValue);
                _nextDamageRefresh = 0f;
                RefreshDamageReadout();
            });
            global.Add(trackDamage);
            _damageRows.Clear();
            _damageReadout = new VisualElement { name = "debug-damage-readout", pickingMode = PickingMode.Ignore };
            _damageReadout.AddToClassList("debug-damage-readout");
            var heading = DamageRow("Player", "Damage", "Avg DPS", "REV/RES");
            heading.AddToClassList("debug-damage-heading");
            _damageReadout.Add(heading);
            root.Add(_damageReadout);
            _nextDamageRefresh = 0f;
            RefreshDamageReadout();
            global.Add(new Button(() =>
            {
                _session.Debug.ResetModifiers();
                globalDamage.SetValueWithoutNotify(_session.Debug.PlayerDamageMultiplier);
                _dashArmed = false;
                foreach (var boss in _bosses)
                {
                    if (boss == null || boss.Attacks == null) continue;
                    boss.Attacks.ClearDebugOverrides();
                }
                RefreshAttackPicker();
            })
            { text = "Reset all debug modifiers", focusable = false });
            content.Add(global);

            // all things players
            var playerControls = new Foldout { text = "Player", value = false };
            playerControls.AddToClassList("debug-foldout");
            content.Add(playerControls);
            _playerChoice = new DropdownField("Player") { name = "debug-player-choice" };
            playerControls.Add(_playerChoice);
            _playerHealth = new Label();
            _playerHealth.AddToClassList("debug-hint");
            playerControls.Add(_playerHealth);
            _playerActions = new VisualElement();
            playerControls.Add(_playerActions);
            _takeDamage = new Button(() => SelectedPlayer?.Health.TakeDebugDamage(1))
            { text = "Take 1 damage", focusable = false };
            _healPlayer = new Button(() => SelectedPlayer?.Health.Heal(1))
            { text = "Heal 1 heart", focusable = false };
            _restorePlayer = new Button(() =>
            {
                var health = SelectedPlayer?.Health;
                if (health != null) health.Heal(health.MaxHealth);
            })
            { text = "Restore full health", focusable = false };
            _downPlayer = new Button(() =>
            {
                var health = SelectedPlayer?.Health;
                if (health != null) health.TakeDebugDamage(health.CurrentHealth);
            })
            { text = "Force down", focusable = false };
            _revivePlayer = new Button(() => SelectedPlayer?.Health.DebugRevive())
            { text = "Revive now", focusable = false };
            _playerActions.Add(_takeDamage);
            _playerActions.Add(_healPlayer);
            _playerActions.Add(_restorePlayer);
            _playerActions.Add(_downPlayer);
            _playerActions.Add(_revivePlayer);
            _invincibility = new Toggle("Invulnerability") { focusable = false };
            _invincibility.RegisterValueChangedCallback(evt =>
            {
                if (SelectedPlayer != null) _session.Debug.ForPlayer(SelectedPlayer).Invincibility = evt.newValue;
            });
            _playerActions.Add(_invincibility);
            _noCooldowns = new Toggle("No ability cooldowns") { focusable = false };
            _noCooldowns.RegisterValueChangedCallback(evt =>
            {
                var player = SelectedPlayer;
                if (player != null) _session.Debug.ForPlayer(player).SetNoCooldowns(player, evt.newValue);
            });
            _playerActions.Add(_noCooldowns);
            _infiniteDodge = new Toggle("Infinite dodge") { focusable = false };
            _infiniteDodge.RegisterValueChangedCallback(evt =>
            {
                if (SelectedPlayer != null) _session.Debug.ForPlayer(SelectedPlayer).InfiniteDodge = evt.newValue;
            });
            _playerActions.Add(_infiniteDodge);
            _playerActions.Add(new Button(() => SelectedPlayer?.Abilities?.ClearCooldowns())
            { text = "Reset ability cooldowns", focusable = false });
            _damageMultiplier = new DropdownField("Damage", DamageOptions, 0);
            _damageMultiplier.RegisterValueChangedCallback(_ =>
            {
                if (SelectedPlayer != null && _damageMultiplier.index >= 0)
                    _session.Debug.ForPlayer(SelectedPlayer).DamageMultiplier = DamageMultipliers[_damageMultiplier.index];
            });
            _playerActions.Add(_damageMultiplier);

            _bossControls = new Foldout { name = "debug-boss-controls", text = "Boss", value = false };
            _bossControls.AddToClassList("debug-foldout");
            _bossControls.style.display = DisplayStyle.None;

            _bossChoice = new DropdownField("Boss") { name = "debug-boss-choice" };
            _bossChoice.RegisterValueChangedCallback(_ => RefreshAttackPicker());
            _bossControls.Add(_bossChoice);
            _bossHealth = new Label();
            _bossHealth.AddToClassList("debug-hint");
            _bossControls.Add(_bossHealth);
            _damageBossButton = new Button(() => SelectedBoss?.Health.TakeDebugDamage())
            { name = "damage-boss", text = "Halve current HP", focusable = false };
            _bossControls.Add(_damageBossButton);
            _killBossButton = new Button(() => SelectedBoss?.Health.DebugKill())
            { text = "Kill boss", focusable = false };
            _bossControls.Add(_killBossButton);
            _restoreBossButton = new Button(() => SelectedBoss?.Health.DebugRestoreHealth())
            {
                text = "Restore boss HP",
                focusable = false,
                tooltip = "Keep the current phase and any queued phase transition"
            };
            _bossControls.Add(_restoreBossButton);
            _phaseTwoButton = new Button(() => SelectedBoss?.DebugEnterPhaseTwo())
            {
                name = "enter-boss-phase-two",
                text = "Enter Phase 2",
                focusable = false,
                tooltip = "Lower HP and transition after the current cast and recovery"
            };
            _bossControls.Add(_phaseTwoButton);
            _attackChoice = new DropdownField("Attack") { name = "debug-attack-choice" };
            _attackChoice.RegisterValueChangedCallback(_ =>
            {
                var boss = SelectedBoss;
                if (boss != null && _repeatAttack.value) boss.Attacks.SetDebugRepeat(SelectedAttack);
            });
            _bossControls.Add(_attackChoice);
            _queueAttack = new Button(() =>
            {
                var boss = SelectedBoss;
                if (boss != null) boss.Attacks.QueueDebugAttack(SelectedAttack);
            })
            {
                name = "queue-boss-attack",
                text = "Queue next",
                focusable = false,
                tooltip = "Use this attack at the next legal cast after the current cast recovery and cooldown"
            };
            _bossControls.Add(_queueAttack);
            _repeatAttack = new Toggle("Repeat selected") { name = "repeat-boss-attack", focusable = false };
            _repeatAttack.RegisterValueChangedCallback(evt =>
            {
                var boss = SelectedBoss;
                if (boss != null) boss.Attacks.SetDebugRepeat(evt.newValue ? SelectedAttack : null);
            });
            _bossControls.Add(_repeatAttack);
            _queuedAttack = new Label { name = "queued-boss-attack" };
            _queuedAttack.AddToClassList("debug-hint");
            _bossControls.Add(_queuedAttack);
            _dashButton = new Button(() =>
            {
                _dashArmed = !_dashArmed;
                if (_dashArmed) _dashHint.text = "Click the arena to dash.";
            })
            { name = "test-boss3-dash", text = "Test Boss 3 Dash", focusable = false };
            _bossControls.Add(_dashButton);
            _dashHint = new Label { name = "test-boss3-dash-hint" };
            _dashHint.AddToClassList("debug-hint");
            _dashHint.style.display = DisplayStyle.None;
            _bossControls.Add(_dashHint);
            content.Add(_bossControls);

            var hud = new Foldout { text = "Combat HUD", value = false };
            hud.AddToClassList("debug-foldout");
            content.Add(hud);

            var dashPosition = new Toggle("Dash meters beside character") { focusable = false };
            dashPosition.SetValueWithoutNotify(_session.Debug.DashMetersBesideCharacter);
            dashPosition.RegisterValueChangedCallback(evt => _session.Debug.DashMetersBesideCharacter = evt.newValue);
            hud.Add(dashPosition);

            var resourcePosition = new Toggle("Flow / Pressure beside character") { focusable = false };
            resourcePosition.SetValueWithoutNotify(_session.Debug.ResourceMeterBesideCharacter);
            resourcePosition.RegisterValueChangedCallback(evt => _session.Debug.ResourceMeterBesideCharacter = evt.newValue);
            hud.Add(resourcePosition);

            var visualizations = new Foldout { text = "Visualizations", value = false };
            visualizations.AddToClassList("debug-foldout");
            content.Add(visualizations);
            var invisibleWalls = new Toggle("Invisible walls") { name = "invisible-walls", focusable = false };
            invisibleWalls.SetValueWithoutNotify(_session.Debug.ShowInvisibleWalls);
            invisibleWalls.RegisterValueChangedCallback(evt => _session.Debug.ShowInvisibleWalls = evt.newValue);
            visualizations.Add(invisibleWalls);

            var showHitboxes = new Toggle("Show hitboxes") { name = "show-hitboxes", focusable = false };
            showHitboxes.SetEnabled(visualizationTuning != null);
            showHitboxes.SetValueWithoutNotify(_session.Debug.ShowHitboxes);
            showHitboxes.RegisterValueChangedCallback(evt => _session.Debug.ShowHitboxes = evt.newValue);
            visualizations.Add(showHitboxes);
            var playerHurtboxes = new Toggle("Player hurtboxes")
            {
                name = "player-hurtboxes",
                focusable = false,
                tooltip = "Shows damage-receiving players hidden while downed or invulnerable (including Invincibility)"
            };
            playerHurtboxes.SetValueWithoutNotify(_session.Debug.ShowPlayerHurtboxes);
            playerHurtboxes.RegisterValueChangedCallback(evt => _session.Debug.ShowPlayerHurtboxes = evt.newValue);
            visualizations.Add(playerHurtboxes);
            var enemyHurtboxes = new Toggle("Enemy / dummy hurtboxes") { name = "enemy-hurtboxes", focusable = false };
            enemyHurtboxes.SetValueWithoutNotify(_session.Debug.ShowEnemyHurtboxes);
            enemyHurtboxes.RegisterValueChangedCallback(evt => _session.Debug.ShowEnemyHurtboxes = evt.newValue);
            visualizations.Add(enemyHurtboxes);
            var playerAttacks = new Toggle("Player attacks") { name = "player-attacks", focusable = false };
            playerAttacks.SetValueWithoutNotify(_session.Debug.ShowPlayerAttacks);
            playerAttacks.RegisterValueChangedCallback(evt => _session.Debug.ShowPlayerAttacks = evt.newValue);
            visualizations.Add(playerAttacks);
            var bossAttacks = new Toggle("Boss attacks") { name = "boss-attacks", focusable = false };
            bossAttacks.SetValueWithoutNotify(_session.Debug.ShowBossAttacks);
            bossAttacks.RegisterValueChangedCallback(evt => _session.Debug.ShowBossAttacks = evt.newValue);
            visualizations.Add(bossAttacks);
            var reverberationAreas = new Toggle("REV/RES areas") { name = "reverberation-areas", focusable = false };
            reverberationAreas.SetValueWithoutNotify(_session.Debug.ShowReverberationAreas);
            reverberationAreas.RegisterValueChangedCallback(evt => _session.Debug.ShowReverberationAreas = evt.newValue);
            visualizations.Add(reverberationAreas);
            var specialZones = new Toggle("Special zones") { name = "special-zones", focusable = false };
            specialZones.SetValueWithoutNotify(_session.Debug.ShowSpecialZones);
            specialZones.RegisterValueChangedCallback(evt => _session.Debug.ShowSpecialZones = evt.newValue);
            visualizations.Add(specialZones);
            var snapshotHint = new Label("Dashed areas show past impacts, not active damage.");
            snapshotHint.AddToClassList("debug-hint");
            snapshotHint.style.whiteSpace = WhiteSpace.Normal;
            visualizations.Add(snapshotHint);
            _panel.style.display = IsOpen ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static void BlockMenuNavigation(EventBase evt) => evt.StopImmediatePropagation();

        private static void BlockMenuKeyboardInput(EventBase evt)
        {
            if (evt.target is VisualElement target &&
                target.GetFirstAncestorOfType<SliderInt>()?.name == "player-damage-multiplier") return;
            evt.StopImmediatePropagation();
        }

        private void RefreshBossPicker()
        {
            var previous = SelectedBoss;
            _dashArmed = false;
            _bossScene = SceneManager.GetActiveScene();
            _gameManager = FindFirstObjectByType<GameManager>();
            _encounter = FindFirstObjectByType<EncounterManager>();
            _bosses.Clear();
            var names = new List<string>();
            foreach (var boss in FindObjectsByType<BaseBoss>(FindObjectsSortMode.InstanceID))
            {
                if (boss.gameObject.scene != _bossScene || !boss.isActiveAndEnabled || boss.IsDefeated
                    || boss.Attacks == null || !boss.Attacks.isActiveAndEnabled) continue;
                _bosses.Add(boss);
                names.Add($"{_bosses.Count}. {boss.DisplayName}");
            }
            _bossChoice.choices = names;
            _bossChoice.style.display = _bosses.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            var index = _bosses.IndexOf(previous);
            _bossChoice.index = _bosses.Count == 0 ? -1 : Mathf.Max(0, index);
            _bossControls.style.display = _bosses.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            RefreshAttackPicker();
        }

        private void RefreshAttackPicker()
        {
            var previous = SelectedAttack;
            var boss = SelectedBoss;
            var attacks = boss != null ? boss.Attacks : null;
            _shownAttackPhase = attacks != null ? attacks.CurrentPhase : 0;
            _attackPrefabs.Clear();
            var labels = new List<string>();
            if (attacks != null)
            {
                foreach (var entry in attacks.DebugAttackOptions)
                {
                    if (entry.attack == null || entry.count <= 0 || _attackPrefabs.Contains(entry.attack)) continue;
                    _attackPrefabs.Add(entry.attack);
                    var label = AttackLabel(entry.attack);
                    labels.Add(labels.Contains(label) ? $"{label} ({labels.Count + 1})" : label);
                }
            }

            _attackChoice.choices = labels;
            var selected = attacks == null ? null : attacks.DebugRepeatedAttack ?? attacks.DebugQueuedAttack ?? previous;
            var index = _attackPrefabs.IndexOf(selected);
            // changing bosses or phase must not edit a repeat request as a dropdown side effect
            _attackChoice.SetValueWithoutNotify(labels.Count == 0 ? string.Empty : labels[Mathf.Max(0, index)]);
            _repeatAttack.SetValueWithoutNotify(attacks != null && attacks.DebugRepeatedAttack != null);
            _attackChoice.SetEnabled(labels.Count > 0);
            _queueAttack.SetEnabled(labels.Count > 0);
            _repeatAttack.SetEnabled(labels.Count > 0);
        }

        private static string AttackLabel(GameObject prefab) =>
            Regex.Replace(prefab.name.Replace('_', ' '), "(?<=[a-z0-9])(?=[A-Z])", " ");

        private void RefreshPlayerControls()
        {
            var selected = SelectedPlayer;
            var canHealAll = false;
            var canReviveAll = false;
            var roster = new List<Player>();
            foreach (var player in _session.Players)
            {
                if (player == null) continue;

                roster.Add(player);
                var playerHealth = player.Health;

                if (playerHealth == null || !playerHealth.isActiveAndEnabled) continue;

                canHealAll |= !playerHealth.IsDowned && playerHealth.CurrentHealth < playerHealth.MaxHealth;
                canReviveAll |= playerHealth.IsDowned && !playerHealth.RevivalPrevented;
            }

            var everyoneInvincible = roster.Count > 0;

            foreach (var player in roster) everyoneInvincible &= _session.Debug.ForPlayer(player).Invincibility;
            _allInvincible.SetValueWithoutNotify(everyoneInvincible);
            _healAll.SetEnabled(canHealAll && !GameManager.IsSceneLoading);
            _reviveAll.SetEnabled(canReviveAll && !GameManager.IsSceneLoading);
            roster.Sort((a, b) => a.PlayerIndex.CompareTo(b.PlayerIndex));

            var labels = new List<string>();

            foreach (var player in roster)
                labels.Add($"P{player.PlayerIndex + 1} · {(player.Character != null ? player.Character.DisplayName : player.name)}");

            var changed = roster.Count != _players.Count;

            for (var i = 0; !changed && i < roster.Count; i++)
                changed = roster[i] != _players[i] || labels[i] != _playerChoice.choices[i];

            if (changed)
            {
                _players.Clear();
                _players.AddRange(roster);
                _playerChoice.choices = labels;
                var index = _players.IndexOf(selected);
                _playerChoice.SetValueWithoutNotify(labels.Count == 0 ? string.Empty : labels[Mathf.Max(0, index)]);
            }

            var target = SelectedPlayer;
            var health = target != null ? target.Health : null;
            var available = health != null && health.isActiveAndEnabled && target.isActiveAndEnabled
                && !GameManager.IsSceneLoading;
            _playerChoice.SetEnabled(_players.Count > 0);
            _playerActions.SetEnabled(available);
            _playerHealth.text = health != null
                ? $"HP {health.CurrentHealth}/{health.MaxHealth} · {health.LifeState}"
                    + (health.RevivalPrevented ? " · Revival blocked by encounter" : string.Empty)
                : "No joined player";

            _takeDamage.SetEnabled(available && !health.IsDowned);
            _downPlayer.SetEnabled(available && !health.IsDowned);
            _healPlayer.SetEnabled(available && !health.IsDowned && health.CurrentHealth < health.MaxHealth);
            _restorePlayer.SetEnabled(available && !health.IsDowned && health.CurrentHealth < health.MaxHealth);
            _revivePlayer.SetEnabled(available && health.IsDowned && !health.RevivalPrevented);

            if (target == null) return;

            var modifiers = _session.Debug.ForPlayer(target);
            _invincibility.SetValueWithoutNotify(modifiers.Invincibility);
            _noCooldowns.SetValueWithoutNotify(modifiers.NoCooldowns);
            _infiniteDodge.SetValueWithoutNotify(modifiers.InfiniteDodge);

            var damageIndex = System.Array.IndexOf(DamageMultipliers, modifiers.DamageMultiplier);

            _damageMultiplier.SetValueWithoutNotify(DamageOptions[Mathf.Max(0, damageIndex)]);
        }

        private static VisualElement DamageRow(string player, string total, string dps, string resonance)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("debug-damage-row");
            row.Add(new Label(player) { pickingMode = PickingMode.Ignore });
            row.Add(new Label(total) { pickingMode = PickingMode.Ignore });
            row.Add(new Label(dps) { pickingMode = PickingMode.Ignore });
            row.Add(new Label(resonance) { pickingMode = PickingMode.Ignore });
            return row;
        }

        private void RefreshDamageReadout()
        {
            var debug = _session.Debug;
            var show = debug.IsDamageTracking && !GameManager.IsSceneLoading && _session.Players.Count > 0;
            _damageReadout.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show || Time.unscaledTime < _nextDamageRefresh) return;
            _nextDamageRefresh = Time.unscaledTime + .15f;
            // Read the clock first so crossing a scene boundary always clears rows before rendering them.
            float seconds = debug.DamageTrackingSeconds;
            int rowIndex = 0;
            foreach (var player in _session.Players)
            {
                if (player == null) continue;
                if (rowIndex == _damageRows.Count)
                {
                    var newRow = DamageRow(string.Empty, string.Empty, string.Empty, string.Empty);
                    _damageRows.Add(newRow);
                    _damageReadout.Add(newRow);
                }

                var row = _damageRows[rowIndex++];
                row.style.display = DisplayStyle.Flex;
                var (total, resonance) = debug.DamageTotalsFor(player);
                var name = player.Character != null ? player.Character.DisplayName : string.Empty;
                ((Label)row[0]).text = $"P{player.PlayerIndex + 1} {name}";
                ((Label)row[0]).style.color = player.CharacterTint;
                ((Label)row[1]).text = total.ToString("0.#");
                ((Label)row[2]).text = seconds > 0f ? (total / seconds).ToString("0.#") : "—";
                ((Label)row[3]).text = resonance.ToString("0.#");
            }
            for (int i = rowIndex; i < _damageRows.Count; i++) _damageRows[i].style.display = DisplayStyle.None;
        }

        private void LateUpdate()
        {
            if (_session == null || _hitboxOverlay == null) return;
            if (_damageReadout != null) RefreshDamageReadout();
            if (visualizationTuning != null) _session.Debug.ExpireAttackSnapshots(visualizationTuning.snapshotDuration);
            var show = visualizationTuning != null && (_session.Debug.ShowInvisibleWalls || _session.Debug.ShowHitboxes
                && (_session.Debug.ShowPlayerHurtboxes || _session.Debug.ShowEnemyHurtboxes
                    || _session.Debug.ShowPlayerAttacks || _session.Debug.ShowBossAttacks
                    || _session.Debug.ShowSpecialZones || _session.Debug.ShowReverberationAreas));
            _hitboxOverlay.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show) _hitboxOverlay.MarkDirtyRepaint();
        }

        private void PreviewResonance()
        {
            var boss = SelectedBoss;
            if (!boss || boss.IsDefeated || GameManager.IsSceneLoading) return;
            foreach (var hud in FindObjectsByType<BossEncounterHUD>(FindObjectsSortMode.None))
                if (hud.TryPreviewResonance(boss)) break;
        }

        private void RefreshDiscordanceSlider(BaseBoss boss)
        {
            var meter = boss ? boss.GetComponent<BossDiscordance>() : null;
            var active = meter && meter.IsActive && meter.Maximum > 0f;
            _bossDiscordance.SetEnabled(active);
            _previewResonance.SetEnabled(active);
            var value = active ? 100f * (meter.Value / meter.Maximum) : 0f;
            _bossDiscordance.SetValueWithoutNotify(value);
            var percent = active ? Mathf.FloorToInt(value) : -1;
            if (_shownDiscordancePercent == percent) return;
            _shownDiscordancePercent = percent;
            _bossDiscordance.label = active ? $"Boss Discordance ({percent}%)" : "Boss Discordance";
        }

        private void Update()
        {
            if (_session == null || _panel == null) return;
            var openedThisFrame = false;
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
            {
                IsOpen = !IsOpen;
                openedThisFrame = IsOpen;
                _panel.style.display = IsOpen ? DisplayStyle.Flex : DisplayStyle.None;
                if (!IsOpen) _dashArmed = false;
            }

            if (IsOpen)
            {
                var boss = SelectedBoss;
                if (openedThisFrame || SceneManager.GetActiveScene() != _bossScene || _bossChoice.index >= 0
                    && (boss == null || !boss.isActiveAndEnabled || boss.IsDefeated || !boss.Attacks || !boss.Attacks.isActiveAndEnabled))
                {
                    RefreshBossPicker();
                    boss = SelectedBoss;
                }
                var showEncounterControls = _gameManager && (_gameManager.State == GameState.Lobby || _gameManager.IsEncounterScene);
                _encounterControls.style.display = showEncounterControls ? DisplayStyle.Flex : DisplayStyle.None;
                if (showEncounterControls)
                {
                    var loadBlock = _gameManager.DebugEncounterLoadBlock;
                    _encounterHint.text = loadBlock ?? string.Empty;
                    _encounterHint.style.display = loadBlock != null ? DisplayStyle.Flex : DisplayStyle.None;
                    for (var i = 0; i < _loadEncounter.Length; i++)
                        _loadEncounter[i].SetEnabled(loadBlock == null &&
                            Application.CanStreamedLevelBeLoaded(TestEncounters[i].ScenePath));
                    _restartEncounter.SetEnabled(loadBlock == null && _gameManager.IsEncounterScene &&
                        Application.CanStreamedLevelBeLoaded(_bossScene.path));
                    _returnToLobby.SetEnabled(_gameManager.CanUseEncounterTesting && _gameManager.IsEncounterScene);
                    _playEnding.SetEnabled(_gameManager.CanDebugPlayEnding
                        || loadBlock == null && Application.CanStreamedLevelBeLoaded(FinaleScenePath));
                    // players can't go down during a boss intro, so the wipe waits for the fight.
                    _playBusRide.SetEnabled(_gameManager.CanDebugLoseWithRide && _encounter && _encounter.IsFightStarted);
                    _resetDiscordance.SetEnabled(_encounter && _encounter.HasDiscordance && _gameManager.IsEncounterScene
                        && _gameManager.CanUseEncounterTesting);
                }

                RefreshPlayerControls();

                _discordanceGain.SetValueWithoutNotify(_session.Debug.DisableDiscordanceIncrease);

                var bossAvailable = boss != null && boss.Health != null && !boss.IsDefeated && !GameManager.IsSceneLoading;
                RefreshDiscordanceSlider(bossAvailable ? boss : null);

                _damageBossButton.SetEnabled(bossAvailable);
                _killBossButton.SetEnabled(bossAvailable);
                _restoreBossButton.SetEnabled(bossAvailable && boss.Health.CurrentHealth < boss.Health.MaxHealth);

                _bossHealth.text = bossAvailable ? $"{boss.DisplayName} · Phase {boss.Phase}/{boss.BossTotalPhases} · HP {boss.Health.CurrentHealth:0.##}/{boss.Health.MaxHealth:0.##}" : string.Empty;
                if (boss != null)
                {
                    if (boss.Attacks.CurrentPhase != _shownAttackPhase) RefreshAttackPicker();
                    var queued = boss.Attacks.DebugQueuedAttack;
                    var phase = $"Phase {boss.Phase}";
                    var status = queued == null ? phase : $"{phase} · Queued: {AttackLabel(queued)}";
                    if (_queuedAttack.text != status) _queuedAttack.text = status;
                }
                _phaseTwoButton.style.display = boss != null && boss.BossTotalPhases > 1 ? DisplayStyle.Flex : DisplayStyle.None;
                _phaseTwoButton.SetEnabled(boss != null && boss.CanDebugEnterPhaseTwo);

                var dash = (boss as Boss3Controller)?.Movement as Boss3Movement;
                if (!dash) _dashArmed = false;
                _dashButton.style.display = dash ? DisplayStyle.Flex : DisplayStyle.None;
                _dashButton.text = _dashArmed ? "Cancel dash test" : "Test Boss 3 Dash";
                _dashButton.SetEnabled(dash && (_dashArmed || dash.CanDash));
                _dashHint.style.display = _dashArmed ? DisplayStyle.Flex : DisplayStyle.None;
            }

            // block mouse combat before player input routing
            var blockMouse = false;
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.isPressed) _suppressDashClick = false;
            if (IsOpen && mouse != null && _panel.panel != null)
            {
                var mousePosition = mouse.position.ReadValue();
                var screenPoint = mousePosition;
                screenPoint.y = Screen.height - screenPoint.y;
                var panelPoint = RuntimePanelUtils.ScreenToPanel(_panel.panel, screenPoint);
                blockMouse = openedThisFrame || _panel.worldBound.Contains(panelPoint);
                if (_dashArmed && !blockMouse && mouse.leftButton.wasPressedThisFrame)
                {
                    _suppressDashClick = true;
                    var boss = SelectedBoss as Boss3Controller;
                    var camera = Camera.main;
                    if (boss && boss.HasArena && camera && boss.Movement is Boss3Movement dash)
                    {
                        var ray = camera.ScreenPointToRay(mousePosition);
                        var floor = new Plane(Vector3.up, new Vector3(0f, boss.ArenaGroundY, 0f));
                        if (floor.Raycast(ray, out var distance) && dash.TryDash(ray.GetPoint(distance)))
                            _dashArmed = false;
                        else _dashHint.text = dash.CanDash ? "Landing blocked. Pick another point." : "Dash unavailable. Try again shortly.";
                    }
                }
            }
            _session.Debug.BlocksMouseCombat = blockMouse || _dashArmed || _suppressDashClick;
        }

        private void OnDisable()
        {
            _dashArmed = false;
            _suppressDashClick = false;
            if (_session != null) _session.Debug.BlocksMouseCombat = false;
        }
    }
}
