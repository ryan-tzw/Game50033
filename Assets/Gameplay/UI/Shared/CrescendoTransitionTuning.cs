namespace Game50033
{
    using UnityEngine;
    using UnityEngine.UIElements;

    [CreateAssetMenu(menuName = "Game50033/Tuning/Crescendo Transitions")]
    public sealed class CrescendoTransitionTuning : ScriptableObject
    {
        [SerializeField] internal Material inkMaterial;
        [SerializeField] internal PanelSettings scenePanelSettings;

        [Header("Panel reveal")]
        [Min(0f)] public float opening = 0.3f;
        [Min(0f)] public float closing = 0.18f;
        [Min(0f)] public float dialogueOpening = 0.2f;
        public AnimationCurve panelEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [Tooltip("Reveal centre in normalized panel coordinates, starting at the top left.")]
        public Vector2 origin = new(0.46f, 0.56f);
        [Min(1)] public int noiseScale = 4;
        [Range(0f, 0.45f)] public float noiseAmplitude = 0.14f;
        [Min(2f)] public float edgeDotSpacing = 9f;
        [Range(0.1f, 0.75f)] public float edgeDotRadius = 0.55f;
        [Min(0f)] public float edgeWidth = 27f;
        [Tooltip("Peak scale above rest for the amorphous backing. The panel itself stays at its resting size.")]
        [Range(0f, 0.16f)] public float overshoot = 0.02f;
        [Tooltip("Backing scale offset over the opening, multiplied by Overshoot. Zero is resting size.")]
        public AnimationCurve settle = new(new Keyframe(0f, -2f, 0f, 6f),
            new Keyframe(0.67f, 1f), new Keyframe(1f, 0f));
        [Tooltip("Fraction of the reveal by which the coloured backing leads the foreground.")]
        [Range(0f, 0.3f)] public float backingLead = 0.1f;

        [Header("Result entrance")]
        [Min(0f)] public float resultDuration = 0.5f;
        [Range(0f, 0.25f)] public float resultOvershoot = 0.075f;
        [Range(0f, 0.35f)] public float resultStagger = 0.12f;
        [Range(0f, 1f)] public float defeatImpact = 0.55f;

        [Header("Scene wipe")]
        [Min(0f)] public float cover = 0.65f;
        [Min(0f)] public float reveal = 0.65f;
        [Min(2f)] public float sceneDotSpacing = 46f;
        [Tooltip("Maximum dot radius as a fraction of cell spacing. 0.708 is the minimum for complete coverage.")]
        [Range(0.708f, 1f)] public float sceneDotRadius = 0.76f;
        [Range(0f, 0.9f)] public float spatialDelay = 0.62f;
        [Tooltip("Direction of cover in screen coordinates. Positive Y points down.")]
        public Vector2 wipeDirection = Vector2.right;
        public AnimationCurve sceneEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [ColorUsage(false)] public Color sceneInk = new(28f / 255f, 23f / 255f, 34f / 255f);
    }
}
