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
        [Min(0f)] public float ashParticleSize = 1f;
        [Min(0.01f)] public float minAshLifetime = 0.55f;
        [Min(0.01f)] public float maxAshLifetime = 1.42f;
        public Vector2 ashWindDirection = new(1f, 0.4f);
        [Min(0f)] public float ashWindStrength = 1f;
        [Min(0f)] public float ashTurbulence = 1f;
        [Min(0f)] public float ashDispersalSpeed = 1f;
    }
}
