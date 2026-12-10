namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.SceneManagement;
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
        private sealed class ReductionFlight
        {
            internal readonly Vector3 Origin;
            internal readonly float Amount, StartedAt, FlightDuration, Bend;
            internal readonly int Seed;
            internal float ArrivedAt = float.PositiveInfinity;
            internal float ImpactFraction;

            internal ReductionFlight(DiscordanceReduction reduction, float maximum, float flightDuration, int seed)
            {
                Origin = reduction.GlyphCentre;
                Amount = reduction.Amount / maximum;
                FlightDuration = flightDuration;
                Seed = seed;
                Bend = seed % 2 == 0 ? 1f : -.8f;
                StartedAt = Time.time + reduction.DepartureDelay;
            }
        }

        private readonly List<ReductionFlight> _reductions = new();
        private readonly List<DiscordanceMeterInk.RemovedInk> _removedInk = new();
        private VisualElement _resonanceFlightLayer;
        private Camera _flightCamera;
        private float _displayedDiscordance;
        private float _discordanceFillSlant;
        private bool _inkVisible;
        private int _nextFlightSeed;
        private float _latestImpact = float.NegativeInfinity;
        private static readonly Color WhiteGold = new Color(1f, .98f, .85f);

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
                _discordance.ResonanceReduced += QueueReduction;
                _discordance.PresentationCleared += ClearReductions;
                _discordance.LevelChanged += UpdateStatuses;
                SceneManager.activeSceneChanged += OnSceneChanged;
                SetDiscordance(_discordance.Value / _discordance.Maximum);
                UpdateStatuses(_discordance.Level, _discordance.Level);
            }

            if (gameManager != null)
            {
                gameManager.StateChanged += UpdateVisibility;
                UpdateVisibility(gameManager.State, gameManager.State);
            }
            else
                RefreshVisibility();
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
            SetDiscordance(tracker.Discordance / tracker.DiscordanceMax);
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
            _shown = visible;
            _panel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (visible) return;
            ResetTutorialIntro();
            ClearReductions();
            _resonanceFlightLayer?.RemoveFromHierarchy();
            _resonanceFlightLayer = null;
        }

        internal void PresentTutorial(TutorialCombatTracker tracker)
        {
            if (_meterInk == null) return;
            var release = UpdateReductions(tracker.Discordance / tracker.DiscordanceMax);
            PresentDiscordance(tracker.DiscordanceLevel, release);
        }

        internal void TrackerLevelChanged(int previous, int current)
        {
            UpdateStatuses(previous, current);
            _inkFeedback.TrackLevel(previous, current, true);
        }

        internal void TrackerResonanceReduced(DiscordanceReduction reduction, float maximum) =>
            TryQueueFlight(reduction, maximum);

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
            _displayedDiscordance = -1f;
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
            SetDiscordance(.76f);
            UpdateStatuses(2, 2);
        }

        private void OnDisable()
        {
            _inkFeedback.Bind(null);
            ClearReductions();
            _resonanceFlightLayer?.RemoveFromHierarchy();
            _resonanceFlightLayer = null;
            _shown = null;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            if (_health != null) _health.HealthChanged -= UpdateHealth;
            if (boss != null) boss.PhaseChanged -= UpdatePhase;
            if (_discordance != null)
            {
                _discordance.ResonanceReduced -= QueueReduction;
                _discordance.PresentationCleared -= ClearReductions;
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
            _discordanceFillSlant = PaintMeter(_discordanceBar, _discordanceFill, discordanceTint, discordanceHeight);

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
                _meterInk = new DiscordanceMeterInk(discordanceVisuals, _discordanceFillSlant, slant, border);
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

        private void SetDiscordance(float fraction)
        {
            fraction = Mathf.Clamp01(fraction);
            if (_displayedDiscordance == fraction) return;
            var percent = Mathf.FloorToInt(100f * fraction);
            if (percent != Mathf.FloorToInt(100f * _displayedDiscordance))
                _discordanceValue.text = $"{percent}%";
            _displayedDiscordance = fraction;
            _discordanceFill.style.width = Length.Percent(100f * fraction);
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

        private void LateUpdate()
        {
            RefreshVisibility();
            if (_discordance == null) return;
            var actual = _discordance.Value / _discordance.Maximum;
            if (_shown != true || !_discordance.IsActive || GameManager.IsSceneLoading)
            {
                if (_reductions.Count > 0) ClearReductions();
                ClearInk();
                SetDiscordance(actual);
                return;
            }

            var release = UpdateReductions(actual);
            if (_meterInk != null) PresentDiscordance(_discordance.Level, release);
        }

        private void PresentDiscordance(int level, float release)
        {
            var shake = level >= 3 ? discordanceVisuals.overchargedShake : level == 2 ? discordanceVisuals.stageTwoShake : 0f;
            shake *= Ease(release);
            var time = Time.time * discordanceVisuals.motionSpeed;
            var sinceImpact = Time.time - _latestImpact;
            var kick = sinceImpact < discordanceVisuals.impactShakeDuration
                ? discordanceVisuals.impactShakeAmplitude * (1f - Ease(sinceImpact / discordanceVisuals.impactShakeDuration))
                    * Mathf.Cos(sinceImpact * 76f)
                : 0f;
            var offset = new Vector2(Mathf.Sin(time * 32f) * shake - kick,
                Mathf.Sin(time * 43f) * shake * .45f + kick * .3f);

            if (level == 0 && release >= 1f)
            {
                ClearInk();
            }
            else
            {
                var pulse = _inkFeedback.PulseProgress(discordanceVisuals.thresholdPulseDuration);
                _inkVisible = _meterInk.Present(level, _displayedDiscordance, pulse, release, offset, _removedInk);
            }

            _discordanceBar.style.translate = new Translate(offset.x, offset.y);
        }

        private void ClearInk()
        {
            _meterInk?.ClearSpray();
            if (!_inkVisible) return;
            _inkVisible = false;
            _meterInk.style.display = DisplayStyle.None;
            _meterInk.Overprint.style.display = DisplayStyle.None;
            _discordanceBar.style.translate = new Translate(0f, 0f);
        }

        internal bool TryPreviewResonance(BaseBoss source)
        {
            if (source != boss || !isActiveAndEnabled || _discordance == null || !_discordance.IsActive)
                return false;

            var sprite = source.GetComponentInChildren<SpriteRenderer>();
            var origin = sprite != null ? sprite.bounds.center : source.transform.position;
            return TryQueueFlight(new DiscordanceReduction(0f, origin, 0f), _discordance.Maximum);
        }

        private void QueueReduction(DiscordanceReduction reduction) => TryQueueFlight(reduction, _discordance.Maximum);

        private bool TryQueueFlight(DiscordanceReduction reduction, float maximum)
        {
            if (_meterInk == null || !discordanceVisuals.showResonanceFlight || _shown != true
                || _panel.panel == null || GameManager.IsSceneLoading) return false;
            if (!_flightCamera) _flightCamera = Camera.main;
            if (!_flightCamera || _flightCamera.WorldToViewportPoint(reduction.GlyphCentre).z <= 0f) return false;

            _reductions.Add(new ReductionFlight(reduction, maximum,
                Mathf.Max(.01f, discordanceVisuals.resonanceFlightDuration), _nextFlightSeed++ % 256));
            if (_resonanceFlightLayer != null) return true;
            _resonanceFlightLayer = new VisualElement { name = "discordance-resonance-flights", pickingMode = PickingMode.Ignore };
            _resonanceFlightLayer.style.position = Position.Absolute;
            _resonanceFlightLayer.style.left = _resonanceFlightLayer.style.right =
                _resonanceFlightLayer.style.top = _resonanceFlightLayer.style.bottom = 0f;
            _resonanceFlightLayer.generateVisualContent += DrawFlights;
            _panel.parent.Add(_resonanceFlightLayer);
            return true;
        }

        private float UpdateReductions(float actual)
        {
            if (_reductions.Count == 0)
            {
                SetDiscordance(actual);
                return 1f;
            }

            var now = Time.time;
            var reductionTime = Mathf.Max(.01f, discordanceVisuals.meterReductionDuration);
            var impactTime = Mathf.Max(discordanceVisuals.meterImpactDuration, discordanceVisuals.residualSparkleLifetime);
            var effectTime = Mathf.Max(reductionTime, impactTime);
            // Keep authoritative gains live. Only the unrevealed portion of each reduction stays on the HUD.
            var pending = 0f;
            for (var i = _reductions.Count - 1; i >= 0; i--)
            {
                var flight = _reductions[i];
                var sinceArrival = now - flight.ArrivedAt;
                if (sinceArrival >= effectTime)
                    _reductions.RemoveAt(i);
                else
                {
                    var remaining = 1f - Mathf.Clamp01(sinceArrival / reductionTime);
                    pending += flight.Amount * remaining * remaining;
                }
            }

            SetDiscordance(actual + pending);
            var newestRelease = 1f;
            _removedInk.Clear();
            foreach (var flight in _reductions)
            {
                if (float.IsPositiveInfinity(flight.ArrivedAt))
                {
                    if (now - flight.StartedAt < flight.FlightDuration) continue;
                    flight.ArrivedAt = _latestImpact = now;
                    flight.ImpactFraction = _displayedDiscordance;
                }
                var release = Mathf.Clamp01((now - flight.ArrivedAt) / reductionTime);
                if (release >= 1f || flight.Amount <= 0f) continue;
                newestRelease = Mathf.Min(newestRelease, release);
                _removedInk.Add(new DiscordanceMeterInk.RemovedInk(flight.ImpactFraction,
                    Mathf.Max(0f, flight.ImpactFraction - flight.Amount), release));
            }

            _resonanceFlightLayer.style.display = _reductions.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _resonanceFlightLayer.MarkDirtyRepaint();
            return newestRelease;
        }

        private void ClearReductions()
        {
            ClearInk();
            _reductions.Clear();
            _removedInk.Clear();
            _latestImpact = float.NegativeInfinity;
            if (_discordanceBar != null) _discordanceBar.style.translate = new Translate(0f, 0f);
            _flightCamera = null;
            if (_resonanceFlightLayer != null) _resonanceFlightLayer.style.display = DisplayStyle.None;
            if (_discordance != null && _discordanceFill != null && _discordanceValue != null)
                SetDiscordance(_discordance.Value / _discordance.Maximum);
        }

        private void OnSceneChanged(Scene previous, Scene current) => ClearReductions();

        private Vector2 FillBoundary(float fraction)
        {
            var track = _discordanceFill.parent;
            var rect = track.contentRect;
            var edge = rect.width * fraction;
            var slant = Mathf.Min(_discordanceFillSlant, edge * .4f);
            return _resonanceFlightLayer.WorldToLocal(track.LocalToWorld(
                rect.position + new Vector2(edge - slant * .5f, rect.height * .5f)));
        }

        private void DrawFlights(MeshGenerationContext context)
        {
            var now = Time.time;
            foreach (var flight in _reductions)
            {
                var arrived = !float.IsPositiveInfinity(flight.ArrivedAt);
                var impactAge = arrived ? now - flight.ArrivedAt : 0f;
                var elapsed = arrived ? flight.FlightDuration + impactAge : now - flight.StartedAt;
                if (elapsed < 0f) continue;
                var end = FillBoundary(arrived ? flight.ImpactFraction : _displayedDiscordance);
                if (_flightCamera && _flightCamera.WorldToViewportPoint(flight.Origin).z > 0f
                    && (!arrived || impactAge < discordanceVisuals.sparkleTrailDuration))
                {
                    var start = _resonanceFlightLayer.WorldToLocal(RuntimePanelUtils.CameraTransformWorldToPanel(
                        _resonanceFlightLayer.panel, flight.Origin, _flightCamera));
                    DrawComet(context, flight, elapsed, start, end, arrived);
                }

                if (arrived) DrawImpact(context, end, impactAge, flight.Seed);
            }
        }

        private void DrawComet(MeshGenerationContext context, ReductionFlight flight, float elapsed, Vector2 start, Vector2 end, bool arrived)
        {
            var painter = context.painter2D;
            var tuning = discordanceVisuals;
            var gold = tuning.resonanceGold;
            var delta = end - start;
            var side = Vector2.Perpendicular(delta.normalized);
            var bend = side * (flight.Bend * Mathf.Min(tuning.flightBend, delta.magnitude * .28f));
            var centre = PositionAt(elapsed);
            var radius = tuning.sparkleDiameter * .5f * Mathf.Lerp(1f, tuning.sparkleArrivalScale,
                Mathf.InverseLerp(.55f, 1f, elapsed / flight.FlightDuration));
            radius *= Mathf.Lerp(.7f, 1f, Ease(elapsed / .04f));

            var trailStart = Mathf.Max(0f, elapsed - tuning.sparkleTrailDuration);
            var trailEnd = Mathf.Min(elapsed, flight.FlightDuration);
            if (trailStart < trailEnd && delta.sqrMagnitude > 1f)
            {
                var ribbonOpacity = tuning.sparkleRibbonOpacity * (arrived
                    ? 1f - Ease((elapsed - flight.FlightDuration) / tuning.sparkleTrailDuration) : 1f);
                PaintRibbon(radius * .4f, gold, ribbonOpacity * .46f);
                PaintRibbon(radius * .14f, Color.Lerp(gold, WhiteGold, .42f), ribbonOpacity);

                var count = tuning.sparkleTrailParticleCount;
                for (var i = count - 1; i >= 0; i--)
                {
                    var seed = flight.Seed * 67f + i;
                    var age = Mathf.Pow((i + Mathf.Lerp(.5f, Hash(seed), tuning.sparkleTrailSpacingRandomness)) / count, 1.35f);
                    var at = elapsed - tuning.sparkleTrailDuration * age;
                    if (at <= 0f || at >= flight.FlightDuration) continue;
                    var life = Mathf.Clamp01(age / Mathf.Lerp(.55f, 1.1f, Hash(seed + .2f)));
                    var fade = (1f - life) * (1f - life);
                    if (fade < .005f) continue;
                    var point = PositionAt(at) + side * ((Hash(seed + .4f) - .5f) * radius * (.25f + age * .8f));
                    var size = Mathf.Lerp(tuning.sparkleTrailSizeRange.x, tuning.sparkleTrailSizeRange.y, Hash(seed + .6f));
                    var tint = Color.Lerp(gold, WhiteGold, Hash(seed + .8f) * .7f);
                    PaintDisc(painter, point, size * .5f * (1f - life * .5f), tint,
                        tuning.sparkleTrailOpacity * fade * (.55f + .45f * Hash(seed + 1.1f)));
                }
            }

            if (arrived) return;

            var launch = 1f - Ease(elapsed / .15f);
            if (launch > 0f && tuning.launchFlashStrength > 0f)
            {
                var strength = launch * tuning.launchFlashStrength;
                PaintGlow(context, start, tuning.sparkleDiameter * .8f, gold, strength * .72f);
                PaintSparkle(painter, start, tuning.sparkleDiameter * .32f * launch, WhiteGold, strength);
            }

            PaintGlow(context, centre, radius * 1.65f, gold, tuning.sparkleGlowIntensity * .76f);
            var spin = elapsed * tuning.sparkleSpinSpeed * Mathf.Deg2Rad;
            PaintSparkle(painter, centre, radius, gold, 1f, spin);
            PaintSparkle(painter, centre, radius * .76f, WhiteGold, 1f, spin);

            Vector2 PositionAt(float seconds)
            {
                var t = Mathf.Pow(Mathf.Clamp01(seconds / flight.FlightDuration), tuning.flightAcceleration);
                return Vector2.LerpUnclamped(start, end, t) + bend * (2f * t * (1f - t));
            }

            void PaintRibbon(float width, Color tint, float opacity)
            {
                if (opacity <= 0f) return;
                const int segments = 12;
                painter.fillColor = WithOpacity(tint, opacity);
                painter.BeginPath();
                painter.MoveTo(PositionAt(trailStart));
                for (var i = 1; i <= segments; i++)
                    painter.LineTo(RibbonEdge(i / (float)segments, 1f));
                for (var i = segments; i >= 1; i--)
                    painter.LineTo(RibbonEdge(i / (float)segments, -1f));
                painter.ClosePath();
                painter.Fill();

                Vector2 RibbonEdge(float u, float sign)
                {
                    var at = Mathf.Lerp(trailStart, trailEnd, u);
                    var tangent = PositionAt(at + .003f) - PositionAt(at - .003f);
                    return PositionAt(at) + Vector2.Perpendicular(tangent.normalized) * (width * u * u * sign);
                }
            }
        }

        private void DrawImpact(MeshGenerationContext context, Vector2 point, float elapsed, int seed)
        {
            var painter = context.painter2D;
            var tuning = discordanceVisuals;
            var gold = tuning.resonanceGold;
            var progress = elapsed / Mathf.Max(.01f, tuning.meterImpactDuration);
            var flash = 1f - Ease(progress * 2.15f);
            var intensity = tuning.meterImpactIntensity;
            var radius = tuning.meterImpactSize * .5f;
            PaintGlow(context, point, radius * 1.8f, gold, flash * intensity);
            // A wide, shallow contact flash collapses before the shards finish dispersing.
            PaintDisc(painter, point, radius * flash * .28f, WhiteGold, flash * intensity);
            var flare = tuning.meterFlareWidth * flash;
            PaintStreak(painter, point - Vector2.right * flare, point + Vector2.right * flare * .25f,
                4f * flash, gold, flash * intensity);

            for (var i = 0; i < tuning.impactBurstParticleCount; i++)
            {
                var id = seed * 37f + i;
                var angle = (i + .7f * Hash(id)) / tuning.impactBurstParticleCount * Mathf.PI * 2f;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var lifetime = Mathf.Lerp(.53f, 1.12f, Hash(id + .2f));
                var age = progress / lifetime;
                if (age >= 1f) continue;
                var fade = 1f - age;
                var tip = point + direction * (radius * .12f + tuning.impactBurstSpread * Ease(age) * Mathf.Lerp(.5f, 1f, Hash(id + .4f)));
                var tail = tip - direction * tuning.impactStreakLength * Mathf.Lerp(.4f, 1f, Hash(id + .6f)) * fade * Ease(age * 5f);
                PaintStreak(painter, tail, tip, Mathf.Lerp(1.2f, 3.5f, Hash(id + .8f)) * fade,
                    Color.Lerp(gold, WhiteGold, Hash(id + 1.1f)), intensity * fade);
            }

            var residual = tuning.residualSparkleLifetime > 0f ? 1f - Ease(elapsed / tuning.residualSparkleLifetime) : 0f;
            PaintGlow(context, point, radius * .6f, gold, residual * intensity * .32f);
            PaintSparkle(painter, point + new Vector2(3f, -5f), radius * .2f * residual, gold, residual * intensity);
        }

        private static Color WithOpacity(Color tint, float opacity)
        {
            tint.a *= Mathf.Clamp01(opacity);
            return tint;
        }

        private static void PaintGlow(MeshGenerationContext context, Vector2 centre, float radius, Color tint, float opacity)
        {
            if (radius <= 0f || opacity <= .005f) return;
            const int segments = 24;
            const int rings = 4;
            var mesh = context.Allocate(1 + segments * rings, segments * (3 + (rings - 1) * 6));
            AddVertex(centre, opacity);
            for (var ring = 1; ring <= rings; ring++)
            {
                var u = ring / (float)rings;
                for (var i = 0; i < segments; i++)
                {
                    var angle = i * Mathf.PI * 2f / segments;
                    AddVertex(centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * u),
                        opacity * (1f - u) * (1f - u));
                    var current = (ushort)(1 + (ring - 1) * segments + i);
                    var next = (ushort)(1 + (ring - 1) * segments + (i + 1) % segments);
                    mesh.SetNextIndex(ring == 1 ? (ushort)0 : (ushort)(current - segments));
                    mesh.SetNextIndex(current);
                    mesh.SetNextIndex(next);
                    if (ring == 1) continue;
                    mesh.SetNextIndex((ushort)(current - segments));
                    mesh.SetNextIndex(next);
                    mesh.SetNextIndex((ushort)(next - segments));
                }
            }

            void AddVertex(Vector2 point, float alpha) => mesh.SetNextVertex(new Vertex
            {
                position = new Vector3(point.x, point.y, Vertex.nearZ),
                tint = WithOpacity(tint, alpha)
            });
        }

        private static void PaintDisc(Painter2D painter, Vector2 centre, float radius, Color tint, float opacity)
        {
            if (radius <= 0f || opacity <= .005f) return;
            painter.fillColor = WithOpacity(tint, opacity);
            painter.BeginPath();
            painter.Arc(centre, radius, 0f, 360f);
            painter.ClosePath();
            painter.Fill();
        }

        private static void PaintStreak(Painter2D painter, Vector2 start, Vector2 end, float width, Color tint, float opacity)
        {
            if (width <= 0f || opacity <= .005f || (end - start).sqrMagnitude < .01f) return;
            painter.strokeColor = WithOpacity(tint, opacity);
            painter.lineWidth = width;
            painter.lineCap = LineCap.Round;
            painter.BeginPath();
            painter.MoveTo(start);
            painter.LineTo(end);
            painter.Stroke();
        }

        private static void PaintSparkle(Painter2D painter, Vector2 centre, float radius, Color tint, float opacity, float rotation = 0f)
        {
            if (radius <= 0f || opacity <= .005f) return;
            painter.fillColor = WithOpacity(tint, opacity);
            painter.BeginPath();
            painter.MoveTo(Point(0));
            for (var i = 1; i < 8; i++) painter.LineTo(Point(i));
            painter.ClosePath();
            painter.Fill();

            Vector2 Point(int i)
            {
                var angle = i * Mathf.PI * .25f + rotation;
                var reach = radius * (i % 2 == 0 ? 1f : .27f) * (i % 4 == 2 ? .83f : 1f);
                return centre + new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * reach;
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
