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
            internal float ArrivedAt = float.PositiveInfinity;
            internal float ImpactFraction;

            internal ReductionFlight(DiscordanceReduction reduction, float maximum, float flightDuration, float bend)
            {
                Origin = reduction.GlyphCentre;
                Amount = reduction.Amount / maximum;
                FlightDuration = flightDuration;
                Bend = bend;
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
                if (label.ClassListContains("boss-name") && typography.headingFont != null)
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
            if (_meterInk == null) return;
            var level = _discordance.Level;
            if (level == 0 && release >= 1f)
            {
                ClearInk();
                return;
            }

            var pulse = _inkFeedback.PulseProgress(discordanceVisuals.thresholdPulseDuration);
            _inkVisible = _meterInk.Present(level, _displayedDiscordance, pulse, release, _removedInk);
            var shake = level >= 3 ? discordanceVisuals.overchargedShake : level == 2 ? discordanceVisuals.stageTwoShake : 0f;
            shake *= Ease(release);
            var time = Time.time * discordanceVisuals.motionSpeed;
            _discordanceBar.style.translate = new Translate(Mathf.Sin(time * 32f) * shake, Mathf.Sin(time * 43f) * shake * .45f);
        }

        private void ClearInk()
        {
            if (!_inkVisible) return;
            _inkVisible = false;
            _meterInk.style.display = DisplayStyle.None;
            _meterInk.Overprint.style.display = DisplayStyle.None;
            _discordanceBar.style.translate = new Translate(0f, 0f);
        }

        private void QueueReduction(DiscordanceReduction reduction)
        {
            if (_meterInk == null || !discordanceVisuals.showResonanceFlight || _shown != true
                || _panel.panel == null || GameManager.IsSceneLoading) return;
            if (!_flightCamera) _flightCamera = Camera.main;
            if (!_flightCamera || _flightCamera.WorldToViewportPoint(reduction.GlyphCentre).z <= 0f) return;

            var bend = _reductions.Count % 2 == 0 ? 1f : -.8f;
            _reductions.Add(new ReductionFlight(reduction, _discordance.Maximum,
                Mathf.Max(.01f, discordanceVisuals.resonanceFlightDuration), bend));
            if (_resonanceFlightLayer != null) return;
            _resonanceFlightLayer = new VisualElement { name = "discordance-resonance-flights", pickingMode = PickingMode.Ignore };
            _resonanceFlightLayer.style.position = Position.Absolute;
            _resonanceFlightLayer.style.left = _resonanceFlightLayer.style.right =
                _resonanceFlightLayer.style.top = _resonanceFlightLayer.style.bottom = 0f;
            _resonanceFlightLayer.generateVisualContent += DrawFlights;
            _panel.parent.Add(_resonanceFlightLayer);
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
            var effectTime = Mathf.Max(reductionTime, discordanceVisuals.meterImpactDuration);
            // Keep authoritative gains live. Only the unrevealed portion of each reduction stays on the HUD.
            var pending = 0f;
            for (var i = _reductions.Count - 1; i >= 0; i--)
            {
                var flight = _reductions[i];
                var sinceArrival = now - flight.ArrivedAt;
                if (sinceArrival >= effectTime)
                    _reductions.RemoveAt(i);
                else
                    pending += flight.Amount * (1f - Ease(sinceArrival / reductionTime));
            }

            SetDiscordance(actual + pending);
            var newestRelease = 1f;
            _removedInk.Clear();
            foreach (var flight in _reductions)
            {
                if (float.IsPositiveInfinity(flight.ArrivedAt))
                {
                    if (now - flight.StartedAt < flight.FlightDuration) continue;
                    flight.ArrivedAt = now;
                    flight.ImpactFraction = _displayedDiscordance;
                }
                var release = Mathf.Clamp01((now - flight.ArrivedAt) / reductionTime);
                if (release >= 1f) continue;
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
            var painter = context.painter2D;
            foreach (var flight in _reductions)
            {
                if (!float.IsPositiveInfinity(flight.ArrivedAt))
                {
                    DrawImpact(painter, FillBoundary(flight.ImpactFraction),
                        (now - flight.ArrivedAt) / Mathf.Max(.01f, discordanceVisuals.meterImpactDuration));
                    continue;
                }

                var elapsed = now - flight.StartedAt;
                if (elapsed < 0f) continue;
                if (!_flightCamera || _flightCamera.WorldToViewportPoint(flight.Origin).z <= 0f) continue;
                var start = _resonanceFlightLayer.WorldToLocal(RuntimePanelUtils.CameraTransformWorldToPanel(
                    _resonanceFlightLayer.panel, flight.Origin, _flightCamera));
                var end = FillBoundary(_displayedDiscordance);
                var delta = end - start;
                var side = Vector2.Perpendicular(delta.normalized);
                var bend = side * (flight.Bend * Mathf.Min(discordanceVisuals.flightBend, delta.magnitude * .28f));
                var diameter = discordanceVisuals.sparkleDiameter;
                var gold = discordanceVisuals.resonanceGold;

                const int dots = 8;
                for (var i = dots; i >= 1; i--)
                {
                    var age = i / (float)dots;
                    var at = elapsed - discordanceVisuals.sparkleTrailDuration * age;
                    if (discordanceVisuals.sparkleTrailDuration <= 0f || at <= 0f) continue;
                    var point = PositionAt(at) + side * ((Hash(i) - .5f) * 8f * age);
                    painter.fillColor = CrescendoDecorations.Alpha(gold, gold.a * discordanceVisuals.sparkleTrailOpacity * (1f - age * .9f));
                    painter.BeginPath();
                    painter.Arc(point, Mathf.Lerp(2.8f, .65f, age) * diameter / 28f, 0f, 360f);
                    painter.ClosePath();
                    painter.Fill();
                }

                var centre = PositionAt(elapsed);
                var radius = diameter * .5f * Mathf.Lerp(1f, discordanceVisuals.sparkleArrivalScale,
                    Mathf.InverseLerp(.55f, 1f, elapsed / flight.FlightDuration));
                radius *= Mathf.Lerp(.7f, 1f, Ease(elapsed / .04f));
                PaintSparkle(painter, centre, radius, gold);
                PaintSparkle(painter, centre, radius * .65f, discordanceVisuals.sweepInk);

                Vector2 PositionAt(float seconds)
                {
                    var t = Mathf.Pow(Mathf.Clamp01(seconds / flight.FlightDuration), discordanceVisuals.flightAcceleration);
                    return Vector2.LerpUnclamped(start, end, t) + bend * (2f * t * (1f - t));
                }
            }
        }

        private void DrawImpact(Painter2D painter, Vector2 point, float progress)
        {
            if (progress >= 1f) return;
            var fade = 1f - Ease(progress);
            var gold = discordanceVisuals.resonanceGold;
            var tint = CrescendoDecorations.Alpha(gold, gold.a * fade * discordanceVisuals.meterImpactOpacity);
            var radius = discordanceVisuals.sparkleDiameter * .5f;
            PaintSparkle(painter, point, radius * Mathf.Lerp(1f, 1.45f, Ease(progress)), tint);
            var cream = CrescendoDecorations.Alpha(discordanceVisuals.sweepInk, fade * tint.a);
            PaintSparkle(painter, point, radius * (.62f - .35f * progress), cream);
        }

        private static void PaintSparkle(Painter2D painter, Vector2 centre, float radius, Color tint)
        {
            painter.fillColor = tint;
            painter.BeginPath();
            painter.MoveTo(centre + new Vector2(0f, -radius));
            for (var i = 1; i < 8; i++)
            {
                var angle = i * Mathf.PI * .25f;
                var reach = radius * (i % 2 == 0 ? 1f : .27f);
                painter.LineTo(centre + new Vector2(Mathf.Sin(angle) * .83f, -Mathf.Cos(angle)) * reach);
            }
            painter.ClosePath();
            painter.Fill();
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
