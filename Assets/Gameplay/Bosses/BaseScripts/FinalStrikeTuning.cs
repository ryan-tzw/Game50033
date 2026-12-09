using UnityEngine;

namespace Game50033
{
    [CreateAssetMenu(menuName = "Game50033/Combat/Final Strike Tuning")]
    public sealed class FinalStrikeTuning : ScriptableObject
    {
        [Header("Camera and Slow Motion (Real Seconds)")]
        [Range(0.05f, 1f)] public float slowTimeScale = 0.35f;
        [Min(0f)] public float slowHoldDuration = 1f;
        [Min(0f)] public float slowRecoveryDuration = 1f;
        [Range(0.1f, 1f)] public float cameraSizeScale = 0.65f;
        [Min(0f)] public float cameraPanDuration = 0.26f;
        [Min(0f)] public float cameraReturnDuration = 0.35f;
        [Min(0f)] public float cameraShakeDuration = 0.18f;
        [Min(0f)] public float cameraShakeAmplitude = 0.12f;

        [Header("Impact and Defeat (Gameplay Seconds)")]
        [Min(0.01f)] public float fatalFlashDuration = 0.22f;
        [Min(0f)] public float spriteShakeDuration = 0.24f;
        [Min(0f)] public float spriteShakeDistance = 0.16f;
        [Min(0f)] public float poseHoldDuration = 0.27f;
        [Min(0.1f)] public float animationSpeed = 1f;
        [Min(0f)] public float knockbackDistance = 0.55f;
        [Min(0.01f)] public float knockbackDuration = 0.20f;

        [Header("Ash Dissolve")]
        public Shader ashParticleShader;
        [Min(0.01f)] public float dissolveDuration = 1.30f;
        [Min(0.01f)] public float erosionNoiseScale = 0.29f;
        [Range(0f, 1f)] public float erosionNoiseWeight = 0.28f;
        [Range(0f, 1f)] public float erosionGrain = 0.14f;
        [Min(0f)] public float erosionEdgeDuration = 0.115f;
        public Color erosionEdgeColor = new(0.843f, 0.788f, 0.659f);
        [Range(0, 4)] public int fineAshParticlesPerPixel = 2;
        [Min(0f), Tooltip("Overall size multiplier for both particle sizes.")] public float ashParticleSize = 1f;
        [Min(0f)] public float coarseAshSizeMultiplier = 1.8f;
        [Min(0f)] public float fineAshSizeMultiplier = 2.8f;
        [Range(0f, 1f), Tooltip("Fraction of starting size lost over the particle's lifetime.")]
        public float ashLifetimeShrinkage = 0.25f;
        [Range(0f, 1f), Tooltip("Minimum linear brightness of the strongest colour channel.")]
        public float ashMinimumBrightness = 0.055f;
        [Range(0f, 1f), Tooltip("Fraction of particles that receive the accent boost.")]
        public float ashAccentChance = 0.08f;
        [Range(0f, 0.5f), Tooltip("Extra brightness for accent particles.")]
        public float ashAccentBoost = 0.22f;
        [Range(0f, 0.5f), Tooltip("Adds a small amount of light in each particle's sampled colour.")]
        public float ashEmission = 0.06f;
        [Range(0f, 0.95f), Tooltip("Fraction of the lifetime to hold full opacity before fading.")]
        public float ashFadeStart = 0.45f;
        [Min(0.01f)] public float minAshLifetime = 0.55f;
        [Min(0.01f)] public float maxAshLifetime = 1.42f;
        [Tooltip("Camera-relative wind direction. Positive X is right and positive Y is up.")]
        public Vector2 ashWindDirection = new(1f, 0.4f);
        [Min(0f)] public float ashWindStrength = 1f;
        [Min(0f), Tooltip("Independent upward velocity multiplier.")] public float ashLiftStrength = 1f;
        [Min(0f)] public float ashTurbulence = 1f;
        [Min(0f)] public float ashDispersalSpeed = 1f;
    }
}
