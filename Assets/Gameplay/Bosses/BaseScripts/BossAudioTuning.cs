namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Audio;

    /// <summary>
    /// Non-attack sounds for one boss under <c>Assets/Tuning/Bosses</c>
    /// <see cref="EncounterAudio"/> plays them from <see cref="IEncounterBoss"/> events
    /// Attack sounds stay in <see cref="BossAttackAudioTuning"/>
    /// Empty cues are silent
    /// </summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Boss Audio", fileName = "BossAudio")]
    public sealed class BossAudioTuning : ScriptableObject
    {
        [Tooltip("Gameplay SFX mixer group")]
        public AudioMixerGroup output;
        public AudioClip ambience;
        [Range(0f, 1f)] public float explorationLevel = 0.17f;
        [Range(0f, 1f)] public float combatLevel = 0.045f;
        [Min(0.05f)] public float fadeSeconds = 1.2f;
        public SoundCue approach = new();
        [Min(0f)] public float approachDistance = 7f;
        public SoundCue idle = new();
        [Min(1f)] public float idleInterval = 16f;

        [Tooltip("Fight starts")]
        public SoundCue intro = new();
        [Tooltip("Boss takes a hit and is throttled since players hit together")]
        public SoundCue hurt = new() { minInterval = 0.4f };
        [Tooltip("Next phase starts")]
        public SoundCue phaseChange = new() { important = true };
        public SoundCue defeated = new() { important = true };
    }
}
