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
        private readonly bool[] _present = new bool[4];
        private VisualElement _row;
        private Label _joinHint;
        private LobbyManager _lobby;
        private bool _started;
        private bool _rosterDirty;
        private bool _hidden;
        private int _appliedRevision = -1;
        private InstrumentAbilitiesView _abilitiesView;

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
            root.pickingMode = PickingMode.Ignore;
            _row = root.Q("players");
            _joinHint = root.Q<Label>("join-hint");
            if (tuning == null || playerPanel == null || styleSheet == null || _row == null || _joinHint == null || session == null
                || instrumentTheme == null || instrumentTuning == null || instrumentStyles == null)
            {
                Debug.LogError("GameplayHUD requires its session, tuning, template, stylesheet and document roots.", this);
                return;
            }
            if (!root.styleSheets.Contains(styleSheet)) root.styleSheets.Add(styleSheet);
            if (!root.styleSheets.Contains(instrumentStyles)) root.styleSheets.Add(instrumentStyles);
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
            ClearVictoryAwards();
            _lobby = scene.name == SceneNames.Lobby ? FindFirstObjectByType<LobbyManager>() : null;
            _hidden = scene.name == SceneNames.Cutscene1;
            _row.style.display = _hidden ? DisplayStyle.None : DisplayStyle.Flex;
            // hide the document's contents, not its component: panel instances and listeners survive the cutscene.
            if (_hidden) _joinHint.style.display = DisplayStyle.None;
        }

        internal void ShowVictoryAwards(Player mostHealth, Player mostResonances)
        {
            foreach (var panel in _panels)
            {
                var player = panel?.BoundPlayer;
                if (player == null) continue;

                panel.ClearVictoryAwards();
                var accent = player.Character != null ? player.Character.Tint : player.PlayerColor;
                var award = player == mostResonances ? "Most Resonances"
                    : player == mostHealth ? "Most HP left"
                    : "Bandmate";
                panel.AddVictoryAward(BuildVictoryAward(award, accent, player == mostResonances, player == mostHealth));
            }
        }

        internal void ClearVictoryAwards()
        {
            foreach (var panel in _panels) panel?.ClearVictoryAwards();
        }

        private VisualElement BuildVictoryAward(string title, Color accent, bool resonance, bool health)
        {
            var label = new Label(title) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("victory-award-label");
            CrescendoDecorations.StyleText(label, instrumentTheme.Label, instrumentTheme.Cream);
            var badge = CrescendoDecorations.Strip(label, instrumentTuning.highlight,
                CrescendoDecorations.Alpha(instrumentTheme.BasePlum, 0.96f));
            badge.AddToClassList("victory-award");
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("victory-award-icon");
            if (resonance || !health)
            {
                icon.AddToClassList(resonance ? "victory-award-icon--resonance" : "victory-award-icon--bandmate");
                icon.style.unityBackgroundImageTintColor = accent;
            }
            else
            {
                icon.generateVisualContent += context =>
                {
                    var rect = context.visualElement.contentRect;
                    var painter = context.painter2D;
                    painter.fillColor = accent;
                    CrescendoDecorations.TraceHeart(painter, rect.width, rect.height, tuning.heartNotchDepth, tuning.heartBottomTaper);
                    painter.Fill();
                };
            }
            badge.Insert(0, icon);
            return badge;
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
                    else if (_panels[index].BoundPlayer != player) _panels[index].BindPlayer(player);
                }
                var order = 0;
                for (var i = 0; i < _panels.Length; i++)
                {
                    if (!_present[i] && _panels[i] != null)
                    {
                        _panels[i].RemoveFromHierarchy();
                        _panels[i] = null;
                    }
                    if (_panels[i] == null) continue;
                    if (_row.IndexOf(_panels[i]) != order) _row.Insert(order, _panels[i]);
                    order++;
                }
            }
            _joinHint.style.display = !_hidden && _lobby != null && _row.childCount < 4 ? DisplayStyle.Flex : DisplayStyle.None;
            _joinHint.style.left = _row.childCount == 0 ? new StyleLength(0f) : new StyleLength(StyleKeyword.Auto);
            _joinHint.style.right = _row.childCount == 0 ? 0 : 20;
            if (_hidden) return;
            var hasAnimatedDecoration = false;
            foreach (var panel in _panels)
            {
                if (panel == null) continue;
                panel.Refresh(_lobby);
                hasAnimatedDecoration |= panel.HasAnimatedDecoration;
            }
            if (hasAnimatedDecoration) CrescendoDecorations.UpdateDecorationTime(Time.unscaledTime);
        }

        private void OnDisable()
        {
            if (session != null)
            {
                session.PlayerRegistered -= RosterChanged;
                session.PlayerUnregistered -= RosterChanged;
            }
            SceneManager.sceneLoaded -= SceneLoaded;
            for (var i = 0; i < _panels.Length; i++) _panels[i] = null;
            _row?.Clear();
            _abilitiesView = null;
        }
    }
}
