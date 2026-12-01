namespace Game50033
{
    using UnityEngine;

    /// <summary>
    /// Configures Guitar sound effects
    /// </summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Guitar Audio", fileName = "GuitarAudio")]
    public sealed class GuitarAudioTuning : ScriptableObject
    {
        [Header("Primary: Sweeping Combo")]
        [Tooltip("The sound for each combo strike, in order. A longer combo reuses the last entry.")]
        public SoundCue[] comboStrikes = new SoundCue[3];
        [Tooltip("A strike that spends the boost Strum granted.")]
        public SoundCue empoweredStrike = new();

        [Header("Secondary: Strum")]
        [Tooltip("The Strum starts winding up.")]
        public SoundCue strumCast = new();
        [Tooltip("The wave leaves the guitar.")]
        public SoundCue strumTravel = new();

        [Header("Defensive: Backstep Sweep")]
        public SoundCue backstepSweep = new();

        [Header("Special: Overhead Smash")]
        public SoundCue smashWindup = new();
        public SoundCue smashImpact = new();
    }
}
