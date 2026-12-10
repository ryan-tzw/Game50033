namespace Game50033
{
    using System;
    using UnityEngine;
    using UnityEngine.Serialization;

    /// <summary>
    /// Authored settings of the boarding school bus ride, the short cutscene after a Full Set defeat: fades,
    /// how fast the road slides past, the bus's bounce, the sign and the sound slots. Scenery placement is in the
    /// BoardingSchoolBus scene; shared cutscene presentation (letterbox, skip) stays in Cutscene Tuning.
    /// </summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Bus Ride Cutscene", fileName = "BusRideTuning")]
    public sealed class BusRideTuning : ScriptableObject
    {
        [Serializable]
        public sealed class Sound
        {
            [Tooltip("Leave empty for silence.")]
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 0.7f;
        }

        [Header("Fades")]
        [Tooltip("Seconds on black before the ride fades in. The hold and fade out of the lost fight are in GameFlow "
            + "(Defeat Ride Hold / Fade Seconds), since they happen in the boss scene.")]
        [Min(0f)] public float holdOnBlackSeconds = 0.5f;
        [Min(0f)] public float fadeInSeconds = 1f;
        [Tooltip("Seconds to fade to black at the end (or on a skip), before the run summary.")]
        [Min(0f)] public float fadeOutSeconds = 1.2f;

        [Header("Road")]
        [Tooltip("World units per second the road and scenery slide backwards past the bus.")]
        [Min(0f)] public float scrollSpeed = 6f;
        [Tooltip("Speed of each scenery layer relative to the road, in the scene's layer order. The ride camera "
            + "has perspective, so 1 everywhere already gives depth; lower a far layer to exaggerate it.")]
        public float[] layerSpeeds = { 1f, 1f, 1f, 1f };

        [Header("Departure")]
        [Tooltip("Seconds into the ride when the camera stops following and the bus drives off ahead. "
            + "Past the ride's end (or below 0) it never does.")]
        public float departAt = 4.4f;
        [Tooltip("Seconds over which the road slows to a stop while the bus picks up the same speed.")]
        [Min(0.01f)] public float departBlendSeconds = 1f;

        [Header("Bus")]
        [Tooltip("Height of the bus's steady bounce, world units.")]
        [Min(0f)] public float bobHeight = 0.04f;
        [Tooltip("Bounces per second.")]
        [Min(0f)] public float bobRate = 2.4f;
        [Tooltip("Radius of the bus's wheels in world units, so they turn at road speed.")]
        [Min(0.01f)] public float wheelRadius = 0.36f;
        [Tooltip("Written on the bus's side.")]
        public string signText = "BOARDING SCHOOL";
        public Color signColor = new(0.16f, 0.12f, 0.1f, 1f);

        [Header("Sound")]
        [Tooltip("The bus's own sound (engine, pulling away), on the scene's Gameplay SFX source. It starts with the "
            + "ride, at the same moment Depart At counts from, so a sound's pull-away can be lined up with Depart At. "
            + "Fades out with the screen.")]
        [FormerlySerializedAs("rideLoop")]
        public Sound rideSound = new();
        [Tooltip("Loop the ride sound (for a steady engine hum); off plays it once.")]
        public bool loopRideSound;
        [Tooltip("The ride's music, played through the Music Manager so it replaces whatever was playing. "
            + "Empty: silence. Fades out with the screen at the end.")]
        public Sound music = new();
    }
}
