namespace Game50033
{
    using System;
    using UnityEngine;
    using UnityEngine.Serialization;

    [CreateAssetMenu(menuName = "Game50033/Tuning/Crescendo UI Playground", fileName = "CrescendoUiPlayground")]
    public sealed class CrescendoUiPlaygroundTuning : ScriptableObject
    {
        [SerializeField] internal CrescendoTransitionTuning transitions;
        [SerializeField] internal ResonanceUnifiedTuning resonanceGlyphs;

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

        [Serializable]
        internal sealed class VictoryBannerStyle
        {
            [Min(0f)] public float top = 23f;
            [Min(0.1f)] public float scale = 1f;
            [Min(1f)] public float titleSize = 72f;
            [Min(1f)] public float gradeSize = 186f;
            [Min(1f)] public float durationSize = 22f;
            [Min(0f)] public float titleOutline = 4f;
            [Tooltip("Plum outline width for the Victory and Full Set Complete headings.")]
            [Min(0f)] public float victoryHeadingOutline = 9f;
            [Tooltip("Offset of the coral overprint on the Victory and Full Set Complete headings.")]
            public Vector2 victoryHeadingOverprintOffset = new(3f, 4f);
            [Min(0f)] public float gradeOutline = 5f;
            public Vector2 overprintOffset = new(6f, 7f);
            public Vector2 splotchSize = new(180f, 116f);
            public Vector2 splotchOffset = new(-4f, 22f);
            [Min(0f)] public float splotchRadius = 53f;
            [Tooltip("Width of the circular halftone band around the paint edge, in reference UI units. Set to zero for a smooth edge.")]
            [Min(0f)] public float edgeDitherWidth = 16f;
            public CrescendoDecorations.BackingStyle splotch = new()
            {
                shapeVariation = 0.6f, offset = Vector2.zero, protrusion = 21f,
                distortionStrength = 19f, noiseScale = 2.7f, distortionSpeed = 0.65f
            };
            public CrescendoDecorations.BackingStyle durationInk = new()
            {
                shapeVariation = 0.85f, offset = Vector2.zero, protrusion = 3f,
                distortionStrength = 5f, noiseScale = 5.5f, distortionSpeed = 0.45f
            };
            [Min(0f)] public float awardOutlineWidth = 1.5f;
            [Min(1f)] public float staffWidth = 510f;
            public CrescendoDecorations.StaffStyle staff = new()
            {
                position = new Vector2(9f, 106f), waveHeight = 21f, waveCycles = 0.98f,
                wavePhase = 0.02f, tailDrop = 11f, tailDropStart = 0.82f,
                lineCount = 4, lineSpacing = 7f, thickness = 2.25f,
                endFade = 0.15f, opacity = 0.96f, noteSize = 41f, clefSize = 94f,
                glyphPositions = new[] { 0.17f, 0.72f, 0.82f },
                glyphStaffLines = new[] { 2, 1, 0 }
            };
        }

        [Header("Victory banner")]
        [SerializeField] internal VictoryBannerStyle victoryBanner = new();

        [Serializable]
        internal sealed class ScoreMeterSpacing
        {
            [Tooltip("Gap between the battle duration and the first meter.")]
            [Min(0f)] public float durationGap = 8f;
            [Tooltip("Vertical gap between meter rows.")]
            [Min(0f)] public float rowGap = 6f;
            [Tooltip("Horizontal gap between each icon and its meter.")]
            [Min(0f)] public float iconGap = 7f;
        }

        [Header("Score Meter Spacing")]
        [SerializeField] internal ScoreMeterSpacing victoryScoreMeters = new();
        [SerializeField] internal ScoreMeterSpacing fullSetScoreMeters = new() { durationGap = 6f, rowGap = 4f };

        [Header("Full Set summary")]
        [Tooltip("Vertical spacing between the label and time row. Negative values tighten the visible gap left by the fonts.")]
        [SerializeField] internal float fullSetTotalLabelGap = -12f;
        [SerializeField] internal Vector2 fullSetTotalBackingSize = new(164f, 44f);
        [SerializeField] internal Vector2 fullSetTotalBackingOffset = new(0f, 12f);
        [SerializeField] internal CrescendoDecorations.StaffStyle fullSetStaff = new()
        {
            clefSize = 124f,
            glyphs = new[] { CrescendoDecorations.MusicalGlyph.EighthNote, CrescendoDecorations.MusicalGlyph.EighthNote,
                CrescendoDecorations.MusicalGlyph.EighthNote, CrescendoDecorations.MusicalGlyph.TrebleClef },
            glyphPositions = new[] { 0.08f, 0.14f, 0.72f, 0.88f },
            glyphStaffLines = new[] { 2, 3, 1, 0 }
        };
        [Tooltip("Player sprite frames used for the successful Full Set results pose.")]
        [SerializeField] internal Sprite[] victoryPlayerFrames;
        [Min(1f)] [SerializeField] internal float victoryPlayerFramesPerSecond = 8f;

        [Header("Defeat panel")]
        [Tooltip("Animation speed multiplier for the outer Defeat panel backing.")]
        [SerializeField, Range(0f, 1f)] internal float defeatMotionScale = 0.65f;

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
