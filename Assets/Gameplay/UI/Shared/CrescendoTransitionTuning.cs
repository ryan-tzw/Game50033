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
        [Min(1)] public int noiseScale = 3;
        [Range(0f, 0.45f)] public float noiseAmplitude = 0.23f;
        [Min(2f)] public float edgeDotSpacing = 12f;
        [Range(0.1f, 0.75f)] public float edgeDotRadius = 0.72f;
        [Min(0f)] public float edgeWidth = 52f;
        [Tooltip("Peak scale above rest for the backing. A value of 0.12 is 12%.")]
        [Range(0f, 0.16f)] public float overshoot = 0.12f;
        [Tooltip("Backing scale offset over reveal progress, multiplied by Overshoot. Closing reverses the curve.")]
        public AnimationCurve settle = new(new Keyframe(0f, 0f), new Keyframe(0.45f, 0f, 0f, 5.71f),
            new Keyframe(0.725f, 1f), new Keyframe(1f, 0f, -5.71f, 0f));
        [Tooltip("Width of the accent outline around the reveal dots in UI units. Zero disables the outline.")]
        [Min(0f)] public float edgeOutlineWidth = 2f;

        [Header("Result entrance")]
        [Min(0f)] public float resultDuration = 0.5f;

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
