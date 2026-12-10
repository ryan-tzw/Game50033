namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Audio;
    using UnityEngine.UIElements;

    /// <summary>
    /// Play opens the mode picker, then the story intro and lobby. Settings holds audio and gameplay options.
    /// Quit closes the game. Works with no joined players: UI Toolkit reads the project-wide UI actions, so
    /// any keyboard, mouse or gamepad can drive it. An option is always focused (Start by default), so a
    /// controller can navigate and confirm without mouse hover.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class MainMenu : MonoBehaviour
    {
        [Tooltip("Run order asset; Start loads its intro scene, or its lobby scene when no intro is set.")]
        [SerializeField] private GameFlow flow;
        [Tooltip("Mixer whose exposed volume parameters the Settings sliders drive.")]
        [SerializeField] private AudioMixer mixer;
        [SerializeField] private MainMenuTuning tuning;

        private VisualElement _mainPanel;
        private VisualElement _settingsPanel;
        private VisualElement _modePanel;
        private Button _bandPractice, _fullSet, _modeBack;
        private Button _start;
        private Button _settings;
        private Button _quit;
        private Button _back;
        private Slider _master;
        private Slider _music;
        private Slider _sfx;
        private VisualElement _hint, _menuButtons;
        private Label _hintAction;
        private bool _showingSettings;
        private bool _showingModes;
        private Focusable _defaultFocus;
        private bool _loading;
        private UIAudio _audio;
        private CrescendoMenuControls.FloatingNote _focusNote;
        private CrescendoMenuControls _controls;
        private VisualElement _logo;
        private int _logoRevision;
        private int _logoThemeRevision;

        private CrescendoPanelTransition _settingsTransition;
        private CrescendoPanelTransition _modeTransition;
        private SettingsCategories _settingsCategories;

        private void OnEnable()
        {
            _audio = GetComponent<UIAudio>();
            GameSession.EndForMainMenu();
            var root = GetComponent<UIDocument>().rootVisualElement;
            _mainPanel = root.Q("main-panel");
            _settingsPanel = root.Q("settings-overlay");
            _modePanel = root.Q("mode-panel");
            _bandPractice = root.Q<Button>("band-practice");
            _fullSet = root.Q<Button>("full-set");
            _modeBack = root.Q<Button>("mode-back");
            _start = root.Q<Button>("start");
            _settings = root.Q<Button>("settings");
            _quit = root.Q<Button>("quit");
            _back = root.Q<Button>("back");
            _master = root.Q<Slider>("master-volume");
            _music = root.Q<Slider>("music-volume");
            _sfx = root.Q<Slider>("sfx-volume");
            _hint = root.Q("hint");
            _hintAction = _hint.Q<Label>("hint-action");
            _menuButtons = _hint.Q("menu-buttons");
            _logo = root.Q("logo");
            if (_mainPanel == null || _settingsPanel == null || _modePanel == null || _bandPractice == null
                || _fullSet == null || _modeBack == null || _start == null || _settings == null || _quit == null
                || _back == null || _master == null || _music == null || _sfx == null || _logo == null || tuning == null
                || tuning.theme == null || tuning.decorations == null)
            {
                Debug.LogError("MainMenu could not find its elements in the UXML.", this);
                enabled = false;
                return;
            }

            var controls = _controls = new CrescendoMenuControls(tuning);
            RefreshLogo();
            _logo.parent.RegisterCallback<GeometryChangedEvent>(ResizeLogo);
            _focusNote = StyleScreen(root, controls, tuning);
            _settingsTransition = new CrescendoPanelTransition(root.Q("settings-panel"), tuning.decorations.transitions, tuning.theme.Coral);
            _settingsTransition.Reset(false);
            _modeTransition = new CrescendoPanelTransition(_modePanel, tuning.decorations.transitions, tuning.theme.Coral);
            _modeTransition.Reset(false);

            _start.clicked += OpenModes;
            _bandPractice.clicked += StartPractice;
            _fullSet.clicked += StartFullSet;
            _modeBack.clicked += CloseModes;
            _settings.clicked += OpenSettings;
            _quit.clicked += Quit;
            _back.clicked += CloseSettings;
            root.RegisterCallback<NavigationCancelEvent>(HandleCancel);

            VolumeSettings.ApplyAll(mixer);
            _settingsCategories = new SettingsCategories(root, controls, tuning, persist: true);
            BindSlider(_master, root.Q<Label>("master-value"), VolumeSettings.Channel.Master, controls);
            BindSlider(_music, root.Q<Label>("music-value"), VolumeSettings.Channel.Music, controls);
            BindSlider(_sfx, root.Q<Label>("sfx-value"), VolumeSettings.Channel.Sfx, controls);

            ShowPanel(settings: false, _start);
        }

        private static CrescendoMenuControls.FloatingNote StyleScreen(VisualElement root, CrescendoMenuControls controls, MainMenuTuning tuning)
        {
            controls.DecorateCard(root.Q("main-panel"), root.Q("main-options"));
            controls.DecorateCard(root.Q("settings-panel"), root.Q("settings-options"));
            controls.DecorateCard(root.Q("mode-panel"), root.Q("mode-options"));
            controls.StyleHeading(root.Q<Label>("settings-title"));
            controls.StyleHeading(root.Q<Label>("mode-title"));
            controls.AddHighlight(root.Q<Button>("band-practice"));
            controls.AddHighlight(root.Q<Button>("full-set"));
            foreach (var mode in new[] { "practice", "full-set" })
            {
                controls.StyleText(root.Q<Label>(mode + "-title"), tuning.theme.Heading, tuning.theme.Cream, 33f);
                controls.StyleText(root.Q<Label>(mode + "-description"), tuning.theme.Body, tuning.theme.Cream, 21f);
            }
            controls.StyleButton(root.Q<Button>("mode-back"), "arrow-left");
            controls.StyleButton(root.Q<Button>("start"), "play", 1.25f);
            controls.StyleButton(root.Q<Button>("settings"), "settings", 1.25f);
            controls.StyleButton(root.Q<Button>("quit"), "log-out", 1.25f);
            controls.StyleButton(root.Q<Button>("back"), "arrow-left");
            var hint = root.Q("hint");
            hint.Insert(0, InputPromptGlyphs.Navigation(tuning.theme, false, "Move"));
            var adjust = InputPromptGlyphs.Navigation(tuning.theme, true, "Adjust");
            adjust.name = "hint-adjust";
            hint.Insert(1, adjust);
            controls.StyleText(root.Q<Label>("hint-action"), tuning.theme.Body, tuning.theme.Cream, 17f);
            return controls.AddFloatingNote(root.Q("menu-root"));
        }

        internal static System.Action PreviewScreen(VisualElement root, MainMenuTuning tuning, bool settings, bool modes = false)
        {
            var controls = new CrescendoMenuControls(tuning);
            var logo = root.Q("logo");
            controls.RefreshLogo(logo);
            logo.parent.RegisterCallback<GeometryChangedEvent>(evt => controls.FitLogo(logo, evt.newRect.width));
            var note = StyleScreen(root, controls, tuning);
            root.Q("main-panel").style.display = settings || modes ? DisplayStyle.None : DisplayStyle.Flex;
            root.Q("settings-overlay").style.display = settings ? DisplayStyle.Flex : DisplayStyle.None;
            root.Q("mode-panel").style.display = modes ? DisplayStyle.Flex : DisplayStyle.None;
            var categories = new SettingsCategories(root, controls, tuning, persist: false);
            UpdateHints(root.Q("hint"), root.Q("menu-buttons"), root.Q<Label>("hint-action"), tuning.theme, settings);
            foreach (var (channel, volume) in new[] { ("master", 0.8f), ("music", 0.65f), ("sfx", 0.9f) })
            {
                var slider = root.Q<Slider>(channel + "-volume");
                var label = root.Q<Label>(channel + "-value");
                controls.StyleSlider(slider, label);
                slider.SetValueWithoutNotify(volume);
                label.text = $"{Mathf.RoundToInt(volume * 100f)}%";
                slider.RegisterValueChangedCallback(evt => label.text = $"{Mathf.RoundToInt(evt.newValue * 100f)}%");
            }
            var focus = settings ? categories.Audio : root.Q(modes ? "band-practice" : "start");
            focus.schedule.Execute(focus.Focus);
            return () => note.Update(Time.unscaledTime);
        }

        private void OnDisable()
        {
            _logo?.parent?.UnregisterCallback<GeometryChangedEvent>(ResizeLogo);
            if (_start == null) return;
            _start.clicked -= OpenModes;
            _bandPractice.clicked -= StartPractice;
            _fullSet.clicked -= StartFullSet;
            _modeBack.clicked -= CloseModes;
            _settings.clicked -= OpenSettings;
            _quit.clicked -= Quit;
            _back.clicked -= CloseSettings;
            VolumeSettings.Save();
        }

        private void Update()
        {
            if (_logoRevision != tuning.Revision || _logoThemeRevision != tuning.theme.Revision)
                RefreshLogo();
            CrescendoDecorations.UpdateDecorationTime(Time.unscaledTime);
            // a mouse click on empty space clears focus; give it back so a controller is never stranded.
            var focusController = _mainPanel?.focusController;
            if (focusController != null && focusController.focusedElement == null && _defaultFocus != null)
                _defaultFocus.Focus();
            _focusNote?.Update(Time.unscaledTime);
            RefreshHintButtons();
        }

        private void RefreshLogo()
        {
            _controls.RefreshLogo(_logo);
            _logoRevision = tuning.Revision;
            _logoThemeRevision = tuning.theme.Revision;
        }

        private void ResizeLogo(GeometryChangedEvent change) => _controls.FitLogo(_logo, change.newRect.width);

        private void BindSlider(Slider slider, Label value, VolumeSettings.Channel channel, CrescendoMenuControls controls)
        {
            controls.StyleSlider(slider, value);
            slider.lowValue = 0f;
            slider.highValue = 1f;
            slider.SetValueWithoutNotify(VolumeSettings.Get(channel));
            value.text = $"{Mathf.RoundToInt(slider.value * 100f)}%";
            slider.RegisterValueChangedCallback(evt =>
            {
                VolumeSettings.Set(mixer, channel, evt.newValue);
                value.text = $"{Mathf.RoundToInt(evt.newValue * 100f)}%";
            });
        }

        private void ShowPanel(bool settings, Focusable focus)
        {
            _mainPanel.style.display = settings ? DisplayStyle.None : DisplayStyle.Flex;
            if (settings)
            {
                _settingsPanel.style.display = DisplayStyle.Flex;
                _settingsTransition.SetVisible(true);
            }
            else
            {
                _settingsTransition.SetVisible(false,
                    afterClose: () => _settingsPanel.style.display = DisplayStyle.None);
            }
            _showingSettings = settings;
            _menuButtons.userData = null;
            UpdateHints(_hint, _menuButtons, _hintAction, tuning.theme, settings);
            _defaultFocus = focus;
            // focus after layout so the newly shown panel can take it.
            _hint.schedule.Execute(() => focus.Focus());
        }

        private void RefreshHintButtons() => InputPromptGlyphs.RefreshAlternatives(_menuButtons,
            _showingSettings ? "Esc" : "E", _showingSettings ? "B" : "A", tuning.theme);

        private static void UpdateHints(VisualElement hint, VisualElement buttons, Label action, CrescendoUiTheme theme, bool settings)
        {
            hint.Q("hint-adjust").style.display = settings ? DisplayStyle.Flex : DisplayStyle.None;
            action.text = settings ? "Back" : "Select";
            InputPromptGlyphs.RefreshAlternatives(buttons, settings ? "Esc" : "E", settings ? "B" : "A", theme);
        }

        private void OpenSettings()
        {
            if (GameManager.IsSceneLoading) return;
            if (_audio != null) _audio.PlaySettingsOpen();
            _settingsCategories.SelectAudio();
            ShowPanel(settings: true, _settingsCategories.Audio);
        }

        private void CloseSettings()
        {
            if (_audio != null) _audio.PlayBack();
            VolumeSettings.Save();
            ShowPanel(settings: false, _settings);
        }

        private void HandleCancel(NavigationCancelEvent evt)
        {
            if (_showingModes) CloseModes();
            else if (_showingSettings) CloseSettings();
            else return;
            evt.StopPropagation();
        }

        private void OpenModes()
        {
            if (GameManager.IsSceneLoading) return;
            _audio?.PlayConfirm();
            _showingModes = true;
            _mainPanel.style.display = DisplayStyle.None;
            _modePanel.style.display = DisplayStyle.Flex;
            _modePanel.SetEnabled(true);
            _modeTransition.SetVisible(true);
            _defaultFocus = _bandPractice;
            _bandPractice.schedule.Execute(_bandPractice.Focus);
        }

        private void CloseModes()
        {
            if (_loading || !_showingModes) return;
            _audio?.PlayBack();
            _showingModes = false;
            _modePanel.SetEnabled(false);
            _modeTransition.SetVisible(false, afterClose: () => _modePanel.style.display = DisplayStyle.None);
            ShowPanel(settings: false, _start);
        }

        private void StartPractice() => StartGame(GameMode.BandPractice);
        private void StartFullSet() => StartGame(GameMode.FullSet);

        private void StartGame(GameMode mode)
        {
            if (_loading || !_showingModes) return;
            if (_audio != null) _audio.PlayConfirm();
            var next = flow == null ? SceneNames.Lobby
                : GameplaySettings.SkipIntro || string.IsNullOrEmpty(flow.introScene) ? flow.lobbyScene : flow.introScene;
            _loading = GameManager.LoadSceneAsync(next, flow != null ? flow.transitions : null);
            if (!_loading) return;
            GameSession.SelectMode(mode);
            _modePanel.SetEnabled(false);
        }

        private void Quit()
        {
            if (GameManager.IsSceneLoading) return;
            if (_audio != null) _audio.PlayConfirm();
            VolumeSettings.Save();
#if UNITY_EDITOR
            Debug.Log("Quit pressed (ignored in the Editor).", this);
#else
            Application.Quit();
#endif
        }

        private sealed class SettingsCategories
        {
            private readonly Button[] _buttons;
            private readonly VisualElement[] _pages;
            private readonly VisualElement[][] _rows;
            private readonly Button _back;
            private readonly VisualElement _adjustHint;
            private readonly float _volumeStep;
            private int _selected;

            internal Button Audio => _buttons[0];

            internal SettingsCategories(VisualElement root, CrescendoMenuControls controls, MainMenuTuning tuning, bool persist)
            {
                _back = root.Q<Button>("back");
                _adjustHint = root.Q("hint-adjust");
                _volumeStep = tuning.volumeStep;
                _buttons = root.Q("settings-tabs").Query<Button>().ToList().ToArray();
                _pages = new VisualElement[_buttons.Length];
                _rows = new VisualElement[_buttons.Length][];
                var fontSize = tuning.decorations.typography.menuOption.size;
                for (var i = 0; i < _buttons.Length; i++)
                {
                    var index = i;
                    var button = _buttons[i];
                    controls.AddHighlight(button);
                    controls.StyleText(button, tuning.theme.Body, tuning.theme.Cream, fontSize);
                    button.clicked += () => Select(index);
                    var page = _pages[i] = root.Q(button.name + "-options");
                    _rows[i] = page.Query<VisualElement>(className: "settings-control").ToList().ToArray();
                }

                BindToggle("skip-intro", () => GameplaySettings.SkipIntro, value => GameplaySettings.SkipIntro = value);
                BindToggle("skip-tutorial", () => GameplaySettings.SkipTutorialPrompt, value => GameplaySettings.SkipTutorialPrompt = value);
                root.Q("settings-options").RegisterCallback<NavigationMoveEvent>(Navigate, TrickleDown.TrickleDown);
                SelectAudio();

                void BindToggle(string name, System.Func<bool> read, System.Action<bool> write)
                {
                    var toggle = root.Q<Toggle>(name);
                    controls.AddHighlight(toggle);
                    controls.StyleText(toggle.labelElement, tuning.theme.Body, tuning.theme.Cream, fontSize);
                    if (persist) toggle.SetValueWithoutNotify(read());

                    var state = new Label { pickingMode = PickingMode.Ignore };
                    state.AddToClassList("settings-toggle-state");
                    controls.StyleText(state, tuning.theme.Body, tuning.theme.Cream, fontSize);
                    toggle.Add(state);
                    UpdateState(toggle.value);
                    toggle.RegisterValueChangedCallback(evt =>
                    {
                        UpdateState(evt.newValue);
                        if (persist) write(evt.newValue);
                    });

                    void UpdateState(bool value)
                    {
                        state.text = value ? "On" : "Off";
                        state.style.color = value ? tuning.theme.Coral : tuning.theme.Cream;
                    }
                }
            }

            internal void SelectAudio() => Select(0);

            private void Select(int index)
            {
                _selected = index;
                for (var i = 0; i < _buttons.Length; i++)
                {
                    var selected = i == index;
                    _buttons[i].EnableInClassList("settings-category--selected", selected);
                    _pages[i].style.display = selected ? DisplayStyle.Flex : DisplayStyle.None;
                }
                _adjustHint.style.display = _pages[index].name == "audio-options" ? DisplayStyle.Flex : DisplayStyle.None;
            }

            private void Navigate(NavigationMoveEvent evt)
            {
                if (evt.target is not VisualElement target) return;
                var direction = evt.direction;
                var horizontalStep = direction == NavigationMoveEvent.Direction.Left ? -1
                    : direction == NavigationMoveEvent.Direction.Right ? 1 : 0;
                var category = System.Array.IndexOf(_buttons, target);
                var rows = _rows[_selected];
                VisualElement next = null;
                if (category >= 0)
                {
                    if (horizontalStep != 0)
                    {
                        var index = Mathf.Clamp(category + horizontalStep, 0, _buttons.Length - 1);
                        Select(index);
                        next = _buttons[index];
                    }
                    else if (direction == NavigationMoveEvent.Direction.Down)
                    {
                        Select(category);
                        next = _rows[category][0];
                    }
                    else if (direction == NavigationMoveEvent.Direction.Up)
                        next = _buttons[category];
                }
                else if (target == _back && direction == NavigationMoveEvent.Direction.Up)
                    next = rows[^1];
                else
                {
                    var row = System.Array.FindIndex(rows, control => control == target || control.Contains(target));
                    if (row < 0) return;
                    if (direction == NavigationMoveEvent.Direction.Up)
                        next = row == 0 ? _buttons[_selected] : rows[row - 1];
                    else if (direction == NavigationMoveEvent.Direction.Down)
                        next = row + 1 < rows.Length ? rows[row + 1] : _back;
                    else if (horizontalStep != 0)
                    {
                        if (rows[row] is Slider slider)
                            slider.value = Mathf.Clamp01(Mathf.Round(slider.value / _volumeStep + horizontalStep) * _volumeStep);
                        next = rows[row];
                    }
                }
                if (next == null) return;
                // Skip Unity's spatial focus move while the selected page lays out.
                target.focusController.IgnoreEvent(evt);
                next.schedule.Execute(next.Focus);
                evt.StopImmediatePropagation();
            }
        }
    }
}
