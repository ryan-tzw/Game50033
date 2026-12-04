namespace Game50033
{
    using System.Globalization;
    using System.Text;
    using UnityEngine;
    using UnityEngine.UIElements;

    internal sealed class CrescendoMenuControls
    {
        private readonly MainMenuTuning _tuning;
        private readonly CrescendoUiTheme _theme;
        private readonly CrescendoUiPlaygroundTuning _decorations;

        internal CrescendoMenuControls(MainMenuTuning tuning)
        {
            _tuning = tuning;
            _theme = tuning.theme;
            _decorations = tuning.decorations;
        }

        internal void DecorateCard(VisualElement host, VisualElement content)
        {
            host.AddToClassList("crescendo-panel");
            host.Insert(0, CrescendoDecorations.Backing(_decorations.panel, _decorations.backing,
                _decorations.backingMaterial, _theme.Coral));
            var surface = CrescendoDecorations.Surface(_decorations.panel, _theme.BasePlum, _theme.Cream);
            surface.pickingMode = PickingMode.Ignore;
            surface.Add(CrescendoDecorations.CornerInk(_decorations.dither, _decorations.ditherMaterial, _theme.Coral, 0.55f));
            host.Add(surface);
            surface.Add(content);
        }

        internal void StyleText(VisualElement element, CrescendoUiTheme.Typography typography, Color color, float size)
        {
            element.style.unityFontDefinition = FontDefinition.FromFont(typography.Font);
            element.style.unityFontStyleAndWeight = typography.Style;
            element.style.fontSize = size;
            element.style.color = color;
        }

        internal void StyleHeading(Label heading) =>
            StyleText(heading, _theme.Heading, _theme.Cream, _decorations.typography.menuTitle.size);

        internal void StyleButton(Button button, string icon, float contentScale = 1f)
        {
            var caption = button.text;
            button.text = string.Empty;
            button.tooltip = caption;
            var highlight = CrescendoDecorations.Strip(new Label { pickingMode = PickingMode.Ignore },
                _decorations.highlight, CrescendoDecorations.Alpha(_theme.Coral, 0.36f));
            highlight.AddToClassList("crescendo-menu-highlight");
            button.Add(highlight);

            var glyph = new VisualElement { pickingMode = PickingMode.Ignore };
            glyph.AddToClassList("crescendo-menu-icon");
            glyph.AddToClassList("lucide-" + icon);
            glyph.style.unityBackgroundImageTintColor = _theme.Cream;
            glyph.style.width = glyph.style.height = 24f * contentScale;
            glyph.style.marginRight = 15f * contentScale;
            button.Add(glyph);

            var label = new Label(caption) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("crescendo-menu-button-text");
            StyleText(label, _theme.Body, _theme.Cream, _decorations.typography.menuOption.size * contentScale);
            button.Add(label);
        }

        internal void RefreshLogo(VisualElement logo)
        {
            logo.style.width = _tuning.logoWidth;
            logo.style.height = _tuning.logoSize * 1.94f;
            FitLogo(logo, logo.parent.layout.width);
            logo.Q("logo-staff")?.RemoveFromHierarchy();
            logo.Q("logo-clef")?.RemoveFromHierarchy();
            var staff = CrescendoDecorations.Staff(_tuning.logoStaff, _tuning.musicFont, _theme.Cream,
                _tuning.logoStaffSize.x, _tuning.logoStaffSize.y,
                noteOverprint: _theme.Coral);
            staff.name = "logo-staff";
            logo.Insert(0, staff);
            logo.Insert(1, BuildLogoClef());

            var title = logo.Q<Label>("logo-title");
            var overprint = logo.Q<Label>("logo-overprint");
            var creamSilhouette = logo.Q<Label>("logo-cream-silhouette");
            var coralSilhouette = logo.Q<Label>("logo-coral-silhouette");
            // draw both outlines first so neither can leave a dark seam over the other ink.
            if (creamSilhouette == null)
            {
                creamSilhouette = new Label(title.text) { name = "logo-cream-silhouette", pickingMode = PickingMode.Ignore };
                coralSilhouette = new Label(overprint.text) { name = "logo-coral-silhouette", pickingMode = PickingMode.Ignore };
                logo.Insert(2, creamSilhouette);
                logo.Insert(3, coralSilhouette);
            }
            const string letters = "Crescendo";
            var steppedWordmark = new StringBuilder();
            for (var i = 0; i < letters.Length; i++)
            {
                if (i == letters.Length - 1)
                    steppedWordmark.AppendFormat(CultureInfo.InvariantCulture, "<space={0}px>", _tuning.logoFinalLetterSpacing);
                steppedWordmark.AppendFormat(CultureInfo.InvariantCulture, "<voffset={0}px>{1}</voffset>",
                    _tuning.logoLetterStep * i, letters[i]);
            }
            var wordmark = steppedWordmark.ToString();
            creamSilhouette.text = coralSilhouette.text = overprint.text = title.text = wordmark;
            StyleLogoText(creamSilhouette, _theme.BasePlum, Vector2.zero, _tuning.logoOutlineWidth);
            StyleLogoText(coralSilhouette, _theme.BasePlum, _tuning.logoOverprint, _tuning.logoOutlineWidth);
            StyleLogoText(overprint, _theme.Coral, _tuning.logoOverprint);
            StyleLogoText(title, _theme.Cream, Vector2.zero);
        }

        private VisualElement BuildLogoClef()
        {
            var clef = new VisualElement { name = "logo-clef", pickingMode = PickingMode.Ignore };
            clef.style.position = Position.Absolute;
            clef.style.left = _tuning.logoClefPosition.x;
            clef.style.top = _tuning.logoClefPosition.y;
            var glyph = ((char)CrescendoDecorations.MusicalGlyph.TrebleClef).ToString();
            AddInk(_theme.BasePlum, Vector2.zero, _tuning.logoOutlineWidth);
            AddInk(_theme.BasePlum, _tuning.logoClefOverprint, _tuning.logoOutlineWidth);
            AddInk(_theme.Coral, _tuning.logoClefOverprint);
            AddInk(_theme.Cream, Vector2.zero);
            return clef;

            void AddInk(Color color, Vector2 offset, float outline = 0f)
            {
                var label = new Label(glyph) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("crescendo-music-glyph");
                label.style.unityFontDefinition = FontDefinition.FromFont(_tuning.musicFont);
                label.style.fontSize = _tuning.logoClefSize;
                label.style.color = color;
                label.style.left = offset.x;
                label.style.top = offset.y;
                label.style.unityTextOutlineColor = _theme.BasePlum;
                label.style.unityTextOutlineWidth = outline;
                clef.Add(label);
            }
        }

        internal void FitLogo(VisualElement logo, float hostWidth)
        {
            if (float.IsNaN(hostWidth)) return;
            var availableWidth = Mathf.Max(1f, hostWidth - 40f);
            logo.style.scale = new Scale(Vector2.one * Mathf.Min(1f, availableWidth / _tuning.logoWidth));
        }

        private void StyleLogoText(Label text, Color ink, Vector2 offset, float outlineWidth = 0f)
        {
            text.AddToClassList("menu-logo-text");
            StyleText(text, _theme.Heading, ink, _tuning.logoSize);
            text.style.letterSpacing = _tuning.logoLetterSpacing;
            text.style.top = _tuning.logoTextTop;
            text.style.translate = new Translate(offset.x, offset.y);
            text.style.unityTextOutlineColor = _theme.BasePlum;
            text.style.unityTextOutlineWidth = outlineWidth;
        }

        internal void StyleSlider(Slider slider, Label value)
        {
            StyleText(slider, _theme.Body, _theme.Cream, _decorations.typography.menuOption.size);
            StyleText(value, _theme.Numbers, _theme.Coral, _decorations.typography.selectedMenuOption.size);
            slider.Q(className: "unity-base-slider__tracker").style.backgroundColor = _theme.SecondarySurface;
            slider.Q(className: "unity-base-slider__dragger").style.backgroundColor = _theme.Coral;
        }

        internal void AddPauseMotif(VisualElement card)
        {
            card.Add(CrescendoDecorations.Staff(_tuning.pauseStaff, _tuning.musicFont,
                _theme.Cream, 185f, 62f, _theme.Coral));
        }

        internal FloatingNote AddFloatingNote(VisualElement host) => new(host, _tuning);

        internal sealed class FloatingNote
        {
            private readonly MainMenuTuning _tuning;
            private readonly VisualElement _host;
            private readonly VisualElement _note;
            private Vector3? _mousePosition;

            internal FloatingNote(VisualElement host, MainMenuTuning tuning)
            {
                _tuning = tuning;
                _host = host;
                host.RegisterCallback<PointerMoveEvent>(FocusOnMouseMove, TrickleDown.TrickleDown);
                _note = new VisualElement { name = "menu-focus-note", pickingMode = PickingMode.Ignore };
                _note.AddToClassList("crescendo-menu-note");
                _note.style.width = _note.style.height = tuning.noteSize;
                _note.generateVisualContent += context =>
                {
                    var painter = context.painter2D;
                    PaintNote(painter, tuning.noteSize, new Vector2(2f, 2f), tuning.theme.Coral);
                    PaintNote(painter, tuning.noteSize, Vector2.zero, tuning.theme.Cream);
                };
                host.Add(_note);
            }

            private void FocusOnMouseMove(PointerMoveEvent evt)
            {
                if (evt.pointerId != PointerId.mousePointerId || _mousePosition == evt.position) return;
                _mousePosition = evt.position;
                for (var element = evt.target as VisualElement; element != null && element != _host; element = element.parent)
                {
                    if (!element.ClassListContains("crescendo-menu-button") && !element.ClassListContains("crescendo-volume-slider"))
                        continue;
                    if (element.enabledInHierarchy && element.focusController?.focusedElement != element)
                        element.Focus();
                    break;
                }
            }

            private static void PaintNote(Painter2D painter, float size, Vector2 offset, Color color)
            {
                Vector2 Point(float x, float y) => offset + new Vector2(x, y) * size;
                painter.fillColor = color;
                painter.BeginPath();
                painter.MoveTo(Point(0.43f, 0.64f));
                painter.LineTo(Point(0.55f, 0.12f));
                painter.BezierCurveTo(Point(0.56f, 0.05f), Point(0.61f, 0.03f), Point(0.67f, 0.06f));
                painter.LineTo(Point(0.95f, 0.18f));
                painter.BezierCurveTo(Point(0.98f, 0.20f), Point(0.98f, 0.23f), Point(0.97f, 0.26f));
                painter.LineTo(Point(0.91f, 0.47f));
                painter.LineTo(Point(0.65f, 0.36f));
                painter.LineTo(Point(0.53f, 0.81f));
                painter.BezierCurveTo(Point(0.49f, 0.94f), Point(0.34f, 1f), Point(0.19f, 0.96f));
                painter.BezierCurveTo(Point(0.04f, 0.93f), Point(0.01f, 0.82f), Point(0.08f, 0.73f));
                painter.BezierCurveTo(Point(0.15f, 0.62f), Point(0.31f, 0.60f), Point(0.43f, 0.64f));
                painter.ClosePath();
                painter.Fill();
            }

            internal void Update(float time)
            {
                var target = _host.focusController?.focusedElement as Button;
                var visible = target != null && target.enabledInHierarchy && _host.Contains(target);
                _note.style.visibility = visible ? Visibility.Visible : Visibility.Hidden;
                if (!visible) return;

                var bounds = target.worldBound;
                var anchor = _host.WorldToLocal(new Vector2(bounds.xMin, bounds.center.y));
                var bob = Mathf.Sin(time * _tuning.noteFrequency * Mathf.PI * 2f) * _tuning.noteAmplitude;
                _note.style.translate = new Translate(anchor.x - _tuning.noteSize - 5f,
                    anchor.y - _tuning.noteSize * 0.5f + bob);
            }
        }
    }
}
