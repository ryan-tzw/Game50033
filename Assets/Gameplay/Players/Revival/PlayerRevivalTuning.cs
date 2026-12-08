namespace Game50033
{
    using UnityEngine;

    [CreateAssetMenu(menuName = "Game50033/Tuning/Player Revival", fileName = "PlayerRevival")]
    public sealed class PlayerRevivalTuning : ScriptableObject
    {
        [Header("Downed marker")]
        [Min(1f)] public float countdownHeightAt1080 = 38f;
        [Min(0.01f)] public float ringScale = 1.3f;
        public Color ringTrack = new(0.16f, 0.10f, 0.20f, 0.88f);
        public Color blockedRing = new(0.8f, 0.76f, 0.85f, 0.85f);

        [Header("Healing pillar")]
        [Min(0.01f)] public float beamLeadSeconds = 3f;
        [Min(0.01f)] public float pillarWidth = 2.15f;
        [Min(0.01f)] public float pillarHeight = 2.7f;
        [Range(0f, 2f)] public float initialIntensity = 0.55f;
        [Range(0f, 2f)] public float peakIntensity = 1.55f;
        [Range(0f, 2f)] public float finishIntensity = 1.35f;

        [Header("Controller pulse")]
        [Min(0f)] public float rumbleSeconds = 0.3f;
        [Range(0f, 1f)] public float rumbleLow = 0.45f;
        [Range(0f, 1f)] public float rumbleHigh = 0.7f;
    }
}
