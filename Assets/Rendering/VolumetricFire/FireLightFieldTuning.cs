namespace Game50033
{
    using UnityEngine;

    [CreateAssetMenu(menuName = "Crescendo/Rendering/Fire Light Field")]
    public sealed class FireLightFieldTuning : ScriptableObject
    {
        public enum ShadowMode { Unshadowed, Environment, EnvironmentAndActors, EnvironmentAndPlanar }
        public enum ShadowDebugView { None, Heightfield, EmissionSources, Illumination, PlanarMasks }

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

        [Header("Projected Shadows")]
        public ShadowMode shadows;
        [Tooltip("World layers included in the heightfield. Only opaque environment meshes are captured.")]
        public LayerMask occluderLayers = ~0;
        [Range(64, 512)] public int heightfieldResolution = 256;
        [Range(4, 32)] public int shadowSteps = 16;
        [Range(1, 3)] public int sourceSamples = 3;
        [Tooltip("Spread in world units between nearby shadow samples on rings, jets and trails. Smaller values give sharper shadows.")]
        [Min(0f)] public float sourceSpread = 2.2f;
        [Tooltip("How strongly an occluded sample darkens a shadow when nearby parts of that same flame still provide light.")]
        [Range(0f, 1f)] public float shadowEdgeContrast = .65f;
        [Range(0f, 1f)] public float shadowStrength = .75f;
        [Min(.01f)] public float heightBias = .12f;
        [Min(.01f)] public float softness = .14f;
        [Tooltip("Limits projected shadow length by treating field receivers as slightly above the arena floor.")]
        [Min(0f)] public float receiverHeight = .04f;
        [Header("Planar Silhouettes")]
        [Tooltip("Minimum light field and per-emitter mask resolution in planar mode.")]
        [Range(128, 1024)] public int planarResolution = 512;
        [Tooltip("Maximum projected masks per camera. Rings and sweeps are assigned masks first.")]
        [Range(1, 8)] public int planarEmitters = 6;
        [Tooltip("Minimum height above the ground used for silhouette projection.")]
        [Min(.1f)] public float planarSourceHeight = .8f;
        [Min(.25f)] public float planarMaxThrow = 3.25f;

        [Header("Shadow Debugging")]
        public ShadowDebugView shadowDebugView;
        [Tooltip("The XZ receiver location used for the representative emission source preview.")]
        public Vector2 debugReceiver;

        [Header("Flicker")]
        [Range(0f, 1f)] public float intensityVariation = 0.16f;
        [Min(0f)] public float slowNoiseSpeed = 1.3f;
        [Min(0f)] public float fastNoiseSpeed = 7f;
        [Range(0f, 1f)] public float fastNoiseWeight = 0.18f;
        [Min(0f)] public float localNoiseScale = 0.8f;
    }
}
