namespace Game50033
{
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.UIElements;

    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class GameplayHUD : MonoBehaviour
    {
        [SerializeField] private GameSession session;
        [SerializeField] private GameplayHudTuning tuning;
        [SerializeField] private VisualTreeAsset playerPanel;
        [SerializeField] private StyleSheet styleSheet;
        [SerializeField] private CrescendoUiTheme instrumentTheme;
        [SerializeField] private CrescendoUiPlaygroundTuning instrumentTuning;
        [SerializeField] private StyleSheet instrumentStyles;
        [SerializeField] private Font musicFont;
        private readonly PlayerHudPanel[] _panels = new PlayerHudPanel[4];
        private readonly CharacterCombatHud[] _attached = new CharacterCombatHud[4];
        private Camera _combatCamera;
        private GameManager _sceneManager;
        private EncounterManager _encounter;
        private VisualElement _root;
        private readonly bool[] _present = new bool[4];
        private VisualElement _row;
        private VisualElement _joinHint, _lobbyControls;
        private VisualElement _joinButtons, _pickButtons, _backButtons;
        private LobbyManager _lobby;
        private bool _started;
        private bool _rosterDirty;
        private bool _hidden;
        private bool _resultsLayout;
        private int _appliedRevision = -1;
        private InstrumentAbilitiesView _abilitiesView;
        internal InstrumentAbilitiesView InspectionView => _abilitiesView;

        private void Start()
        {
            _started = true;
            OnEnable();
        }

        private void OnEnable()
        {
            if (!_started) return;
            if (session == null) session = GetComponentInParent<GameSession>();
            if (session == null) session = FindFirstObjectByType<GameSession>();
            var root = GetComponent<UIDocument>().rootVisualElement;
            _root = root;
            root.pickingMode = PickingMode.Ignore;
            _row = root.Q("players");
            _joinHint = root.Q("join-hint");
            _lobbyControls = root.Q("lobby-controls");
            _joinButtons = root.Q("join-buttons");
            _pickButtons = root.Q("pick-buttons");
            _backButtons = root.Q("back-buttons");
            if (tuning == null || playerPanel == null || styleSheet == null || _row == null || _joinHint == null || session == null
                || instrumentTheme == null || instrumentTuning == null || instrumentStyles == null)
            {
                Debug.LogError("GameplayHUD requires its session, tuning, template, stylesheet and document roots.", this);
                return;
            }
            if (!root.styleSheets.Contains(styleSheet)) root.styleSheets.Add(styleSheet);
            if (!root.styleSheets.Contains(instrumentStyles)) root.styleSheets.Add(instrumentStyles);
            _lobbyControls.Insert(0, InputPromptGlyphs.Navigation(instrumentTheme, true, "Browse"));
            _abilitiesView = new InstrumentAbilitiesView(instrumentTheme, instrumentTuning, tuning, musicFont);
            session.PlayerRegistered += RosterChanged;
            session.PlayerUnregistered += RosterChanged;
            SceneManager.sceneLoaded += SceneLoaded;
            _appliedRevision = -1;
            _rosterDirty = true;
            SceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ClearResultAwards();
            _sceneManager = FindFirstObjectByType<GameManager>();
            _encounter = FindFirstObjectByType<EncounterManager>();
            _combatCamera = null;
            foreach (var hud in _attached) hud?.Hide();
            foreach (var panel in _panels) panel?.ClearRevivalFeedback();
            _lobby = scene.name == SceneNames.Lobby ? FindFirstObjectByType<LobbyManager>() : null;
            // the defeat bus ride shows the row again for its run summary (SetHidden).
            SetHidden(scene.name == SceneNames.Cutscene1 || scene.name == SceneNames.BoardingSchoolBus);
        }

        internal void SetHidden(bool hidden)
        {
            _hidden = hidden;
            _row.style.display = _hidden ? DisplayStyle.None : DisplayStyle.Flex;
            // hide the document's contents, not its component: panel instances and listeners survive the cutscene.
            if (_hidden) _joinHint.style.display = DisplayStyle.None;
        }

        internal void EnableResultsLayout() => _resultsLayout = true;
        internal bool ToggleInspection => tuning == null || tuning.toggleAbilityInspection;

        internal void ShowResultAwards(EncounterManager encounter)
        {
            foreach (var panel in _panels)
            {
                var player = panel?.BoundPlayer;
                if (player == null || encounter.AwardFor(player.PlayerIndex) is not { } award) continue;

                panel.ShowVictoryAward(new ResultAwardPanel(player.CharacterTint, award,
                    instrumentTheme, instrumentTuning, tuning, player.PlayerIndex));
            }
        }

        internal void ClearResultAwards()
        {
            _resultsLayout = false;
            if (_row != null) _row.style.scale = StyleKeyword.Null;
            foreach (var panel in _panels) panel?.ClearVictoryAwards();
        }

        private void RosterChanged(Player changed) => _rosterDirty = true;

        private void LateUpdate()
        {
            if (_abilitiesView == null || _row == null || _joinHint == null || session == null || tuning == null) return;
            if (_appliedRevision != tuning.Revision)
            {
                _appliedRevision = tuning.Revision;
                GetComponent<UIDocument>().rootVisualElement.style.unityFontDefinition = FontDefinition.FromFont(tuning.font);
                _joinHint.style.unityFontDefinition = FontDefinition.FromFont(tuning.font);
                _row.style.bottom = tuning.bottomMargin;
                _joinHint.style.bottom = tuning.bottomMargin;
                _joinHint.style.fontSize = tuning.previewFontSize;
                foreach (var panel in _panels) panel?.ApplyTuning();
            }

            // reconcile once after all join/leave callbacks this frame. Prefab replacement can unregister and
            // register the same index in one operation; rebind that card instead of briefly destroying its UI.
            if (_rosterDirty)
            {
                _rosterDirty = false;
                for (var i = 0; i < _present.Length; i++) _present[i] = false;
                foreach (var player in session.Players)
                {
                    if (player == null || player.PlayerIndex < 0 || player.PlayerIndex >= _panels.Length) continue;
                    var index = player.PlayerIndex;
                    _present[index] = true;
                    if (_panels[index] == null)
                    {
                        _panels[index] = new PlayerHudPanel(player, tuning, playerPanel, _abilitiesView) { name = "player-panel-" + index };
                        _row.Add(_panels[index]);
                    }
                    else if (_panels[index].BoundPlayer != player)
                    {
                        _attached[index]?.Dispose();
                        _attached[index] = null;
                        _panels[index].BindPlayer(player);
                    }
                }
                var order = 0;
                for (var i = 0; i < _panels.Length; i++)
                {
                    if (!_present[i] && _panels[i] != null)
                    {
                        _attached[i]?.Dispose();
                        _attached[i] = null;
                        _panels[i].RemoveFromHierarchy();
                        _panels[i] = null;
                    }
                    if (_panels[i] == null) continue;
                    if (_row.IndexOf(_panels[i]) != order) _row.Insert(order, _panels[i]);
                    order++;
                }
            }
            _lobbyControls.style.display = _lobby != null && !_lobby.SelectionLocked ? DisplayStyle.Flex : DisplayStyle.None;
            _joinHint.style.display = !_hidden && _lobby != null && _row.childCount < 4 ? DisplayStyle.Flex : DisplayStyle.None;
            _joinHint.style.left = _row.childCount == 0 ? new StyleLength(0f) : new StyleLength(StyleKeyword.Auto);
            _joinHint.style.right = _row.childCount == 0 ? 0 : 20;
            if (_hidden) return;
            if (_lobby != null)
            {
                InputPromptGlyphs.RefreshAlternatives(_joinButtons, "E", "A", instrumentTheme);
                InputPromptGlyphs.RefreshAlternatives(_pickButtons, "E", "A", instrumentTheme);
                InputPromptGlyphs.RefreshAlternatives(_backButtons, "Q", "B", instrumentTheme);
            }
            if (_resultsLayout) FitResultHudRow();
            var hasAnimatedDecoration = false;
            foreach (var panel in _panels)
            {
                if (panel == null) continue;
                panel.Refresh(_lobby);
                hasAnimatedDecoration |= panel.HasAnimatedDecoration;
            }
            if (hasAnimatedDecoration) CrescendoDecorations.UpdateDecorationTime(Time.unscaledTime);

            var inLobby = _lobby != null && _sceneManager?.State == GameState.Lobby;
            var inFight = _encounter != null && _encounter.IsFightStarted && _sceneManager?.State == GameState.Encounter;
            var canShowAttached = (inLobby || inFight) && !_sceneManager.IsGamePaused;
            if (canShowAttached && (_combatCamera == null || !_combatCamera.isActiveAndEnabled))
                _combatCamera = Camera.main;
            for (var i = 0; i < _panels.Length; i++)
            {
                var player = _panels[i]?.BoundPlayer;
                if (!canShowAttached || _combatCamera == null || player == null || !player.isActiveAndEnabled
                    || !player.HasActiveInput
                    || (inLobby && (!player.TryGetComponent<PlayerCharacterSelect>(out var selector) || !selector.IsSpawned)))
                {
                    _attached[i]?.Hide();
                    continue;
                }

                if (_attached[i] == null) _attached[i] = new CharacterCombatHud(_root, _row, player, tuning);
                _attached[i].Refresh(_combatCamera, _root.contentRect.size, _panels[i]);
            }
        }

        private void FitResultHudRow()
        {
            var width = _row.contentRect.width;
            var columns = _row.childCount * (tuning.columnWidth + tuning.playerGap);
            if (!(width > 0f && columns > 0f)) return;

            const float sideMargin = 12f;
            var scale = Mathf.Clamp01((width - 2f * sideMargin) / columns);
            _row.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        private void OnDisable()
        {
            ClearResultAwards();
            if (session != null)
            {
                session.PlayerRegistered -= RosterChanged;
                session.PlayerUnregistered -= RosterChanged;
            }
            SceneManager.sceneLoaded -= SceneLoaded;
            for (var i = 0; i < _panels.Length; i++)
            {
                _panels[i] = null;
                _attached[i]?.Dispose();
                _attached[i] = null;
            }
            _row?.Clear();
            _abilitiesView = null;
        }
    }
}
