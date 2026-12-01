namespace Game50033
{
    using UnityEngine;

    /// <summary>
    /// Lobby sounds under <c>Assets/Tuning/Lobby</c> played by <see cref="LobbyAudio"/>
    /// Empty cues are silent
    /// </summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Lobby Audio", fileName = "LobbyAudio")]
    public sealed class LobbyAudioTuning : ScriptableObject
    {
        [Header("Players")]
        public SoundCue playerJoined = new();
        public SoundCue playerLeft = new();

        [Header("Character selection")]
        [Tooltip("Highlight moves and variants alternate")]
        public SoundCue browse = new();
        [Tooltip("Class cue layered on browse and matched by display name")]
        public ClassCue[] classSelect = System.Array.Empty<ClassCue>();
        [Tooltip("Character picked")]
        public SoundCue confirm = new();
        [Tooltip("Layered on confirm as the player is ready")]
        public SoundCue ready = new() { important = true };
        [Tooltip("Character taken or failed to spawn")]
        public SoundCue invalid = new();
        [Tooltip("Player steps into the unready ring")]
        public SoundCue unready = new();

        [Header("Starting the run")]
        [Tooltip("Start zone countdown tick")]
        public SoundCue countdownTick = new();
        [Tooltip("Run begins")]
        public SoundCue startGame = new() { important = true };

        [System.Serializable]
        public struct ClassCue
        {
            [Tooltip("Matches if the character name contains this text ignoring case")]
            public string nameContains;
            public SoundCue cue;
        }
    }
}
