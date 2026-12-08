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
        [Min(0f)] public float spriteShakeDuration = 0.20f;
        [Min(0f)] public float spriteShakeDistance = 0.12f;
        [Min(0f)] public float poseHoldDuration = 0.35f;
        [Min(0.1f)] public float animationSpeed = 1f;

        [Header("Black Bolt Retreat")]
        [Min(0f)] public float recoilDistance = 0.55f;
        [Min(0.01f)] public float recoilDuration = 0.20f;
        [Min(0.1f)] public float retreatSpeed = 10f;
    }
}
