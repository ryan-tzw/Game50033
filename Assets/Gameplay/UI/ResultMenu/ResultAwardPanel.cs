using UnityEngine;
using UnityEngine.UIElements;

namespace Game50033
{
    internal sealed class ResultAwardPanel : VisualElement
    {
        internal ResultAwardPanel(Color accent, EncounterAward award, CrescendoUiTheme theme,
            CrescendoUiPlaygroundTuning decorations, GameplayHudTuning hud, int playerSlot)
        {
            name = "encounter-award";
            pickingMode = PickingMode.Ignore;
            AddToClassList("encounter-award");
            var definition = EncounterAwards.Definition(award);
            Add(CrescendoDecorations.Backing(decorations.panel, decorations.backing, decorations.backingMaterial, accent,
                (hud?.playerGap ?? 14f) * .5f, playerSlot, hud?.inspectBackingScale ?? .42f, hud?.panelCornerRadius));

            var surface = CrescendoDecorations.Surface(decorations.panel, theme.BasePlum, theme.Cream);
            surface.AddToClassList("encounter-award-surface");
            surface.pickingMode = PickingMode.Ignore;
            if (hud != null)
            {
                var padding = hud.inspectPadding;
                var radius = hud.panelCornerRadius;
                surface.style.paddingLeft = surface.style.paddingRight = surface.style.paddingTop = surface.style.paddingBottom = padding;
                surface.style.borderTopLeftRadius = surface.style.borderTopRightRadius =
                    surface.style.borderBottomLeftRadius = surface.style.borderBottomRightRadius = radius;
                surface.style.backgroundColor = hud.inspectBackground;
            }
            Add(surface);

            var watermark = Medal(definition.Icon, theme.Cream, theme.BasePlum, showInnerRim: false, outlineOnly: true);
            watermark.AddToClassList("encounter-award-watermark");
            surface.Add(watermark);
            surface.Add(CrescendoDecorations.CornerInk(decorations.dither, decorations.ditherMaterial,
                accent, hud?.inspectDitherStrength ?? .38f));

            var medal = new VisualElement { pickingMode = PickingMode.Ignore };
            medal.AddToClassList("encounter-award-medal");
            var overprint = Medal(null, accent, accent, showInnerRim: false);
            overprint.AddToClassList("encounter-award-medal-overprint");
            medal.Add(overprint);
            medal.Add(Medal(definition.Icon, theme.Cream, theme.BasePlum, showInnerRim: true));
            surface.Add(medal);

            var copy = new VisualElement { pickingMode = PickingMode.Ignore };
            copy.AddToClassList("encounter-award-copy");
            surface.Add(copy);
            var title = new Label(definition.Title) { name = "encounter-award-title", pickingMode = PickingMode.Ignore };
            var description = new Label(definition.Tooltip) { name = "encounter-award-description", pickingMode = PickingMode.Ignore };
            CrescendoDecorations.StyleText(title, theme.Heading, theme.Cream);
            CrescendoDecorations.StyleText(description, theme.Body, theme.Cream);
            var textSize = hud?.previewFontSize ?? 17f;
            title.style.fontSize = textSize * 1.35f;
            description.style.fontSize = textSize;
            copy.Add(title);
            copy.Add(description);

            if (decorations.transitions == null) return;
            RegisterCallback<AttachToPanelEvent>(Reveal);

            void Reveal(AttachToPanelEvent evt)
            {
                UnregisterCallback<AttachToPanelEvent>(Reveal);
                new CrescendoPanelTransition(this, decorations.transitions, accent, wipeLeftToRight: true)
                    .SetVisible(true, decorations.transitions.resultDuration);
            }
        }

        private static VisualElement Medal(string glyph, Color rim, Color face, bool showInnerRim, bool outlineOnly = false)
        {
            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList("encounter-award-medal-art");
            art.generateVisualContent += context =>
            {
                var width = context.visualElement.contentRect.width;
                if (width <= 0f) return;
                var painter = context.painter2D;
                painter.strokeColor = rim;
                painter.lineWidth = width * .04f;
                for (var i = 0; i < 2; i++)
                {
                    var direction = i == 0 ? -1f : 1f;
                    var root = .5f + direction * .12f;
                    var tip = .5f + direction * .26f;
                    painter.fillColor = rim;
                    painter.BeginPath();
                    painter.MoveTo(new Vector2(root - .125f, .61f) * width);
                    painter.LineTo(new Vector2(root + .125f, .61f) * width);
                    painter.LineTo(new Vector2(tip + .125f, 1.14f) * width);
                    painter.LineTo(new Vector2(tip, 1.03f) * width);
                    painter.LineTo(new Vector2(tip - .125f, 1.14f) * width);
                    painter.ClosePath();
                    if (outlineOnly) painter.Stroke();
                    else painter.Fill();
                }
                var center = new Vector2(.5f, .46f) * width;
                Circle(.45f, rim);
                if (!outlineOnly && glyph != null) Circle(.397f, face);
                if (showInnerRim)
                {
                    Circle(.345f, rim);
                    Circle(.321f, face);
                }

                void Circle(float radius, Color color)
                {
                    painter.fillColor = color;
                    painter.BeginPath();
                    painter.Arc(center, radius * width, 0f, 360f, ArcDirection.Clockwise);
                    painter.ClosePath();
                    if (outlineOnly) painter.Stroke();
                    else painter.Fill();
                }
            };
            if (glyph != null)
            {
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("encounter-award-medal-icon");
                icon.AddToClassList("result-award-icon--" + glyph);
                icon.style.unityBackgroundImageTintColor = rim;
                art.Add(icon);
            }
            return art;
        }
    }
}
