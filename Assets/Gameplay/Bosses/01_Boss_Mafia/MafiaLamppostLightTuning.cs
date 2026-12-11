namespace Game50033
{
    using UnityEngine;

    [CreateAssetMenu(menuName = "Game50033/Tuning/Mafia Lamppost Lights")]
    public sealed class MafiaLamppostLightTuning : ScriptableObject
    {
        public bool modulationEnabled = true;
        [Range(0f, .1f)] public float intensityVariation = .025f;
        [Range(0f, .1f)] public float rangeVariation = .015f;
        [Min(0f)] public float noiseSpeed = .22f;
    }
}
