namespace Game50033
{
    using UnityEngine;
    using UnityEngine.UIElements;

    internal sealed class InstrumentAbilitiesView
    {
        private static readonly PlayerAbility[] AbilityOrder =
            { PlayerAbility.Primary, PlayerAbility.Secondary, PlayerAbility.Special, PlayerAbility.Defensive };

        private readonly CrescendoUiTheme theme;
        private readonly CrescendoUiPlaygroundTuning tuning;
        private readonly GameplayHudTuning hud;
        private readonly Font musicFont;

        internal InstrumentAbilitiesView(CrescendoUiTheme theme, CrescendoUiPlaygroundTuning tuning, GameplayHudTuning hud, Font musicFont)
        {
            this.theme = theme;
            this.tuning = tuning;
            this.hud = hud;
            this.musicFont = musicFont;
        }

        internal CrescendoTransitionTuning Transitions => tuning.transitions;

        internal int ThemeRevision => theme.Revision;
        internal int TuningRevision => tuning.Revision;
        internal float CardWidth => Mathf.Min(tuning.abilityPanelWidth, hud.columnWidth);

        internal VisualElement BuildExplainer(RevPreviewType effects, AbilityInteraction interactions)
        {
            if (interactions == AbilityInteraction.None) return null;
            var panel = CrescendoDecorations.Surface(tuning.panel, theme.BasePlum, theme.Cream);
            panel.name = "mechanics-explainer";
            panel.pickingMode = PickingMode.Ignore;
            panel.AddToClassList("instrument-card-explainer");
            var radius = tuning.panel.radius * 0.45f;
            panel.style.borderTopLeftRadius = panel.style.borderTopRightRadius =
                panel.style.borderBottomLeftRadius = panel.style.borderBottomRightRadius = radius;
            panel.style.paddingTop = panel.style.paddingBottom = tuning.panel.verticalPadding * 0.5f;
            panel.Add(CrescendoDecorations.CornerInk(tuning.dither, tuning.ditherMaterial, theme.Coral, 0.65f));
            if ((interactions & AbilityInteraction.Reverberation) != 0)
                AddMechanic(panel, "Reverb", "Leaves a field allies can trigger.", false);
            else
                effects = RevPreviewType.None;
            if ((interactions & AbilityInteraction.Resonance) != 0)
                AddMechanic(panel, "Resonance", "Triggers an ally’s field.", true);
            if ((effects & RevPreviewType.Reprise) != 0)
                AddMechanic(panel, "Reprise", "Replays the attack that created it.", false, RevPreviewType.Reprise);
            if ((effects & RevPreviewType.Encore) != 0)
                AddMechanic(panel, "Encore", "Replays the triggering attack.", false, RevPreviewType.Encore);
            if ((effects & RevPreviewType.Burst) != 0)
                AddMechanic(panel, "Burst", "Releases a burst of damage when triggered.", false, RevPreviewType.Burst);
            if ((effects & RevPreviewType.Amp) != 0)
                AddMechanic(panel, "Amp", "Boosts the triggering attack's damage.", false, RevPreviewType.Amp);
            if ((effects & RevPreviewType.Sustain) != 0)
                AddMechanic(panel, "Sustain", "Creates a lingering damaging field.", false, RevPreviewType.Sustain);
            return panel;
        }

        internal VisualElement BuildPicker(CharacterDefinition character, Color accent, bool keyboard, VisualElement rosterRow, int playerSlot, bool playStation = false)
        {
            var picker = new VisualElement { pickingMode = PickingMode.Ignore };
            picker.style.width = CardWidth;
            var effects = RevPreviewType.None;
            var resonance = false;
            CollectMechanics(character, ref effects, ref resonance);
            if (effects != RevPreviewType.None || resonance)
                picker.Add(BuildExplainer(effects, AbilityInteraction.Reverberation | AbilityInteraction.Resonance));
            picker.Add(BuildCard(character, accent, keyboard, rosterRow, playerSlot, playStation));
            return picker;
        }

        private VisualElement BuildCard(CharacterDefinition character, Color accent, bool keyboard, VisualElement rosterRow, int playerSlot, bool playStation = false)
        {
            var panelName = $"{character.DisplayName.ToLowerInvariant()}-panel";
            var container = Element(panelName, "crescendo-panel");
            container.style.width = CardWidth;
            container.Add(CrescendoDecorations.Backing(tuning.panel, tuning.backing, tuning.backingMaterial, accent,
                (hud.columnWidth - CardWidth) * 0.5f, playerSlot));
            var panel = CrescendoDecorations.Surface(tuning.panel, theme.BasePlum, theme.Cream);
            panel.pickingMode = PickingMode.Ignore;
            container.Add(panel);
            panel.Add(CrescendoDecorations.CornerInk(tuning.dither, tuning.ditherMaterial, accent));

            var header = Element("ability-header", "instrument-card-header");
            var title = Type(character.DisplayName, theme.Heading, theme.Cream, tuning.typography.classTitle);
            title.name = "class-title";
            title.AddToClassList("instrument-card-title");
            header.Add(title);
            header.Add(AbilitiesHighlight(accent));
            panel.Add(header);

            for (var index = 0; index < AbilityOrder.Length; index++)
            {
                var ability = AbilityOrder[index];
                panel.Add(BuildAbilityRow(character, ability, accent, index == 0, keyboard, playStation));
            }

            var medallions = Element("medallions", "instrument-card-medallions");
            medallions.Add(BuildFooterStaff(CardWidth, 52f, theme.Cream, accent));
            medallions.Add(rosterRow);
            panel.Add(medallions);
            var staff = CrescendoDecorations.Staff(tuning.headerStaff, musicFont, theme.Cream,
                CardWidth - tuning.headerStaff.position.x, 72f, accent);
            container.Add(staff);
            title.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                var titleEnd = title.worldBound.xMax - container.worldBound.xMin + 8f;
                var start = Mathf.Max(tuning.headerStaff.position.x, titleEnd);
                staff.style.left = start;
                staff.style.width = Mathf.Max(1f, CardWidth - start);
            });
            return container;
        }

        internal VisualElement BuildFooterStaff(float panelWidth, float height, Color color, Color? clefOverprint = null)
        {
            var width = panelWidth - tuning.panel.horizontalPadding - tuning.panel.borderWidth - tuning.footerStaff.position.x;
            return CrescendoDecorations.Staff(tuning.footerStaff, musicFont, color, width, height, clefOverprint);
        }

        private VisualElement BuildAbilityRow(CharacterDefinition character, PlayerAbility ability, Color accent, bool first, bool keyboard, bool playStation)
        {
            var preview = character.GetAbilityPreview(ability);
            var row = Element(ability.ToString().ToLowerInvariant(), "instrument-card-ability");
            row.style.paddingTop = row.style.paddingBottom = tuning.rowSpacing * 0.55f;
            if (first)
            {
                row.style.borderTopColor = CrescendoDecorations.Alpha(theme.Cream, 0.8f);
                row.style.borderTopWidth = 2f;
            }
            var iconSlot = Element(null, "instrument-card-icon-slot");
            iconSlot.style.width = tuning.rowIconSize;
            iconSlot.style.height = tuning.rowIconSize + 10f;
            var icon = new HudAbilityIcon();
            icon.Configure(hud, false, tuning.rowIconSize, false);
            icon.SetAppearance(accent, preview.icon, character.AbilityPalette, false, string.Empty, null, false);
            icon.SetInteractionBadges(preview.interactions);
            iconSlot.Add(icon);
            iconSlot.Add(BuildPrompt(ability, keyboard, playStation));
            row.Add(iconSlot);

            var info = Element(null, "instrument-card-ability-text");
            var heading = Element(null, "instrument-card-ability-heading");
            heading.Add(Type(string.IsNullOrWhiteSpace(preview.name) ? ability.ToString() : preview.name, theme.Heading, theme.Cream, tuning.typography.abilityName));
            heading.Add(AbilityCategory(ability, accent));
            info.Add(heading);
            var description = Type(string.IsNullOrWhiteSpace(preview.description) ? "Details coming soon." : preview.description, theme.Body, theme.Cream, tuning.typography.abilityDescription);
            description.AddToClassList("instrument-card-description");
            info.Add(description);
            if (preview.interactions != AbilityInteraction.None)
            {
                var tags = Element(null, "instrument-card-effects");
                AddMechanicTags(tags, preview);
                info.Add(tags);
            }
            row.Add(info);
            return row;
        }

        internal void AddMechanicTags(VisualElement tags, CharacterDefinition.AbilityPreview preview)
        {
            if ((preview.interactions & AbilityInteraction.Reverberation) != 0)
                tags.Add(BuildMechanicTag(AbilityInteraction.Reverberation, preview.conditionalInteractions,
                    preview.revType));
            if ((preview.interactions & AbilityInteraction.Resonance) != 0)
                tags.Add(BuildMechanicTag(AbilityInteraction.Resonance, preview.conditionalInteractions));
        }

        internal (VisualElement Backing, VisualElement Dither) BuildInspectionDecoration(Color accent, int playerSlot)
        {
            var backing = CrescendoDecorations.Backing(tuning.panel, tuning.backing, tuning.backingMaterial, accent,
                hud.playerGap * 0.5f, playerSlot, hud.inspectBackingScale, hud.panelCornerRadius);
            backing.name = "inspect-backing";
            var dither = CrescendoDecorations.CornerInk(tuning.dither, tuning.ditherMaterial, accent, hud.inspectDitherStrength);
            return (backing, dither);
        }

        internal VisualElement AbilityCategory(PlayerAbility ability, Color accent)
        {
            var category = Highlight(ability.ToString().ToUpperInvariant(), accent, tuning.typography.abilityCategory);
            category.style.paddingLeft = category.style.paddingRight =
                tuning.highlight.horizontalPadding * 0.65f + tuning.highlight.slant * 0.5f;
            return category;
        }

        private VisualElement BuildMechanicTag(AbilityInteraction kind, AbilityInteraction conditionalInteractions, RevPreviewType effect = RevPreviewType.None)
        {
            var tag = Element(null, "instrument-card-effect");
            tag.style.backgroundColor = CrescendoDecorations.Alpha(Color.Lerp(theme.SecondarySurface, theme.Coral, 0.28f), 0.88f);
            const float badgeSize = 18f;
            var badge = HudAbilityIcon.CreatePreviewBadge(hud, kind, badgeSize);
            if ((conditionalInteractions & kind) != 0) badge.style.opacity = 0.45f;
            tag.Add(badge);
            var title = kind == AbilityInteraction.Resonance ? "Resonating" : effect == RevPreviewType.None ? "Reverb" : "Reverb:";
            tag.Add(Type(title, theme.Subheading, theme.Cream, tuning.typography.mechanicTagLabel));
            if (effect != RevPreviewType.None)
            {
                var effectLabel = Type(effect.ToString(), theme.Body, theme.Cream, tuning.typography.mechanicTagEffect);
                var typeBadge = CreateRevTypeBadge(effect, badgeSize);
                if (typeBadge != null)
                {
                    typeBadge.AddToClassList("instrument-card-effect-type");
                    effectLabel.style.marginLeft = 0;
                    tag.Add(typeBadge);
                }
                tag.Add(effectLabel);
            }
            return tag;
        }

        private VisualElement BuildPrompt(PlayerAbility ability, bool keyboard, bool playStation)
        {
            var prompt = Element(null, "instrument-card-prompt", PickingMode.Ignore);
            prompt.style.backgroundColor = theme.BasePlum;
            prompt.style.borderTopColor = prompt.style.borderBottomColor =
                prompt.style.borderLeftColor = prompt.style.borderRightColor = theme.Cream;
            var mouse = keyboard ? ability switch
            {
                PlayerAbility.Primary => hud.leftMouse,
                PlayerAbility.Secondary => hud.rightMouse,
                _ => null
            } : null;
            if (mouse != null)
            {
                var icon = new Image { vectorImage = mouse, tintColor = theme.Cream, pickingMode = PickingMode.Ignore };
                icon.AddToClassList("instrument-card-prompt-icon");
                prompt.Add(icon);
            }
            else
            {
                var key = keyboard
                    ? ability switch { PlayerAbility.Special => "E", PlayerAbility.Defensive => "Q", PlayerAbility.Primary => "L", _ => "R" }
                    : ability switch { PlayerAbility.Primary => "X", PlayerAbility.Secondary => "Y", PlayerAbility.Special => "A", _ => "B" };
                if (keyboard) prompt.Add(Type(key, theme.Label, theme.Cream, tuning.typography.inputPrompt));
                else
                {
                    prompt.AddToClassList("instrument-card-prompt--face");
                    prompt.Add(playStation ? InputPromptGlyphs.PlayStationFace(key)
                        : Type(key, theme.Label, InputPromptGlyphs.FaceColor(key, false), tuning.typography.inputPrompt));
                }
            }
            return prompt;
        }

        internal VisualElement BuildMedallion(CharacterDefinition character)
        {
            var frame = Element(null, "instrument-card-medallion", PickingMode.Ignore);
            var gradient = new HudAccentGradient();
            frame.Add(gradient);
            var artwork = new Image { image = character != null ? character.Portrait : null, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            if (character != null)
                artwork.style.unityMaterial = new StyleMaterialDefinition(character.AbilityPalette);
            artwork.AddToClassList("instrument-card-medallion-art");
            frame.Add(artwork);
            return frame;
        }

        internal void StyleMedallion(VisualElement frame, Color accent, bool selected, bool claimed)
        {
            frame.Q<HudAccentGradient>().SetAppearance(hud, accent);
            frame.style.opacity = claimed ? 0.3f : 1f;
            var border = selected ? Color.Lerp(accent, Color.white, 0.4f) : accent;
            frame.style.borderTopColor = frame.style.borderBottomColor = frame.style.borderLeftColor = frame.style.borderRightColor = border;
            frame.style.borderTopWidth = frame.style.borderBottomWidth = frame.style.borderLeftWidth = frame.style.borderRightWidth = selected ? 3f : 2f;
            var scale = selected ? hud.portraitHighlightScale : 1f;
            frame.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        private static void CollectMechanics(CharacterDefinition character, ref RevPreviewType types, ref bool resonance)
        {
            if (character == null) return;
            foreach (var ability in AbilityOrder)
            {
                var preview = character.GetAbilityPreview(ability);
                if ((preview.interactions & AbilityInteraction.Reverberation) != 0) types |= preview.revType;
                resonance |= (preview.interactions & AbilityInteraction.Resonance) != 0;
            }
        }

        private VisualElement CreateRevTypeBadge(RevPreviewType effect, float size)
        {
            var glyph = effect switch
            {
                RevPreviewType.Amp => ReverberationGlyph.Amp,
                RevPreviewType.Burst => ReverberationGlyph.Burst,
                RevPreviewType.Encore => ReverberationGlyph.Encore,
                RevPreviewType.Reprise => ReverberationGlyph.Reprise,
                RevPreviewType.Sustain => ReverberationGlyph.Sustain,
                _ => (ReverberationGlyph?)null
            };
            if (!glyph.HasValue || tuning.resonanceGlyphs == null) return null;
            var mask = tuning.resonanceGlyphs.GlyphMask(glyph.Value, out var uv);
            if (mask == null) return null;

            var badge = Element("rev-type-badge", "instrument-card-rev-type-badge", PickingMode.Ignore);
            badge.style.width = badge.style.height = size;
            var image = new Image
            {
                image = mask, uv = uv, scaleMode = ScaleMode.StretchToFill,
                tintColor = new Color32(193, 248, 243, 255), pickingMode = PickingMode.Ignore
            };
            image.style.width = image.style.height = Length.Percent(100f);
            badge.Add(image);
            return badge;
        }

        private void AddMechanic(VisualElement parent, string title, string description, bool resonance,
            RevPreviewType effect = RevPreviewType.None)
        {
            var row = Element(null, "instrument-card-mechanic");
            const float badgeSize = 22f;
            var kind = resonance ? AbilityInteraction.Resonance : AbilityInteraction.Reverberation;
            row.Add(CreateRevTypeBadge(effect, badgeSize) ?? HudAbilityIcon.CreatePreviewBadge(hud, kind, badgeSize));
            var name = Type(title, theme.Heading, theme.Cream, tuning.typography.mechanicName);
            name.AddToClassList("instrument-card-mechanic-name");
            row.Add(name);
            var text = Type(description, theme.Body, theme.Cream, tuning.typography.mechanicDescription);
            text.AddToClassList("instrument-card-mechanic-description");
            row.Add(text);
            parent.Add(row);
        }

        internal VisualElement Highlight(string value, Color color, CrescendoUiPlaygroundTuning.TextStyle textStyle) =>
            CrescendoDecorations.Strip(Type(value, theme.Subheading, theme.BasePlum, textStyle), tuning.highlight, color);

        internal VisualElement AbilitiesHighlight(Color accent) => CrescendoDecorations.Strip(
            Type("ABILITIES", theme.Subheading, theme.BasePlum, tuning.typography.abilitiesSubheading),
            tuning.highlight, accent, trailingStripes: true);

        internal Label Type(string text, CrescendoUiTheme.Typography role, Color color, CrescendoUiPlaygroundTuning.TextStyle textStyle)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("instrument-card-label");
            ApplyTypography(label, role, textStyle);
            label.style.color = color;
            return label;
        }

        internal void ApplyTypography(TextElement element, CrescendoUiTheme.Typography role, CrescendoUiPlaygroundTuning.TextStyle style)
        {
            var font = style.fontOverride != null ? style.fontOverride : role.Font;
            if (font != null) element.style.unityFontDefinition = FontDefinition.FromFont(font);
            element.style.fontSize = style.size * tuning.typeScale;
            element.style.unityFontStyleAndWeight = role.Style;
        }

        private static VisualElement Element(string name, string className, PickingMode picking = PickingMode.Ignore)
        {
            var element = new VisualElement { name = name, pickingMode = picking };
            element.AddToClassList(className);
            return element;
        }
    }
}
