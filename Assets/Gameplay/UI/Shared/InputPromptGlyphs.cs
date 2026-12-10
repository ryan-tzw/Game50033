namespace Game50033
{
    using System;
    using UnityEngine;
    using UnityEngine.InputSystem;
    using UnityEngine.InputSystem.DualShock;
    using UnityEngine.UIElements;

    [Flags]
    internal enum PromptControllers { None = 0, Xbox = 1, PlayStation = 2 }

    internal static class InputPromptGlyphs
    {
        internal static string ExpandInline(string text, PromptControllers controllers) =>
            text.Replace("[Dodge]", InlineAlternatives("Space", "XboxRT", "PSR2", controllers))
                .Replace("[Inspect]", InlineAlternatives("Tab", "XboxLT", "PSL2", controllers));

        private static string InlineAlternatives(string key, string xbox, string playStation, PromptControllers controllers)
        {
            var text = InlineSprite(key);
            if ((controllers & PromptControllers.Xbox) != 0) text += " / " + InlineSprite(xbox);
            if ((controllers & PromptControllers.PlayStation) != 0) text += " / " + InlineSprite(playStation);
            return text;
        }

        private static string InlineSprite(string name) => $"<sprite=\"TutorialInputIcons\" name=\"{name}\">";

        internal static VisualElement Navigation(CrescendoUiTheme theme, bool horizontal, string caption)
        {
            var hint = new VisualElement { pickingMode = PickingMode.Ignore };
            hint.AddToClassList("kenney-navigation");
            var stick = new VisualElement { pickingMode = PickingMode.Ignore };
            stick.AddToClassList("kenney-navigation-icon");
            stick.AddToClassList(horizontal ? "kenney-stick-horizontal" : "kenney-stick-vertical");
            stick.style.unityBackgroundImageTintColor = theme.Cream;
            var letter = new Label("L") { pickingMode = PickingMode.Ignore };
            letter.AddToClassList("kenney-stick-letter");
            CrescendoDecorations.StyleText(letter, theme.Label, theme.BasePlum);
            stick.Add(letter);
            hint.Add(stick);

            var keys = new VisualElement { pickingMode = PickingMode.Ignore };
            keys.AddToClassList("kenney-navigation-icon");
            keys.AddToClassList("kenney-keys-side");
            keys.style.unityBackgroundImageTintColor = horizontal ? theme.Coral : theme.Cream;
            var centreKeys = new VisualElement { pickingMode = PickingMode.Ignore };
            centreKeys.AddToClassList("kenney-keys-centre");
            centreKeys.style.unityBackgroundImageTintColor = horizontal ? theme.Cream : theme.Coral;
            keys.Add(centreKeys);
            hint.Add(keys);

            var text = new Label(caption) { pickingMode = PickingMode.Ignore };
            text.AddToClassList("kenney-navigation-caption");
            CrescendoDecorations.StyleText(text, theme.Body, theme.Cream);
            hint.Add(text);
            return hint;
        }

        internal static void StyleTrigger(Label label, GameplayHudTuning tuning, bool trigger, bool right = false)
        {
            var host = label.parent;
            host.EnableInClassList("kenney-trigger", trigger);
            var art = host.Q("kenney-trigger-art");
            if (!trigger)
            {
                art?.RemoveFromHierarchy();
                return;
            }
            if (art == null)
            {
                art = new VisualElement { name = "kenney-trigger-art", pickingMode = PickingMode.Ignore };
                art.AddToClassList("kenney-trigger-art");
                var outline = new VisualElement { name = "kenney-trigger-outline", pickingMode = PickingMode.Ignore };
                outline.AddToClassList("kenney-trigger-outline");
                art.Add(outline);
                host.hierarchy.Insert(0, art);
            }
            art.EnableInClassList("kenney-trigger-right", right);
            art.style.unityBackgroundImageTintColor = tuning.promptBackground;
            art.Q("kenney-trigger-outline").style.unityBackgroundImageTintColor = tuning.Foreground;
            label.style.color = tuning.Foreground;
            label.style.unityFontDefinition = FontDefinition.FromFont(tuning.promptFont != null ? tuning.promptFont : tuning.font);
            label.style.unityFontStyleAndWeight = FontStyle.Normal;
            host.style.backgroundColor = StyleKeyword.Null;
            host.style.borderTopColor = host.style.borderBottomColor =
                host.style.borderLeftColor = host.style.borderRightColor = StyleKeyword.Null;
        }

        internal static bool IsPlayStation(PlayerInput input)
        {
            if (input == null) return false;
            foreach (var device in input.devices)
                if (device is DualShockGamepad) return true;
            return false;
        }

        internal static PromptControllers ConnectedControllers
        {
            get
            {
                var controllers = PresentControllers;
                return controllers == PromptControllers.None ? PromptControllers.Xbox : controllers;
            }
        }

        internal static PromptControllers PresentControllers
        {
            get
            {
                var controllers = PromptControllers.None;
                foreach (var pad in Gamepad.all)
                    if (pad.enabled) controllers |= pad is DualShockGamepad ? PromptControllers.PlayStation : PromptControllers.Xbox;
                return controllers;
            }
        }

        internal static Color FaceColor(string xboxButton, bool playStation) => (playStation, xboxButton) switch
        {
            (false, "A") => new Color32(0x7d, 0xc6, 0x38, 255),
            (false, "B") => new Color32(0xe8, 0x55, 0x54, 255),
            (false, "X") => new Color32(0x53, 0xa8, 0xe4, 255),
            (false, "Y") => new Color32(0xff, 0xcf, 0x44, 255),
            (true, "A") => new Color32(0x78, 0xa8, 0xed, 255),
            (true, "B") => new Color32(0xe9, 0x67, 0x69, 255),
            (true, "X") => new Color32(0xe4, 0x88, 0xc6, 255),
            _ => new Color32(0x65, 0xce, 0xb0, 255)
        };

        internal static VisualElement PlayStationFace(string xboxButton)
        {
            var glyph = new VisualElement { pickingMode = PickingMode.Ignore, name = "playstation-" + xboxButton };
            glyph.AddToClassList("input-prompt-symbol");
            glyph.generateVisualContent += context =>
            {
                var rect = glyph.contentRect;
                var center = rect.center;
                var radius = Mathf.Min(rect.width, rect.height) * 0.245f;
                if (radius <= 0f) return;

                var painter = context.painter2D;
                painter.strokeColor = FaceColor(xboxButton, true);
                painter.lineWidth = Mathf.Max(1f, radius * 0.28f);
                painter.lineCap = LineCap.Round;
                painter.lineJoin = LineJoin.Round;
                painter.BeginPath();
                if (xboxButton == "B")
                {
                    painter.Arc(center, radius, 0f, 360f, ArcDirection.Clockwise);
                    painter.ClosePath();
                }
                else if (xboxButton == "A")
                {
                    var diagonal = radius * 0.77f;
                    painter.MoveTo(center + new Vector2(-diagonal, -diagonal));
                    painter.LineTo(center + new Vector2(diagonal, diagonal));
                    painter.MoveTo(center + new Vector2(diagonal, -diagonal));
                    painter.LineTo(center + new Vector2(-diagonal, diagonal));
                }
                else
                {
                    var triangle = xboxButton == "Y";
                    painter.MoveTo(center + new Vector2(triangle ? 0f : -radius, -radius));
                    if (!triangle) painter.LineTo(center + new Vector2(radius, -radius));
                    painter.LineTo(center + new Vector2(radius, radius));
                    painter.LineTo(center + new Vector2(-radius, radius));
                    painter.ClosePath();
                }
                painter.Stroke();
            };
            return glyph;
        }

        internal static void RefreshAlternatives(VisualElement host, string key, string face, CrescendoUiTheme theme)
        {
            if (host == null) return;
            RefreshAlternatives(host, key, face, theme, ConnectedControllers);
        }

        internal static void RefreshAlternatives(VisualElement host, string key, string face, CrescendoUiTheme theme,
            PromptControllers controllers)
        {
            if (host.userData is PromptControllers previous && previous == controllers) return;
            host.userData = controllers;
            host.Clear();
            if ((controllers & PromptControllers.Xbox) != 0) host.Add(Badge(face, theme, true));
            if ((controllers & PromptControllers.PlayStation) != 0)
            {
                var badge = Badge(null, theme, true);
                badge.Add(PlayStationFace(face));
                host.Add(badge);
            }
            host.Add(Badge(key, theme, false));
        }

        internal static void RefreshPausePrompts(VisualElement host, CrescendoUiTheme theme, PromptControllers controllers)
        {
            host.Clear();
            host.Add(Badge("Esc", theme, false));
            if (controllers == PromptControllers.None) return;

            var badge = Badge(null, theme, true);
            var menu = new VisualElement { name = "controller-menu", pickingMode = PickingMode.Ignore };
            menu.AddToClassList("input-prompt-symbol");
            menu.generateVisualContent += context =>
            {
                var bounds = menu.contentRect;
                if (bounds.width <= 0f) return;
                var center = bounds.center;
                var painter = context.painter2D;
                painter.strokeColor = theme.Cream;
                painter.lineWidth = bounds.width * 0.075f;
                var half = bounds.width * 0.225f;
                var pitch = bounds.width * 0.15f;
                painter.BeginPath();
                for (int i = -1; i <= 1; i++)
                {
                    var y = center.y + i * pitch;
                    painter.MoveTo(new Vector2(center.x - half, y));
                    painter.LineTo(new Vector2(center.x + half, y));
                }
                painter.Stroke();
            };
            badge.Add(menu);
            host.Add(badge);
        }

        private static VisualElement Badge(string text, CrescendoUiTheme theme, bool face)
        {
            var badge = new VisualElement { pickingMode = PickingMode.Ignore };
            badge.AddToClassList(face ? "input-prompt-face" : "input-prompt-key");
            badge.style.backgroundColor = theme.BasePlum;
            badge.style.borderTopColor = badge.style.borderRightColor =
                badge.style.borderBottomColor = badge.style.borderLeftColor = theme.Cream;
            if (text != null)
            {
                var label = new Label(text) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("input-prompt-letter");
                CrescendoDecorations.StyleText(label, theme.Label, face ? FaceColor(text, false) : theme.Cream);
                badge.Add(label);
            }
            return badge;
        }
    }
}
