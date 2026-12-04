namespace Game50033
{
    using System;
    using UnityEngine;
    using UnityEngine.Serialization;

    [CreateAssetMenu(menuName = "Game50033/Tuning/Crescendo UI Playground", fileName = "CrescendoUiPlayground")]
    public sealed class CrescendoUiPlaygroundTuning : ScriptableObject
    {
        [Serializable]
        internal struct TextStyle
        {
            [Min(1f)] public float size;
            [Tooltip("Leave empty to use the shared theme font for this role.")]
            public Font fontOverride;

            internal TextStyle(float size)
            {
                this.size = size;
                fontOverride = null;
            }
        }

        [Serializable]
        internal sealed class Typography
        {
            [Header("Ability cards")]
            public TextStyle classTitle = new(42f);
            public TextStyle abilitiesSubheading = new(15f);
            public TextStyle abilityName = new(22.3f);
            public TextStyle abilityCategory = new(13.4f);
            public TextStyle abilityDescription = new(17f);
            public TextStyle inputPrompt = new(15f);
            public TextStyle mechanicTagLabel = new(15.6f);
            public TextStyle mechanicTagEffect = new(17f);

            [Header("Mechanics explainer")]
            public TextStyle mechanicName = new(21.2f);
            public TextStyle mechanicDescription = new(17f);

            [Header("Menu and preview")]
            public TextStyle menuTitle = new(55.8f);
            public TextStyle selectedMenuOption = new(27.6f);
            public TextStyle menuOption = new(24.8f);
            public TextStyle previewButton = new(15f);
            public TextStyle sampleTitle = new(36f);
            public TextStyle sampleDescription = new(17f);
        }

        [SerializeField] internal CrescendoDecorations.SurfaceStyle panel = new();
        [SerializeField] internal Material backingMaterial;
        [SerializeField] internal CrescendoDecorations.BackingStyle backing = new();
        [SerializeField] internal Material ditherMaterial;
        [SerializeField] internal CrescendoDecorations.DitherStyle dither = new();
        [SerializeField] internal CrescendoDecorations.StripStyle highlight = new();
        [SerializeField] internal CrescendoDecorations.StaffStyle headerStaff = new()
        {
            position = new Vector2(169f, 6f), lineSpacing = 7.75f
        };
        [SerializeField] internal CrescendoDecorations.StaffStyle footerStaff = new()
        {
            position = new Vector2(-18f, 0f), waveHeight = 15f, wavePhase = 0.61f, lineCount = 4, lineSpacing = 5f,
            noteSize = 37f, clefSize = 56f,
            opacity = 0.55f,
            glyphs = new[]
            {
                CrescendoDecorations.MusicalGlyph.EighthNote, CrescendoDecorations.MusicalGlyph.Empty,
                CrescendoDecorations.MusicalGlyph.Empty, CrescendoDecorations.MusicalGlyph.Empty,
                CrescendoDecorations.MusicalGlyph.EighthNote
            }
        };

        [Header("Specimens")]
        [SerializeField] internal bool overrideGuitarAccent = true;
        [SerializeField] internal Color guitarAccent = new Color32(255, 192, 92, 255);
        [SerializeField, Range(0.7f, 1.25f)] internal float typeScale = 1f;
        [SerializeField] internal Typography typography = new();
        [SerializeField, Min(0f)] internal float rowSpacing = 8f;
        [SerializeField, Min(1f)] internal float rowIconSize = 62f;
        [SerializeField, Min(1f), FormerlySerializedAs("guitarWidth")] internal float abilityPanelWidth = 412f;
        [SerializeField, Min(1f)] internal float menuWidth = 375f;

        internal int Revision { get; private set; }
        private void OnValidate() => Revision++;
    }
}
