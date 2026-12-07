namespace Game50033
{
    using UnityEngine;

    /// <summary>
    /// Configures Trombone sound effects
    /// </summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Trombone Audio", fileName = "TromboneAudio")]
    public sealed class TromboneAudioTuning : ScriptableObject
    {
        [Header("Primary: Pressure Shot")]
        [Tooltip("Variants alternate from shot to shot.")]
        public SoundCue pressureShot = new();

        [Header("Secondary: Command Zone")]
        public SoundCue zonePlace = new();
        [Tooltip("Loops while the zone exists, stops when it ends.")]
        public SoundCue zoneHum = new();
        [Tooltip("The zone ends.")]
        public SoundCue zoneExpire = new();

        [Header("Defensive: Guard")]
        public SoundCue guardRaise = new();
        [Tooltip("An attack is actually blocked.")]
        public SoundCue guardSuccess = new();

        [Header("Special: Pressure Blast")]
        public SoundCue blastWindup = new();
        public SoundCue blastRelease = new();
    }
}
