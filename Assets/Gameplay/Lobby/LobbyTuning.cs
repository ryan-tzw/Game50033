namespace Game50033
{
    using System;
    using UnityEngine;

    [CreateAssetMenu(menuName = "Game50033/Tuning/Lobby", fileName = "LobbyTuning")]
    public sealed class LobbyTuning : ScriptableObject
    {
        public UnreadySettings unready = new();
        public HouseCutawaySettings houseCutaway = new();
        [Header("Tutorial")]
        public CutsceneTuning.SpeakerStyle tutorialSpeaker = new() { speaker = CutsceneSpeaker.TrainingDummy };
        [Tooltip("Alternate speech blips for the tutorial speaker.")]
        public AudioClip[] tutorialVoiceClips = Array.Empty<AudioClip>();
        [Min(0f)] public float tutorialVoiceInterval = 0.11f;
        [Min(0f)] public float tutorialReadySeconds = 3f;
        [Min(0f)] public float tutorialHintDelay = 8f;
        [Min(0f)] public float selectionRumbleSeconds = 0.22f;
        [Range(0f, 1f)] public float selectionRumbleStrength = 0.22f;

        [Serializable]
        public sealed class UnreadySettings
        {
            [Tooltip("Seconds a ready player must stay in the character-select area before returning to character select.")]
            [Min(0f)] public float countdownSeconds = 2f;
            [Tooltip("Seconds after finishing character select before the area can send that player back again. They must also step out of it first.")]
            [Min(0f)] public float reselectCooldownSeconds = 2f;
            [Tooltip("World height above the player's feet where the countdown number is shown.")]
            public float labelHeight = 1.1f;
            public Color labelColor = new(0.45f, 0.9f, 1f);
        }

        [Serializable]
        public sealed class HouseCutawaySettings
        {
            [Tooltip("Distance from the character-select area within which a player makes the house see-through.")]
            [Min(0f)] public float revealRadius = 2.6f;
            [Tooltip("How see-through the house gets (0 invisible, 1 opaque).")]
            [Range(0f, 1f)] public float fadedAlpha = 0.25f;
            [Tooltip("Seconds to fade fully in or out.")]
            [Min(0.01f)] public float fadeSeconds = 0.25f;
        }
    }
}
