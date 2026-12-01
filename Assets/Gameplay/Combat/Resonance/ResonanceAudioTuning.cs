namespace Game50033
{
    using UnityEngine;

    /// <summary>
    /// Reverberation and Resonance sounds
    /// </summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Resonance Audio", fileName = "ResonanceAudio")]
    public sealed class ResonanceAudioTuning : ScriptableObject
    {
        [Header("Reverberation")]
        [Tooltip("REV placed")]
        public SoundCue reverberationCreated = new();

        [Header("Resonance all effects")]
        [Tooltip("Teammate attack triggers a REV and plays with every effect below")]
        public SoundCue resonance = new() { important = true };

        [Header("Layered on top by effect")]
        public SoundCue burst = new();
        public SoundCue sustain = new();
        public SoundCue reprise = new();
        public SoundCue encore = new();
        public SoundCue amp = new();
    }
}
