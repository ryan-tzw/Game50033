namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Audio;

    /// <summary>
    /// Progression sounds under <c>Assets/Tuning/Flow</c>
    /// Transitions results countdown and Discordance
    /// Played by <see cref="EncounterAudio"/> and the lobby
    /// Empty cues are silent
    /// </summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Flow Audio", fileName = "FlowAudio")]
    public sealed class FlowAudioTuning : ScriptableObject
    {
        [Tooltip("Gameplay SFX mixer group")]
        public AudioMixerGroup output;

        [Header("Scenes")]
        [Tooltip("Scene opens")]
        public SoundCue sceneTransition = new();

        [Header("Results")]
        public SoundCue victory = new() { important = true };
        public SoundCue defeat = new() { important = true };
        public SoundCue resultNavigate = new();
        [Tooltip("Delay before the results sting so it clears the boss defeat sound")]
        [Min(0f)] public float resultsDelay = 0.5f;

        [Header("Ready circle")]
        [Tooltip("Countdown tick")]
        public SoundCue countdownTick = new();
        [Tooltip("Countdown done")]
        public SoundCue readyCircleComplete = new() { important = true };

        [Header("Discordance")]
        [Tooltip("Meter goes up a level")]
        public SoundCue discordanceRise = new() { important = true };
        [Tooltip("Meter drops a level")]
        public SoundCue discordanceDrop = new();
    }
}
