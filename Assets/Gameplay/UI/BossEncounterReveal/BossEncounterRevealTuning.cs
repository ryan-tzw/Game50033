namespace Game50033
{
    using System;
    using UnityEngine;
    using UnityEngine.Audio;
    using UnityEngine.UIElements;

    [CreateAssetMenu(menuName = "Game50033/Tuning/Boss Encounter Reveal", fileName = "BossEncounterReveal")]
    internal sealed class BossEncounterRevealTuning : ScriptableObject
    {
        internal enum SignatureEffect { None, Bark, Bottle, Arc }

        [Serializable]
        internal sealed class Profile
        {
            public string scene;
            public Color accent = Color.white;
            public Color overprint = Color.black;
            [Min(0f)] public float focusHeight = 0.8f;
            [Range(0.65f, 1f)] public float zoom = 0.88f;
            [Min(0f)] public float shakeDistance = 0.12f;
            [Tooltip("part of the reveal used for the pan in")]
            [Range(0.15f, 0.65f)] public float panPortion = 0.30f;
            [Tooltip("part of the reveal used for the return")]
            [Range(0.15f, 0.30f)] public float exitPortion = 0.27f;
            [Tooltip("part of the pan to wait before the ribbons come in")]
            [Range(0f, 0.45f)] public float ribbonDelay = 0.13f;
            [Tooltip("part of the pan where the ribbons finish")]
            [Range(0.5f, 1f)] public float ribbonArrival = 0.93f;
            [Tooltip("flip the ribbon direction")]
            public bool sweepFromRight;
            public Vector2 titleEntryOffset = new(-50f, 15f);
            [Min(0.01f)] public float titleSettleSeconds = 0.23f;
            [Tooltip("how big the title starts before slamming down")]
            [Range(1f, 1.8f)] public float titlePeakScale = 1.4f;
            [Min(0.01f)] public float shakeSeconds = 0.18f;

            [Header("Boss signature")]
            public SignatureEffect signatureEffect;
            public AudioClip signatureClip;
            [Range(0f, 1f)] public float signatureVolume = 0.65f;
            [Tooltip("seconds after the title lands")]
            [Min(0f)] public float signatureDelay = 0.22f;
            [Min(0.01f)] public float signatureDuration = 0.30f;
            [Tooltip("seconds after the effect starts before the clip plays")]
            [Min(0f)] public float signatureClipDelay;
            [Tooltip("fade the clip out after this many seconds, 0 plays all of it")]
            [Min(0f)] public float signatureClipSeconds;
            [Tooltip("bottle sprite for the bottle effect")]
            public Sprite signatureSprite;
        }

        public VisualTreeAsset titleCard;
        public PanelSettings panel;
        public CrescendoUiTheme theme;
        [Tooltip("boss name colour, kept apart from the boss accent so it reads over every ribbon")]
        public Color nameColor = Color.white;
        [Tooltip("dark outline around the boss name, in pixels")]
        [Min(0f)] public float nameOutlineWidth = 3f;
        [Header("Shared reveal audio")]
        public AudioMixerGroup output;
        public AudioClip panSwish;
        [Range(0f, 1f)] public float swishVolume = 0.76f;
        [Tooltip("point in the swish that lands on the title hit")]
        [Min(0f)] public float swishPeakSeconds = 0.484f;
        [Tooltip("lead in before the swish peak")]
        [Min(0.01f)] public float swishLeadSeconds = 0.484f;
        public AudioClip titleStab;
        [Range(0f, 1f)] public float stabVolume = 0.72f;
        [Tooltip("where the hit lands in the clip")]
        [Min(0f)] public float stabTransientSeconds = 0.025f;
        [Tooltip("music volume during the pan")]
        [Range(0f, 1f)] public float musicGain = 0.24f;
        [Min(0.01f)] public float musicDuckSeconds = 0.12f;
        [Tooltip("boss music volume on the title hit, goes back to full on exit")]
        [Range(0f, 1f)] public float titleMusicGain = 0.82f;
        [Min(0f)] public float soundtrackFadeSeconds = 0.065f;

        [Header("Card motion")]
        [Tooltip("seconds the impact frame freezes before the title settles and the shake plays out")]
        [Range(0f, 0.25f)] public float hitStopSeconds = 0.09f;
        [Tooltip("how far the ribbons keep travelling during the hold, in screen widths per second")]
        [Min(0f)] public float ribbonDrift = 0.046f;
        [Tooltip("how fast the title keeps travelling during the hold, in pixels per second")]
        [Min(0f)] public float titleDrift = 14f;
        [Tooltip("extra camera zoom in over the hold, as a part of the focus size")]
        [Range(0f, 0.2f)] public float holdPush = 0.05f;
        [Tooltip("seconds for the ribbons and title to fly off the far side; the camera return keeps its own time")]
        [Min(0.01f)] public float cardExitSeconds = 0.2f;

        [Header("Encounters")]
        public Profile[] profiles = Array.Empty<Profile>();

        internal Profile Find(string scene)
        {
            foreach (var profile in profiles)
                if (profile != null && profile.scene == scene) return profile;
            return null;
        }
    }
}
