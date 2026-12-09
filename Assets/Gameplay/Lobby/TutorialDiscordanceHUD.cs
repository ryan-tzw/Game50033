namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.UIElements;

    /// <summary>
    /// The boss HUD's Discordance bar and status chips on their own, for the lobby tutorial. Uses the boss HUD's
    /// UXML and USS, hides the boss's name and health, and reads the meter from the TutorialCombatTracker.
    /// Hidden until Show() is called (e.g. from a tutorial step).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class TutorialDiscordanceHUD : MonoBehaviour
    {
        [SerializeField] private TutorialCombatTracker tracker;
        [SerializeField] private GameplayHudTuning typography;
        [SerializeField] private StyleSheet styleSheet;
        [Tooltip("Show the bar straight away. Off = hidden until Show().")]
        [SerializeField] private bool visibleOnStart;
        [Tooltip("Distance from the top of the screen, as a percentage of the screen height.")]
        [SerializeField, Range(0f, 100f)] private float topPercent = 30f;

        private VisualElement _panel, _bar, _fill;
        private Label _value;
        private VisualElement[] _statuses = System.Array.Empty<VisualElement>();
        private VisualElement[] _markers = System.Array.Empty<VisualElement>();
        private IVisualElementScheduledItem[] _pulses = System.Array.Empty<IVisualElementScheduledItem>();
        private bool _built;

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            _panel = root.Q("boss-hud");
            if (_panel == null || tracker == null || styleSheet == null)
            {
                Debug.LogError("Tutorial Discordance HUD needs the boss HUD's UXML, its stylesheet and a TutorialCombatTracker.", this);
                return;
            }
            _panel.style.top = Length.Percent(topPercent);
            if (!root.styleSheets.Contains(styleSheet)) root.styleSheets.Add(styleSheet);

            _bar = root.Q("discordance");
            _fill = root.Q("discordance-fill");
            _value = root.Q<Label>("discordance-value");
            _statuses = new[]
            {
                root.Q("resistance-status"),
                root.Q("haste-status"),
                root.Q("overcharge-status")
            };
            _statuses[0].tooltip = "Reduces conventional damage. Resonance damage stays at full strength.";
            _statuses[1].tooltip = "Shortens the wait between attacks.";
            _statuses[2].tooltip = "Stronger damage resistance, much shorter attack waits and recovery, and no extra idle at the default tuning.";

            // the Discordance bar and its status chips: hide the boss's name and health
            HideElement(root.Q(className: "boss-nameplate"));
            HideElement(root.Q("health"));
            _bar.style.display = DisplayStyle.Flex;

            if (!_built)
            {
                ApplyTypography();
                PaintBar();
                PaintStatuses();
                BuildMarkers(root);
                _built = true;
            }

            tracker.DiscordanceChanged += UpdateValue;
            tracker.DiscordanceLevelChanged += UpdateLevel;
            UpdateValue(tracker.Discordance);
            UpdateLevel(tracker.DiscordanceLevel, tracker.DiscordanceLevel);

            _panel.style.display = visibleOnStart ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OnDisable()
        {
            if (tracker != null)
            {
                tracker.DiscordanceChanged -= UpdateValue;
                tracker.DiscordanceLevelChanged -= UpdateLevel;
            }
            foreach (var pulse in _pulses) pulse?.Pause();
        }

        // ================================================== hook these to tutorial step events

        public void Show()
        {
            if (_panel != null) _panel.style.display = DisplayStyle.Flex;
        }

        public void Hide()
        {
            if (_panel != null) _panel.style.display = DisplayStyle.None;
        }

        // ================================================== updates (same as the boss HUD's bar)

        private void UpdateValue(float value)
        {
            var fraction = Mathf.Clamp01(value / tracker.DiscordanceMax);
            _fill.style.width = Length.Percent(100f * fraction);
            _value.text = $"{Mathf.FloorToInt(100f * fraction)}%";
        }

        private void UpdateLevel(int previous, int current)
        {
            _bar.EnableInClassList("boss-discordance--overcharged", current >= 3);
            for (var i = 0; i < _statuses.Length; i++)
                if (_statuses[i] != null) _statuses[i].style.display = i < current ? DisplayStyle.Flex : DisplayStyle.None;

            for (var i = 0; i < _markers.Length; i++)
            {
                var marker = _markers[i];
                if (marker == null) continue;
                marker.EnableInClassList("boss-marker--reached", i < current);
                if ((i < previous) == (i < current)) continue;
                marker.AddToClassList("boss-marker--pulse");
                _pulses[i].ExecuteLater(320);
            }
        }

        // ================================================== building the bar

        private static void HideElement(VisualElement element)
        {
            if (element != null) element.style.display = DisplayStyle.None;
        }

        // the level markers, at the values where DiscordanceTuning's level goes up
        private void BuildMarkers(VisualElement root)
        {
            var container = root.Q("discordance-markers");
            container.Clear();
            var settings = tracker.DiscordanceSettings;
            if (settings == null) return;

            var maximum = tracker.DiscordanceMax;
            var thresholds = new List<float>();
            var lastLevel = settings.LevelFor(0f);
            const int samples = 1000;
            for (var i = 1; i <= samples; i++)
            {
                var value = maximum * i / samples;
                var level = settings.LevelFor(value);
                while (level > lastLevel)
                {
                    thresholds.Add(value);
                    lastLevel++;
                }
            }

            _markers = new VisualElement[thresholds.Count];
            _pulses = new IVisualElementScheduledItem[thresholds.Count];
            for (var i = 0; i < thresholds.Count; i++)
            {
                var fraction = Mathf.Clamp01(thresholds[i] / maximum);
                if (fraction >= 1f) continue;

                var marker = new VisualElement { pickingMode = PickingMode.Ignore };
                marker.AddToClassList("boss-meter__marker");
                marker.AddToClassList("boss-discordance__marker");
                marker.style.left = Length.Percent(100f * fraction);
                container.Add(marker);
                _markers[i] = marker;
                _pulses[i] = marker.schedule.Execute(() => marker.RemoveFromClassList("boss-marker--pulse"));
                _pulses[i].Pause();
            }
        }

        private void ApplyTypography()
        {
            if (typography == null) return;
            _panel.style.color = typography.Foreground;
            _panel.Query<Label>().ForEach(label =>
            {
                var font = label.ClassListContains("boss-meter__value") && typography.abilityNumberFont != null
                    ? typography.abilityNumberFont : typography.font;
                if (font != null) label.style.unityFontDefinition = FontDefinition.FromFont(font);
            });
        }

        // same painting as the boss HUD's Discordance row
        private void PaintBar()
        {
            var theme = typography != null ? typography.Theme : null;
            Color cream = theme != null ? theme.Cream : new Color32(243, 228, 207, 255);
            Color plum = theme != null ? theme.BasePlum : new Color32(28, 23, 34, 255);
            const float border = 2f;
            const float slant = 16f;
            const float leadingEdge = 49f;
            var height = Mathf.Max(14f, typography != null ? typography.bossDiscordanceHeight : 26f);
            var requestedInset = typography != null ? typography.bossMeterInset : 2f;
            var inset = Mathf.Clamp(requestedInset, 0f, (height - 2f * border - 2f) * 0.5f);
            var fillInset = border + inset;
            var backdrop = CrescendoDecorations.Alpha(plum, 0.94f);
            Color tint = new Color32(125, 70, 174, 255);

            _bar.style.height = height;
            _bar.style.marginTop = 0f;   // no health row above it to share a seam with
            CrescendoDecorations.PaintRibbon(_bar, backdrop, cream, border, slant);

            var track = _bar.Q(className: "boss-meter__track");
            track.style.top = track.style.bottom = fillInset;
            var fillSlant = slant * (height - 2f * fillInset) / height;
            track.style.left = leadingEdge - fillSlant * 0.5f;
            track.style.right = fillInset * (1f + slant / height);
            _bar.Q(className: "boss-meter__icon").style.left = leadingEdge - 8f;
            _bar.Q(className: "boss-meter__icon--discordance").style.unityBackgroundImageTintColor = tint;
            CrescendoDecorations.PaintRibbon(_fill, tint, Color.clear, 0f, fillSlant);

            var surge = new VisualElement { pickingMode = PickingMode.Ignore };
            surge.AddToClassList("boss-meter__fill");
            surge.AddToClassList("boss-discordance__surge");
            surge.style.left = surge.style.right = surge.style.top = surge.style.bottom = 0;
            _fill.Add(surge);
            CrescendoDecorations.PaintRibbon(surge, new Color32(165, 76, 198, 255), Color.clear, 0f, fillSlant);
        }

        // same chip shapes and icon tint as the boss HUD
        private void PaintStatuses()
        {
            var theme = typography != null ? typography.Theme : null;
            Color cream = theme != null ? theme.Cream : new Color32(243, 228, 207, 255);
            Color plum = theme != null ? theme.BasePlum : new Color32(28, 23, 34, 255);
            var background = CrescendoDecorations.Alpha(theme != null ? theme.SecondarySurface : plum, 0.94f);
            var slant = typography != null ? typography.bossBuffChipSlant : 8f;
            var outline = typography != null ? typography.bossBuffChipOutlineWidth : 2f;
            Color iconTint = typography != null ? typography.bossBuffIconTint : new Color32(179, 124, 217, 255);

            _panel.Query<VisualElement>(className: "boss-status").ForEach(status =>
            {
                var shape = new VisualElement { pickingMode = PickingMode.Ignore };
                shape.AddToClassList("boss-status__shape");
                status.Insert(0, shape);
                CrescendoDecorations.PaintRibbon(shape, background, cream, outline, slant);
            });
            _panel.Query<VisualElement>(className: "boss-status__icon").ForEach(icon =>
                icon.style.unityBackgroundImageTintColor = iconTint);
        }
    }
}