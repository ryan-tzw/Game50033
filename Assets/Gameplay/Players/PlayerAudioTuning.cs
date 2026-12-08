namespace Game50033
{
    using System;
    using UnityEngine;

    /// <summary>
    /// Sounds every player shares
    /// </summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Player Audio", fileName = "PlayerAudio")]
    public sealed class PlayerAudioTuning : ScriptableObject
    {
        [Serializable]
        private struct SceneRevivalLevel
        {
            public string scene;
            [Range(0f, 1f)] public float level;
        }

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

        // Using this to tune revive sounds 
        [Tooltip("Revival volume multipliers for individual scenes.")]
        [SerializeField] private SceneRevivalLevel[] sceneRevivalLevels = Array.Empty<SceneRevivalLevel>();

        [Header("Ability readiness")]
        [Tooltip("Secondary Defensive or Special cooldown ends")]
        public SoundCue abilityReady = new();
        [Tooltip("Cooldowns under this length stay silent")]
        [Min(0f)] public float minCooldownForReadyCue = 2f;

        internal float RevivalLevelFor(string scene)
        {
            foreach (var entry in sceneRevivalLevels)
                if (entry.scene == scene) return entry.level;
            return 1f;
        }
    }
}
