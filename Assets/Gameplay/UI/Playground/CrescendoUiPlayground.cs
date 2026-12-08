namespace Game50033
{
    using UnityEngine;
    using UnityEngine.UIElements;

    [ExecuteAlways, RequireComponent(typeof(UIDocument))]
    public sealed class CrescendoUiPlayground : MonoBehaviour
    {
        [SerializeField] private CrescendoUiTheme theme;
        [SerializeField] private CrescendoUiPlaygroundTuning tuning;
        [SerializeField] private GameplayHudTuning hud;
        [SerializeField] private Font musicFont;
        [SerializeField] private StyleSheet sharedStyles;
        [SerializeField] private StyleSheet specimenStyles;
        [SerializeField] private StyleSheet iconStyles;
        [SerializeField] private CharacterDefinition guitar;
        [SerializeField] private CharacterDefinition[] roster;
        [SerializeField] private Texture2D outdoor;
        [SerializeField] private Texture2D dark;
        [SerializeField] private Texture2D nightclub;

        [Header("Screen previews")]
        [SerializeField] private VisualTreeAsset mainMenuTree, pauseMenuTree, playerHudTree, bossHudTree, resultsTree, dialogueTree;
        [SerializeField] private StyleSheet bossHudStyles;
        [SerializeField] private MainMenuTuning menuTuning;
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private CutsceneTuning cutsceneTuning;
        [SerializeField] private Sprite seatedPlayer;
        [SerializeField] private GameObject[] resultInstruments;

        private enum ScreenPreview
        {
            MainMenu, ModePicker, Settings, Pause, FullSetPause, Abilities, PlayerHud, Inspection, BossHud,
            Victory, Defeat, FullSetComplete, FullSetEnded, Dialogue
        }
        private static readonly string[] ScreenLabels =
            { "Main Menu", "Mode Picker", "Settings", "Pause", "Full Set Pause", "Abilities", "Player HUD", "Inspection",
                "Boss HUD", "Victory", "Defeat", "Full Set Complete", "Full Set Ended", "Dialogue" };
        private ScreenPreview _selectedScreen;
        private VisualElement _screens, _screenViewport, _screenContent;
        private GameObject _previewHost;
        private System.Action _tickScreen;

        private VisualElement _host;
        private VisualElement _stage;
        private VisualElement _backdrop;
        private VisualElement _specimens;
        private VisualElement _components;
        private VisualElement _fourPlayers;
        private int _revision = -1;
        private int _themeRevision = -1;
        private int _hudRevision = -1;
        private int _menuRevision = -1;
        private int _dialogueRevision = -1;
        private int _activeBackdrop;
        private enum PreviewView { Specimens, FourPlayers, Components, Screens }
        private PreviewView _view;
        private bool _refresh = true;
        private UIDocument _document;

        private InstrumentAbilitiesView _abilitiesView;

        private void OnEnable()
        {
            _document = GetComponent<UIDocument>();
            _refresh = true;
        }

        private void OnValidate() => _refresh = true;

        private void OnDisable()
        {
            ClearPreview();
            _stage?.RemoveFromHierarchy();
            _stage = null;
            _host = null;
        }

        private void Update()
        {
            if (_document == null || theme == null || tuning == null || hud == null || guitar == null) return;
            var root = _document.rootVisualElement;
            if (root == null || root.panel == null) return;
            CrescendoDecorations.UpdateDecorationTime(Time.unscaledTime);
            if (!_refresh && _host == root && _stage?.parent == root && _revision == tuning.Revision
                && _themeRevision == theme.Revision && _hudRevision == hud.Revision
                && _menuRevision == (menuTuning?.Revision ?? -1)
                && _dialogueRevision == (cutsceneTuning?.PresentationRevision ?? -1))
            {
                _tickScreen?.Invoke();
                return;
            }
            Rebuild(root);
        }

        private void Rebuild(VisualElement root)
        {
            ClearPreview();
            _stage?.RemoveFromHierarchy();
            _host = root;
            _revision = tuning.Revision;
            _themeRevision = theme.Revision;
            _hudRevision = hud.Revision;
            _menuRevision = menuTuning?.Revision ?? -1;
            _dialogueRevision = cutsceneTuning?.PresentationRevision ?? -1;
            _refresh = false;

            _abilitiesView = new InstrumentAbilitiesView(theme, tuning, hud, musicFont);
            _stage = Element("playground", "ui-playground");
            if (sharedStyles != null) _stage.styleSheets.Add(sharedStyles);
            if (iconStyles != null) _stage.styleSheets.Add(iconStyles);
            if (specimenStyles != null) _stage.styleSheets.Add(specimenStyles);
            root.Add(_stage);

            _backdrop = Element("backdrop", "ui-playground-backdrop", PickingMode.Ignore);
            _stage.Add(_backdrop);
            SetBackdrop(_activeBackdrop);

            _specimens = Element("specimens", "ui-playground-specimens");
            _stage.Add(_specimens);
            var accent = tuning.overrideGuitarAccent ? tuning.guitarAccent : guitar.Tint;
            var guitarGroup = Element("guitar-specimen", "ui-playground-guitar");
            guitarGroup.style.width = CardWidth;
            guitarGroup.Add(BuildAbilities(guitar, accent, true));
            _specimens.Add(guitarGroup);
            _specimens.Add(BuildMenu());
            _components = BuildComponents(accent);
            _stage.Add(_components);
            _fourPlayers = BuildFourPlayerView();
            _stage.Add(_fourPlayers);

            _screens = BuildScreenGallery();
            _stage.Add(_screens);

            var controls = Element("backgrounds", "ui-playground-controls");
            _stage.Add(controls);
            AddBackdropButton(controls, "Outdoor", 0);
            AddBackdropButton(controls, "Dark", 1);
            AddBackdropButton(controls, "Nightclub", 2);
            AddViewButton(controls, "Specimens", "specimens-view", PreviewView.Specimens);
            AddViewButton(controls, "Four Players", "four-player-view", PreviewView.FourPlayers);
            AddViewButton(controls, "Components", "component-view", PreviewView.Components);
            AddViewButton(controls, "Screens", "screens-view", PreviewView.Screens);
            SetView(_view);
        }

        private VisualElement BuildScreenGallery()
        {
            var gallery = Element("screen-gallery", "ui-playground-screens");
            _screenViewport = Element("screen-viewport", "ui-playground-screen-viewport", PickingMode.Ignore);
            var choices = Element("screen-choices", "ui-playground-screen-tabs");
            gallery.Add(choices);
            gallery.Add(_screenViewport);
            for (var i = 0; i < ScreenLabels.Length; i++)
            {
                var screen = (ScreenPreview)i;
                var button = new Button { name = $"screen-{screen}", text = ScreenLabels[i] };
                // Mount after the click dispatch finishes and keep the tab strip outside the preview tree.
                button.clicked += () => button.schedule.Execute(() =>
                {
                    if (_view == PreviewView.Screens && _screens.Contains(button)) SelectScreen(screen);
                });
                StyleControl(button);
                choices.Add(button);
            }
            return gallery;
        }

        private void SelectScreen(ScreenPreview screen)
        {
#if UNITY_EDITOR
            ResolveMissingScreenAssets();
#endif
            _selectedScreen = screen;
            ClearPreview();
            for (var i = 0; i < ScreenLabels.Length; i++)
            {
                var choice = (ScreenPreview)i;
                StyleBackdropSelection(_screens.Q<Button>($"screen-{choice}"), choice == screen);
            }

            _screenContent = Element("screen-preview", "ui-playground-screen-preview", PickingMode.Ignore);
            _screenViewport.Add(_screenContent);
            var missingAsset = screen switch
            {
                ScreenPreview.MainMenu or ScreenPreview.ModePicker or ScreenPreview.Settings => mainMenuTree == null || menuTuning == null,
                ScreenPreview.Pause or ScreenPreview.FullSetPause => pauseMenuTree == null || menuTuning == null,
                ScreenPreview.PlayerHud or ScreenPreview.Inspection => playerHudTree == null,
                ScreenPreview.BossHud => bossHudTree == null || bossHudStyles == null,
                ScreenPreview.Victory or ScreenPreview.Defeat => resultsTree == null || playerHudTree == null,
                ScreenPreview.FullSetComplete or ScreenPreview.FullSetEnded => resultsTree == null || playerHudTree == null
                    || gameFlow == null || gameFlow.runScenes == null,
                ScreenPreview.Dialogue => dialogueTree == null || cutsceneTuning == null,
                _ => false
            };
            if (missingAsset)
            {
                _screenContent.Add(SamplePanel($"{ScreenLabels[(int)screen]} preview assets could not be loaded."));
                Debug.LogError($"Crescendo UI Playground could not load the production assets for the {screen} preview.", this);
                return;
            }

            switch (screen)
            {
                case ScreenPreview.MainMenu:
                case ScreenPreview.ModePicker:
                case ScreenPreview.Settings:
                    mainMenuTree.CloneTree(_screenContent);
                    _tickScreen = MainMenu.PreviewScreen(_screenContent, menuTuning, screen == ScreenPreview.Settings,
                        screen == ScreenPreview.ModePicker);
                    break;
                case ScreenPreview.Pause:
                case ScreenPreview.FullSetPause:
                    pauseMenuTree.CloneTree(_screenContent);
                    var note = PauseMenu.StyleScreen(_screenContent, menuTuning);
                    if (screen == ScreenPreview.FullSetPause)
                        _screenContent.Q("retry-encounter").style.display = DisplayStyle.None;
                    var resume = _screenContent.Q<Button>("resume");
                    resume.schedule.Execute(resume.Focus);
                    _tickScreen = () => note.Update(Time.unscaledTime);
                    break;
                case ScreenPreview.Abilities:
                    var card = BuildAbilities(guitar, guitar.Tint, true);
                    card.AddToClassList("ui-playground-single-panel");
                    _screenContent.Add(card);
                    break;
                case ScreenPreview.PlayerHud:
                case ScreenPreview.Inspection:
                    _screenContent.Add(BuildHudRow(screen == ScreenPreview.Inspection, false));
                    break;
                case ScreenPreview.BossHud:
                    bossHudTree.CloneTree(_screenContent);
                    var bossPanel = _screenContent.Q("boss-hud");
                    bossPanel.styleSheets.Add(bossHudStyles);
                    PreviewComponent<BossEncounterHUD>().ShowPreview(_screenContent, hud);
                    break;
                case ScreenPreview.Victory:
                case ScreenPreview.Defeat:
                case ScreenPreview.FullSetComplete:
                case ScreenPreview.FullSetEnded:
                    var victory = screen == ScreenPreview.Victory;
                    _screenContent.Add(BuildHudRow(false, victory));
                    resultsTree.CloneTree(_screenContent);
                    var results = PreviewComponent<ResultMenu>();
                    if (screen is ScreenPreview.FullSetComplete or ScreenPreview.FullSetEnded)
                        results.ShowFullSetPreview(_screenContent, theme, tuning, musicFont, seatedPlayer, resultInstruments,
                            roster, gameFlow, screen == ScreenPreview.FullSetComplete);
                    else results.ShowPreview(_screenContent, theme, tuning, musicFont, seatedPlayer, resultInstruments, roster, hud, victory);
                    _tickScreen = results.UpdatePreview;
                    break;
                case ScreenPreview.Dialogue:
                    dialogueTree.CloneTree(_screenContent);
                    var dialogue = PreviewComponent<CutsceneDialogueView>();
                    dialogue.ShowPreview(_screenContent, theme, tuning, cutsceneTuning);
                    _tickScreen = dialogue.UpdatePreview;
                    break;
            }
        }

#if UNITY_EDITOR
        private void ResolveMissingScreenAssets()
        {
            // An already open scene can retain empty fields after the gallery adds new serialized references.
            // Resolve them for this editor session without dirtying the user's scene.
            const string ui = "Assets/Gameplay/UI/";
            const string cutscenes = "Assets/Gameplay/Cutscenes/";
            LoadIfMissing(ref mainMenuTree, ui + "MainMenu/MainMenu.uxml");
            LoadIfMissing(ref pauseMenuTree, ui + "PauseMenu/PauseMenu.uxml");
            LoadIfMissing(ref playerHudTree, ui + "GameplayHUD/PlayerHudPanel.uxml");
            LoadIfMissing(ref bossHudTree, ui + "BossEncounterHUD/BossEncounterHUD.uxml");
            LoadIfMissing(ref bossHudStyles, ui + "BossEncounterHUD/BossEncounterHUD.uss");
            LoadIfMissing(ref resultsTree, ui + "ResultMenu/ResultMenu.uxml");
            LoadIfMissing(ref dialogueTree, cutscenes + "UI/Cutscene.uxml");
            LoadIfMissing(ref menuTuning, "Assets/Tuning/UI/MainMenuTuning.asset");
            LoadIfMissing(ref gameFlow, "Assets/Tuning/Flow/GameFlow.asset");
            LoadIfMissing(ref cutsceneTuning, "Assets/Tuning/Cutscenes/CutsceneTuning.asset");

            if (seatedPlayer == null)
            {
                foreach (var asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/AnimationSheet.png"))
                {
                    if (asset is not Sprite sprite || sprite.name != "AnimationSheet_41") continue;
                    seatedPlayer = sprite;
                    break;
                }
            }

            if (resultInstruments == null || resultInstruments.Length != 4)
                resultInstruments = new GameObject[4];
            const string instruments = ui + "ResultMenu/Prefabs/";
            LoadIfMissing(ref resultInstruments[0], instruments + "PlayerCymbal.prefab");
            LoadIfMissing(ref resultInstruments[1], instruments + "PlayerGuitar.prefab");
            LoadIfMissing(ref resultInstruments[2], instruments + "PlayerFlute.prefab");
            LoadIfMissing(ref resultInstruments[3], instruments + "PlayerTrombone.prefab");
        }

        private static void LoadIfMissing<T>(ref T asset, string path) where T : Object
        {
            if (asset == null) asset = UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
        }
#endif

        private VisualElement BuildHudRow(bool inspection, bool victory)
        {
            var row = Element("preview-hud-row", "hud-root", PickingMode.Ignore);
            row.style.bottom = hud.bottomMargin;
            for (var i = 0; i < roster.Length; i++)
            {
                var character = roster[i];
                if (character == null) continue;
                var panel = new PlayerHudPanel(null, hud, playerHudTree, _abilitiesView) { name = $"preview-player-{i}" };
                row.Add(panel);
                panel.ShowSample(character, i == 0, i == 2, inspection && i == 0, i);
                if (victory)
                    panel.ShowVictoryAward(new ResultAwardPanel(character.Tint, ResultMenu.SampleAward(i), theme, tuning, hud, i));
            }
            row.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                var columns = row.childCount * (hud.columnWidth + hud.playerGap);
                if (columns > 0f) row.style.scale = new Scale(Vector2.one * Mathf.Clamp01((evt.newRect.width - 16f) / columns));
            });
            return row;
        }

        private T PreviewComponent<T>() where T : Component
        {
            // Keep scene controllers inactive. Only their presentation methods bind to the cloned view.
            _previewHost = new GameObject("Playground screen preview") { hideFlags = HideFlags.HideAndDontSave };
            _previewHost.SetActive(false);
            return _previewHost.AddComponent<T>();
        }

        private void ClearPreview()
        {
            _screenContent?.RemoveFromHierarchy();
            _screenContent = null;
            _tickScreen = null;
            if (_previewHost == null) return;
            if (Application.isPlaying) Destroy(_previewHost);
            else DestroyImmediate(_previewHost);
            _previewHost = null;
        }

        private float CardWidth => _abilitiesView.CardWidth;

        private VisualElement BuildFourPlayerView()
        {
            var group = Element("four-player-view-content", "ui-playground-four-player");
            var row = Element("four-player-row", "ui-playground-four-player-row");
            foreach (var character in roster)
            {
                if (character == null) continue;
                var column = Element(null, "ui-playground-column");
                column.style.width = hud.columnWidth;
                column.style.marginLeft = column.style.marginRight = hud.playerGap * 0.5f;
                var accent = character == guitar && tuning.overrideGuitarAccent ? tuning.guitarAccent : character.Tint;
                column.Add(BuildAbilities(character, accent, character == guitar, row.childCount));
                row.Add(column);
            }
            group.Add(row);
            return group;
        }

        private VisualElement BuildComponents(Color accent)
        {
            var gallery = Element("components", "ui-playground-component-grid");
            var plain = SamplePanel("Rounded panel");
            plain.Add(_abilitiesView.Type("Plum surface · Cream outline", theme.Body, theme.MutedText, tuning.typography.sampleDescription));
            gallery.Add(plain);

            var backing = Element("backing-sample", "crescendo-panel");
            backing.AddToClassList("ui-playground-component");
            backing.Add(CrescendoDecorations.Backing(tuning.panel, tuning.backing, tuning.backingMaterial, accent));
            var ink = SamplePanel("Backing and corner dither");
            ink.Add(CrescendoDecorations.CornerInk(tuning.dither, tuning.ditherMaterial, theme.Coral));
            ink.Add(_abilitiesView.Type("Solid backing · Tapered corner dots", theme.Body, theme.MutedText, tuning.typography.sampleDescription));
            backing.Add(ink);
            gallery.Add(backing);

            var strips = SamplePanel("Slanted highlights");
            strips.Add(_abilitiesView.AbilitiesHighlight(accent));
            strips.Add(_abilitiesView.Highlight("SPECIAL", accent, tuning.typography.abilityCategory));
            strips.Add(_abilitiesView.Highlight("Resume", theme.Coral, tuning.typography.selectedMenuOption));
            gallery.Add(strips);

            var staff = SamplePanel("Musical notation");
            var slot = Element(null, "ui-playground-staff-sample", PickingMode.Ignore);
            slot.Add(CrescendoDecorations.Staff(tuning.footerStaff, musicFont, theme.Coral, 300f, 100f));
            staff.Add(slot);
            gallery.Add(staff);
            return gallery;
        }

        private VisualElement SamplePanel(string heading)
        {
            var panel = CrescendoDecorations.Surface(tuning.panel, theme.BasePlum, theme.Cream);
            panel.AddToClassList("ui-playground-component");
            panel.Add(_abilitiesView.Type(heading, theme.Heading, theme.Cream, tuning.typography.sampleTitle));
            return panel;
        }

        private void AddViewButton(VisualElement controls, string text, string name, PreviewView view)
        {
            var button = new Button(() => SetView(view)) { name = name, text = text };
            StyleControl(button);
            controls.Add(button);
        }

        private void SetView(PreviewView view)
        {
            _view = view;
            _specimens.style.display = view == PreviewView.Specimens ? DisplayStyle.Flex : DisplayStyle.None;
            _fourPlayers.style.display = view == PreviewView.FourPlayers ? DisplayStyle.Flex : DisplayStyle.None;
            _components.style.display = view == PreviewView.Components ? DisplayStyle.Flex : DisplayStyle.None;
            StyleBackdropSelection(_stage.Q<Button>("specimens-view"), view == PreviewView.Specimens);
            StyleBackdropSelection(_stage.Q<Button>("four-player-view"), view == PreviewView.FourPlayers);
            StyleBackdropSelection(_stage.Q<Button>("component-view"), view == PreviewView.Components);
            _screens.style.display = view == PreviewView.Screens ? DisplayStyle.Flex : DisplayStyle.None;
            StyleBackdropSelection(_stage.Q<Button>("screens-view"), view == PreviewView.Screens);
            if (view == PreviewView.Screens) SelectScreen(_selectedScreen);
            else ClearPreview();
        }

        private VisualElement BuildAbilities(CharacterDefinition character, Color accent, bool keyboard, int playerSlot = 0)
        {
            var medallions = Element("preview-roster", "instrument-card-roster", PickingMode.Ignore);
            foreach (var instrument in roster)
            {
                if (instrument == null || instrument.Portrait == null) continue;
                var portrait = _abilitiesView.BuildMedallion(instrument);
                var selected = instrument == character;
                _abilitiesView.StyleMedallion(portrait, selected ? accent : instrument.Tint, selected, false);
                medallions.Add(portrait);
            }
            return _abilitiesView.BuildPicker(character, accent, keyboard, medallions, playerSlot);
        }

        private VisualElement BuildMenu()
        {
            var container = Element("menu-specimen", "crescendo-panel");
            container.style.width = tuning.menuWidth;
            container.Add(CrescendoDecorations.Backing(tuning.panel, tuning.backing, tuning.backingMaterial, theme.Coral));
            var panel = CrescendoDecorations.Surface(tuning.panel, theme.BasePlum, theme.Cream);
            panel.AddToClassList("ui-playground-menu");
            panel.Add(CrescendoDecorations.CornerInk(tuning.dither, tuning.ditherMaterial, theme.Coral));
            var title = _abilitiesView.Type("Paused", theme.Heading, theme.Cream, tuning.typography.menuTitle);
            title.AddToClassList("ui-playground-menu-title");
            panel.Add(title);
            panel.Add(_abilitiesView.Highlight("Resume", theme.Coral, tuning.typography.selectedMenuOption));
            var settings = _abilitiesView.Type("Settings", theme.Subheading, theme.Cream, tuning.typography.menuOption);
            settings.AddToClassList("ui-playground-menu-option");
            panel.Add(settings);
            var leave = _abilitiesView.Type("Return to Lobby", theme.Subheading, theme.Cream, tuning.typography.menuOption);
            leave.AddToClassList("ui-playground-menu-option");
            panel.Add(leave);
            var ornament = Element(null, "ui-playground-menu-ornament", PickingMode.Ignore);
            ornament.Add(_abilitiesView.BuildFooterStaff(tuning.menuWidth, 52f, theme.Coral));
            panel.Add(ornament);
            container.Add(panel);
            return container;
        }

        private void AddBackdropButton(VisualElement controls, string text, int index)
        {
            var button = new Button(() => SetBackdrop(index)) { text = text, name = $"backdrop-{index}" };
            StyleControl(button);
            controls.Add(button);
            StyleBackdropSelection(button, index == _activeBackdrop);
        }

        private void StyleControl(Button button)
        {
            button.AddToClassList("ui-playground-backdrop-button");
            _abilitiesView.ApplyTypography(button, theme.Label, tuning.typography.previewButton);
            button.style.color = theme.Cream;
            button.style.backgroundColor = theme.BasePlum;
        }

        private void SetBackdrop(int index)
        {
            _activeBackdrop = index;
            var texture = index switch { 1 => dark, 2 => nightclub, _ => outdoor };
            _backdrop.style.backgroundImage = texture != null ? new StyleBackground(texture) : StyleKeyword.None;
            _backdrop.style.unityBackgroundImageTintColor = index == 1 ? new Color(0.6f, 0.62f, 0.7f) : Color.white;
            for (var button = 0; button < 3; button++)
            {
                var control = _stage.Q<Button>($"backdrop-{button}");
                if (control != null) StyleBackdropSelection(control, button == index);
            }
        }

        private void StyleBackdropSelection(Button button, bool selected)
        {
            button.EnableInClassList("ui-playground-selected-backdrop", selected);
            var border = selected ? theme.Cream : theme.MutedText;
            button.style.borderTopColor = button.style.borderBottomColor =
                button.style.borderLeftColor = button.style.borderRightColor = border;
        }

        private static VisualElement Element(string name, string className, PickingMode picking = PickingMode.Position)
        {
            var element = new VisualElement { name = name, pickingMode = picking };
            element.AddToClassList(className);
            return element;
        }
    }
}
