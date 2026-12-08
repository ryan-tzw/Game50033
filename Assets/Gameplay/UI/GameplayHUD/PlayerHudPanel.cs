namespace Game50033
{
    using UnityEngine;
    using UnityEngine.InputSystem;
    using UnityEngine.UIElements;

    public sealed class PlayerHudPanel : VisualElement
    {
        private enum PanelMode { Selecting, Ready, Gameplay }
        private Player _player;
        private PlayerInput _input;
        private PlayerCharacterSelect _selector;
        private readonly GameplayHudTuning _tuning;
        private readonly HudAbilityIcon[] _icons = new HudAbilityIcon[5];
        private readonly InstrumentAbilitiesView _abilitiesView;
        private VisualElement _selectionCard;
        private int _cardThemeRevision = -1;
        private int _cardTuningRevision = -1;
        private readonly PlayerAbility[] _slots = new PlayerAbility[4];
        internal PlayerAbility AbilityAt(int slot) => _slots[slot];
        internal void SetRechargeFlash(int slot, float amount) => _icons[slot].SetRechargeFlash(amount);
        internal void SetDodgeRechargeFlash(float amount) => _icons[4].SetRechargeFlash(amount);

        internal void ClearRechargeFlashes()
        {
            foreach (var icon in _icons) icon.SetRechargeFlash(0f);
        }

        private readonly VisualElement _selection, _gameplay, _gameplayGroup, _rosterRow, _victoryAwards, _revivalFlash;
        private readonly HudHealthBar _hearts;
        private readonly Label _selectionStatus;
        private readonly Label _revivalCountdown;
        private PlayerHealth _revivalHealth;
        private float _revivalFlashAt = float.NegativeInfinity;
        private readonly VisualElement _portrait;
        private VisualElement[] _portraits = System.Array.Empty<VisualElement>();
        private CharacterRoster _shownRoster;
        private CharacterDefinition _shownCharacter;
        private int _shownHighlight = -1, _shownTaken = -1, _shownPreviewRevision = -1;
        private string _scheme;
        private bool _playStation;
        private Color _accent;
        private PanelMode? _mode;

        private readonly VisualElement _inspector, _inspectCard, _inspectSurface;
        private readonly CrescendoPanelTransition _selectionTransition, _inspectionTransition;
        private VisualElement _inspectBacking, _inspectDither, _inspectExplainer;
        private CharacterDefinition _inspectDecoratedCharacter;
        private int _inspectThemeRevision = -1, _inspectDecorationRevision = -1;
        private readonly VisualElement _inspectHint;
        private readonly Label _inspectKey, _inspectCaption, _inspectName, _inspectDescription;
        private readonly VisualElement _inspectCategory, _inspectEffects;
        private readonly VisualElement[] _inspectMarkers = new VisualElement[4];
        private readonly (VisualElement Row, Label Name, Label Value)[] _inspectStats = new (VisualElement, Label, Label)[3];
        private InputActionAsset _inspectInputAsset;
        private InputAction _inspectHold, _inspectPrevious, _inspectNext;
        private bool _inspecting;
        private bool _inspectingAward, _awardVerticalHeld;
        private ResultAwardBadge _victoryAward;
        private int _inspectSlot;
        private int _renderedInspectSlot = -1;

        public Player BoundPlayer => _player;

        internal bool HasAnimatedDecoration => _inspector.style.display != DisplayStyle.None
            || (_selection.style.display != DisplayStyle.None && _selectionCard != null);

        internal PlayerHudPanel(Player player, GameplayHudTuning tuning, VisualTreeAsset template, InstrumentAbilitiesView abilitiesView)
        {
            _tuning = tuning;
            _abilitiesView = abilitiesView;
            pickingMode = PickingMode.Ignore;
            AddToClassList("player-hud-panel");
            template.CloneTree(this);
            for (var i = 0; i < 5; i++) _icons[i] = this.Q<HudAbilityIcon>("slot-" + i);
            _hearts = this.Q<HudHealthBar>("hearts");
            _selection = this.Q("selection");
            _gameplay = this.Q("gameplay");
            _gameplayGroup = this.Q("gameplay-group");
            _revivalFlash = this.Q("revival-flash");
            _revivalCountdown = this.Q<Label>("revival-countdown");
            _victoryAwards = this.Q("victory-awards");
            _rosterRow = this.Q("roster");
            _selectionStatus = this.Q<Label>("selection-status");
            _inspector = this.Q("ability-inspector");
            _portrait = this.Q("active-portrait");
            _inspectCard = this.Q("inspect-card");
            _inspectSurface = this.Q("inspect-surface");
            _selectionTransition = new CrescendoPanelTransition(_selection, abilitiesView.Transitions, Color.clear);
            _inspectionTransition = new CrescendoPanelTransition(_inspector, abilitiesView.Transitions, Color.clear);
            _selectionTransition.Reset(false);
            _inspectionTransition.Reset(false);
            _inspectHint = this.Q("inspect-hint");
            _inspectKey = this.Q<Label>("inspect-key");
            _inspectCaption = this.Q<Label>("inspect-caption");
            _inspectName = this.Q<Label>("inspect-name");
            _inspectCategory = this.Q("inspect-type");
            _inspectEffects = this.Q("inspect-effects");
            _inspectDescription = this.Q<Label>("inspect-description");
            for (var i = 0; i < _inspectStats.Length; i++)
                _inspectStats[i] = (this.Q("inspect-stat-" + i), this.Q<Label>("inspect-stat-name-" + i),
                    this.Q<Label>("inspect-stat-value-" + i));
            for (var i = 0; i < _inspectMarkers.Length; i++)
            {
                var slot = i;
                var marker = new VisualElement { pickingMode = PickingMode.Ignore };
                marker.AddToClassList("ability-inspect-marker");
                marker.style.display = DisplayStyle.None;
                _inspectMarkers[i] = marker;
                _icons[i].Insert(0, marker);
                _icons[i].RegisterCallback<PointerEnterEvent>(_ =>
                {
                    if (_inspecting && _scheme == "Keyboard&Mouse")
                    {
                        _inspectSlot = slot;
                        SelectAward(false);
                    }
                });
            }

            ApplyTuning();
            RegisterCallback<AttachToPanelEvent>(_ => BindRevivalHealth(_player != null ? _player.Health : null));
            RegisterCallback<DetachFromPanelEvent>(_ => BindRevivalHealth(null));
            if (player != null) BindPlayer(player);
        }

        public void BindPlayer(Player player)
        {
            ClearVictoryAwards();
            _player = player;
            if (panel != null) BindRevivalHealth(player.Health);
            _input = player.GetComponent<PlayerInput>();
            _selector = player.GetComponent<PlayerCharacterSelect>();
            _scheme = null;
            _shownCharacter = null;
            _shownHighlight = _shownTaken = -1;
            _mode = null;
            _inspecting = false;
            _inspectionTransition.Reset(false);
            _selectionTransition.Reset(false);
            for (var i = 0; i < _inspectMarkers.Length; i++)
            {
                _icons[i].SetInteractionBadges(AbilityInteraction.None);
                _icons[i].pickingMode = PickingMode.Ignore;
                _inspectMarkers[i].style.display = DisplayStyle.None;
            }
            _inspectSlot = 0;
            _renderedInspectSlot = -1;
        }

        internal void AddVictoryAward(ResultAwardBadge award)
        {
            _victoryAward = award;
            _victoryAwards.Add(award);
            _victoryAwards.style.display = DisplayStyle.Flex;
        }

        private void BindRevivalHealth(PlayerHealth health)
        {
            if (_revivalHealth != null)
            {
                _revivalHealth.RevivalCompleted -= StartRevivalFlash;
                _revivalHealth.HealthReset -= ClearRevivalFeedback;
            }
            _revivalHealth = health;
            ClearRevivalFeedback();
            if (health == null) return;
            health.RevivalCompleted += StartRevivalFlash;
            health.HealthReset += ClearRevivalFeedback;
        }

        private void StartRevivalFlash()
        {
            if (_player.isActiveAndEnabled && !GameManager.IsSceneLoading)
                _revivalFlashAt = Time.unscaledTime;
        }

        internal void ClearRevivalFeedback()
        {
            _revivalFlashAt = float.NegativeInfinity;
            _revivalFlash.style.display = DisplayStyle.None;
            _revivalCountdown.style.display = DisplayStyle.None;
            _gameplayGroup.EnableInClassList("hud-downed", false);
            _gameplayGroup.style.opacity = 1f;
        }

        private void RefreshRevivalFeedback(bool downed)
        {
            var health = _player.Health;
            var showCountdown = downed && !health.RevivalPrevented && _player.isActiveAndEnabled;
            _gameplayGroup.EnableInClassList("hud-downed", downed);
            _gameplayGroup.style.opacity = downed ? _tuning.downedHudOpacity : 1f;
            _revivalCountdown.style.display = showCountdown ? DisplayStyle.Flex : DisplayStyle.None;
            if (showCountdown)
                _revivalCountdown.text = Mathf.CeilToInt(health.RevivalRemaining) + "s";

            if (downed || !_player.isActiveAndEnabled || GameManager.IsSceneLoading)
                _revivalFlashAt = float.NegativeInfinity;
            var fade = 1f - Mathf.Clamp01((Time.unscaledTime - _revivalFlashAt)
                / Mathf.Max(0.001f, _tuning.revivalFlashSeconds));
            _revivalFlash.style.display = fade > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            _revivalFlash.style.opacity = fade * fade * _tuning.revivalFlashOpacity;
        }

        internal void ClearVictoryAwards()
        {
            SelectAward(false);
            _victoryAward = null;
            _awardVerticalHeld = false;
            if (_player != null) _player.AwardInspectionOwnsVerticalInput = false;
            _victoryAwards.Clear();
            _victoryAwards.style.display = DisplayStyle.None;
        }

        public void ApplyTuning()
        {
            // theme text elements can override the inherited font definition, so apply the authored font to each label.
            var theme = _tuning.Theme;
            var foreground = _tuning.Foreground;
            var defaultFont = FontDefinition.FromFont(_tuning.font);
            _gameplay.Query<TextElement>().ForEach(text => text.style.unityFontDefinition = defaultFont);
            foreach (var label in new[] { _inspectName, _inspectDescription, _inspectKey, _inspectCaption })
            {
                label.style.unityFontDefinition = defaultFont;
                label.style.color = foreground;
            }
            _selectionStatus.style.unityFontDefinition = defaultFont;
            var headingFont = FontDefinition.FromFont(_tuning.headingFont != null ? _tuning.headingFont : _tuning.font);
            var labelFont = FontDefinition.FromFont(_tuning.promptFont != null ? _tuning.promptFont : _tuning.font);
            var iconWidth = _tuning.iconSize * 4 + _tuning.dodgeIconSize + _tuning.iconGap * 4;
            var heartRowHeight = Mathf.Max(_tuning.heartHeight + _tuning.heartOutlineWidth * 2f, _tuning.healthBarHeight) + 2f;
            var abilityRowHeight = Mathf.Max(_tuning.iconSize, _tuning.dodgeIconSize);
            var heartGap = _tuning.promptHeight * 0.5f + 8f;
            var controlsHeight = abilityRowHeight + heartGap + heartRowHeight;
            var controlsWidth = Mathf.Max(iconWidth, _tuning.healthBarWidth);
            var portraitWidth = _tuning.instrumentSize + _tuning.instrumentGap;
            var groupWidth = controlsWidth + portraitWidth;
            var groupLeft = (_tuning.columnWidth - groupWidth) * 0.5f;
            style.width = _tuning.columnWidth;
            style.height = StyleKeyword.Auto;
            style.marginLeft = style.marginRight = _tuning.playerGap * 0.5f;
            _inspectSurface.style.borderTopWidth = _inspectSurface.style.borderBottomWidth = _tuning.panelBorderWidth;
            _inspectSurface.style.borderLeftWidth = _inspectSurface.style.borderRightWidth = _tuning.panelBorderWidth;
            _inspectSurface.style.borderTopLeftRadius = _inspectSurface.style.borderTopRightRadius = _tuning.panelCornerRadius;
            _inspectSurface.style.borderBottomLeftRadius = _inspectSurface.style.borderBottomRightRadius = _tuning.panelCornerRadius;
            _gameplay.style.height = controlsHeight;
            _gameplayGroup.style.width = _revivalFlash.style.width = groupWidth;
            _gameplayGroup.style.height = _revivalFlash.style.height = controlsHeight;
            _gameplayGroup.style.left = _revivalFlash.style.left = groupLeft;
            _gameplayGroup.style.bottom = 0f;
            _revivalFlash.style.backgroundColor = foreground;
            _revivalCountdown.style.unityFontDefinition = FontDefinition.FromFont(
                _tuning.revivalCountdownFont ?? _tuning.abilityNumberFont ?? _tuning.font);
            _revivalCountdown.style.fontSize = _tuning.revivalCountdownSize;
            _revivalCountdown.style.left = groupLeft + portraitWidth;
            _revivalCountdown.style.width = controlsWidth;
            _revivalCountdown.style.color = foreground;
            _revivalCountdown.style.unityTextOutlineColor = _tuning.Ink;
            _revivalCountdown.style.unityTextOutlineWidth = 1.2f;
            var controls = this.Q("gameplay-controls");
            controls.style.width = controlsWidth;
            controls.style.height = controlsHeight;
            this.Q("abilities").style.height = abilityRowHeight;
            this.Q("abilities").style.justifyContent = Justify.Center;
            _hearts.style.height = heartRowHeight;
            _hearts.style.marginTop = heartGap;
            _portrait.style.width = _portrait.style.height = _tuning.instrumentSize;
            _portrait.style.bottom = 1f;
            _inspectHint.style.width = _tuning.instrumentSize;
            _inspectKey.style.unityFontDefinition = labelFont;
            _inspectKey.style.fontSize = _tuning.promptFontSize;
            _inspectKey.parent.style.height = _tuning.promptHeight;
            _inspectKey.parent.style.backgroundColor = _tuning.promptBackground;
            _inspectKey.parent.style.borderTopColor = _inspectKey.parent.style.borderBottomColor =
                _inspectKey.parent.style.borderLeftColor = _inspectKey.parent.style.borderRightColor = foreground;
            _inspectKey.parent.style.borderTopWidth = _inspectKey.parent.style.borderBottomWidth = _tuning.promptBorderWidth;
            _inspectKey.parent.style.borderLeftWidth = _inspectKey.parent.style.borderRightWidth = _tuning.promptBorderWidth;
            if (_inspectKey.parent.ClassListContains("kenney-trigger"))
                InputPromptGlyphs.StyleTrigger(_inspectKey, _tuning, true);
            _inspector.style.marginBottom = _tuning.inspectGap;
            for (var i = 0; i < 5; i++)
            {
                _icons[i].Configure(_tuning, i == 4, compactFrame: true);
                if (i < 4) _icons[i].style.marginRight = _tuning.iconGap;
            }
            var inspectPadding = _tuning.inspectPadding;
            _inspectSurface.style.paddingLeft = _inspectSurface.style.paddingRight = inspectPadding;
            _inspectSurface.style.paddingTop = _inspectSurface.style.paddingBottom = inspectPadding;
            _inspectSurface.style.backgroundColor = _tuning.inspectBackground;
            _inspectSurface.style.borderTopColor = _inspectSurface.style.borderBottomColor =
                _inspectSurface.style.borderLeftColor = _inspectSurface.style.borderRightColor = foreground;
            _inspectCaption.style.unityTextOutlineColor = _tuning.Ink;
            _inspectCaption.style.unityTextOutlineWidth = 0.75f;
            _inspectCaption.style.unityFontStyleAndWeight = FontStyle.Bold;
            _inspectCaption.style.fontSize = _tuning.previewFontSize * 0.85f;
            _inspectName.style.unityFontDefinition = headingFont;
            _inspectName.style.unityFontStyleAndWeight = FontStyle.Normal;
            _inspectName.style.fontSize = _tuning.previewFontSize * 1.35f;
            _inspectDescription.style.fontSize = _tuning.previewFontSize;
            foreach (var stat in _inspectStats)
            {
                stat.Name.style.unityFontDefinition = labelFont;
                stat.Name.style.color = theme != null ? theme.MutedText : foreground;
                stat.Value.style.unityFontDefinition = FontDefinition.FromFont(_tuning.abilityNumberFont ?? _tuning.font);
                stat.Row.style.backgroundColor = theme != null ? theme.SecondarySurface : _tuning.promptBackground;
                stat.Name.style.fontSize = _tuning.inspectStatFontSize;
                stat.Value.style.fontSize = _tuning.inspectStatFontSize;
            }
            _renderedInspectSlot = -1;
            _inspectDecoratedCharacter = null;
            _selectionStatus.style.height = 22f;
            _selectionStatus.style.fontSize = _tuning.previewFontSize * 0.85f;
            _shownRoster = null;
            _scheme = null;
            _mode = null;
            MarkDirtyRepaint();
            _hearts.Configure(_tuning);
        }

        public void Refresh(LobbyManager lobby = null)
        {
            if (_player == null) return;
            var mode = lobby == null ? PanelMode.Gameplay
                : _selector != null && _selector.State == PlayerCharacterSelect.SelectState.Selecting ? PanelMode.Selecting : PanelMode.Ready;
            if (_mode != mode)
            {
                _mode = mode;
                _renderedInspectSlot = -1;
                _shownCharacter = null;
                _selectionTransition.SetVisible(mode == PanelMode.Selecting);
                _selection.SetEnabled(mode == PanelMode.Selecting);
                _gameplay.style.display = mode != PanelMode.Selecting ? DisplayStyle.Flex : DisplayStyle.None;
                MarkDirtyRepaint();
            }
            var selectingTurn = mode == PanelMode.Selecting && lobby.ActiveSelector == _selector;
            var accent = _player.CharacterTint;
            _selection.style.opacity = mode == PanelMode.Selecting && !selectingTurn ? 0.45f : 1f;
            if (selectingTurn)
            {
                var turnColor = Color.Lerp(accent, Color.white, 0.65f);
                _selection.style.borderTopColor = _selection.style.borderBottomColor = turnColor;
                _selection.style.borderLeftColor = _selection.style.borderRightColor = turnColor;
            }
            var scheme = _input != null ? _input.currentControlScheme : string.Empty;
            var playStation = InputPromptGlyphs.IsPlayStation(_input);
            var chosen = _player.Character;
            _selectionTransition.FringeTint = accent;
            _inspectionTransition.FringeTint = accent;
            _hearts.Refresh(_player.Health, accent);

            RefreshRevivalFeedback(mode != PanelMode.Selecting && _player.Health.IsDowned);

            if (_scheme != scheme || _playStation != playStation || _accent != accent || mode != PanelMode.Selecting
                && (_shownCharacter != chosen || chosen != null && _shownPreviewRevision != chosen.PreviewRevision))
            {
                if (_scheme != scheme) _shownRoster = null;
                _scheme = scheme;
                _playStation = playStation;
                _renderedInspectSlot = -1;
                _accent = accent;
                _shownCharacter = null;
                _shownHighlight = -1;
                ApplyCharacterAppearance(chosen, accent, scheme == "Keyboard&Mouse", playStation);
                MarkDirtyRepaint();
                _hearts.MarkDirtyRepaint();
            }

            RefreshInspector(mode, scheme);

            if (mode == PanelMode.Selecting)
            {
                _selectionStatus.text = selectingTurn ? $"P{_player.PlayerIndex + 1} — Your turn" : "Waiting for your turn";
                var roster = lobby.Roster;
                if (_shownRoster != roster || _portraits.Length != roster.Count)
                {
                    _shownRoster = roster;
                    _rosterRow.Clear();
                    _portraits = new VisualElement[roster.Count];
                    for (var i = 0; i < roster.Count; i++)
                    {
                        var characterIndex = i;
                        var frame = new VisualElement
                        {
                            name = "character-" + i,
                            pickingMode = _scheme == "Keyboard&Mouse" ? PickingMode.Position : PickingMode.Ignore
                        };
                        frame.RegisterCallback<PointerEnterEvent>(_ =>
                        {
                            if (_input != null && _input.currentControlScheme == "Keyboard&Mouse" && _selector != null)
                                _selector.PreviewCharacter(characterIndex);
                        });
                        frame.RegisterCallback<ClickEvent>(evt =>
                        {
                            if (evt.button != 0 || _input == null || _input.currentControlScheme != "Keyboard&Mouse" || _selector == null) return;
                            _selector.PreviewCharacter(characterIndex);
                            _selector.TryConfirm();
                            evt.StopPropagation();
                        });
                        frame.AddToClassList("instrument-card-medallion-target");
                        var portrait = _abilitiesView.BuildMedallion(roster[i]);
                        portrait.style.transitionDuration = new System.Collections.Generic.List<TimeValue> { new(_tuning.portraitHighlightDuration, TimeUnit.Second) };
                        frame.Add(portrait);
                        _portraits[i] = portrait;
                        _rosterRow.Add(frame);
                    }
                    _shownHighlight = _shownTaken = -1;
                }
                if (roster.Count == 0)
                {
                    ClearSelectionCard();
                    _shownCharacter = null;
                    _selectionStatus.text = "No characters configured";
                    return;
                }
                var highlight = Mathf.Clamp(_selector.HighlightIndex, 0, roster.Count - 1);
                var character = roster[highlight];
                var taken = 0;
                for (var i = 0; i < roster.Count; i++)
                    if (lobby.IsClaimedByOther(roster[i], _selector)) taken |= 1 << i;
                _selectionStatus.text = !selectingTurn ? "Waiting for your turn"
                    : (taken & (1 << highlight)) != 0 ? "Taken by another player" : $"P{_player.PlayerIndex + 1} — Your turn";
                if (_shownHighlight != highlight || _shownTaken != taken)
                {
                    _shownHighlight = highlight;
                    _shownTaken = taken;
                    for (var i = 0; i < _portraits.Length; i++)
                    {
                        var classColor = roster[i] != null ? roster[i].Tint : accent;
                        _abilitiesView.StyleMedallion(_portraits[i], classColor, i == highlight, (taken & (1 << i)) != 0);
                    }
                    _selectionStatus.text = !selectingTurn ? "Waiting for your turn"
                        : (taken & (1 << highlight)) != 0 ? "Taken by another player" : $"P{_player.PlayerIndex + 1} — Your turn";
                }
                if (_shownCharacter != character || character != null && _shownPreviewRevision != character.PreviewRevision
                    || _cardThemeRevision != _abilitiesView.ThemeRevision || _cardTuningRevision != _abilitiesView.TuningRevision)
                {
                    _shownCharacter = character;
                    _shownPreviewRevision = character != null ? character.PreviewRevision : -1;
                    _cardThemeRevision = _abilitiesView.ThemeRevision;
                    _cardTuningRevision = _abilitiesView.TuningRevision;
                    ClearSelectionCard();
                    if (character == null) _selectionStatus.text = "Unavailable";
                    if (character != null)
                    {
                        _selectionCard = _abilitiesView.BuildPicker(character, character.Tint, scheme == "Keyboard&Mouse", _rosterRow, _player.PlayerIndex, playStation);
                        _selection.Insert(0, _selectionCard);
                    }
                }
                return;
            }

            if (_shownCharacter != chosen)
            {
                _shownCharacter = chosen;
                _shownPreviewRevision = chosen != null ? chosen.PreviewRevision : -1;
            }
            var abilities = _player.Abilities;
            for (var i = 0; i < 4; i++)
            {
                _icons[i].SetState(abilities != null ? abilities.GetAbilityState(_slots[i]) : default);
                var ready = abilities != null && abilities.isActiveAndEnabled && _player.isActiveAndEnabled
                    && _player.HasActiveInput && !_player.Health.IsDowned
                    ? abilities.GetReadyInteractions(_slots[i]) : AbilityInteraction.None;
                if (abilities == null || !abilities.IsResonanceReady(_slots[i])) ready &= ~AbilityInteraction.Resonance;
                _icons[i].RefreshReadyInteractions(ready, abilities != null && abilities.HasCompatibleReverberation(_slots[i]));
            }
            var movement = _player.Movement;
            _icons[4].SetState(movement != null ? new PlayerAbilityState(movement.DodgeRechargeRemaining,
                movement.DodgeRechargeTime, movement.DodgeCharges, movement.MaxDodgeCharges) : default);
        }

        private void ClearSelectionCard()
        {
            if (_selectionCard == null) return;
            _rosterRow.RemoveFromHierarchy();
            _selectionCard.RemoveFromHierarchy();
            _selection.Insert(0, _rosterRow);
            _selectionCard = null;
        }

        private void SetPortrait(VisualElement portrait, CharacterDefinition character)
        {
            portrait.Clear();
            if (character == null || character.Portrait == null) return;
            var medallion = _abilitiesView.BuildMedallion(character);
            medallion.style.width = medallion.style.height = Length.Percent(100f);
            medallion.style.marginLeft = medallion.style.marginRight = 0f;
            _abilitiesView.StyleMedallion(medallion, character.Tint, false, false);
            medallion.style.borderTopColor = medallion.style.borderBottomColor =
                medallion.style.borderLeftColor = medallion.style.borderRightColor = _tuning.Foreground;
            portrait.Add(medallion);
        }

        private void ApplyCharacterAppearance(CharacterDefinition chosen, Color accent, bool keyboard, bool playStation)
        {
            SetPortrait(_portrait, chosen);
            _portrait.style.display = chosen != null && chosen.Portrait != null ? DisplayStyle.Flex : DisplayStyle.None;
            _slots[0] = PlayerAbility.Primary;
            _slots[1] = PlayerAbility.Secondary;
            _slots[2] = keyboard ? PlayerAbility.Defensive : PlayerAbility.Special;
            _slots[3] = keyboard ? PlayerAbility.Special : PlayerAbility.Defensive;
            for (var i = 0; i < 5; i++)
            {
                var text = keyboard ? i == 2 ? "Q" : i == 3 ? "E" : string.Empty
                    : i == 0 ? "X" : i == 1 ? "Y" : i == 2 ? "A" : i == 3 ? "B" : playStation ? "R2" : "RT";
                var svg = keyboard ? i == 0 ? _tuning.leftMouse : i == 1 ? _tuning.rightMouse : i == 4 ? _tuning.space : null : null;
                var preview = i < 4 && chosen != null ? chosen.GetAbilityPreview(_slots[i]) : default;
                var artwork = i == 4 ? _tuning.dodgeIcon : preview.icon;
                _icons[i].SetAppearance(accent, artwork, chosen != null ? chosen.AbilityPalette : null, i == 4, text, svg, !keyboard && i < 4, playStation);
                _icons[i].SetInteractionBadges(preview.interactions, preview.conditionalInteractions);
            }
        }

        internal void ShowSample(CharacterDefinition character, bool keyboard, bool playStation, bool inspection, int slot)
        {
            _selection.style.display = DisplayStyle.None;
            _gameplay.style.display = DisplayStyle.Flex;
            _inspectHint.style.display = DisplayStyle.Flex;
            SetInspectionPrompt(keyboard, playStation);
            ApplyCharacterAppearance(character, character.Tint, keyboard, playStation);
            _hearts.ShowSample(4, 5, character.Tint);
            _inspector.style.display = inspection ? DisplayStyle.Flex : DisplayStyle.None;
            if (inspection)
            {
                _inspectSlot = keyboard ? 3 : 2;
                RenderInspection(character, slot, new PlayerAbilityStats(("DMG", "166–332"), ("CD", "12 s")));
            }
        }

        private void SetInspectionPrompt(bool keyboard, bool playStation)
        {
            var text = keyboard ? "Tab" : playStation ? "L2" : "LT";
            if (_inspectKey.text == text) return;
            _inspectKey.text = text;
            _inspectKey.parent.style.width = _tuning.promptHeight * (keyboard ? 1.5f : 1f);
            if (keyboard)
            {
                _inspectKey.style.unityFontDefinition = FontDefinition.FromFont(_tuning.font);
                _inspectKey.style.unityFontStyleAndWeight = FontStyle.Normal;
                _inspectKey.style.color = _tuning.Foreground;
                _inspectKey.parent.style.backgroundColor = _tuning.promptBackground;
                _inspectKey.parent.style.borderTopColor = _inspectKey.parent.style.borderBottomColor =
                    _inspectKey.parent.style.borderLeftColor = _inspectKey.parent.style.borderRightColor = _tuning.Foreground;
            }
            InputPromptGlyphs.StyleTrigger(_inspectKey, _tuning, !keyboard);
        }

        private void RefreshInspector(PanelMode mode, string scheme)
        {
            // use the paired action asset again after a player rebinds.
            var actions = _input != null ? _input.actions : null;
            if (_inspectInputAsset != actions)
            {
                _inspectInputAsset = actions;
                _inspectHold = actions?.FindAction("Player/InspectAbilities");
                _inspectPrevious = actions?.FindAction("Player/InspectPrevious");
                _inspectNext = actions?.FindAction("Player/InspectNext");
            }

            var keyboard = scheme == "Keyboard&Mouse";
            var available = mode != PanelMode.Selecting && _player.Character != null && _player.isActiveAndEnabled
                && _player.HasActiveInput && _inspectHold != null && _inspectHold.enabled;
            _inspectHint.style.display = available ? DisplayStyle.Flex : DisplayStyle.None;
            var gesture = _tuning.toggleAbilityInspection ? "Press" : "Hold";
            SetInspectionPrompt(keyboard, _playStation);
            _inspectHint.tooltip = gesture + " " + _inspectKey.text + " to inspect abilities";
            var open = available && (_tuning.toggleAbilityInspection
                ? _inspecting ^ _inspectHold.WasPressedThisFrame()
                : _inspectHold.IsPressed());
            _player.AwardInspectionOwnsVerticalInput = open && _victoryAward != null;
            if (!open) SelectAward(false);
            else if (_victoryAward != null)
            {
                if (!_inspecting) _awardVerticalHeld = true;
                var vertical = _player.ReadInspectionVertical();
                if (Mathf.Abs(vertical) < .35f) _awardVerticalHeld = false;
                if (!_awardVerticalHeld && Mathf.Abs(vertical) >= .6f)
                {
                    _awardVerticalHeld = true;
                    SelectAward(vertical > 0f);
                }
            }
            if (open != _inspecting || open && _renderedInspectSlot < 0)
            {
                _inspecting = open;
                _inspectionTransition.SetVisible(open && !_inspectingAward);
                _renderedInspectSlot = -1;
                for (var i = 0; i < _inspectMarkers.Length; i++)
                {
                    _icons[i].pickingMode = open && keyboard ? PickingMode.Position : PickingMode.Ignore;
                    if (!open) _inspectMarkers[i].style.display = DisplayStyle.None;
                }
            }

            if (!open || _inspectingAward) return;

            if (!keyboard)
            {
                if (_inspectPrevious?.WasPressedThisFrame() == true) _inspectSlot = (_inspectSlot + 3) % 4;
                if (_inspectNext?.WasPressedThisFrame() == true) _inspectSlot = (_inspectSlot + 1) % 4;
            }

            RenderInspection(_player.Character, _player.PlayerIndex);
        }

        private void SelectAward(bool select)
        {
            if (_inspectingAward == select) return;
            _inspectingAward = select;
            _victoryAward?.Inspect(select);
            _inspectionTransition.SetVisible(_inspecting && !select);
            if (_player != null)
                for (var i = 0; i < _inspectMarkers.Length; i++)
                    _inspectMarkers[i].style.display = !select && _inspecting && i == _inspectSlot ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void RenderInspection(CharacterDefinition character, int playerIndex, PlayerAbilityStats? sampleStats = null)
        {
            if (_inspectDecoratedCharacter != character || _inspectThemeRevision != _abilitiesView.ThemeRevision
                || _inspectDecorationRevision != _abilitiesView.TuningRevision)
            {
                _inspectBacking?.RemoveFromHierarchy();
                _inspectDither?.RemoveFromHierarchy();
                (_inspectBacking, _inspectDither) = _abilitiesView.BuildInspectionDecoration(character.Tint, playerIndex);
                _inspectCard.Insert(0, _inspectBacking);
                _inspectSurface.Insert(0, _inspectDither);
                _inspectDecoratedCharacter = character;
                _inspectThemeRevision = _abilitiesView.ThemeRevision;
                _inspectDecorationRevision = _abilitiesView.TuningRevision;
                _renderedInspectSlot = -1;
            }
            if (_renderedInspectSlot == _inspectSlot) return;
            _renderedInspectSlot = _inspectSlot;
            var ability = _slots[_inspectSlot];
            var preview = character.GetAbilityPreview(ability);
            var stats = sampleStats ?? _player?.Abilities?.GetAbilityStats(ability) ?? default;
            var accent = Color.Lerp(character.Tint, Color.white, 0.25f);

            _inspectName.text = string.IsNullOrEmpty(preview.name) ? ability.ToString() : preview.name;
            _inspectCategory.Clear();
            _inspectCategory.Add(_abilitiesView.AbilityCategory(ability, accent));
            _inspectEffects.Clear();
            _abilitiesView.AddMechanicTags(_inspectEffects, preview);
            _inspectEffects.style.display = _inspectEffects.childCount == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            _inspectDescription.text = preview.description;
            _inspectExplainer?.RemoveFromHierarchy();
            _inspectExplainer = _abilitiesView.BuildExplainer(preview.revType, preview.interactions);
            if (_inspectExplainer != null) _inspector.Insert(0, _inspectExplainer);

            for (var i = 0; i < _inspectMarkers.Length; i++)
            {
                var marker = _inspectMarkers[i];
                marker.style.display = i == _inspectSlot ? DisplayStyle.Flex : DisplayStyle.None;
                marker.style.borderTopColor = marker.style.borderBottomColor = accent;
                marker.style.borderLeftColor = marker.style.borderRightColor = accent;
            }

            for (var i = 0; i < _inspectStats.Length; i++)
            {
                var stat = _inspectStats[i];
                var entry = i == 0 ? stats.First : i == 1 ? stats.Second : stats.Third;
                stat.Row.style.display = string.IsNullOrEmpty(entry.Label) ? DisplayStyle.None : DisplayStyle.Flex;
                stat.Name.text = entry.Label;
                stat.Value.text = entry.Value;
                stat.Value.style.color = accent;
            }
        }

    }
}
