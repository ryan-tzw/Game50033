namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;

    [System.Serializable]
    public struct IntroEntry
    {
        [Header("Intro")]
        public string name;
        [Min(0f)] public float panTime;
        [Min(0f)] public float focusTime;

    }
    [CreateAssetMenu(menuName = "Game50033/Tuning/Boss Intro", fileName = "BossIntros")]
    public sealed class BossIntroTuning : ScriptableObject
    {
        public List<IntroEntry> intros = new();

        [Header("Player entrance")]
        [Min(0f)] public float playerSpacing = 1.5f;
        [Tooltip("Maximum scripted walk speed in units per second.")]
        [Min(0.1f)] public float walkSpeed = 2f;
        [Tooltip("Optional source for the walk duration and easing.")]
        [SerializeField] private BossIntroTuning sharedWalkTiming;
        [Tooltip("Shared arrival time after the scripted walk begins.")]
        [Min(0.1f)] public float entranceWalkDuration = 1.65f;
        [Tooltip("How close players need to get before moving to the next point")]
        [Min(0.01f)] public float entranceArrivalDistance = 0.05f;
        [Tooltip("Fraction of the walk used to accelerate.")]
        [Range(0.05f, 0.45f)] public float entranceEaseInFraction = 0.12f;
        [Tooltip("Fraction of the walk used to slow down into the final position.")]
        [Range(0.05f, 0.45f)] public float entranceEaseFraction = 0.25f;

        internal BossIntroTuning WalkTiming => sharedWalkTiming != null ? sharedWalkTiming : this;
    }
}
