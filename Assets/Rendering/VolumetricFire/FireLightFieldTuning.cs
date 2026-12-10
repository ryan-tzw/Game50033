namespace Game50033
{
    using UnityEngine;

    [CreateAssetMenu(menuName = "Crescendo/Rendering/Fire Light Field")]
    public sealed class FireLightFieldTuning : ScriptableObject
    {
        public bool masterEnabled = true;
        [Tooltip("Show a preview of the world XZ illumination texture in the upper-right corner.")]
        public bool debugPreview;
        [Range(64, 1024)] public int resolution = 256;
        public Vector2 worldCentre;
        public Vector2 worldSize = new(36f, 36f);

        [Header("Lighting")]
        [Min(0f)] public float intensity = 0.95f;
        [Min(.05f)] public float falloffDistance = 2.2f;
        [Min(0f)] public float heightFalloff = 0.8f;
        [Min(0f)] public float overlapCompression = 0.65f;
        [Range(0f, 1f)] public float trailIntensity = 0.5f;
        public Color warmOrange = new(1f, .48f, .19f);
        public Color warmYellow = new(1f, .68f, .34f);

        [Header("Flicker")]
        [Range(0f, 1f)] public float intensityVariation = 0.16f;
        [Min(0f)] public float slowNoiseSpeed = 1.3f;
        [Min(0f)] public float fastNoiseSpeed = 7f;
        [Range(0f, 1f)] public float fastNoiseWeight = 0.18f;
        [Min(0f)] public float localNoiseScale = 0.8f;
    }
}
