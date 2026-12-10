namespace Game50033
{
    using UnityEngine;

    [CreateAssetMenu(menuName = "Game50033/Tuning/Player Dust", fileName = "PlayerDustTuning")]
    public sealed class PlayerDustTuning : ScriptableObject
    {
        public Material material;
        [Header("Walking")]
        public bool walkingEnabled = true;
        [Tooltip("Particles per second at the player's base walk speed.")]
        [Min(0f)] public float walkingRate = 7f;

        [Header("Dodge")]
        public bool dodgeEnabled = true;
        [Min(0)] public int dodgeBurstCount = 12;
        [Tooltip("Particles per second at the dodge's average travel speed.")]
        [Min(0f)] public float dodgeTrailRate = 12f;
        [Min(0f)] public float dodgeBurstSizeMultiplier = 1.6f;
        [Min(0f)] public float dodgeTrailSizeMultiplier = 1.25f;

        [Header("Dodge Burst")]
        [Min(0f)] public float dodgeBurstArcRadius = .28f;
        [Range(0f, 170f)] public float dodgeBurstArcAngle = 150f;
        [Min(.01f)] public float dodgeBurstLifetime = .62f;
        [Range(0f, 1f)] public float dodgeBurstOpacity = .65f;
        [Min(0f)] public float dodgeBurstBackwardSpeed = 1.8f;
        [Range(.1f, 1f)] public float dodgeBurstVerticalScale = .62f;

        [Header("Puffs")]
        public Color color = new Color32(187, 179, 161, 255);
        [Range(0f, 1f)] public float opacity = .48f;
        [Min(.01f)] public float lifetime = .34f;
        public Vector2 lifetimeVariation = new Vector2(.75f, 1.25f);
        [Min(.01f)] public float size = .28f;
        public Vector2 sizeVariation = new Vector2(.55f, 1.35f);
        [Min(0f)] public float heightAboveFeet = .045f;
        [Min(0f)] public float spawnSpread = .05f;
        [Min(0f)] public float backwardSpeed = .55f;
        [Min(0f)] public float lateralSpeed = .42f;
        [Min(0f)] public float riseSpeed = .28f;
        [Min(0f)] public float drag = 3.8f;
    }
}
