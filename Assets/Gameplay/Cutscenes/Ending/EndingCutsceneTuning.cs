namespace Game50033
{
    using System;
    using UnityEngine;

    /// <summary>
    /// Authored settings of the game's ending (after the final Full Set victory over Boss 3): camera shots on the
    /// ending Timeline's clock, where the joined siblings stand around the fallen DJ, when they start celebrating,
    /// and the "The End" screen. Dialogue wording is in the ending's Dialogue Script; shared cutscene presentation
    /// (dialogue box, skip, voices) stays in Cutscene Tuning.
    /// </summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Ending Cutscene", fileName = "EndingCutsceneTuning")]
    public sealed class EndingCutsceneTuning : ScriptableObject
    {
        [Serializable]
        public sealed class Shot
        {
            [Tooltip("Seconds on the ending Timeline. The camera eases from the previous shot to this one, arriving at this time. "
                + "The Timeline holds while a line waits for a press, so the camera holds too.")]
            [Min(0f)] public float time;
            [Tooltip("Ground point at the centre of the screen, in world space (the arena centre is 0, 0, 0).")]
            public Vector3 focus;
            [Tooltip("Orthographic camera size; smaller is closer. Boss 3's gameplay camera is 5.85.")]
            [Min(0.5f)] public float size = 3f;
        }

        [Serializable]
        public sealed class DownedBoss
        {
            [Tooltip("Frames in order: the resting pose first, then the spark frames. Loops back to the first.")]
            public Sprite[] frames = Array.Empty<Sprite>();
            [Tooltip("Seconds the resting pose (first frame) holds, picked at random between x and y each time, "
                + "so the crackles don't come on a beat.")]
            public Vector2 restSeconds = new(1.2f, 2.6f);
            [Tooltip("Seconds each spark frame shows.")]
            [Min(0.01f)] public float sparkFrameSeconds = 0.08f;
        }

        [Serializable]
        public sealed class Sound
        {
            [Tooltip("Leave empty for silence.")]
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 0.8f;
        }

        [Header("Fades")]
        [Tooltip("Seconds to fade the victory screen to black before the ending starts.")]
        [Min(0f)] public float fadeToBlackSeconds = 0.6f;
        [Tooltip("Seconds to fade in on the siblings once the cast is in place.")]
        [Min(0f)] public float fadeInSeconds = 1.2f;
        [Tooltip("Seconds to fade to black after the last line (or a skip), before \"The End\".")]
        [Min(0f)] public float fadeOutSeconds = 1.5f;

        [Header("Downed DJ")]
        [Tooltip("Arena point the siblings gather round; keep it under the Downed DJ in the Boss 3 scene.")]
        public Vector3 stageCentre = Vector3.zero;
        public DownedBoss downedBoss = new();

        [Header("Camera")]
        [Tooltip("Camera keys in Timeline time, in order. Before the first key the camera sits on it; after the last it holds.")]
        public Shot[] shots = Array.Empty<Shot>();

        [Header("Siblings")]
        [Tooltip("Where each joined sibling stands, relative to the fallen DJ, when two players won.")]
        public Vector3[] twoSiblings = { new(-1.5f, 0f, -0.7f), new(1.5f, 0f, -0.7f) };
        [Tooltip("Three players.")]
        public Vector3[] threeSiblings = { new(-1.7f, 0f, -0.3f), new(0f, 0f, -1.2f), new(1.7f, 0f, -0.3f) };
        [Tooltip("Four players.")]
        public Vector3[] fourSiblings = { new(-1.9f, 0f, 0.3f), new(-0.8f, 0f, -1.1f), new(0.8f, 0f, -1.1f), new(1.9f, 0f, 0.3f) };
        [Tooltip("Timeline second from which the siblings jump for joy.")]
        [Min(0f)] public float celebrateFrom = 14.5f;
        [Tooltip("Dialogue line (by id) the siblings say together while celebrating; its sound plays when it appears.")]
        public string cheerLineId = "end_yay";
        [Tooltip("Plays when the siblings' cheer line appears (a \"yay\").")]
        public Sound cheerSound = new();

        [Header("Crowd")]
        [Tooltip("Looping crowd cheer. Starts at this Timeline second and fades out with the screen.")]
        public Sound crowdCheer = new();
        [Min(0f)] public float crowdCheerFrom = 6.2f;
        [Tooltip("Seconds for the crowd cheer to swell in.")]
        [Min(0f)] public float crowdCheerFadeIn = 0.8f;

        [Header("The End")]
        public string title = "The End";
        [Tooltip("Seconds for the title to fade in once the screen is black.")]
        [Min(0f)] public float titleFadeSeconds = 1.5f;
        [Tooltip("Seconds the title holds alone before the run summary opens.")]
        [Min(0f)] public float titleHoldSeconds = 2f;
        [Min(1f)] public float titleSize = 120f;
        public string mainMenuOption = "Back to Main Menu";
        public string lobbyOption = "Back to Lobby";
        [Tooltip("Shown under the vote once the run summary is confirmed.")]
        public string choiceInstructions = "Move to choose. Press confirm to vote or undo your vote.";
    }
}
