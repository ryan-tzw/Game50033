namespace Game50033
{
    using UnityEngine;

    [CreateAssetMenu(menuName = "Game50033/Tuning/Boss Attack Audio", fileName = "BossAttackAudio")]
    public sealed class BossAttackAudioTuning : ScriptableObject
    {
        public AudioClip windUpSound;
        public AudioClip releaseSound;
        [Tooltip("Projectile hit on a player and the hurt sound still plays")]
        public AudioClip impactSound;

        public SoundCue minionStep = new();
        public SoundCue reload = new();
        public SoundCue landing = new();
        public SoundCue fireLoop = new();
        public UnityEngine.Audio.AudioMixerGroup output;
        [Min(0.1f)] public float stepDistance = 1.3f;
        [Min(0f)] public float repeatReleaseInterval;
        [System.NonSerialized] internal float lastRelease = float.NegativeInfinity;
        [Range(0f, 1f)] public float volume = 1f;
    }
}
