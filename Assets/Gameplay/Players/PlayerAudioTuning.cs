namespace Game50033
{
    using UnityEngine;

    /// <summary>
    /// Sounds every player shares
    /// </summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Player Audio", fileName = "PlayerAudio")]
    public sealed class PlayerAudioTuning : ScriptableObject
    {
        [Header("Movement")]
        public SoundCue dodge = new();
        public SoundCue softFootstep = new();
        public SoundCue hardFootstep = new();
        [Min(0.1f)] public float stride = 1.25f;
        public string softGroundScene = "BossOneScene";

        [Header("Health")]
        [Tooltip("Hit that leaves the player up and variants alternate")]
        public SoundCue hurt = new();
        [Tooltip("Hit that downs a player and replaces hurt")]
        public SoundCue downed = new();
        [Tooltip("Auto revive")]
        public SoundCue revived = new();

        [Header("Ability readiness")]
        [Tooltip("Secondary Defensive or Special cooldown ends")]
        public SoundCue abilityReady = new();
        [Tooltip("Cooldowns under this length stay silent")]
        [Min(0f)] public float minCooldownForReadyCue = 2f;
    }
}
