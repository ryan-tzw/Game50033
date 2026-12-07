namespace Game50033
{
    using UnityEngine;
    using UnityEngine.UIElements;

    internal static class ResultAwardBadge
    {
        internal static VisualElement Create(Player player, Player mostHealth, Player mostResonances,
            CrescendoUiTheme theme, CrescendoUiPlaygroundTuning decorations, bool defeat = false)
        {
            var resonance = player == mostResonances;
            var health = !resonance && player == mostHealth;
            var accent = player.CharacterTint;
            return Create(accent, health, resonance, theme, decorations, defeat);
        }

        internal static VisualElement Create(Color accent, bool health, bool resonance,
            CrescendoUiTheme theme, CrescendoUiPlaygroundTuning decorations, bool defeat = false, int encounterNumber = 0)
        {
            var badge = new VisualElement { pickingMode = PickingMode.Ignore };
            badge.AddToClassList("result-award-badge");
            var tune = decorations.victoryBanner;
            badge.Add(CrescendoDecorations.BrushStroke(tune.durationInk, decorations.backingMaterial,
                theme.BasePlum, accent, tune.awardOutlineWidth));

            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("result-award-icon");
            if (health)
            {
                icon.generateVisualContent += context =>
                {
                    var rect = icon.contentRect;
                    var painter = context.painter2D;
                    painter.fillColor = theme.Cream;
                    CrescendoDecorations.TraceHeart(painter, rect.width, rect.height, rect.height * 0.3f, 0.16f);
                    painter.Fill();
                };
            }
            else
            {
                icon.AddToClassList(resonance ? "result-award-icon--resonance" : "result-award-icon--bandmate");
                icon.style.unityBackgroundImageTintColor = theme.Cream;
            }
            badge.Add(icon);

            var title = resonance ? "Most Resonances" : health ? "Most HP left" : "Bandmate";
            if (encounterNumber > 0) title += $" · {encounterNumber}";
            var label = new Label(title) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("result-award-label");
            CrescendoDecorations.StyleText(label, theme.Label, theme.Cream);
            badge.Add(label);
            var transitions = decorations.transitions;
            if (transitions != null) badge.RegisterCallback<AttachToPanelEvent>(Reveal);
            return badge;

            void Reveal(AttachToPanelEvent evt)
            {
                badge.UnregisterCallback<AttachToPanelEvent>(Reveal);
                // Let the badge continue to reveal after the enclosing defeat modal settles.
                var duration = transitions.opening + (defeat ? transitions.resultDuration : 0f);
                new CrescendoPanelTransition(badge, transitions, accent, animateBacking: false, wipeLeftToRight: true)
                    .SetVisible(true, duration);
            }
        }
    }
}
