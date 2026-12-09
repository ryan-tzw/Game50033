namespace Game50033
{
    using UnityEngine;
    using UnityEngine.UIElements;
    using static DiscordanceVisualFeedback;

    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class BossEncounterHUD : MonoBehaviour
    {
        [SerializeField] private BaseBoss boss;
        [SerializeField] private GameManager gameManager;
        [SerializeField] private GameplayHudTuning typography;
        [SerializeField] private StyleSheet styleSheet;
        [SerializeField] private DiscordanceVisualTuning discordanceVisuals;

        private BossHealth _health;
        private BossDiscordance _discordance;
        private VisualElement _panel, _healthFill, _phaseBreak, _discordanceBar, _discordanceFill;
        private Label _healthValue, _discordanceValue;
        private VisualElement[] _statuses;
        private VisualElement[] _markers;
        private IVisualElementScheduledItem[] _markerPulses;
        private bool _started;
        private VisualElement _styledPanel;
        private GameState _gameState = GameState.Encounter;
        private bool? _shown;
        private readonly DiscordanceVisualFeedback _inkFeedback = new();
        private DiscordanceMeterInk _meterInk;
        private VisualElement _resonanceStream;
        private Camera _streamCamera;
        private bool _inkVisible;

        private void Start()
        {
            _started = true;
            Bind();
        }

        private void OnEnable()
        {
            if (_started) Bind();
        }

        private void Bind()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            _panel = root.Q("boss-hud");
            if (_panel == null || boss == null || boss.Health == null || styleSheet == null)
            {
                Debug.LogError("Boss encounter HUD requires a boss, its UXML and a stylesheet.", this);
                if (_panel != null) _panel.style.display = DisplayStyle.None;
                return;
            }

            if (!root.styleSheets.Contains(styleSheet)) root.styleSheets.Add(styleSheet);
            _discordance = boss.GetComponent<BossDiscordance>();
            BindView(root, boss.DisplayName, _discordance != null);

            _health = boss.Health;
            _health.HealthChanged += UpdateHealth;
            boss.PhaseChanged += UpdatePhase;
            UpdateHealth(_health.CurrentHealth, _health.MaxHealth);
            UpdatePhase(boss.Phase);

            if (_discordance != null)
            {
                _inkFeedback.Bind(_discordance);
                BuildMarkers(root, _discordance.Thresholds, _discordance.Maximum);
                _discordance.ValueChanged += UpdateDiscordance;
                _discordance.LevelChanged += UpdateStatuses;
                UpdateDiscordance(_discordance.Value);
                UpdateStatuses(_discordance.Level, _discordance.Level);
            }

            if (gameManager != null)
            {
                gameManager.StateChanged += UpdateVisibility;
                UpdateVisibility(gameManager.State, gameManager.State);
            }
        }

        internal void BindTutorial(VisualElement root, TutorialCombatTracker tracker)
        {
            root.pickingMode = PickingMode.Ignore;
            _panel = root.Q("boss-hud");

            if (!root.styleSheets.Contains(styleSheet)) root.styleSheets.Add(styleSheet);
            BindView(root, string.Empty, true);
            BuildMarkers(root, tracker.DiscordanceSettings?.thresholds ?? System.Array.Empty<float>(), tracker.DiscordanceMax);
            _panel.AddToClassList("boss-hud--tutorial");
            TrackerLevelChanged(tracker.DiscordanceLevel, tracker.DiscordanceLevel);
            SetDiscordance(tracker.Discordance, tracker.DiscordanceMax);
        }

        internal bool TutorialIntroAnimating { get; private set; }
        private bool _introPlayed;
        private bool _introCentred;

        // the meter appears at screen centre with a title once per tutorial
        internal void ShowTutorialIntro()
        {
            if (_panel == null) return;
            ShowTutorial(true);
            if (_introPlayed) return;
            _introPlayed = true;
            _introCentred = true;
            _panel.AddToClassList("boss-hud--enter");
            _panel.AddToClassList("boss-hud--snap");
            _panel.AddToClassList("boss-hud--intro");
            // wait for layout then place at centre without a slide and fade in
            _panel.schedule.Execute(() =>
            {
                if (!_introCentred) return;
                _panel.style.top = (_panel.parent.resolvedStyle.height - _panel.resolvedStyle.height) * .5f;
                _panel.schedule.Execute(() =>
                {
                    _panel.RemoveFromClassList("boss-hud--snap");
                    _panel.RemoveFromClassList("boss-hud--enter");
                }).StartingIn(50);
            }).StartingIn(50);
        }

        // slides the same meter up to its normal spot and fades the title
        internal void MoveTutorialIntro()
        {
            if (_panel == null || !_introCentred) return;
            _introCentred = false;
            TutorialIntroAnimating = true;
            _panel.RemoveFromClassList("boss-hud--intro");
            _panel.style.top = StyleKeyword.Null;
            _panel.RegisterCallback<TransitionEndEvent>(OnIntroMoved);
            _panel.schedule.Execute(EndIntroMove).StartingIn(1200);
        }

        private void OnIntroMoved(TransitionEndEvent evt)
        {
            foreach (var property in evt.stylePropertyNames)
                if (property == "top") EndIntroMove();
        }

        private void EndIntroMove()
        {
            TutorialIntroAnimating = false;
            _panel?.UnregisterCallback<TransitionEndEvent>(OnIntroMoved);
        }

        private void ResetTutorialIntro()
        {
            _introPlayed = false;
            _introCentred = false;
            EndIntroMove();
            _panel.RemoveFromClassList("boss-hud--intro");
            _panel.RemoveFromClassList("boss-hud--enter");
            _panel.RemoveFromClassList("boss-hud--snap");
            _panel.style.top = StyleKeyword.Null;
        }

        internal void ShowTutorial(bool visible)
        {
            if (_panel == null) return;
            if (!visible) ResetTutorialIntro();
            _panel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) ClearInk();
        }

        internal void PresentTutorial(TutorialCombatTracker tracker)
        {
            if (_meterInk != null) PresentDiscordance(tracker.Discordance, tracker.DiscordanceMax, tracker.DiscordanceLevel);
        }

        internal void TrackerLevelChanged(int previous, int current)
        {
            UpdateStatuses(previous, current);
            _inkFeedback.TrackLevel(previous, current, true);
        }

        internal void TrackerResonanceReduced(float before, float after, Vector3 origin) =>
            _inkFeedback.RecordReduction(before, after, origin);

        private void BindView(VisualElement root, string displayName, bool hasDiscordance)
        {
            var bossName = root.Q<Label>("boss-name");
            bossName.text = displayName;
            ApplyTypography();

            _healthFill = root.Q("health-fill");
            _phaseBreak = root.Q("phase-break");
            _healthValue = root.Q<Label>("health-value");
            _discordanceBar = root.Q("discordance");
            _discordanceFill = root.Q("discordance-fill");
            var discordanceDisplay = hasDiscordance ? DisplayStyle.Flex : DisplayStyle.None;
            _discordanceBar.style.display = discordanceDisplay;
            if (_styledPanel != _panel)
            {
                BuildRibbons();
                _styledPanel = _panel;
            }
            _discordanceValue = root.Q<Label>("discordance-value");
            _statuses = new[]
            {
                root.Q("resistance-status"),
                root.Q("haste-status"),
                root.Q("overcharge-status")
            };
            _statuses[0].tooltip = "Reduces conventional damage. Resonance damage stays at full strength.";
            _statuses[1].tooltip = "Shortens the wait between attacks.";
            _statuses[2].tooltip = "Stronger damage resistance, much shorter attack waits and recovery, and no extra idle at the default tuning.";
        }

        private void BuildMarkers(VisualElement root, System.Collections.Generic.IReadOnlyList<float> thresholds, float maximum)
        {
            var markerContainer = root.Q("discordance-markers");
            markerContainer.Clear();
            _markers = new VisualElement[thresholds.Count];
            _markerPulses = new IVisualElementScheduledItem[thresholds.Count];
            for (var i = 0; i < thresholds.Count; i++)
            {
                var fraction = Mathf.Clamp01(thresholds[i] / maximum);
                if (fraction >= 1f) continue;

                var marker = new VisualElement { pickingMode = PickingMode.Ignore };
                marker.AddToClassList("boss-meter__marker");
                marker.AddToClassList("boss-discordance__marker");
                marker.style.left = Length.Percent(100f * fraction);
                markerContainer.Add(marker);
                _markers[i] = marker;
                _markerPulses[i] = marker.schedule.Execute(() => marker.RemoveFromClassList("boss-marker--pulse"));
                _markerPulses[i].Pause();
            }
        }

        internal void ShowPreview(VisualElement root, GameplayHudTuning tuning)
        {
            typography = tuning;
            _panel = root.Q("boss-hud");
            BindView(root, "DJ Bot", true);
            BuildMarkers(root, new[] { 33f, 66f, 100f }, 100f);
            UpdateHealth(18650f, 30000f);
            UpdatePhaseMarker(15000f, 30000f, 1);
            SetDiscordance(76f, 100f);
            UpdateStatuses(2, 2);
        }

        private void OnDisable()
        {
            _inkFeedback.Bind(null);
            ClearInk();
            if (_health != null) _health.HealthChanged -= UpdateHealth;
            if (boss != null) boss.PhaseChanged -= UpdatePhase;
            if (_discordance != null)
            {
                _discordance.ValueChanged -= UpdateDiscordance;
                _discordance.LevelChanged -= UpdateStatuses;
            }
            if (gameManager != null) gameManager.StateChanged -= UpdateVisibility;
            if (_markerPulses != null)
                foreach (var pulse in _markerPulses) pulse?.Pause();
        }

        private void ApplyTypography()
        {
            if (typography == null) return;
            _panel.style.color = typography.Foreground;
            _panel.Query<Label>().ForEach(label =>
            {
                var font = typography.font;
                if ((label.ClassListContains("boss-name") || label.ClassListContains("boss-intro-title")) && typography.headingFont != null)
                    font = typography.headingFont;
                else if (label.ClassListContains("boss-meter__value") && typography.abilityNumberFont != null)
                    font = typography.abilityNumberFont;
                if (font != null) label.style.unityFontDefinition = FontDefinition.FromFont(font);
            });
        }

        private void BuildRibbons()
        {
            var theme = typography != null ? typography.Theme : null;
            Color cream = theme != null ? theme.Cream : new Color32(243, 228, 207, 255);
            Color coral = theme != null ? theme.Coral : new Color32(239, 130, 107, 255);
            Color plum = theme != null ? theme.BasePlum : new Color32(28, 23, 34, 255);
            const float border = 2f;
            const float slant = 16f;
            var healthHeight = Mathf.Max(20f, typography != null ? typography.bossHealthHeight : 26f);
            var discordanceHeight = Mathf.Max(14f, typography != null ? typography.bossDiscordanceHeight : 26f);
            var requestedInset = typography != null ? typography.bossMeterInset : 2f;
            var inset = Mathf.Clamp(requestedInset, 0f, (Mathf.Min(healthHeight, discordanceHeight) - 2f * border - 2f) * 0.5f);
            var fillInset = border + inset;
            const float leadingEdge = 49f;
            var backdrop = CrescendoDecorations.Alpha(plum, 0.94f);

            var healthTint = new Color32(173, 42, 78, 255);
            Color discordanceTint = new Color32(125, 70, 174, 255);
            PaintMeter(_panel.Q("health"), _healthFill, healthTint, healthHeight);
            var discordanceFillSlant = PaintMeter(_discordanceBar, _discordanceFill, discordanceTint, discordanceHeight);

            // Each outline is drawn inside its row. Overlap the rows by one outline width to share a seam.
            _discordanceBar.style.marginTop = -border;

            _panel.Q(className: "boss-meter__icon--discordance").style.unityBackgroundImageTintColor = discordanceTint;
            _panel.Q(className: "boss-meter__icon--health").generateVisualContent += context =>
            {
                var rect = context.visualElement.contentRect;
                var painter = context.painter2D;
                painter.fillColor = healthTint;
                CrescendoDecorations.TraceHeart(painter, rect.width, rect.height,
                    typography != null ? typography.heartNotchDepth * rect.height / typography.heartHeight : 2f,
                    typography != null ? typography.heartBottomTaper : 0.24f);
                painter.Fill();
            };

            if (discordanceVisuals != null)
            {
                _meterInk = new DiscordanceMeterInk(discordanceVisuals, discordanceFillSlant, slant, border);
                _meterInk.style.display = DisplayStyle.None;
                _meterInk.Overprint.style.display = DisplayStyle.None;
                _discordanceBar.Insert(0, _meterInk.Overprint);
                _discordanceFill.parent.Insert(1, _meterInk);
            }

            const float plateSlant = 24f;
            var plateOverprint = _panel.Q("boss-nameplate-overprint");
            var plateOffset = typography != null ? typography.bossNameplateOverprintOffset : new Vector2(2f, 3f);
            plateOverprint.style.translate = new Translate(plateOffset.x, plateOffset.y);
            CrescendoDecorations.PaintRibbon(plateOverprint,
                CrescendoDecorations.Alpha(coral, 0.78f), Color.clear, 0f, plateSlant);
            var plate = _panel.Q("boss-nameplate-face");
            CrescendoDecorations.PaintRibbon(plate, backdrop, cream, border, plateSlant);
            var nameY = typography != null ? typography.bossNameVerticalOffset : -5f;
            plate.Q<Label>("boss-name").style.translate = new Translate(0f, nameY);
            if (typography != null && typography.BossDecorations != null)
            {
                var decorations = typography.BossDecorations;
                plate.Insert(0, CrescendoDecorations.CornerInk(decorations.dither, decorations.ditherMaterial,
                    coral, animate: false, opacityOverride: typography.bossNameplateDitherOpacity,
                    falloffOverride: typography.bossNameplateDitherFalloff, ribbonFrame: new Vector2(plateSlant, border)));
            }

            var buffBackground = CrescendoDecorations.Alpha(theme != null ? theme.SecondarySurface : plum, 0.94f);
            var buffSlant = typography != null ? typography.bossBuffChipSlant : 8f;
            var buffOutline = typography != null ? typography.bossBuffChipOutlineWidth : 2f;
            Color buffIconTint = typography != null ? typography.bossBuffIconTint : new Color32(179, 124, 217, 255);
            _panel.Query<VisualElement>(className: "boss-status").ForEach(status =>
            {
                var shape = new VisualElement { pickingMode = PickingMode.Ignore };
                shape.AddToClassList("boss-status__shape");
                status.Insert(0, shape);
                CrescendoDecorations.PaintRibbon(shape, buffBackground, cream, buffOutline, buffSlant);
            });
            _panel.Query<VisualElement>(className: "boss-status__icon").ForEach(icon =>
                icon.style.unityBackgroundImageTintColor = buffIconTint);

            float PaintMeter(VisualElement meter, VisualElement fill, Color tint, float height)
            {
                meter.style.height = height;
                CrescendoDecorations.PaintRibbon(meter, backdrop, cream, border, slant);

                var track = meter.Q(className: "boss-meter__track");
                track.style.top = track.style.bottom = fillInset;
                var fillSlant = slant * (height - 2f * fillInset) / height;
                track.style.left = leadingEdge - fillSlant * 0.5f;
                track.style.right = fillInset * (1f + slant / height);
                meter.Q(className: "boss-meter__icon").style.left = leadingEdge - 8f;
                CrescendoDecorations.PaintRibbon(fill, tint, Color.clear, 0f, fillSlant);
                return fillSlant;
            }
        }

        private void UpdateHealth(float current, float maximum)
        {
            _healthFill.style.width = Length.Percent(100f * Mathf.Clamp01(current / maximum));
            _healthValue.text = $"{Mathf.CeilToInt(current):N0} / {Mathf.CeilToInt(maximum):N0}";
        }

        private void UpdatePhase(int phase) => UpdatePhaseMarker(_health.FirstPhaseBreak, _health.MaxHealth, phase);

        private void UpdatePhaseMarker(float? threshold, float maximum, int phase)
        {
            _phaseBreak.style.display = threshold.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (threshold.HasValue)
                _phaseBreak.style.left = Length.Percent(100f * Mathf.Clamp01(threshold.Value / maximum));
            _phaseBreak.EnableInClassList("boss-marker--reached", phase >= 2);
        }

        private void UpdateDiscordance(float value) => SetDiscordance(value, _discordance.Maximum);

        internal void SetDiscordance(float value, float maximum)
        {
            var fraction = Mathf.Clamp01(value / maximum);
            _discordanceFill.style.width = Length.Percent(100f * fraction);
            _discordanceValue.text = $"{Mathf.FloorToInt(100f * fraction)}%";
        }

        private void UpdateStatuses(int previous, int current)
        {
            for (var i = 0; i < _statuses.Length; i++)
                _statuses[i].style.display = i < current ? DisplayStyle.Flex : DisplayStyle.None;
            for (var i = 0; i < _markers.Length; i++)
            {
                var marker = _markers[i];
                if (marker == null) continue;
                marker.EnableInClassList("boss-marker--reached", i < current);
                if ((i < previous) == (i < current)) continue;
                marker.AddToClassList("boss-marker--pulse");
                _markerPulses[i].ExecuteLater(320);
            }
        }

        private void UpdateVisibility(GameState previous, GameState next)
        {
            _gameState = next;
            RefreshVisibility();
        }

        private void Update()
        {
            RefreshVisibility();
            if (_meterInk == null || _shown != true || _discordance == null || !_discordance.IsActive)
            {
                ClearInk();
                return;
            }

            PresentDiscordance(_discordance.Value, _discordance.Maximum, _discordance.Level);
        }

        private void PresentDiscordance(float value, float maximum, int level)
        {
            var release = _inkFeedback.ReleaseProgress(discordanceVisuals.resonanceDuration);
            var pulse = _inkFeedback.PulseProgress(discordanceVisuals.thresholdPulseDuration);
            var fraction = Mathf.Clamp01(value / maximum);
            if (level == 0 && release >= 1f)
            {
                ClearInk();
                return;
            }

            _inkVisible = _meterInk.Present(level, fraction, pulse, release, _inkFeedback.Before, _inkFeedback.After);
            var shake = level >= 3 ? discordanceVisuals.overchargedShake : level == 2 ? discordanceVisuals.stageTwoShake : 0f;
            shake *= Ease(release);
            var time = Time.time * discordanceVisuals.motionSpeed;
            _discordanceBar.style.translate = new Translate(Mathf.Sin(time * 32f) * shake, Mathf.Sin(time * 43f) * shake * .45f);
            PresentStream(discordanceVisuals.showResonanceStream && release < .45f);
        }

        private void ClearInk()
        {
            if (!_inkVisible) return;
            _inkVisible = false;
            _meterInk.style.display = DisplayStyle.None;
            _meterInk.Overprint.style.display = DisplayStyle.None;
            _discordanceBar.style.translate = new Translate(0f, 0f);
            PresentStream(false);
        }

        private void PresentStream(bool visible)
        {
            if (_resonanceStream == null && visible)
            {
                _resonanceStream = new VisualElement { pickingMode = PickingMode.Ignore };
                _resonanceStream.style.position = Position.Absolute;
                _resonanceStream.style.left = _resonanceStream.style.right = _resonanceStream.style.top = _resonanceStream.style.bottom = 0f;
                _resonanceStream.generateVisualContent += DrawStream;
                _panel.parent.Insert(0, _resonanceStream);
            }
            if (_resonanceStream == null) return;
            _resonanceStream.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (visible) _resonanceStream.MarkDirtyRepaint();
        }

        private void DrawStream(MeshGenerationContext context)
        {
            if (!_streamCamera) _streamCamera = Camera.main;
            if (!_streamCamera || _streamCamera.WorldToViewportPoint(_inkFeedback.Origin).z <= 0f) return;
            var start = _resonanceStream.WorldToLocal(RuntimePanelUtils.CameraTransformWorldToPanel(
                _resonanceStream.panel, _inkFeedback.Origin, _streamCamera));
            var end = _resonanceStream.WorldToLocal(_meterInk.LocalToWorld(new Vector2(
                _meterInk.contentRect.width * _inkFeedback.After, _meterInk.contentRect.height * .5f)));
            var progress = _inkFeedback.ReleaseProgress(discordanceVisuals.resonanceDuration) / .45f;
            var offset = Vector2.Perpendicular((end - start).normalized) * Mathf.Min(76f, Vector2.Distance(start, end) * .16f);
            var painter = context.painter2D;
            for (var i = 0; i < 8; i++)
            {
                var u = Ease(progress) - i * .045f;
                if (u <= 0f || u >= 1f) continue;
                var point = Vector2.LerpUnclamped(start, end, u) + offset * (4f * u * (1f - u));
                var tint = discordanceVisuals.lilacInk;
                tint.a *= discordanceVisuals.streamOpacity * (1f - Ease(progress)) * (1f - i / 8f);
                painter.fillColor = tint;
                painter.BeginPath();
                painter.Arc(point, Mathf.Lerp(2.5f, .8f, i / 8f), 0f, 360f);
                painter.ClosePath();
                painter.Fill();
            }
        }

        // shown during the encounter once the boss has started; a boss that waits for an intro (Boss One's
        // camera reveal) stays Inactive until then, so the HUD appears with the fight.
        private void RefreshVisibility()
        {
            if (_panel == null || boss == null) return;
            var show = (gameManager == null || _gameState == GameState.Encounter) && boss.State != BossState.Inactive;
            if (_shown == show) return;
            _shown = show;
            _panel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
