namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Audio;

    [CreateAssetMenu(menuName = "Game50033/Tuning/Boss 3 Attack Audio", fileName = "Boss3AttackAudio")]
    public sealed class Boss3AttackAudioTuning : ScriptableObject
    {
        public AudioMixerGroup output;
        [Range(0f, 1f)] public float volume = 1f;
        [Header("Bouncing Arc")]
        public SoundCue arcWindup = new(), arcDischarge = new(), arcRicochet = new();
        [Header("Homing Spark")]
        public SoundCue sparkWarning = new(), sparkLaunch = new(), sparkImpact = new();
        [Header("Spiral Surge")]
        public SoundCue spiralBuildup = new(), spiralSlam = new(), spiralBolt = new();
        [Header("Electric Knives")]
        public SoundCue knifeTracking = new(), knifeLock = new(), knifeThrow = new(), knifeLanding = new();
        [Header("Storm Wheel")]
        public SoundCue stormCharge = new(), stormLoop = new();
        [Min(0f)] public float stormFadeSeconds = 0.25f;
        [Header("Dashes")]
        public SoundCue reposition = new();
        [Range(0.5f, 2f)] public float repositionPitch = 1.12f;
        public SoundCue dashWarning = new(), dashMovement = new(), dashSlash = new();
        [Header("Recall and Overload")]
        public SoundCue recallWarning = new(), recallReturn = new(), overload = new();
        [Header("Tether Network")]
        public SoundCue tetherActivation = new(), tetherLoop = new();
    }
}
