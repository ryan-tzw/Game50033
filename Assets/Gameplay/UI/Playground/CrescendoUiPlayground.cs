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

        private VisualElement _host;
        private VisualElement _stage;
        private VisualElement _backdrop;
        private VisualElement _specimens;
        private VisualElement _components;
        private VisualElement _fourPlayers;
        private int _revision = -1;
        private int _themeRevision = -1;
        private int _activeBackdrop;
        private enum PreviewView { Specimens, FourPlayers, Components }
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
                && _themeRevision == theme.Revision) return;
            Rebuild(root);
        }

        private void Rebuild(VisualElement root)
        {
            _stage?.RemoveFromHierarchy();
            _host = root;
            _revision = tuning.Revision;
            _themeRevision = theme.Revision;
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

            var controls = Element("backgrounds", "ui-playground-controls");
            _stage.Add(controls);
            AddBackdropButton(controls, "Outdoor", 0);
            AddBackdropButton(controls, "Dark", 1);
            AddBackdropButton(controls, "Nightclub", 2);
            AddViewButton(controls, "Specimens", "specimens-view", PreviewView.Specimens);
            AddViewButton(controls, "Four Players", "four-player-view", PreviewView.FourPlayers);
            AddViewButton(controls, "Components", "component-view", PreviewView.Components);
            SetView(_view);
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
