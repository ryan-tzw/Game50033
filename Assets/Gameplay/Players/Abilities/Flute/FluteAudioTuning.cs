namespace Game50033
{
    using UnityEngine;

    /// <summary>
    /// Configures Flute sound effects
    /// </summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Flute Audio", fileName = "FluteAudio")]
    public sealed class FluteAudioTuning : ScriptableObject
    {
        [Header("Primary: Homing Note")]
        public SoundCue homingNote = new();

        [Header("Secondary: Rapid Shot")]
        public SoundCue rapidShot = new();

        [Header("Special: Charged Shot")]
        [Tooltip("Starts when the charge begins, stops on release or cancel.")]
        public SoundCue chargeStart = new();
        [Tooltip("Once, when the charge reaches full.")]
        public SoundCue chargeReady = new();
        public SoundCue chargeRelease = new();

        [Header("Defensive: Evasive Step")]
        public SoundCue evasiveStep = new();
        [Tooltip("An attack is actually avoided during the Evasive Step.")]
        public SoundCue evasionSuccess = new();

        [Header("Voice shaping (warmer, lower, softer attack")]
        [Tooltip("Homing Note.")]
        public FluteVoiceShaping primaryShaping = new() { pitchSemitones = -12f, lowPassHz = 3000f, fadeInMs = 10f, maxSeconds = 0f };
        [Tooltip("Rapid Shot.")]
        public FluteVoiceShaping secondaryShaping = new() { pitchSemitones = -12f, lowPassHz = 3000f, fadeInMs = 10f, maxSeconds = 0f };
        [Tooltip("Charge start, charge ready and charge release.")]
        public FluteVoiceShaping specialShaping = new() { pitchSemitones = -7f, lowPassHz = 3000f, fadeInMs = 10f, maxSeconds = 0f };
        [Tooltip("Evasive Step and successful evasion.")]
        public FluteVoiceShaping defensiveShaping = new() { pitchSemitones = -12f, lowPassHz = 3000f, fadeInMs = 10f, maxSeconds = 0f };

        [Header("Projectile hits")]
        [Tooltip("A Homing Note lands")]
        public SoundCue homingHit = new();
        [Tooltip("Rapid Shot lands, plays on every pulse")]
        public SoundCue rapidHit = new();
        public FluteVoiceShaping homingHitShaping = new() { pitchSemitones = -12f, lowPassHz = 3000f, fadeInMs = 8f, maxSeconds = 0f, fadeOutMs = 80f };
        public FluteVoiceShaping rapidHitShaping = new() { pitchSemitones = -12f, lowPassHz = 3000f, fadeInMs = 8f, maxSeconds = 0f, fadeOutMs = 80f };

        [Header("Per-player sound limits")]
        [Tooltip("Shortest time between two Homing Note sounds from one player.")]
        [Min(0f)] public float primaryMinInterval = 0.6f;
        [Tooltip("Shortest time between two Rapid Shot sounds from one player")]
        [Min(0f)] public float secondaryMinInterval = 0.4f;
        [Tooltip("Shortest time between two Homing hit sounds from one player.")]
        [Min(0f)] public float homingHitMinInterval = 0.15f;
        [Tooltip("Shortest time between two Rapid Shot hit sounds from one player, note to keep it under the pulse spacing (0.12 s) to make sure that every pulse is heard.")]
        [Min(0f)] public float rapidHitMinInterval = 0.08f;
    }
}
