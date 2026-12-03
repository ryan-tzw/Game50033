using UnityEngine;

namespace Game50033
{
    [CreateAssetMenu(menuName = "Crescendo/Boss 3/Arena Equalizer")]
    public sealed class Boss3ArenaEqualizerTuning : ScriptableObject
    {
        [Header("Geometry")]
        [Min(0.10f)] public float barSpacing = 0.38f;
        [Min(0.02f)] public float barWidth = 0.15f;
        [Min(0.02f)] public float barDepth = 0.13f;
        [Min(0f)] public float minimumBarHeight = 0.075f;
        [Min(0f)] public float maximumRearBarHeight = 0.85f;
        [Min(0f)] public float maximumForegroundBarHeight = 0.28f;
        [Min(0.02f)] public float baseStripWidth = 0.19f;

        [Header("Audio Response")]
        [Range(4, 48)] public int frequencyBands = 20;
        [Range(1, 12)] public int spectrumRepetitions = 4;
        [Min(0f)] public float sensitivity = 90f;
        [Range(0.1f, 1f), Tooltip("Lower values bring quieter bands closer to the loudest bands.")]
        public float amplitudeExponent = 0.60f;
        [Min(0.1f)] public float riseSpeed = 26f;
        [Min(0.1f)] public float decaySpeed = 7f;

        [Header("Neon Palette")]
        [Min(0f), Tooltip("Seconds for the base strip and bars to fade in when combat begins. Zero shows them immediately.")]
        public float fadeInDuration = 0.5f;
        public Color baseStripColor = new(0.35f, 0.045f, 0.98f);
        [Range(0f, 1f)] public float baseStripOpacity = 0.62f;
        [Min(0f)] public float baseStripEmission = 1.65f;
        public Color[] barColors =
        {
            new(0.59f, 0.12f, 1f),
            new(0.25f, 0.27f, 1f),
            new(0.025f, 0.79f, 1f),
            new(0.06f, 1f, 0.65f),
            new(1f, 0.16f, 0.48f),
            new(0.98f, 0.055f, 0.89f)
        };
        [Range(0f, 1f)] public float barOpacity = 0.66f;
        [Min(0f)] public float barEmission = 2.1f;
    }
}
