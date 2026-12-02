namespace Game50033
{
    using System.Collections.Generic;
    // using NUnit.Framework;
    using UnityEngine;

    [System.Serializable]
    public struct IntroEntry
    {
        [Header("Intro")]
        public string name;
        [Min(0f)] public float panTime;
        [Min(0f)] public float focusTime;

    }
    /// Timing and player placement for the arena entry
    [CreateAssetMenu(menuName = "Game50033/Tuning/Boss Intro", fileName = "BossIntros")]
    public sealed class BossIntroTuning : ScriptableObject
    {
        public List<IntroEntry> intros = new();

        [Header("Player entrance")]
        [Min(0f)] public float playerSpacing = 1.5f;
        [Min(0.1f)] public float walkSpeed = 2f;
        [Tooltip("Target maximum walk-in duration")]
        [Min(0.1f)] public float entranceWalkDuration = 1.25f;
        [Tooltip("Fraction used to speed up and slow down at each end")]
        [Range(0.05f, 0.45f)] public float entranceEaseFraction = 0.25f;
    }
}
