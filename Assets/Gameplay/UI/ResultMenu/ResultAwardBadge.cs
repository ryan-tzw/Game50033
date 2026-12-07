namespace Game50033
{
    using UnityEngine;
    using UnityEngine.UIElements;

    internal sealed class ResultAwardBadge : VisualElement
    {
        private readonly VisualElement _tooltip;
        private readonly VisualElement _marker;
        private bool _hovered;
        private bool _selected;

        internal static ResultAwardBadge Create(Color accent, EncounterAward award,
            CrescendoUiTheme theme, CrescendoUiPlaygroundTuning decorations, int playerSlot,
            bool defeat = false, int encounterNumber = 0)
            => new(accent, award, theme, decorations, playerSlot, defeat, encounterNumber);

        private ResultAwardBadge(Color accent, EncounterAward award, CrescendoUiTheme theme,
            CrescendoUiPlaygroundTuning decorations, int playerSlot, bool defeat, int encounterNumber)
        {
            AddToClassList("result-award-badge");
            var tune = decorations.victoryBanner;
            var definition = EncounterAwards.Definition(award);
            Add(CrescendoDecorations.BrushStroke(tune.durationInk, decorations.backingMaterial,
                theme.BasePlum, accent, tune.awardOutlineWidth));
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("result-award-icon");
            icon.AddToClassList("result-award-icon--" + definition.Icon);
            icon.style.unityBackgroundImageTintColor = theme.Cream;
            Add(icon);

            var title = encounterNumber > 0 ? $"{definition.Title} · {encounterNumber}" : definition.Title;
            var label = new Label(title) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("result-award-label");
            CrescendoDecorations.StyleText(label, theme.Label, theme.Cream);
            Add(label);

            _marker = new VisualElement { pickingMode = PickingMode.Ignore };
            _marker.AddToClassList("ability-inspect-marker");
            _marker.AddToClassList("result-award-marker");
            _marker.style.borderTopColor = _marker.style.borderRightColor =
                _marker.style.borderBottomColor = _marker.style.borderLeftColor = theme.Cream;
            _marker.style.display = DisplayStyle.None;
            Add(_marker);

            _tooltip = new VisualElement { pickingMode = PickingMode.Ignore };
            _tooltip.AddToClassList("result-award-tooltip");
            _tooltip.Add(CrescendoDecorations.Backing(decorations.panel, decorations.backing,
                decorations.backingMaterial, accent, horizontalAllowance: 5f, playerSlot: playerSlot, edgeScale: 0.4f));
            var surface = CrescendoDecorations.Surface(decorations.panel, theme.BasePlum, theme.Cream);
            surface.pickingMode = PickingMode.Ignore;
            surface.Add(CrescendoDecorations.CornerInk(decorations.dither, decorations.ditherMaterial, accent, 0.24f));
            var description = new Label(definition.Tooltip) { pickingMode = PickingMode.Ignore, name = "award-tooltip-description" };
            CrescendoDecorations.StyleText(description, theme.Body, theme.Cream);
            surface.Add(description);
            _tooltip.Add(surface);

            RegisterCallback<PointerEnterEvent>(_ => { _hovered = true; RefreshTooltip(); });
            RegisterCallback<PointerLeaveEvent>(_ => { _hovered = false; RefreshTooltip(); });
            RegisterCallback<DetachFromPanelEvent>(_ => _tooltip.RemoveFromHierarchy());
            var transitions = decorations.transitions;
            if (transitions != null) RegisterCallback<AttachToPanelEvent>(Reveal);

            void Reveal(AttachToPanelEvent evt)
            {
                UnregisterCallback<AttachToPanelEvent>(Reveal);
                var duration = transitions.opening + (defeat ? transitions.resultDuration : 0f);
                new CrescendoPanelTransition(this, transitions, accent, animateBacking: false, wipeLeftToRight: true)
                    .SetVisible(true, duration);
            }
        }

        internal void Inspect(bool selected)
        {
            if (_selected == selected) return;
            _selected = selected;
            _marker.style.display = selected ? DisplayStyle.Flex : DisplayStyle.None;
            RefreshTooltip();
        }

        private void RefreshTooltip()
        {
            if ((_hovered || _selected) && parent != null)
            {
                if (_tooltip.parent == null) parent.Add(_tooltip);
            }
            else _tooltip.RemoveFromHierarchy();
        }
    }
}
