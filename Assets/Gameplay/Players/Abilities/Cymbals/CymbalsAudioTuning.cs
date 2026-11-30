namespace Game50033
{
    using UnityEngine;

    /// <summary>
    /// Cymbals sound effects (<c>Assets/Tuning/Instruments/Cymbals/CymbalsAudio.asset</c>). An empty cue is silent.
    /// Combo hit sounds and the successful-parry sound belong to <c>CymbalsHitEffect</c> and <c>CymbalsParryEffect</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Cymbals Audio", fileName = "CymbalsAudio")]
    public sealed class CymbalsAudioTuning : ScriptableObject
    {
        [Header("Primary: five-hit combo")]
        [Tooltip("The sound for each combo hit as the cymbals meet, in order last entry here would be used as the finishing clash.")]
        public SoundCue[] comboHits = new SoundCue[5];

        [Header("Secondary: Throw")]
        public SoundCue throwOut = new();
        [Tooltip("Recasting the thrown cymbal.")]
        public SoundCue recast = new();
        [Tooltip("The cymbal returns to the player, or the player dashes to it.")]
        public SoundCue catchCymbal = new();

        [Header("Defensive: Parry")]
        public SoundCue parryRaise = new();

        [Header("Special: Crash")]
        public SoundCue crashWindup = new();
        public SoundCue crashImpact = new();
    }
}
