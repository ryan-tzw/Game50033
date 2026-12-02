namespace Game50033
{
    using NUnit.Framework;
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
    /// Timing and player placement for the arena entry
    [CreateAssetMenu(menuName = "Game50033/Tuning/Boss Intro", fileName = "BossIntros")]
    public sealed class BossIntroTuning : ScriptableObject
    {
        public List<IntroEntry> intros = new();
    }
}
