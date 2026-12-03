using System;
using UnityEngine;

namespace Game50033
{
    [CreateAssetMenu(menuName = "Crescendo/Boss 3/Spectator Crowd")]
    public sealed class Boss3SpectatorCrowdTuning : ScriptableObject
    {
        [Serializable]
        internal struct CrowdLoop
        {
            [SerializeField] internal string name;
            [SerializeField] internal Sprite[] frames;
        }

        [SerializeField, Min(0f)] internal float framesPerSecond = 4f;
        [SerializeField, Min(0f)] internal float speedVariation = 0.24f;
        [SerializeField] internal CrowdLoop[] loops;
    }
}
