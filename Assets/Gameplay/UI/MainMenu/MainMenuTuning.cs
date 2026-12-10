namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Audio;

    /// <summary>Authored main menu settings. The asset lives at Assets/Tuning/UI/MainMenuTuning.asset.</summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Main Menu", fileName = "MainMenuTuning")]
    public sealed class MainMenuTuning : ScriptableObject
    {
        [Tooltip("How much one left/right press changes a volume slider (0-1).")]
        [Range(0.01f, 0.5f)] public float volumeStep = 0.1f;
        [SerializeField] internal AudioMixer mixer;

        [Header("Shared menu styling")]
        [SerializeField] internal CrescendoUiTheme theme;
        [SerializeField] internal CrescendoUiPlaygroundTuning decorations;
        [SerializeField] internal Font musicFont;
        [Header("Crescendo wordmark")]
        [SerializeField, Min(1f)] internal float logoWidth = 890f;
        [SerializeField, Min(1f)] internal float logoSize = 144f;
        [SerializeField] internal float logoLetterSpacing = -1.8f;
        [SerializeField] internal float logoFinalLetterSpacing = -5f;
        [SerializeField] internal float logoLetterStep = 6.25f;
        [SerializeField] internal float logoTextTop = 0f;
        [SerializeField, Min(0f)] internal float logoOutlineWidth = 10f;
        [SerializeField] internal Vector2 logoOverprint = new(5f, 9f);
        [SerializeField] internal Vector2 logoStaffSize = new(755f, 92f);
        [SerializeField] internal Vector2 logoClefPosition = new(781f, 48f);
        [SerializeField, Min(1f)] internal float logoClefSize = 134f;
        [SerializeField] internal Vector2 logoClefOverprint = new(5f, 7f);
        [SerializeField] internal CrescendoDecorations.StaffStyle logoStaff = new()
        {
            position = new Vector2(134f, 167f), rotation = -3f, waveHeight = 25f, waveCycles = 1.17f, wavePhase = 0.925f,
            tailDrop = 45f, tailDropStart = 0.73f,
            opacity = 1f, lineSpacing = 5.8f, thickness = 2.45f, endFade = 0.085f,
            noteSize = 63f,
            noteOverprintOffset = new Vector2(3f, 4f),
            glyphs = new[] { CrescendoDecorations.MusicalGlyph.EighthNote, CrescendoDecorations.MusicalGlyph.EighthNote },
            glyphPositions = new[] { 0.19f, 0.48f }
        };

        [Header("Floating selection note")]
        [SerializeField, Min(1f)] internal float noteSize = 25f;
        [SerializeField, Min(0f)] internal float noteAmplitude = 4f;
        [SerializeField, Min(0f)] internal float noteFrequency = 0.65f;

        [Header("Pause backdrop")]
        [SerializeField] internal CrescendoDecorations.StaffStyle pauseStaff = new()
        {
            position = new Vector2(161f, -10f), waveHeight = 12f, wavePhase = 0.51f, lineSpacing = 6f,
            endFade = 0.28f, noteSize = 30f, clefSize = 79f, opacity = 0.88f,
            clefOverprintOffset = new Vector2(3f, 3f),
            glyphs = new[] { CrescendoDecorations.MusicalGlyph.EighthNote, CrescendoDecorations.MusicalGlyph.EighthNote,
                CrescendoDecorations.MusicalGlyph.TrebleClef }
        };
        [SerializeField] internal Shader pauseBlurShader;
        [SerializeField, Min(0f)] internal float pauseBlurRadius = 16f;

        internal int Revision { get; private set; }
        private void OnValidate() => Revision++;
    }
}
