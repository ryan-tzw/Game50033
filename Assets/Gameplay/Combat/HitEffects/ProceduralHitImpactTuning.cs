namespace Game50033
{
    using System;
    using UnityEngine;

    [CreateAssetMenu(menuName = "Game50033/Tuning/Procedural Hit Impact", fileName = "ProceduralHitImpact")]
    public sealed class ProceduralHitImpactTuning : ScriptableObject
    {
        [Serializable]
        public struct Style
        {
            [Min(0.01f)] public float duration;
            [Tooltip("Full width and height of the camera-facing quad, in world units.")]
            [Min(0.01f)] public float quadSize;
            public Color energyColor;
            public Color coreColor;
            [Range(0, 10)] public int fragments;
            [Range(0f, 1f)] public float directionalInfluence;

            public Style(float duration, float quadSize, Color32 energy, Color32 core, int fragments)
            {
                this.duration = duration;
                this.quadSize = quadSize;
                energyColor = energy;
                coreColor = core;
                this.fragments = fragments;
                directionalInfluence = 0.8f;
            }
        }

        public Material material;
        public Style normal = new(0.16f, 1.42f, new(229, 203, 166, 255), new(255, 245, 223, 255), 4);
        public Style big = new(0.26f, 1.97f, new(241, 179, 66, 255), new(255, 228, 160, 255), 8);
        public Style resonance = new(0.24f, 2.04f, new(177, 122, 255, 255), new(255, 240, 206, 255), 10);

        public Style GetStyle(HitEffectRequest.Type type) => type switch
        {
            HitEffectRequest.Type.Big => big,
            HitEffectRequest.Type.Resonance => resonance,
            _ => normal
        };
    }
}
