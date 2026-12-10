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

        [Header("Zone aurora")]
        public ZoneAuroraSettings zoneAurora = new();
        public TrainingAuroraSettings trainingAurora = new();

        [Header("Zone typography")]
        public Font zoneTitleFont;
        public Color titleOverprintColour = new Color32(239, 130, 107, 255);
        public Color titleOutlineColour = new Color32(28, 23, 34, 255);
        public ZoneTitleSettings onwardTitle = new()
        {
            text = "ONWARD", offset = new Vector3(0f, .68f, 0f), yaw = -10f, tilt = 12f, bobAmplitude = .035f
        };
        public ReadinessIndicatorSettings onwardReadinessIndicators = new();
        public ZoneTitleSettings changeClassTitle = new()
        {
            text = "CHANGE CLASS", offset = new Vector3(-.08f, 2.55f, 1.65f), size = .39f, yaw = 6f, tilt = 14f,
            tint = new Color32(183, 173, 187, 255), bobAmplitude = .018f
        };

        [Serializable]
        public sealed class ZoneAuroraSettings
        {
            [Min(.01f)] public float curtainHeight = .85f;
            [Min(0f)] public float startFadeInSeconds = .2f;
            [Min(1f)] public float startRewindSpeedMultiplier = 2f;
            [Min(.01f)] public float unreadyHeightMultiplier = .85f;
            [Min(0f)] public float unreadyFadeInSeconds = .22f;
            [Min(0f)] public float unreadyFadeOutSeconds = .28f;
            [Min(.01f)] public float haloHalfWidth = .24f;
            [Range(0f, 1f)] public float idleHaloVisibility = .20f;
            [Min(0f)] public float intensity = 1.1f;
            [Min(0f)] public float upwardSpeed = 1f;
            [Min(.1f)] public float ringsPerHeight = 2.8f;
            [Range(.01f, .45f)] public float ringWidth = .19f;
            [Range(.01f, .5f)] public float crestWidth = .17f;
            [Min(0f)] public float crestIntensity = .16f;
            [Range(0f, 1f)] public float toonStylisation = .85f;
            [Range(2, 8)] public int lightLevels = 4;
            [Min(.01f)] public float completionPulseSeconds = .38f;
        }

        [Serializable]
        public sealed class TrainingAuroraSettings
        {
            public Color tint = new Color32(222, 173, 97, 255);
            public Color highlight = new Color32(243, 228, 207, 255);
            [Min(0.01f)] public float height = 0.24f;
            [Min(0.01f)] public float haloHalfWidth = 0.22f;
            [Min(0f)] public float intensity = 0.83f;
            [Range(0f, 1f)] public float haloVisibility = 0.64f;
            [Range(0f, 1f)] public float wispOpacity = 0.26f;
            [Min(0.01f)] public float fadeInSeconds = 0.17f;
            [Min(0.01f)] public float fadeOutSeconds = 0.24f;
        }

        [Serializable]
        public sealed class ZoneTitleSettings
        {
            public string text;
            [Min(.01f)] public float size = .52f;
            public float tracking = .015f;
            [Tooltip("World-unit offset in the title frame: right, up, and rear for Onward or outward from the house facade.")]
            public Vector3 offset;
            public float yaw, tilt;
            [Tooltip("Onward only. Added to the gameplay circle radius.")]
            public float radialOffset = .06f;
            [Tooltip("Onward only. Maximum angular span of the text.")]
            [Range(10f, 170f)] public float arcSpan = 104f;
            public bool showOverprint = true;
            [Tooltip("Overprint offset relative to the font size in the title's local plane.")]
            public Vector2 overprintOffset = new(.065f, -.075f);
            public bool showOutline = true;
            [Tooltip("Outline width relative to the font size.")]
            [Range(0f, .15f)] public float outlineWidth = .055f;
            [Min(0f)] public float bobAmplitude;
            [Min(.1f)] public float bobPeriod = 4.8f;

            public Color tint = new Color32(239, 130, 107, 255);
            public Color highlight = new Color32(243, 228, 207, 255);
            [Range(0f, 1f)] public float opacity = .94f;
            [Range(0f, 1f)] public float bandIntensity = .22f;
            [Min(.025f)] public float bandSpacing = .17f;
            public float bandSpeed = .11f;
            [Range(2, 8)] public int lightLevels = 4;
        }

        [Serializable]
        public sealed class ReadinessIndicatorSettings
        {
            [Tooltip("Indicator half-size relative to the Onward title size.")]
            [Min(0f)] public float size = .095f;
            [Tooltip("Centre-to-centre spacing along the arc relative to the Onward title size.")]
            [Min(0f)] public float spacing = .32f;
            [Tooltip("Vertical offset relative to the Onward title size. Negative moves the row down.")]
            public float verticalOffset = -.54f;
        }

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
            [Tooltip("How see-through the house gets (0 invisible, 1 opaque).")]
            [Range(0f, 1f)] public float fadedAlpha = 0.25f;
            [Tooltip("Seconds to fade fully in or out.")]
            [Min(0.01f)] public float fadeSeconds = 0.25f;
        }
    }
}
